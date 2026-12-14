(async function () {
  const TAB_DIR = window.CURRENT_TAB_DIR;
  if (!TAB_DIR) return;
  const DATA_URL = `${TAB_DIR}/data.json`;

  let items = [];
  let activeCategoryFilter = 'all';

  // Режим сворачивания категорий (уникальный для каждой вкладки)
  const COLLAPSE_MODE_KEY = `homedock_cat_mode_${TAB_DIR}`;
  const EXPANDED_CATS_KEY = `homedock_expanded_cats_${TAB_DIR}`;

  let catCollapseMode = localStorage.getItem(COLLAPSE_MODE_KEY) || 'remember';
  let expandedCategories = new Set(JSON.parse(localStorage.getItem(EXPANDED_CATS_KEY) || '[]'));

  // Состояние перетаскивания
  let draggedIdx = null;
  let dropTargetIdx = null;
  let dropPosition = 'before'; // 'before' или 'after'
  let isDragging = false;

  const root = document.getElementById('links-categories-root');
  const filtersBox = document.getElementById('links-cat-filters');
  const modal = document.getElementById('link-modal');
  const statusText = document.getElementById('status-text');
  const searchInput = document.getElementById('search-input');

  const modeSelect = document.getElementById('cat-collapse-mode');
  if (modeSelect) {
    modeSelect.value = catCollapseMode;
    modeSelect.onchange = () => {
      catCollapseMode = modeSelect.value;
      localStorage.setItem(COLLAPSE_MODE_KEY, catCollapseMode);
      applyCategoryCollapsePolicy(true);
      renderAll();
    };
  }

  function applyCategoryCollapsePolicy(forceReset = false) {
    const allCats = [...new Set(items.map(i => (i.category || 'Прочее').trim()))];
    if (catCollapseMode === 'collapse') {
      expandedCategories.clear();
    } else if (catCollapseMode === 'expand') {
      expandedCategories = new Set(allCats);
    } else if (catCollapseMode === 'remember' && forceReset) {
      expandedCategories = new Set(JSON.parse(localStorage.getItem(EXPANDED_CATS_KEY) || '[]'));
    }
  }

  function toggleCategoryState(catName) {
    if (expandedCategories.has(catName)) {
      expandedCategories.delete(catName);
    } else {
      expandedCategories.add(catName);
    }
    if (catCollapseMode === 'remember') {
      localStorage.setItem(EXPANDED_CATS_KEY, JSON.stringify([...expandedCategories]));
    }
  }

  //---
  const importBtn = document.getElementById('btn-import-browser-tabs');
  if (importBtn) {
    const runTabsImport = async () => {
      const origText = importBtn.textContent;
      importBtn.disabled = true;
      importBtn.textContent = '⏳ Собираю вкладки...';

      try {
        const isOpera = /OPR\/|Opera/i.test(navigator.userAgent);
        const isResumingOpera = sessionStorage.getItem('homedock_opera_import') === DATA_URL;

        if (isOpera && !isResumingOpera) {
          sessionStorage.setItem('homedock_opera_import', DATA_URL);
          if (window.showDockToast) window.showDockToast('Перезапускаю Opera для сбора вкладок...');
          fetch('/api/browser-tabs').catch(() => { });
          return;
        }
        sessionStorage.removeItem('homedock_opera_import');

        // Подстраховка: если старые карточки ещё не успели подгрузиться в items, догружаем их с диска
        if (items.length === 0) {
          try {
            const existingRes = await fetch(DATA_URL + '?t=' + Date.now());
            if (existingRes.ok) {
              const existingData = await existingRes.json();
              if (Array.isArray(existingData) && existingData.length > 0) {
                items.push(...existingData);
              }
            }
          } catch (e) { }
        }

        const res = await fetch('/api/browser-tabs');
        if (!res.ok) throw new Error('Ошибка сервера');
        const tabs = await res.json();

        const validTabs = tabs.filter(t =>
          t.url &&
          /^https?:\/\//i.test(t.url) &&
          !t.url.includes('127.0.0.1:8080') &&
          !t.url.includes('localhost:8080')
        );

        if (!validTabs.length) {
          if (window.showDockToast) window.showDockToast('Открытых вкладок не найдено');
          return;
        }

        let added = 0;
        for (let i = 0; i < validTabs.length; i++) {
          const t = validTabs[i];
          importBtn.textContent = `⏳ Обработка ${i + 1}/${validTabs.length}...`;

          if (items.some(existing => existing.url === t.url)) continue;

          let card = null;
          if (typeof window.extractYouTubeId === 'function' && window.extractYouTubeId(t.url)) {
            card = await window.parseYouTubeCard(t.url, t.title);
          }
          if (!card) {
            card = {
              name: t.title || t.url,
              url: t.url,
              icon: '',
              category: 'Импорт вкладок',
              tag: 'link',
              description: ''
            };
          }

          items.push(card);
          added++;
        }

        if (added > 0) {
          await window.saveTabData(DATA_URL, items);
          applyCategoryCollapsePolicy(false);
          renderAll();
          if (window.showDockToast) window.showDockToast(`Добавлено карточек: ${added}`);
        } else {
          if (window.showDockToast) window.showDockToast('Все открытые вкладки уже есть в списке');
        }
      } catch (e) {
        if (window.showDockToast) window.showDockToast('Ошибка получения вкладок браузера');
      } finally {
        importBtn.disabled = false;
        importBtn.textContent = origText;
      }
    };

    importBtn.onclick = () => {
      if (typeof window.showHelper === 'function') {
        window.showHelper({
          title: '👷‍♀️ Сбор открытых вкладок браузера',
          artUrl: (window.HELPER_ARTS && window.HELPER_ARTS.work) || 'https://githubusercontent.com',
          html: `
            <div><b>Сейчас я аккуратно соберу все открытые вкладки в карточки!</b></div>
            <div style="margin-top: 8px;">Как это сработает:</div>
            <ul>
              <li><b>Opera GX / Chrome / Edge:</b> я мягко перезапущу браузер на пару секунд в режиме чтения вкладок (с полным восстановлением сессии), соберу список и верну его обратно.</li>
              <li><b>Яндекс Браузер и Firefox:</b> прочитаю открытые вкладки напрямую без перезапуска.</li>
              <li><b>YouTube-ролики:</b> автоматически подтяну названия, превью и каналы.</li>
            </ul>
            <div style="opacity: 0.75; font-size: 12px;"><i>⚠️ Если в Opera GX сейчас идёт скачивание файла или заполнение формы — лучше сначала завершить их.</i></div>
          `,
          buttons: [
            { text: 'Отмена', primary: false },
            { text: '🚀 Погнали, собрать!', primary: true, onClick: runTabsImport }
          ]
        });
      } else {
        runTabsImport();
      }
    };

    if (sessionStorage.getItem('homedock_opera_import') === DATA_URL) {
      setTimeout(() => runTabsImport(), 800);
    }
  }
  //---


  async function loadItems() {
    try {
      const res = await fetch(DATA_URL);
      items = res.ok ? await res.json() : [];
    } catch (e) {
      items = [];
    }
    applyCategoryCollapsePolicy(false);
    renderAll();
  }

  function truncateText(text, limit = 120) {
    if (!text) return '';
    return text.length > limit ? text.slice(0, limit).trim() + '…' : text;
  }

  function isImageIcon(val) {
    if (!val) return false;
    return /^(https?:\/\/|data:)/i.test(val) || /\.(png|jpe?g|gif|webp|svg|ico)$/i.test(val);
  }

  function clearDragVisuals() {
    root.querySelectorAll('.drag-over-before, .drag-over-after, .drag-over-cat').forEach(el => {
      el.classList.remove('drag-over-before', 'drag-over-after', 'drag-over-cat');
    });
  }

  async function reorderItems(fromIdx, toIdx, position, targetCategory) {
    if (fromIdx === null || fromIdx < 0 || fromIdx >= items.length) return;

    const [movedItem] = items.splice(fromIdx, 1);
    movedItem.category = targetCategory;

    if (toIdx === null || toIdx < 0) {
      let lastCatPos = -1;
      items.forEach((it, i) => {
        if ((it.category || 'Прочее').trim() === targetCategory) lastCatPos = i;
      });
      if (lastCatPos >= 0) {
        items.splice(lastCatPos + 1, 0, movedItem);
      } else {
        items.push(movedItem);
      }
    } else {
      let insertIdx = toIdx > fromIdx ? toIdx - 1 : toIdx;
      if (position === 'after') insertIdx += 1;
      insertIdx = Math.max(0, Math.min(items.length, insertIdx));
      items.splice(insertIdx, 0, movedItem);
    }

    expandedCategories.add(targetCategory);
    if (catCollapseMode === 'remember') {
      localStorage.setItem(EXPANDED_CATS_KEY, JSON.stringify([...expandedCategories]));
    }
    renderAll();
    await window.saveTabData(DATA_URL, items);
  }






  async function loadItems() {
    try {
      const res = await fetch(DATA_URL);
      items = res.ok ? await res.json() : [];
    } catch (e) {
      items = [];
    }
    applyCategoryCollapsePolicy(false); // строго false!
    renderAll();
  }


  function truncateText(text, limit = 120) {
    if (!text) return '';
    return text.length > limit ? text.slice(0, limit).trim() + '…' : text;
  }

  function isImageIcon(val) {
    if (!val) return false;
    return /^(https?:\/\/|data:)/i.test(val) || /\.(png|jpe?g|gif|webp|svg|ico)$/i.test(val);
  }

  function clearDragVisuals() {
    root.querySelectorAll('.drag-over-before, .drag-over-after, .drag-over-cat').forEach(el => {
      el.classList.remove('drag-over-before', 'drag-over-after', 'drag-over-cat');
    });
  }

  // Перемещение элемента в массиве items и сохранение в JSON
  async function reorderItems(fromIdx, toIdx, position, targetCategory) {
    if (fromIdx === null || fromIdx < 0 || fromIdx >= items.length) return;

    const [movedItem] = items.splice(fromIdx, 1);
    movedItem.category = targetCategory;

    if (toIdx === null || toIdx < 0) {
      // Бросили в пустую область категории или на её заголовок -> ставим в конец этой категории
      let lastCatPos = -1;
      items.forEach((it, i) => {
        if ((it.category || 'Прочее').trim() === targetCategory) lastCatPos = i;
      });
      if (lastCatPos >= 0) {
        items.splice(lastCatPos + 1, 0, movedItem);
      } else {
        items.push(movedItem);
      }
    } else {
      // Корректируем индекс цели после вырезания movedItem
      let insertIdx = toIdx > fromIdx ? toIdx - 1 : toIdx;
      if (position === 'after') insertIdx += 1;
      insertIdx = Math.max(0, Math.min(items.length, insertIdx));
      items.splice(insertIdx, 0, movedItem);
    }

    expandedCategories.add(targetCategory);
    renderAll();
    await window.saveTabData(DATA_URL, items);
  }

  function renderAll() {
    const categories = [...new Set(items.map(i => (i.category || 'Прочее').trim()))];
    const isSearchActive = searchInput && searchInput.value.trim().length > 0;

    filtersBox.innerHTML = `<button class="filter-chip ${activeCategoryFilter === 'all' ? 'active' : ''}" data-cat="all">Все (${items.length})</button>`;
    categories.forEach(cat => {
      const btn = document.createElement('button');
      btn.className = `filter-chip ${activeCategoryFilter === cat ? 'active' : ''}`;
      btn.textContent = cat;
      btn.onclick = () => {
        activeCategoryFilter = cat;
        expandedCategories.add(cat);
        renderAll();
      };
      filtersBox.appendChild(btn);
    });
    filtersBox.querySelector('[data-cat="all"]').onclick = () => {
      activeCategoryFilter = 'all';
      renderAll();
    };

    root.innerHTML = '';
    const catsToShow = activeCategoryFilter === 'all' ? categories : [activeCategoryFilter];

    catsToShow.forEach(cat => {
      const catItems = items
        .map((item, idx) => ({ ...item, _idx: idx }))
        .filter(i => (i.category || 'Прочее').trim() === cat);

      if (catItems.length === 0) return;

      const block = document.createElement('div');
      const isExpanded = expandedCategories.has(cat) || activeCategoryFilter !== 'all';
      block.className = `cat-block ${isExpanded ? '' : 'collapsed'}`;

      block.innerHTML = `
        <div class="cat-header">
          <div>
            <div class="cat-name">${cat}</div>
            <div class="cat-count">${catItems.length} ссылок</div>
          </div>
          <div style="display: flex; align-items: center; gap: 10px;">
            <button type="button" class="card-act-btn btn-del-cat" title="Удалить всю категорию (${catItems.length} шт.)" style="opacity: 0.75;">🗑️</button>
            <div style="opacity: 0.6; font-size: 12px;">▼</div>
          </div>
        </div>
        <div class="cat-body">
          <div class="grid"></div>
        </div>
      `;

      const delCatBtn = block.querySelector('.btn-del-cat');
      if (delCatBtn) {
        delCatBtn.onclick = async (e) => {
          e.stopPropagation();
          if (!confirm(`Удалить категорию «${cat}» и все карточки в ней (${catItems.length} шт.)?`)) return;

          items = items.filter(i => (i.category || 'Прочее').trim() !== cat);
          expandedCategories.delete(cat);
          if (catCollapseMode === 'remember') {
            localStorage.setItem(EXPANDED_CATS_KEY, JSON.stringify([...expandedCategories]));
          }
          if (activeCategoryFilter === cat) activeCategoryFilter = 'all';

          renderAll();
          await window.saveTabData(DATA_URL, items);
          if (window.showDockToast) window.showDockToast(`Категория «${cat}» удалена`);
        };
      }

      block.querySelector('.cat-header').onclick = () => {
        block.classList.toggle('collapsed');
        toggleCategoryState(cat);
      };

      // Разрешаем бросать карточку прямо на блок категории (перенос между категориями)
      block.addEventListener('dragover', (e) => {
        if (draggedIdx === null || isSearchActive) return;
        e.preventDefault();
        e.dataTransfer.dropEffect = 'move';
        block.classList.add('drag-over-cat');
      });

      block.addEventListener('dragleave', (e) => {
        if (!block.contains(e.relatedTarget)) {
          block.classList.remove('drag-over-cat');
        }
      });

      block.addEventListener('drop', async (e) => {
        if (draggedIdx === null || isSearchActive) return;
        e.preventDefault();
        e.stopPropagation();

        const from = draggedIdx;
        const targetCardIdx = dropTargetIdx;
        const pos = dropPosition;

        draggedIdx = null;
        dropTargetIdx = null;
        clearDragVisuals();

        if (from === targetCardIdx) return;
        await reorderItems(from, targetCardIdx, pos, cat);
      });

      const grid = block.querySelector('.grid');

      catItems.forEach(item => {
        const card = document.createElement('div');
        card.className = 'card card-item';
        // Отключаем перетаскивание только во время активного поиска
        card.draggable = !isSearchActive;

        const fullDesc = item.description || '';
        const shortDesc = truncateText(fullDesc, 120);
        const hasLongDesc = fullDesc.length > 120;

        let thumbHtml = '';
        if (isImageIcon(item.icon)) {
          const imgSrc = window.resolveTabAsset(item.icon, TAB_DIR);
          const fallbackLetter = (item.name || '?').slice(0, 2).toUpperCase();
          thumbHtml = `<img src="${imgSrc}" referrerpolicy="no-referrer" alt="" onerror="this.style.display='none'; this.nextElementSibling.style.display='block';">
                       <div class="card-thumb-fallback" style="display:none;">${fallbackLetter}</div>`;
        } else {
          const textIcon = item.icon ? item.icon.slice(0, 3) : (item.name || '?').slice(0, 2).toUpperCase();
          thumbHtml = `<div class="card-thumb-fallback">${textIcon}</div>`;
        }

        let cleanHost = '';
        try { cleanHost = new URL(item.url).hostname.replace(/^www\./, ''); } catch (e) { cleanHost = item.url; }

        card.innerHTML = `
          ${!isSearchActive ? `<div class="drag-handle" title="Перетащить для сортировки">⋮⋮</div>` : ''}
          <div class="card-actions">
            <button class="card-act-btn btn-clone" title="Создать копию карточки">📄</button>
            <button class="card-act-btn btn-edit" title="Редактировать">✏️</button>
            <button class="card-act-btn btn-del" title="Удалить">🗑️</button>
          </div>
          <div class="card-inner">
            <div class="card-thumb">${thumbHtml}</div>
            <div class="card-right">
              <div class="card-title" title="${item.name}">${item.name}</div>
              <div class="card-url">${cleanHost}</div>
              ${fullDesc ? `<div class="card-desc">${shortDesc}</div>` : ''}
              <div class="card-meta-row">
                <span class="tag-pill">${item.tag || 'link'}</span>
                <span class="card-open">Открыть <span class="card-open-arrow">↗</span></span>
              </div>
            </div>
          </div>
        `;

        // События Drag & Drop на самой карточке
        card.addEventListener('dragstart', (e) => {
          if (isSearchActive) {
            e.preventDefault();
            return;
          }
          isDragging = true;
          draggedIdx = item._idx;
          e.dataTransfer.effectAllowed = 'move';
          e.dataTransfer.setData('text/plain', String(item._idx));
          setTimeout(() => card.classList.add('dragging'), 0);
        });

        card.addEventListener('dragover', (e) => {
          if (draggedIdx === null || draggedIdx === item._idx || isSearchActive) return;
          e.preventDefault();
          e.dataTransfer.dropEffect = 'move';

          const rect = card.getBoundingClientRect();
          const isRightHalf = (e.clientX - rect.left) > rect.width / 2;

          root.querySelectorAll('.drag-over-before, .drag-over-after').forEach(el => {
            if (el !== card) el.classList.remove('drag-over-before', 'drag-over-after');
          });

          dropTargetIdx = item._idx;
          if (isRightHalf) {
            dropPosition = 'after';
            card.classList.remove('drag-over-before');
            card.classList.add('drag-over-after');
          } else {
            dropPosition = 'before';
            card.classList.remove('drag-over-after');
            card.classList.add('drag-over-before');
          }
        });

        card.addEventListener('dragleave', (e) => {
          if (!card.contains(e.relatedTarget)) {
            card.classList.remove('drag-over-before', 'drag-over-after');
            if (dropTargetIdx === item._idx) dropTargetIdx = null;
          }
        });

        card.addEventListener('dragend', () => {
          card.classList.remove('dragging');
          draggedIdx = null;
          dropTargetIdx = null;
          clearDragVisuals();
          setTimeout(() => { isDragging = false; }, 50);
        });
        if (hasLongDesc) {
          const descEl = card.querySelector('.card-desc');
          card.addEventListener('mouseenter', () => { descEl.textContent = fullDesc; });
          card.addEventListener('mouseleave', () => { descEl.textContent = shortDesc; });
        }
        card.addEventListener('click', (e) => {
          if (isDragging) return;
          if (e.target.closest('.card-actions') || e.target.closest('.drag-handle')) return;
          if (item.url) window.open(item.url, '_blank');
        });
        card.querySelector('.btn-clone').addEventListener('click', (e) => {
          e.stopPropagation();
          openModal(-1, item);
        });
        card.querySelector('.btn-edit').addEventListener('click', (e) => {
          e.stopPropagation();
          openModal(item._idx);
        });
        card.querySelector('.btn-del').addEventListener('click', async (e) => {
          e.stopPropagation();
          if (!confirm(`Удалить «${item.name}»?`)) return;
          items.splice(item._idx, 1);
          await window.saveTabData(DATA_URL, items);
          renderAll();
        });

        grid.appendChild(card);
      });

      root.appendChild(block);
    });

    window.updateDockCounter();
  }

  function getFormObject() {
    return {
      name: document.getElementById('field-name').value.trim(),
      url: document.getElementById('field-url').value.trim(),
      icon: document.getElementById('field-icon').value.trim(),
      category: document.getElementById('field-category').value.trim(),
      tag: document.getElementById('field-tag').value.trim(),
      description: document.getElementById('field-desc').value.trim()
    };
  }

  function fillFormFromObject(obj, isClone = false) {
    document.getElementById('field-name').value = isClone && obj.name ? `${obj.name} (копия)` : (obj.name || '');
    document.getElementById('field-url').value = obj.url || '';
    document.getElementById('field-icon').value = obj.icon || '';
    document.getElementById('field-category').value = obj.category || '';
    document.getElementById('field-tag').value = obj.tag || '';
    document.getElementById('field-desc').value = obj.description || '';
  }

  document.getElementById('btn-copy-link').onclick = async () => {
    const data = getFormObject();
    try {
      await navigator.clipboard.writeText(JSON.stringify(data, null, 2));
      const btn = document.getElementById('btn-copy-link');
      const oldText = btn.textContent;
      btn.textContent = '✅ Скопировано!';
      if (statusText) statusText.textContent = 'Данные ссылки скопированы в буфер';
      setTimeout(() => { btn.textContent = oldText; }, 1500);
    } catch (e) {
      alert('Браузер заблокировал доступ к буферу обмена.');
    }
  };
  document.getElementById('btn-paste-link').onclick = async () => {
    const btn = document.getElementById('btn-paste-link');
    const origText = btn.textContent;
    try {
      const raw = (await navigator.clipboard.readText()).trim();
      if (!raw) return;

      // 1. Если это JSON карточки — вставляем как раньше
      try {
        const parsed = JSON.parse(raw);
        if (parsed && typeof parsed === 'object' && (parsed.name || parsed.url)) {
          fillFormFromObject(parsed, true);
          if (window.showDockToast) window.showDockToast('Карточка вставлена из JSON');
          return;
        }
      } catch (_) { }

      // 2. Если это ссылка на YouTube — парсим через встроенный парсер
      if (typeof window.extractYouTubeId === 'function' && window.extractYouTubeId(raw)) {
        btn.disabled = true;
        btn.textContent = '⏳ Парсинг YT...';
        const ytCard = await window.parseYouTubeCard(raw);
        if (ytCard) {
          fillFormFromObject(ytCard, true);
          if (window.showDockToast) window.showDockToast(`YouTube распознан: ${ytCard.name}`);
        }
        return;
      }

      // 3. Обычная ссылка — подставляем в URL
      if (/^https?:\/\//i.test(raw)) {
        document.getElementById('field-url').value = raw;
        if (window.showDockToast) window.showDockToast('Ссылка вставлена в поле URL');
      }
    } finally {
      btn.disabled = false;
      btn.textContent = origText;
    }
  };
  function openModal(idx = -1, templateObj = null) {
    document.getElementById('edit-link-index').value = idx;
    if (idx >= 0) {
      document.getElementById('link-modal-title').textContent = 'Редактировать ссылку';
      fillFormFromObject(items[idx], false);
    } else if (templateObj) {
      document.getElementById('link-modal-title').textContent = 'Копия ссылки';
      fillFormFromObject(templateObj, true);
    } else {
      document.getElementById('link-modal-title').textContent = 'Новая ссылка';
      fillFormFromObject({
        category: activeCategoryFilter !== 'all' ? activeCategoryFilter : 'link',
        tag: 'link'
      }, false);
    }
    modal.classList.add('open');
  }
  document.getElementById('btn-open-add-link').onclick = () => openModal(-1);
  document.getElementById('btn-cancel-link').onclick = () => modal.classList.remove('open');
  document.getElementById('btn-save-link').onclick = async () => {
    const idx = parseInt(document.getElementById('edit-link-index').value, 10);
    const newObj = getFormObject();
    if (!newObj.name) newObj.name = 'Без названия';
    if (!newObj.category) newObj.category = 'Прочее';
    if (!newObj.tag) newObj.tag = 'link';
    if (idx >= 0) {
      items[idx] = newObj;
    } else {
      items.push(newObj);
    }
    expandedCategories.add(newObj.category);
    const ok = await window.saveTabData(DATA_URL, items);
    if (ok) {
      modal.classList.remove('open');
      renderAll();
    }
  };
  await loadItems();
})();

