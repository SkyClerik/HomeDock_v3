const HELPER_DIR = 'helper/';
const ASSISTANT_ASSETS_DIR = 'assets/assistant/';

// Локальный словарь эмоций/артов персонажа (без зависимости от GitHub)
const HELPER_ARTS = {
  welcome: `${ASSISTANT_ASSETS_DIR}d_welcome.webp`,
  queenCatwalk: `${ASSISTANT_ASSETS_DIR}d_queen_catwalk.webp`,  
  update: `${ASSISTANT_ASSETS_DIR}d_update.webp`,
  error: `${ASSISTANT_ASSETS_DIR}d_error.webp`,
  rror: `${ASSISTANT_ASSETS_DIR}d_error.webp`,
  default: `${ASSISTANT_ASSETS_DIR}char_default.webp`,
  work: `${ASSISTANT_ASSETS_DIR}char_work.webp`
};
window.HELPER_ARTS = HELPER_ARTS;

window.showHelper = async function (options = {}) {
  const {
    contentFile = 'welcome.html',
    html = null, // Если передан html напрямую — не грузим файл
    title = '👋 Добро пожаловать в Home DOCK',
    artUrl = HELPER_ARTS.default,
    buttonText = 'Понятно',
    buttons = null, // Массив кнопок: [{ text, primary, onClick }]
    onClose = null
  } = options;

  const cssPath = `${HELPER_DIR}tutorial.css`;
  if (!document.querySelector(`link[href="${cssPath}"]`)) {
    const link = document.createElement('link');
    link.rel = 'stylesheet';
    link.href = cssPath;
    document.head.appendChild(link);
  }

  let bodyHtml = html;
  if (bodyHtml === null) {
    const filePath = contentFile.startsWith(HELPER_DIR) ? contentFile : `${HELPER_DIR}${contentFile}`;
    bodyHtml = `<p>Файл <code>${filePath}</code> не найден.</p>`;
    try {
      const textRes = await fetch(filePath);
      if (textRes.ok) {
        const rawText = await textRes.text();
        bodyHtml = (filePath.endsWith('.md') && typeof marked !== 'undefined')
          ? marked.parse(rawText)
          : rawText;
      }
    } catch (e) { }
  }

  const existing = document.getElementById('vn-helper-modal');
  if (existing) existing.remove();

  const modal = document.createElement('div');
  modal.id = 'vn-helper-modal';

  const btnList = Array.isArray(buttons) && buttons.length > 0
    ? buttons
    : [{ text: buttonText, primary: true, onClick: onClose }];

  const footerButtonsHtml = btnList.map((b, idx) => `
    <button type="button" class="${b.primary !== false ? 'settings-save-btn' : 'srv-btn'}" data-vn-btn="${idx}">
      ${b.text}
    </button>
  `).join('');

  modal.innerHTML = `
    <div class="settings-modal vn-modal-box">
      <div class="vn-left-art">
        <img src="${artUrl}" alt="Character">
      </div>

      <div class="vn-right-dialog">
        <div class="vn-header">
          <h3>${title}</h3>
        </div>

        <div class="vn-scroll-text">
          ${bodyHtml}
        </div>

        <div class="vn-footer" style="display: flex; gap: 10px; justify-content: flex-end;">
          ${footerButtonsHtml}
        </div>
      </div>
    </div>
  `;
  document.body.appendChild(modal);

  modal.querySelectorAll('[data-vn-btn]').forEach(btnEl => {
    btnEl.addEventListener('click', async () => {
      const idx = Number(btnEl.getAttribute('data-vn-btn'));
      const cfg = btnList[idx];
      modal.remove();
      if (cfg && typeof cfg.onClick === 'function') {
        await cfg.onClick();
      }
    });
  });
};


// Показать окно "Что нового"
window.openWhatsNewModal = (appName = 'Home DOCK', version = '', saveAfter = false) => {
  window.showHelper({
    contentFile: 'whats-new.html',
    title: `🚀 Что нового в ${appName}${version ? ` v${version}` : ''}`,
    artUrl: HELPER_ARTS.queenCatwalk,
    buttonText: 'Круто, погнали!',
    onClose: saveAfter ? () => saveSeenVersion(version) : null
  });
};

// Показать приветствие (и следом "Что нового")
window.openWelcomeModal = (appName = 'Home DOCK', version = '', saveAfter = false) => {
  window.showHelper({
    contentFile: 'welcome.html',
    title: `👋 Добро пожаловать в ${appName}${version ? ` v${version}` : ''}`,
    artUrl: HELPER_ARTS.welcome,
    buttonText: 'Далее: что нового →',
    onClose: () => window.openWhatsNewModal(appName, version, saveAfter)
  });
};

// Сравнение версий вида "2.2.5" и "2.3.0" (вернет 1, если v1 > v2)
function compareVersions(v1, v2) {
  const a = String(v1).replace(/^v/i, '').split('.').map(n => parseInt(n, 10) || 0);
  const b = String(v2).replace(/^v/i, '').split('.').map(n => parseInt(n, 10) || 0);
  const len = Math.max(a.length, b.length);
  for (let i = 0; i < len; i++) {
    const num1 = a[i] || 0;
    const num2 = b[i] || 0;
    if (num1 > num2) return 1;
    if (num1 < num2) return -1;
  }
  return 0;
}

// Сохранить просмотренную версию в settings.json
async function saveSeenVersion(version) {
  try {
    const res = await fetch(`/settings.json?t=${Date.now()}`);
    const settings = res.ok ? await res.json() : {};
    delete settings.tutorialRead;
    settings.lastSeenVersion = String(version).replace(/^v/i, '');

    if (typeof window.saveTabData === 'function') {
      await window.saveTabData('settings.json', settings);
    }
  } catch (e) { }
}

// Автозапуск при открытии программы
document.addEventListener('DOMContentLoaded', async () => {
  let settings = {};
  let manifest = {};

  try {
    const ts = Date.now();
    const [setRes, manRes] = await Promise.all([
      fetch(`/settings.json?t=${ts}`),
      fetch(`/manifest.json?t=${ts}`)
    ]);
    if (setRes.ok) settings = await setRes.json();
    if (manRes.ok) manifest = await manRes.json();
  } catch (e) { }

  const currentVersion = String(manifest.version || '').trim();
  const rawSaved = settings.lastSeenVersion;
  const isFirstRun = rawSaved === false || rawSaved === null || rawSaved === undefined || String(rawSaved).trim() === '' || String(rawSaved).trim() === '0';
  const appName = manifest.name || 'Home DOCK';

  if (!currentVersion) return;

  if (isFirstRun) {
    window.openWelcomeModal(appName, currentVersion, true);
    return;
  }

  // Показываем "Что нового", если версия в manifest.json новее, чем сохраненная в settings.json
  if (compareVersions(currentVersion, String(rawSaved).trim()) > 0) {
    window.openWhatsNewModal(appName, currentVersion, true);
  }
});
