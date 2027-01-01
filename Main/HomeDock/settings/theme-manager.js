window.DockThemeManager = (() => {
  const SETTINGS_FILE = 'settings.json';
  const THEME_DIR = 'resources/';

  const THEMES = [
    { value: 'styles-gx.css', label: 'Opera GX' },
    { value: 'styles-cp2077.css', label: 'Cyberpunk 2077' },
    { value: 'styles-genshin.css', label: 'Genshin Impact' },
    { value: 'styles-nier.css', label: 'NieR: Automata' },
    { value: 'styles-ubuntu.css', label: 'Ubuntu' },
    { value: 'styles-linux-mint.css', label: 'Linux Mint' },
    { value: 'styles-KDENeon.css', label: 'KDE Neon' },
    { value: 'styles-twitch.css', label: 'Twitch' }
  ];

  let currentSettings = { theme: 'styles-gx.css' };

  function applyTheme(themeFileName) {
    if (!themeFileName) return;
    const themeLink = document.getElementById('theme-link');
    if (themeLink) {
      themeLink.href = `${THEME_DIR}${themeFileName}`;
    }
    window.CURRENT_THEME = themeFileName;
    window.dispatchEvent(new CustomEvent('dock-theme-changed', {
      detail: { theme: themeFileName }
    }));
  }

  async function init() {
    try {
      const res = await fetch(`${SETTINGS_FILE}?v=${Date.now()}`);
      if (res.ok) {
        const data = await res.json();
        currentSettings = { ...currentSettings, ...data };
      }
    } catch { }

    applyTheme(currentSettings.theme);
    window.DOCK_SETTINGS = currentSettings;
  }

  async function saveTheme(themeFileName) {
    try {
      const freshRes = await fetch(`${SETTINGS_FILE}?v=${Date.now()}`);
      if (freshRes.ok) {
        currentSettings = await freshRes.json();
      }
    } catch { }

    currentSettings.theme = themeFileName;
    delete currentSettings.serverStartPath;

    const ok = await window.saveTabData(SETTINGS_FILE, currentSettings);
    if (ok) {
      window.DOCK_SETTINGS = currentSettings;
    }
    return ok;
  }

  document.addEventListener('DOMContentLoaded', init);

  return {
    THEMES,
    applyTheme,
    saveTheme,
    getSettings: () => currentSettings
  };
})();