(function () {
  const TAB_DIR = window.CURRENT_TAB_DIR;
  if (!TAB_DIR) return;

  async function syncTabOwnTheme(themeFileName) {
    if (!themeFileName) return;

    const localCssPath = `${TAB_DIR}/${themeFileName}`;
    let linkTag = document.getElementById('tab-custom-theme');

    try {
      const res = await fetch(localCssPath, { method: 'HEAD' });
      if (res.ok) {
        if (!linkTag) {
          linkTag = document.createElement('link');
          linkTag.id = 'tab-custom-theme';
          linkTag.rel = 'stylesheet';
          document.head.appendChild(linkTag);
        }
        linkTag.href = localCssPath;
      } else if (linkTag) {
        linkTag.remove();
      }
    } catch {
      if (linkTag) linkTag.remove();
    }
  }

  // 1. Применяем тему сразу при открытии вкладки
  const initialTheme = window.CURRENT_THEME || document.getElementById('theme-link')?.getAttribute('href');
  if (initialTheme) {
    syncTabOwnTheme(initialTheme);
  }

  // 2. Слушаем смену темы на лету (только пока открыта именно эта вкладка)
  function handleThemeChange(e) {
    if (window.CURRENT_TAB_DIR !== TAB_DIR) {
      window.removeEventListener('dock-theme-changed', handleThemeChange);
      return;
    }
    syncTabOwnTheme(e.detail?.theme);
  }

  window.addEventListener('dock-theme-changed', handleThemeChange);
})();
