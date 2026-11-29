//! Owns the backend child process: starting it with a per-launch secret, reading its control lines,
//! and stopping it gracefully (falling back to a kill) so it never outlives the desktop shell.

use std::collections::VecDeque;
use std::io::{self, BufRead, BufReader};
use std::path::{Path, PathBuf};
use std::process::{Child, Command, ExitStatus, Stdio};
use std::sync::mpsc::{self, Receiver};
use std::sync::{Arc, Mutex};
use std::thread;
use std::time::{Duration, Instant};

use tauri::Url;

use crate::http_probe;

const READY_PREFIX: &str = "PSHUB_READY ";
const LOGS_PREFIX: &str = "PSHUB_LOGS ";
const ERROR_PREFIX: &str = "PSHUB_ERROR ";
const STDERR_TAIL_LINES: usize = 40;
const TOKEN_HEADER: &str = "X-PSHub-Desktop-Token";

pub enum ControlLine {
    Logs(PathBuf),
    Ready(Url),
}

pub struct BackendProcess {
    child: Child,
    token: String,
    url: Option<Url>,
    stderr_tail: Arc<Mutex<VecDeque<String>>>,
    fatal_error: Arc<Mutex<Option<String>>>,
}

impl BackendProcess {
    pub fn spawn(executable: &Path) -> io::Result<(Self, Receiver<ControlLine>)> {
        let token = new_token()?;
        let mut command = Command::new(executable);
        command
            .env("PSHUB_DESKTOP_TOKEN", &token)
            .env("PSHUB_PARENT_PID", std::process::id().to_string())
            .stdin(Stdio::null())
            .stdout(Stdio::piped())
            .stderr(Stdio::piped());
        if let Some(directory) = executable.parent() {
            command.current_dir(directory);
        }
        hide_console_window(&mut command);

        let mut child = command.spawn()?;
        let (sender, receiver) = mpsc::channel();

        let stdout = child.stdout.take().expect("stdout is piped");
        thread::spawn(move || {
            // Keeps draining stdout for the whole process lifetime so the backend never blocks on a full pipe.
            for line in BufReader::new(stdout).lines().map_while(Result::ok) {
                let message = if let Some(url) = line.strip_prefix(READY_PREFIX) {
                    Url::parse(url.trim()).ok().map(ControlLine::Ready)
                } else {
                    line.strip_prefix(LOGS_PREFIX)
                        .map(|path| ControlLine::Logs(PathBuf::from(path.trim())))
                };
                if let Some(message) = message {
                    let _ = sender.send(message);
                }
            }
        });

        let stderr_tail = Arc::new(Mutex::new(VecDeque::with_capacity(STDERR_TAIL_LINES)));
        let fatal_error = Arc::new(Mutex::new(None));
        let stderr = child.stderr.take().expect("stderr is piped");
        let (tail, fatal) = (Arc::clone(&stderr_tail), Arc::clone(&fatal_error));
        thread::spawn(move || {
            for line in BufReader::new(stderr).lines().map_while(Result::ok) {
                if cfg!(debug_assertions) {
                    eprintln!("[backend] {line}");
                }
                if let Some(message) = line.strip_prefix(ERROR_PREFIX) {
                    *fatal.lock().unwrap() = Some(message.to_owned());
                }
                let mut tail = tail.lock().unwrap();
                if tail.len() == STDERR_TAIL_LINES {
                    tail.pop_front();
                }
                tail.push_back(line);
            }
        });

        Ok((
            Self { child, token, url: None, stderr_tail, fatal_error },
            receiver,
        ))
    }

    pub fn token(&self) -> &str {
        &self.token
    }

    pub fn set_url(&mut self, url: Url) {
        self.url = Some(url);
    }

    pub fn try_exit_status(&mut self) -> Option<ExitStatus> {
        self.child.try_wait().ok().flatten()
    }

    /// The backend's own explanation when it failed, otherwise its latest stderr output.
    pub fn failure_details(&self) -> String {
        if let Some(message) = self.fatal_error.lock().unwrap().clone() {
            return message;
        }
        self.stderr_tail.lock().unwrap().iter().cloned().collect::<Vec<_>>().join("\n")
    }

    /// Asks the backend to stop, waits for it, and kills it if it does not exit in time.
    pub fn shutdown(mut self, timeout: Duration) {
        if self.try_exit_status().is_some() {
            return;
        }

        if let Some(url) = &self.url {
            if let Err(error) = http_probe::post(url, "/api/system/shutdown", &[(TOKEN_HEADER, &self.token)]) {
                eprintln!("Pedido de encerramento ao backend falhou: {error}");
            }
        }

        let deadline = Instant::now() + timeout;
        while Instant::now() < deadline {
            if self.try_exit_status().is_some() {
                return;
            }
            thread::sleep(Duration::from_millis(100));
        }

        eprintln!("Backend não encerrou em {timeout:?}; finalizando o processo.");
        self.kill();
    }

    pub fn kill(&mut self) {
        let _ = self.child.kill();
        let _ = self.child.wait();
    }
}

fn new_token() -> io::Result<String> {
    let mut bytes = [0u8; 32];
    getrandom::fill(&mut bytes).map_err(|error| io::Error::other(error.to_string()))?;
    Ok(bytes.iter().map(|byte| format!("{byte:02x}")).collect())
}

#[cfg(windows)]
fn hide_console_window(command: &mut Command) {
    use std::os::windows::process::CommandExt;
    const CREATE_NO_WINDOW: u32 = 0x0800_0000;
    command.creation_flags(CREATE_NO_WINDOW);
}

#[cfg(not(windows))]
fn hide_console_window(_command: &mut Command) {}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn token_is_long_and_random() {
        let first = new_token().unwrap();
        let second = new_token().unwrap();
        assert_eq!(first.len(), 64);
        assert_ne!(first, second);
    }
}
