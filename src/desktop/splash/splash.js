(() => {
  const params = new URLSearchParams(window.location.search);
  const error = params.get('error');
  if (!error) {
    return;
  }

  const show = (id, text) => {
    const element = document.getElementById(id);
    element.textContent = text;
    element.hidden = !text;
  };

  document.getElementById('loading').hidden = true;
  document.getElementById('failure').hidden = false;
  show('message', error);
  show('details', params.get('details') ?? '');
  const logs = params.get('logs');
  show('logs', logs ? `Logs: ${logs}` : '');

  document.getElementById('retry').addEventListener('click', async () => {
    document.getElementById('failure').hidden = true;
    document.getElementById('loading').hidden = false;
    window.history.replaceState(null, '', window.location.pathname);
    await window.__TAURI__.core.invoke('retry_startup');
  });
})();
