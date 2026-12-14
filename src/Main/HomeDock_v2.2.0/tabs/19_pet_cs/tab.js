(function () {
  if (window.__petCsInitialized) return;
  window.__petCsInitialized = true;

  // Статическое состояние перетаскивания (аналог статического поля в Unity)
  const DragState = {
    active: false,
    fromGrid: null,      // 'bag' | 'equip'
    fromIndex: -1,
    fromSlotKey: '',
    itemSlotType: '',    // 'rod' | 'pickaxe' | ... | ''
    ghostEl: null,
    mouseX: 0,
    mouseY: 0,
    lastHoverTarget: null
  };

  // Единый мост к C# через штатный mountCSharpUi из app.js (сам подставляет текущую папку вкладки)
  function sendToCs(action, payloadObj = {}) {
    if (typeof window.mountCSharpUi === 'function') {
      return window.mountCSharpUi(action, payloadObj);
    }
  }

  // --- Телеграф: проверка валидности цели и подсветка контура ---
  function clearTelegraph() {
    document.querySelectorAll('.telegraph-ok, .telegraph-bad').forEach(el => {
      el.classList.remove('telegraph-ok', 'telegraph-bad');
    });
  }

  function evaluateTargetValidity(targetEl) {
    if (!targetEl) return null;
    const grid = targetEl.dataset.grid;

    if (grid === 'trash') return DragState.fromGrid === 'bag';
    if (grid === 'bag') return (targetEl.dataset.state || 'normal') === 'normal';
    if (grid === 'equip') {
      if (DragState.fromGrid !== 'bag') return false;
      const reqSlot = targetEl.dataset.slotType || '';
      return !!DragState.itemSlotType && DragState.itemSlotType === reqSlot;
    }
    return null;
  }

  function updateTelegraphAtCursor() {
    if (!DragState.active) return;

    const elUnder = document.elementFromPoint(DragState.mouseX, DragState.mouseY);
    const targetEl = elUnder ? elUnder.closest('[data-grid]') : null;

    clearTelegraph();
    DragState.lastHoverTarget = targetEl;

    if (!targetEl) return;
    const isValid = evaluateTargetValidity(targetEl);
    if (isValid === true) targetEl.classList.add('telegraph-ok');
    else if (isValid === false) targetEl.classList.add('telegraph-bad');
  }

  // Опрос телеграфа 2 раза в секунду (500 мс)
  setInterval(updateTelegraphAtCursor, 500);

  function createGhost(imgUrl, emoji, x, y) {
    removeGhost();
    const ghost = document.createElement('div');
    ghost.className = 'pet-drag-ghost';
    ghost.style.left = x + 'px';
    ghost.style.top = y + 'px';
    ghost.innerHTML = `<img src="${imgUrl}" onerror="this.style.display='none'; this.nextElementSibling.style.display='inline';">` +
                      `<span style="display:none; font-size:26px;">${emoji || '📦'}</span>`;
    document.body.appendChild(ghost);
    DragState.ghostEl = ghost;
  }

  function removeGhost() {
    if (DragState.ghostEl) {
      DragState.ghostEl.remove();
      DragState.ghostEl = null;
    }
  }

  document.addEventListener('dragstart', (e) => {
    const src = e.target.closest('[data-grid][draggable="true"]');
    if (!src || !src.closest('#pet-app-root')) return;

    closeContextMenu();
    DragState.active = true;
    DragState.fromGrid = src.dataset.grid;
    DragState.fromIndex = parseInt(src.dataset.index || '-1', 10);
    DragState.fromSlotKey = src.dataset.slotKey || '';
    DragState.itemSlotType = src.dataset.itemSlot || '';
    DragState.mouseX = e.clientX;
    DragState.mouseY = e.clientY;

    if (e.dataTransfer) {
      e.dataTransfer.effectAllowed = 'move';
      const emptyCanvas = document.createElement('canvas');
      emptyCanvas.width = 1;
      emptyCanvas.height = 1;
      e.dataTransfer.setDragImage(emptyCanvas, 0, 0);
    }

    createGhost(src.dataset.dragIcon || '', src.dataset.dragEmoji || '📦', e.clientX, e.clientY);
  });

  document.addEventListener('dragover', (e) => {
    if (!DragState.active) return;
    e.preventDefault();
    DragState.mouseX = e.clientX;
    DragState.mouseY = e.clientY;

    if (DragState.ghostEl) {
      DragState.ghostEl.style.left = e.clientX + 'px';
      DragState.ghostEl.style.top = e.clientY + 'px';
    }
    updateTelegraphAtCursor();
  });

  document.addEventListener('drop', (e) => {
    if (!DragState.active) return;
    e.preventDefault();

    const targetEl = e.target.closest('[data-grid]') || DragState.lastHoverTarget;
    if (targetEl && evaluateTargetValidity(targetEl) === true) {
      sendToCs('OnDropItem', {
        fromGrid: DragState.fromGrid,
        fromIndex: DragState.fromIndex,
        fromSlotKey: DragState.fromSlotKey,
        toGrid: targetEl.dataset.grid,
        toIndex: parseInt(targetEl.dataset.index || '-1', 10),
        toSlotKey: targetEl.dataset.slotKey || ''
      });
    }

    endDrag();
  });

  document.addEventListener('dragend', endDrag);

  function endDrag() {
    DragState.active = false;
    DragState.lastHoverTarget = null;
    clearTelegraph();
    removeGhost();
  }

  // --- Контекстное меню и двухколоночный инспектор по ПКМ ---
  function closeContextMenu() {
    document.getElementById('pet-cs-ctx-menu')?.remove();
  }

  document.addEventListener('click', (e) => {
    if (!e.target.closest('#pet-cs-ctx-menu')) closeContextMenu();
  });

  document.addEventListener('contextmenu', (e) => {
    const cellEl = e.target.closest('#pet-app-root [data-grid]');
    if (!cellEl) return;

    e.preventDefault();
    closeContextMenu();

    const grid = cellEl.dataset.grid;
    const index = parseInt(cellEl.dataset.index || '-1', 10);
    const cellState = cellEl.dataset.state || 'normal';
    const rawInspector = cellEl.dataset.inspector;

    if (grid === 'bag' && !rawInspector) {
      const label = cellState === 'locked' ? '🔓 Разблокировать ячейку' : '🔒 Заблокировать ячейку';
      openPopup(e.clientX, e.clientY, null, [
        { label, action: 'OnToggleLockCell', payload: { index } }
      ]);
      return;
    }

    if (rawInspector) {
      try {
        const info = JSON.parse(rawInspector);
        const actions = info.actions || [];
        if (grid === 'bag') {
          actions.push({ label: '🔒 Заблокировать ячейку', action: 'OnToggleLockCell', payload: { index } });
        }
        openPopup(e.clientX, e.clientY, info, actions);
      } catch (err) {
        console.error('Ошибка парсинга data-inspector:', err);
      }
    }
  });

  function openPopup(x, y, info, actions) {
    const menu = document.createElement('div');
    menu.id = 'pet-cs-ctx-menu';
    menu.className = info ? 'pet-inspector-popup' : 'pet-context-menu';
    menu.style.left = Math.min(window.innerWidth - 420, Math.max(10, x)) + 'px';
    menu.style.top = Math.min(window.innerHeight - 320, Math.max(10, y)) + 'px';

    if (info) {
      const statsHtml = (info.stats || []).map(st =>
        `<div class="pet-insp-stat-row"><span>${st.label}</span><strong>${st.value}</strong></div>`
      ).join('');

      const actionsHtml = (actions || []).map((act, idx) =>
        `<button class="pet-context-item" data-act-idx="${idx}" style="${act.danger ? 'color:#f87171;' : ''}">${act.label}</button>`
      ).join('');

      menu.innerHTML =
        `<div class="pet-insp-left ${info.rarityClass || ''}">` +
          `<div class="pet-insp-header">` +
            `<div class="pet-insp-icon"><img src="${info.iconUrl}" style="width:42px;height:42px;object-fit:contain;" onerror="this.style.display='none';this.nextElementSibling.style.display='inline'"><span style="display:none;font-size:28px;">${info.emoji}</span></div>` +
            `<div><div style="font-weight:bold;font-size:14px;">${info.name}</div><div style="font-size:11px;opacity:0.75;">${info.typeLabel}</div></div>` +
          `</div>` +
          `<div class="pet-insp-stats">${statsHtml}</div>` +
          (info.desc ? `<div class="pet-insp-desc">${info.desc}</div>` : '') +
        `</div>` +
        `<div class="pet-insp-right">` +
          `<div class="pet-insp-actions-title">Действия</div>` +
          actionsHtml +
        `</div>`;
    } else {
      menu.innerHTML = (actions || []).map((act, idx) =>
        `<button class="pet-context-item" data-act-idx="${idx}">${act.label}</button>`
      ).join('');
    }

    menu.querySelectorAll('[data-act-idx]').forEach(btn => {
      btn.addEventListener('click', () => {
        const act = actions[parseInt(btn.dataset.actIdx, 10)];
        closeContextMenu();
        if (act && act.action) {
          sendToCs(act.action, act.payload || {});
        }
      });
    });

    document.body.appendChild(menu);
  }

  // --- Фоновый тик авто-добычи (каждые 3 секунды, пока открыта эта вкладка) ---
  setInterval(() => {
    const root = document.getElementById('pet-app-root');
    if (root && !DragState.active && !document.getElementById('pet-cs-ctx-menu')) {
      sendToCs('OnGameTick', { sec: 3 });
    }
  }, 3000);
})();
