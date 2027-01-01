window.HubSettings = (() => {
  let isEditMode = false;
  let onReloadTabsCallback = null;

  function setReloadCallback(fn) {
    onReloadTabsCallback = fn;
  }

  function isActive() {
    return isEditMode;
  }

  // Вход в единый режим настройки (слева редактирование вкладок, справа панель настроек)
  async function enterEditMode(sidebarNav, cachedTabs) {
    isEditMode = true;
    renderSidebarEditMode(sidebarNav, cachedTabs);
    await renderRightSettingsPanel();
  }

  // Выход из режима настройки
  async function exitEditMode(reloadData = false) {
    isEditMode = false;
    if (onReloadTabsCallback) {
      await onReloadTabsCallback(reloadData);
    }
  }

  // === ЛЕВАЯ КОЛОНКА: Перетаскивание, переименование и корзина ===
  function renderSidebarEditMode(sidebarNav, cachedTabs) {
    const statusText = document.getElementById('status-text');
    sidebarNav.innerHTML = '';

    const editBar = document.createElement('div');
    editBar.className = 'sidebar-edit-bar';

    const saveBtn = document.createElement('button');
    saveBtn.className = 'sidebar-mode-btn save';
    saveBtn.textContent = '💾 Сохранить';

    saveBtn.onclick = async () => {
      const editRows = Array.from(sidebarNav.querySelectorAll('.tab-edit-item'));
      const updatedList = editRows.map(row => ({
        id: row.dataset.tabId,
        title: row.querySelector('.tab-edit-input').value.trim() || row.dataset.tabId
      }));

      saveBtn.disabled = true;
      saveBtn.textContent = '...';
      if (statusText) statusText.textContent = 'Сохранение меню...';

      // Просим все активные вкладки/скрипты поставить фоновые тики на паузу
      window.dispatchEvent(new CustomEvent('tabs:reorder-pause', { detail: { paused: true } }));

      try {
        const res = await fetch('/api/save-tabs-order', {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ tabs: updatedList })
        });
        const result = await res.json();

        if (result.status === 'ok') {
          if (statusText) statusText.textContent = 'Меню сохранено';
          await exitEditMode(true);
        } else {
          saveBtn.disabled = false;
          saveBtn.textContent = '💾 Сохранить';
          if (statusText) statusText.textContent = 'Ошибка сохранения';

          if (result.code === 'FOLDER_LOCKED') {
            window.DockModal?.show({
              image: 'folderLock',
              title: 'Папка вкладки занята',
              text: `Папка «${result.folder}» сейчас используется другой программой.\n\nЗакройте её в Проводнике, редакторе кода или остановите запущенный скрипт, затем нажмите «Повторить».`,
              buttons: [
                { text: 'Отмена', variant: 'secondary' },
                { text: '🔄 Повторить', variant: 'primary', onClick: () => saveBtn.click() }
              ]
            });
          } else {
            window.DockModal?.show({
              image: 'error',
              title: 'Ошибка сохранения',
              text: result.message || 'Неизвестная ошибка сервера',
              buttons: [{ text: 'Окей', variant: 'primary' }]
            });
          }
        }
      } catch {
        saveBtn.disabled = false;
        saveBtn.textContent = '💾 Сохранить';
        if (statusText) statusText.textContent = 'Нет связи с сервером';

        window.DockModal?.show({
          image: 'error',
          title: 'Нет связи с сервером',
          text: 'Не удалось отправить запрос на сохранение. Проверьте, запущен ли сервер.',
          buttons: [{ text: 'Окей', variant: 'primary' }]
        });
      } finally {
        // Возвращаем фоновые тики вкладок в работу
        window.dispatchEvent(new CustomEvent('tabs:reorder-pause', { detail: { paused: false } }));
      }
    };


    const cancelBtn = document.createElement('button');
    cancelBtn.className = 'sidebar-mode-btn';
    cancelBtn.textContent = '✕';
    cancelBtn.title = 'Закрыть настройки';
    cancelBtn.onclick = () => exitEditMode(true);

    editBar.appendChild(saveBtn);
    editBar.appendChild(cancelBtn);
    sidebarNav.appendChild(editBar);

    let draggedRow = null;

    cachedTabs.forEach(tab => {
      const row = document.createElement('div');
      row.className = 'tab-edit-item';
      row.dataset.tabId = tab.id;
      row.draggable = true;

      row.innerHTML = `
        <span class="tab-drag-grip" title="Перетащить">⋮⋮</span>
        <input type="text" class="tab-edit-input" value="${tab.title.replace(/"/g, '&quot;')}">
      `;

      const input = row.querySelector('.tab-edit-input');
      input.addEventListener('focus', () => { row.draggable = false; });
      input.addEventListener('blur', () => { row.draggable = true; });

      row.addEventListener('dragstart', (e) => {
        draggedRow = row;
        e.dataTransfer.effectAllowed = 'move';
        setTimeout(() => row.classList.add('dragging'), 0);
      });

      row.addEventListener('dragover', (e) => {
        if (!draggedRow || draggedRow === row) return;
        e.preventDefault();
        const rect = row.getBoundingClientRect();
        const isBottom = (e.clientY - rect.top) > rect.height / 2;
        row.classList.remove('drag-over-top', 'drag-over-bottom');
        row.classList.add(isBottom ? 'drag-over-bottom' : 'drag-over-top');
      });

      row.addEventListener('dragleave', () => {
        row.classList.remove('drag-over-top', 'drag-over-bottom');
      });

      row.addEventListener('drop', (e) => {
        e.preventDefault();
        row.classList.remove('drag-over-top', 'drag-over-bottom');
        if (!draggedRow || draggedRow === row) return;

        const rect = row.getBoundingClientRect();
        const isBottom = (e.clientY - rect.top) > rect.height / 2;
        if (isBottom) row.after(draggedRow);
        else row.before(draggedRow);
      });

      row.addEventListener('dragend', () => {
        row.classList.remove('dragging');
        sidebarNav.querySelectorAll('.tab-edit-item').forEach(el => {
          el.classList.remove('drag-over-top', 'drag-over-bottom');
        });
        draggedRow = null;
      });

      sidebarNav.appendChild(row);
    });

    const trashZone = document.createElement('div');
    trashZone.className = 'sidebar-trash-zone';
    trashZone.innerHTML = '🗑️ Перетащите вкладку сюда<br><span style="font-size:10.5px; opacity:0.75; font-weight:400;">для удаления</span>';

    trashZone.addEventListener('dragover', (e) => {
      if (!draggedRow) return;
      e.preventDefault();
      e.dataTransfer.dropEffect = 'move';
      trashZone.classList.add('drag-over');
    });

    trashZone.addEventListener('dragleave', () => trashZone.classList.remove('drag-over'));

    trashZone.addEventListener('drop', (e) => {
      e.preventDefault();
      trashZone.classList.remove('drag-over');
      if (!draggedRow) return;

      const tabId = draggedRow.dataset.tabId;
      const currentTitle = draggedRow.querySelector('.tab-edit-input').value.trim() || tabId;
      openTabDeleteModal(tabId, currentTitle);
    });

    sidebarNav.appendChild(trashZone);
  }

  function openTabDeleteModal(tabId, tabTitle) {
    const statusText = document.getElementById('status-text');
    let backdrop = document.getElementById('tab-delete-modal-backdrop');
    if (!backdrop) {
      backdrop = document.createElement('div');
      backdrop.id = 'tab-delete-modal-backdrop';
      backdrop.className = 'tab-del-backdrop';
      document.body.appendChild(backdrop);
    }

    backdrop.innerHTML = `
      <div class="tab-del-modal">
        <h3>🗑️ Удаление вкладки</h3>
        <div style="font-size: 13px; color: #cbd5e1; line-height: 1.45;">
          Вы собираетесь удалить вкладку <b style="color: #fff;">${tabTitle}</b>
          <span style="opacity: 0.6; font-size: 11.5px;">(папка: ${tabId})</span>.
        </div>

        <div class="tab-del-box">
          <div style="font-size: 12px; font-weight: 600; color: #7dd3fc;">Вариант 1: Безопасное скрытие</div>
          <div style="font-size: 11.5px; color: #94a3b8;">Перенести папку вкладки в <code>backups/deleted_tabs/</code>.</div>
          <button type="button" class="tab-del-btn-trash" id="btn-del-tab-trash">📦 Переместить в корзину</button>
        </div>

        <div class="tab-del-box danger">
          <div style="font-size: 12px; font-weight: 600; color: #fda4af;">Вариант 2: Безвозвратное удаление</div>
          <div style="font-size: 11.5px; color: #94a3b8;">
            Все данные внутри вкладки будут стерты навсегда. Введите <b style="color:#fff;">${tabTitle}</b> для подтверждения:
          </div>
          <input type="text" class="tab-del-input" id="input-confirm-tab-name" placeholder="Введите точное название вкладки...">
          <button type="button" class="tab-del-btn-perm" id="btn-del-tab-perm" disabled>🔥 Удалить навсегда</button>
        </div>

        <div style="display: flex; justify-content: flex-end;">
          <button type="button" class="srv-btn" id="btn-del-tab-cancel">Отмена</button>
        </div>
      </div>
    `;

    backdrop.classList.add('open');

    const closeModal = () => backdrop.classList.remove('open');
    document.getElementById('btn-del-tab-cancel').onclick = closeModal;
    backdrop.onclick = (e) => { if (e.target === backdrop) closeModal(); };

    const confirmInput = document.getElementById('input-confirm-tab-name');
    const permBtn = document.getElementById('btn-del-tab-perm');
    const trashBtn = document.getElementById('btn-del-tab-trash');

    confirmInput.addEventListener('input', () => {
      permBtn.disabled = confirmInput.value.trim() !== tabTitle;
    });

    async function executeDelete(mode) {
      trashBtn.disabled = true;
      permBtn.disabled = true;
      if (statusText) statusText.textContent = 'Удаление вкладки...';

      try {
        const res = await fetch('/api/delete-tab', {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ id: tabId, mode })
        });
        const result = await res.json();
        if (result.status === 'ok') {
          closeModal();
          if (localStorage.getItem('homedock-active-tab') === tabId) {
            localStorage.removeItem('homedock-active-tab');
          }
          if (statusText) statusText.textContent = result.message || 'Вкладка удалена';
          await exitEditMode(true);
        } else {
          alert('Ошибка: ' + (result.message || 'не удалось удалить'));
          trashBtn.disabled = false;
        }
      } catch {
        alert('Нет связи с сервером');
        trashBtn.disabled = false;
      }
    }

    trashBtn.onclick = () => executeDelete('trash');
    permBtn.onclick = () => executeDelete('permanent');
  }

  // === ПРАВАЯ ОБЛАСТЬ: Единая панель настроек хаба ===
  async function renderRightSettingsPanel() {
    const tabContent = document.getElementById('tab-content');
    const statusText = document.getElementById('status-text');
    if (!tabContent) return;

    document.body.style.backgroundImage = '';
    const linkCount = document.getElementById('link-count');
    if (linkCount) linkCount.textContent = 'Настройки';

    const curTheme = window.DockThemeManager?.getSettings()?.theme || 'styles-gx.css';
    const themesOptions = (window.DockThemeManager?.THEMES || [])
      .map(t => `<option value="${t.value}" ${t.value === curTheme ? 'selected' : ''}>${t.label}</option>`)
      .join('');

    tabContent.innerHTML = `
      <div class="hub-settings-shell">
        <div class="hub-settings-header">
          <div>
            <h2>⚙️ Настройки и управление хабом</h2>
            <div class="hub-settings-desc">Слева перетаскивайте и переименовывайте вкладки, справа управляйте темами, модулями и шаблонами.</div>
          </div>
          <button type="button" class="srv-btn" id="hub-close-settings">✕ Закрыть настройки</button>
        </div>

        <div class="hub-settings-grid">
          <div class="hub-settings-card">
            <h3>🎨 Оформление</h3>
            <div class="hub-settings-desc">Выбор темы применяется сразу для предпросмотра. Нажмите «Сохранить тему», чтобы зафиксировать выбор.</div>
            <div>
              <label class="hub-field-label" for="hub-theme-select">Тема интерфейса</label>
              <select id="hub-theme-select" class="hub-select">${themesOptions}</select>
            </div>
            <div>
              <button type="button" class="hub-btn-primary" id="hub-save-theme">💾 Сохранить тему</button>
            </div>
          </div>

          <div class="hub-settings-card">
            <h3>🧩 Одиночные дополнения</h3>
            <div class="hub-settings-desc">Модули с флагом <code>singleInstance: true</code>. При выключении вкладка скрывается, а прогресс в Save/data сохраняется.</div>
            <div id="hub-single-modules" class="hub-modules-list">
              <div class="hub-settings-desc">Загрузка списка дополнений...</div>
            </div>
          </div>

          <div class="hub-settings-card">
            <h3>➕ Создать новую вкладку</h3>
            <div class="hub-settings-desc">Выберите многоразовый шаблон (Ссылки, Софт, Дерево и т.д.), задайте название и при необходимости имя папки.</div>
            <div id="hub-multi-templates" class="hub-tpl-list">
              <div class="hub-settings-desc">Загрузка шаблонов...</div>
            </div>
            <div>
              <label class="hub-field-label" for="hub-new-tab-title">Название вкладки в меню</label>
              <input type="text" id="hub-new-tab-title" class="hub-input" placeholder="Например: 🎮 Игры">
            </div>
            <div>
              <label class="hub-field-label" for="hub-new-tab-folder">Имя папки (латиницей, необязательно)</label>
              <input type="text" id="hub-new-tab-folder" class="hub-input" placeholder="Например: 30_games">
            </div>
            <div>
              <button type="button" class="hub-btn-primary" id="hub-create-tab-btn">➕ Создать вкладку</button>
            </div>
          </div>
        </div>
      </div>
    `;

    document.getElementById('hub-close-settings').onclick = () => {
      window.DockThemeManager?.applyTheme(curTheme);
      exitEditMode(true);
    };

    const themeSelect = document.getElementById('hub-theme-select');
    themeSelect.onchange = () => window.DockThemeManager?.applyTheme(themeSelect.value);
    document.getElementById('hub-save-theme').onclick = async () => {
      const ok = await window.DockThemeManager?.saveTheme(themeSelect.value);
      if (ok && statusText) statusText.textContent = 'Тема сохранена в settings.json';
    };

    await loadTemplatesAndModules();
  }

  async function loadTemplatesAndModules() {
    const modulesBox = document.getElementById('hub-single-modules');
    try {
      const [tplRes, modRes] = await Promise.all([
        fetch('/api/templates'),
        fetch('/api/modules')
      ]);
      const multiTpls = await tplRes.json();
      const singleModules = await modRes.json();

      renderSingleModulesList(singleModules);
      renderMultiTemplatesList(multiTpls);
    } catch {
      if (modulesBox) {
        modulesBox.innerHTML = '<div class="hub-settings-desc">Ошибка загрузки данных</div>';
      }
    }
  }

  function renderSingleModulesList(singleModules) {
    const modulesBox = document.getElementById('hub-single-modules');
    const statusText = document.getElementById('status-text');
    if (!modulesBox) return;

    if (!singleModules || singleModules.length === 0) {
      modulesBox.innerHTML = '<div class="hub-settings-desc">Нет папок в <code>tabs/</code> с <code>"singleInstance": true</code></div>';
      return;
    }

    modulesBox.innerHTML = '';
    singleModules.forEach(mod => {
      const modTitle = mod.name || mod.folderId;
      const row = document.createElement('label');
      row.className = 'hub-module-row';
      row.innerHTML = `
        <div class="hub-module-info">
          <div class="hub-module-title">${modTitle}</div>
          ${mod.description ? `<div class="hub-module-sub">${mod.description}</div>` : ''}
        </div>
        <input type="checkbox" class="hub-module-check" ${mod.enabled ? 'checked' : ''}>
      `;

      const chk = row.querySelector('input');
      chk.addEventListener('change', async () => {
        chk.disabled = true;
        if (statusText) statusText.textContent = chk.checked ? `Включение ${modTitle}...` : `Отключение ${modTitle}...`;

        try {
          const res = await fetch('/api/toggle-module', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ folder_id: mod.folderId, enabled: chk.checked })
          });
          const result = await res.json();
          if (result.status === 'ok') {
            if (statusText) statusText.textContent = result.message;
            if (window.DockEvents) {
              await window.DockEvents.emitLocal('module:toggled', {
                folderId: mod.folderId,
                enabled: chk.checked
              });
            }
            if (onReloadTabsCallback) await onReloadTabsCallback(true, true);
          } else {
            alert('Ошибка: ' + result.message);
            chk.checked = !chk.checked;
          }
        } catch {
          alert('Нет связи с сервером');
          chk.checked = !chk.checked;
        } finally {
          chk.disabled = false;
        }
      });

      modulesBox.appendChild(row);
    });
  }

  function renderMultiTemplatesList(multiTpls) {
    const multiBox = document.getElementById('hub-multi-templates');
    const titleInput = document.getElementById('hub-new-tab-title');
    const folderInput = document.getElementById('hub-new-tab-folder');
    const createBtn = document.getElementById('hub-create-tab-btn');
    const statusText = document.getElementById('status-text');
    if (!multiBox || !createBtn) return;

    let selectedTpl = null;
    if (!multiTpls || multiTpls.length === 0) {
      multiBox.innerHTML = '<div class="hub-settings-desc">Нет доступных шаблонов в templates/</div>';
    } else {
      multiBox.innerHTML = '';
      multiTpls.forEach((tpl, idx) => {
        const item = document.createElement('label');
        item.className = 'hub-tpl-item';
        item.innerHTML = `
          <input type="radio" name="hub-tpl-choice" value="${tpl.file}" ${idx === 0 ? 'checked' : ''} style="margin-top:3px;">
          <div>
            <div style="font-weight: 600; font-size: 13.5px;">${tpl.name}</div>
            ${tpl.description ? `<div class="hub-settings-desc">${tpl.description}</div>` : ''}
            <div style="font-size: 11px; opacity: 0.45;">Архив: ${tpl.file}</div>
          </div>
        `;

        const radio = item.querySelector('input');
        if (idx === 0) {
          selectedTpl = tpl.file;
          titleInput.value = tpl.name;
        }

        radio.addEventListener('change', () => {
          selectedTpl = tpl.file;
          titleInput.value = tpl.name;
        });

        multiBox.appendChild(item);
      });
    }

    createBtn.onclick = async () => {
      if (!selectedTpl) {
        alert('Выберите шаблон из списка!');
        return;
      }
      createBtn.disabled = true;
      createBtn.textContent = 'Создание...';

      try {
        const res = await fetch('/api/create-tab', {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({
            template: selectedTpl,
            title: titleInput.value.trim(),
            folder: folderInput.value.trim()
          })
        });
        const result = await res.json();
        if (result.status === 'ok') {
          folderInput.value = '';
          if (statusText) statusText.textContent = 'Вкладка создана';
          if (onReloadTabsCallback) await onReloadTabsCallback(true, true);
        } else {
          alert('Ошибка: ' + result.message);
        }
      } catch {
        alert('Нет связи с сервером');
      } finally {
        createBtn.disabled = false;
        createBtn.textContent = '➕ Создать вкладку';
      }
    };
  }

  return {
    setReloadCallback,
    isActive,
    enterEditMode,
    exitEditMode,
    renderSidebarEditMode
  };
})();
