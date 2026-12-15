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
    link.onerror = () => console.error('[Tutorial] Не удалось загрузить CSS:', cssPath);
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
      } else {
        console.error('[Tutorial] Ошибка загрузки HTML контента:', filePath, textRes.status);
      }
    } catch (e) {
      console.error('[Tutorial] Сетевая ошибка при загрузке HTML контента:', filePath, e);
    }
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

  console.log('[Tutorial] Модалка добавлена в DOM:', {
    id: modal.id,
    display: getComputedStyle(modal).display,
    visibility: getComputedStyle(modal).visibility,
    zIndex: getComputedStyle(modal).zIndex
  });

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
  return window.showHelper({
    contentFile: 'whats-new.html',
    title: `🚀 Что нового в ${appName}${version ? ` v${version}` : ''}`,
    artUrl: HELPER_ARTS.queenCatwalk,
    buttonText: 'Круто, погнали!',
    onClose: saveAfter ? () => saveSeenVersion(version) : null
  });
};

// Показать приветствие (и следом "Что нового")
window.openWelcomeModal = (appName = 'Home DOCK', version = '', saveAfter = false) => {
  return window.showHelper({
    contentFile: 'welcome.html',
    title: `👋 Добро пожаловать в ${appName}${version ? ` v${version}` : ''}`,
    artUrl: HELPER_ARTS.welcome,
    buttonText: 'Далее: что нового →',
    onClose: () => window.openWhatsNewModal(appName, version, saveAfter)
  });
};

// Сравнение версий вида "2.2.5" и "2.3.1" (вернет 1, если v1 > v2)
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
    } else {
      console.error('[Tutorial] window.saveTabData не найдена при попытке сохранить версию');
    }
  } catch (e) {
    console.error('[Tutorial] Ошибка сохранения версии в settings.json:', e);
  }
}

// Автозапуск при открытии программы
document.addEventListener('DOMContentLoaded', async () => {
  console.log('[Tutorial] DOMContentLoaded сработал, начинаем проверку версии...');

  let settings = {};
  let manifest = {};

  try {
    const ts = Date.now();
    const [setRes, manRes] = await Promise.all([
      fetch(`/settings.json?t=${ts}`),
      fetch(`/manifest.json?t=${ts}`)
    ]);

    console.log('[Tutorial] HTTP статусы:', {
      settings: setRes.status,
      manifest: manRes.status
    });

    if (!setRes.ok) {
      console.error('[Tutorial] Не удалось загрузить /settings.json:', setRes.status, setRes.statusText);
    } else {
      const setText = await setRes.text();
      try {
        settings = JSON.parse(setText);
      } catch (parseErr) {
        console.error('[Tutorial] Ошибка парсинга /settings.json:', parseErr, 'Сырой текст:', setText);
      }
    }

    if (!manRes.ok) {
      console.error('[Tutorial] Не удалось загрузить /manifest.json:', manRes.status, manRes.statusText);
    } else {
      const manText = await manRes.text();
      try {
        manifest = JSON.parse(manText);
      } catch (parseErr) {
        console.error('[Tutorial] Ошибка парсинга /manifest.json:', parseErr, 'Сырой текст:', manText);
      }
    }
  } catch (netErr) {
    console.error('[Tutorial] Сетевая ошибка при fetch:', netErr);
    return;
  }

  console.log('[Tutorial] Распарсенные данные:', {
    manifestVersion: manifest.version,
    lastSeenVersion: settings.lastSeenVersion,
    typeOfLastSeen: typeof settings.lastSeenVersion
  });

  const currentVersion = String(manifest.version || '').trim();
  const rawSaved = settings.lastSeenVersion;
  const appName = manifest.name || 'Home DOCK';

  if (!currentVersion) {
    console.warn('[Tutorial] ОСТАНОВКА: в manifest.json пустая или отсутствует version!', manifest);
    return;
  }

  const isFirstRun =
    rawSaved === false ||
    rawSaved === null ||
    rawSaved === undefined ||
    String(rawSaved).trim() === '' ||
    String(rawSaved).trim() === '0';

  if (isFirstRun) {
    console.log('[Tutorial] Определен первый запуск -> вызываем openWelcomeModal');
    try {
      await window.openWelcomeModal(appName, currentVersion, true);
    } catch (modalErr) {
      console.error('[Tutorial] Ошибка при открытии openWelcomeModal:', modalErr);
    }
    return;
  }

  const savedVersion = String(rawSaved).trim();
  if (compareVersions(currentVersion, savedVersion) <= 0) {
    console.log('[Tutorial] ОСТАНОВКА: версия актуальна или уже просмотрена:', { savedVersion, currentVersion });
    return;
  }

  console.log('[Tutorial] Новая версия -> вызываем openWhatsNewModal:', { savedVersion, currentVersion });
  try {
    await window.openWhatsNewModal(appName, currentVersion, true);
  } catch (modalErr) {
    console.error('[Tutorial] Ошибка при открытии openWhatsNewModal:', modalErr);
  }
});
