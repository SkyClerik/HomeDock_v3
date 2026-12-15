(function () {
  if (window.__assistantCsStarted) return;
  window.__assistantCsStarted = true;

  const scriptSrc = document.currentScript ? document.currentScript.src : '';
  const match = scriptSrc.match(/tabs\/([^\/]+)\/bg\.js/i);
  const FOLDER_ID = match ? match[1] : '00_assistant_cs';
  const CS_CLASS = 'AssistantModule';

  let pollTimer = null;
  let isEnabled = true;

  function ensureHost() {
    let host = document.getElementById('hd-assistant-host');
    if (!host) {
      host = document.createElement('div');
      host.id = 'hd-assistant-host';
      host.style.cssText = 'position:fixed; right:22px; bottom:44px; z-index:9998; pointer-events:none;';
      document.body.appendChild(host);
    }
    return host;
  }

  async function pollAssistant() {
    if (!isEnabled) return;
    ensureHost();
    if (typeof window.mountCSharpUi === 'function') {
      await window.mountCSharpUi('OnPoll', {}, CS_CLASS);
    }
  }

  function startPolling() {
    if (pollTimer) clearInterval(pollTimer);
    isEnabled = true;
    const host = ensureHost();
    host.style.display = '';
    setTimeout(pollAssistant, 200);
    pollTimer = setInterval(pollAssistant, 2500);
  }

  function stopPolling() {
    isEnabled = false;
    if (pollTimer) {
      clearInterval(pollTimer);
      pollTimer = null;
    }
    const host = document.getElementById('hd-assistant-host');
    if (host) host.style.display = 'none';
  }

  window.DockEvents?.on('module:toggled', ({ folderId, enabled }) => {
    if (folderId !== FOLDER_ID) return;
    if (enabled) startPolling();
    else stopPolling();
  });

  startPolling();
})();
