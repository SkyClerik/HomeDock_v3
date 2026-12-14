(function () {
  if (window.__assistantCsStarted) return;
  window.__assistantCsStarted = true;

  const scriptSrc = document.currentScript ? document.currentScript.src : '';
  const match = scriptSrc.match(/tabs\/([^\/]+)\/bg\.js/i);
  const MODULE_KEY = match ? match[1] : '00_assistant_cs';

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
    ensureHost();
    if (typeof window.mountCSharpUi === 'function') {
      await window.mountCSharpUi('OnPoll', {}, MODULE_KEY);
    }
  }

  setTimeout(pollAssistant, 400);
  setInterval(pollAssistant, 2500);
})();
