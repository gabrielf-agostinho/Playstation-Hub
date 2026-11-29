mod backend;
mod http_probe;

use std::path::{Path, PathBuf};
use std::sync::atomic::{AtomicBool, Ordering};
use std::sync::mpsc::{Receiver, RecvTimeoutError};
use std::sync::Mutex;
use std::thread;
use std::time::{Duration, Instant};

use tauri::{AppHandle, Manager, RunEvent, State, Url, WebviewWindow};

use backend::{BackendProcess, ControlLine};

const MAIN_WINDOW: &str = "main";
const BACKEND_PATH_VARIABLE: &str = "PSHUB_BACKEND_PATH";
const READY_TIMEOUT: Duration = Duration::from_secs(60);
const HEALTH_TIMEOUT: Duration = Duration::from_secs(30);
const SHUTDOWN_TIMEOUT: Duration = Duration::from_secs(8);
const SUPERVISOR_INTERVAL: Duration = Duration::from_millis(500);

#[cfg(windows)]
const BACKEND_EXECUTABLE: &str = "PlayStationHub.Api.exe";
#[cfg(not(windows))]
const BACKEND_EXECUTABLE: &str = "PlayStationHub.Api";

#[cfg(windows)]
const RUNTIME_IDENTIFIER: &str = "win-x64";
#[cfg(not(windows))]
const RUNTIME_IDENTIFIER: &str = "linux-x64";

struct DesktopState {
    backend: Mutex<Option<BackendProcess>>,
    logs_directory: Mutex<Option<PathBuf>>,
    splash_url: Mutex<Option<Url>>,
    starting: AtomicBool,
    exiting: AtomicBool,
}

struct StartupFailure {
    message: String,
    details: String,
}

impl StartupFailure {
    fn new(message: impl Into<String>, details: impl Into<String>) -> Self {
        Self { message: message.into(), details: details.into() }
    }
}

pub fn run() {
    let app = tauri::Builder::default()
        .manage(DesktopState {
            backend: Mutex::new(None),
            logs_directory: Mutex::new(None),
            splash_url: Mutex::new(None),
            starting: AtomicBool::new(false),
            exiting: AtomicBool::new(false),
        })
        .invoke_handler(tauri::generate_handler![retry_startup])
        .setup(|app| {
            let window = app.get_webview_window(MAIN_WINDOW).expect("main window is declared in tauri.conf.json");
            *app.state::<DesktopState>().splash_url.lock().unwrap() = Some(window.url()?);
            start_backend(app.handle().clone());
            spawn_supervisor(app.handle().clone());
            #[cfg(unix)]
            exit_on_termination_signals(app.handle().clone())?;
            Ok(())
        })
        .build(tauri::generate_context!())
        .expect("failed to build the PlayStation Hub desktop application");

    app.run(|handle, event| {
        if let RunEvent::Exit = event {
            stop_backend(handle);
        }
    });
}

/// Invoked by the splash page's "try again" button.
#[tauri::command]
fn retry_startup(app: AppHandle, state: State<'_, DesktopState>) {
    if state.starting.load(Ordering::SeqCst) {
        return;
    }
    if let Some(mut previous) = state.backend.lock().unwrap().take() {
        previous.kill();
    }
    start_backend(app);
}

fn start_backend(app: AppHandle) {
    let state = app.state::<DesktopState>();
    if state.starting.swap(true, Ordering::SeqCst) {
        return;
    }

    thread::spawn(move || {
        let result = launch(&app);
        let state = app.state::<DesktopState>();
        if let Err(failure) = result {
            if let Some(mut process) = state.backend.lock().unwrap().take() {
                process.kill();
            }
            show_failure(&app, &failure);
        }
        // Released only after a failed process was removed, so the supervisor never reports it twice.
        state.starting.store(false, Ordering::SeqCst);
    });
}

fn launch(app: &AppHandle) -> Result<(), StartupFailure> {
    let executable = locate_backend(app)?;
    let (process, control) = BackendProcess::spawn(&executable).map_err(|error| {
        StartupFailure::new("Não foi possível iniciar o backend.", format!("{}: {error}", executable.display()))
    })?;
    let token = process.token().to_owned();

    let state = app.state::<DesktopState>();
    *state.backend.lock().unwrap() = Some(process);

    let url = wait_until_ready(app, &control)?;
    wait_until_healthy(&url)?;

    if let Some(process) = state.backend.lock().unwrap().as_mut() {
        process.set_url(url.clone());
    }

    let mut session_url = url.join("api/auth/desktop").expect("static path is valid");
    session_url.query_pairs_mut().append_pair("token", &token);
    main_window(app)
        .navigate(session_url)
        .map_err(|error| StartupFailure::new("Não foi possível abrir a interface.", error.to_string()))
}

fn wait_until_ready(app: &AppHandle, control: &Receiver<ControlLine>) -> Result<Url, StartupFailure> {
    let deadline = Instant::now() + READY_TIMEOUT;
    loop {
        let remaining = deadline.saturating_duration_since(Instant::now());
        match control.recv_timeout(remaining) {
            Ok(ControlLine::Logs(directory)) => {
                *app.state::<DesktopState>().logs_directory.lock().unwrap() = Some(directory);
            }
            Ok(ControlLine::Ready(url)) => return Ok(url),
            Err(RecvTimeoutError::Timeout) => {
                return Err(StartupFailure::new(
                    "O backend não ficou pronto a tempo.",
                    format!("Nenhuma resposta em {} segundos.", READY_TIMEOUT.as_secs()),
                ))
            }
            // stdout closed: the process exited, and the supervisor reports why.
            Err(RecvTimeoutError::Disconnected) => return Err(exit_failure(app)),
        }
    }
}

fn wait_until_healthy(url: &Url) -> Result<(), StartupFailure> {
    let deadline = Instant::now() + HEALTH_TIMEOUT;
    let mut last_error = String::new();
    while Instant::now() < deadline {
        match http_probe::get(url, "/api/health") {
            Ok(200) => return Ok(()),
            Ok(status) => last_error = format!("HTTP {status}"),
            Err(error) => last_error = error.to_string(),
        }
        thread::sleep(Duration::from_millis(250));
    }
    Err(StartupFailure::new("A API do backend não respondeu.", last_error))
}

fn exit_failure(app: &AppHandle) -> StartupFailure {
    let state = app.state::<DesktopState>();
    let mut guard = state.backend.lock().unwrap();
    let Some(process) = guard.as_mut() else {
        return StartupFailure::new("O backend foi encerrado.", "");
    };

    // Give the OS a moment to publish the exit status after stdout closes.
    let deadline = Instant::now() + Duration::from_secs(2);
    let mut status = process.try_exit_status();
    while status.is_none() && Instant::now() < deadline {
        thread::sleep(Duration::from_millis(50));
        status = process.try_exit_status();
    }

    let code = status.and_then(|s| s.code()).map_or_else(|| "desconhecido".to_owned(), |c| c.to_string());
    StartupFailure::new(format!("O backend foi encerrado (código {code})."), process.failure_details())
}

/// Detects a backend that dies after startup and brings the user back to the splash with an explanation.
fn spawn_supervisor(app: AppHandle) {
    thread::spawn(move || loop {
        thread::sleep(SUPERVISOR_INTERVAL);
        let state = app.state::<DesktopState>();
        if state.exiting.load(Ordering::SeqCst) {
            return;
        }
        if state.starting.load(Ordering::SeqCst) {
            continue;
        }

        let failure = {
            let mut guard = state.backend.lock().unwrap();
            match guard.as_mut().and_then(|process| process.try_exit_status().map(|status| (status, process.failure_details()))) {
                Some((status, details)) => {
                    guard.take();
                    let code = status.code().map_or_else(|| "desconhecido".to_owned(), |c| c.to_string());
                    Some(StartupFailure::new(format!("O backend foi encerrado inesperadamente (código {code})."), details))
                }
                None => None,
            }
        };

        if let Some(failure) = failure {
            show_failure(&app, &failure);
        }
    });
}

fn stop_backend(app: &AppHandle) {
    let state = app.state::<DesktopState>();
    state.exiting.store(true, Ordering::SeqCst);
    let process = state.backend.lock().unwrap().take();
    if let Some(process) = process {
        process.shutdown(SHUTDOWN_TIMEOUT);
    }
}

/// Routes SIGTERM/SIGINT/SIGHUP (logout, system shutdown, `kill`) through the normal exit path,
/// so the backend is stopped gracefully instead of relying on its parent-process watchdog.
#[cfg(unix)]
fn exit_on_termination_signals(app: AppHandle) -> std::io::Result<()> {
    use signal_hook::consts::{SIGHUP, SIGINT, SIGTERM};

    let mut signals = signal_hook::iterator::Signals::new([SIGTERM, SIGINT, SIGHUP])?;
    thread::spawn(move || {
        if let Some(signal) = signals.forever().next() {
            eprintln!("Sinal {signal} recebido; encerrando.");
            app.exit(0);
        }
    });
    Ok(())
}

fn show_failure(app: &AppHandle, failure: &StartupFailure) {
    let state = app.state::<DesktopState>();
    if state.exiting.load(Ordering::SeqCst) {
        return;
    }
    eprintln!("{}\n{}", failure.message, failure.details);

    let Some(mut url) = state.splash_url.lock().unwrap().clone() else {
        return;
    };
    {
        let mut query = url.query_pairs_mut();
        query.append_pair("error", &failure.message).append_pair("details", &failure.details);
        if let Some(logs) = state.logs_directory.lock().unwrap().as_ref() {
            query.append_pair("logs", &logs.display().to_string());
        }
    }

    if let Err(error) = main_window(app).navigate(url) {
        eprintln!("Não foi possível exibir o erro: {error}");
    }
}

fn locate_backend(app: &AppHandle) -> Result<PathBuf, StartupFailure> {
    if let Ok(path) = std::env::var(BACKEND_PATH_VARIABLE) {
        return Ok(PathBuf::from(path));
    }

    let mut candidates = Vec::new();
    if let Ok(resources) = app.path().resource_dir() {
        candidates.push(resources.join("backend").join(BACKEND_EXECUTABLE));
    }
    if cfg!(debug_assertions) {
        candidates.push(
            Path::new(env!("CARGO_MANIFEST_DIR"))
                .join("../../../artifacts/backend")
                .join(RUNTIME_IDENTIFIER)
                .join(BACKEND_EXECUTABLE),
        );
    }

    candidates.iter().find(|path| path.is_file()).cloned().ok_or_else(|| {
        let searched = candidates.iter().map(|p| p.display().to_string()).collect::<Vec<_>>().join("\n");
        StartupFailure::new(
            "O executável do backend não foi encontrado.",
            format!("Execute scripts/build.sh ou defina {BACKEND_PATH_VARIABLE}. Caminhos verificados:\n{searched}"),
        )
    })
}

fn main_window(app: &AppHandle) -> WebviewWindow {
    app.get_webview_window(MAIN_WINDOW).expect("main window exists while the app runs")
}
