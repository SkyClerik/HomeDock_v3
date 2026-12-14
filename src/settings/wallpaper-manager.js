window.WallpaperManager = (() => {
  let isOpen = false;
  let currentTabId = '';
  let wallpapers = [];
  let activeIndex = 0;

  let wpConfig = {
    selectedFile: '', // пусто = случайные обои из списка
    opacity: 0.35,    // прозрачность картинки (0.0 .. 1.0)
    blur: 0           // размытие в пикселях (0 .. 30)
  };

  function ensureBackdropLayer() {
    let layer = document.getElementById('dock-wallpaper-layer');
    if (!layer) {
      layer = document.createElement('div');
      layer.id = 'dock-wallpaper-layer';
      layer.style.cssText = [
        'position: fixed',
        'inset: -24px',
        'z-index: 0',
        'background-size: cover',
        'background-position: center',
        'background-repeat: no-repeat',
        'pointer-events: none',
        'transition: opacity 0.25s ease, filter 0.2s ease'
      ].join(';');
      document.body.insertBefore(layer, document.body.firstChild);

      const shell = document.querySelector('.app-shell');
      if (shell) {
        shell.style.position = 'relative';
        shell.style.zIndex = '1';
        shell.style.background = 'transparent';
      }
      const viewport = document.querySelector('.tab-viewport');
      if (viewport) {
        viewport.style.background = 'transparent';
      }
    }
    return layer;
  }


  function applyVisualStyle(imageUrl) {
    document.body.style.backgroundImage = '';
    const layer = ensureBackdropLayer();

    if (!imageUrl) {
      layer.style.backgroundImage = 'none';
      layer.style.opacity = '0';
      return;
    }

    layer.style.backgroundImage = `url("${imageUrl}")`;
    layer.style.opacity = String(wpConfig.opacity ?? 0.35);
    layer.style.filter = wpConfig.blur > 0 ? `blur(${wpConfig.blur}px)` : 'none';
  }

  async function applyForTab(tabDir) {
    if (!tabDir) return;
    const tabId = tabDir.split('/').pop();
    currentTabId = tabId;

    wpConfig = { selectedFile: '', opacity: 0.35, blur: 0 };

    try {
      const cfgRes = await fetch(`/save-tabs/${encodeURIComponent(tabId)}/wallpaper_settings.json?v=${Date.now()}`);
      if (cfgRes.ok) {
        const parsed = await cfgRes.json();
        wpConfig = { ...wpConfig, ...parsed };
      }
    } catch { }

    if (wpConfig.selectedFile) {
      applyVisualStyle(`/save-tabs/${encodeURIComponent(tabId)}/wallpapers/${encodeURIComponent(wpConfig.selectedFile)}`);
      return;
    }

    try {
      const res = await fetch(`/api/tab-wallpaper?dir=${encodeURIComponent(tabDir)}`);
      const data = await res.json();
      applyVisualStyle(data.url || '');
    } catch {
      applyVisualStyle('');
    }
  }

  async function saveConfig() {
    if (!currentTabId) return;
    await window.saveTabData(`tabs/${currentTabId}/wallpaper_settings.json`, wpConfig);
  }

  async function openPanel() {
    const tabDir = window.CURRENT_TAB_DIR;
    if (!tabDir) return;

    isOpen = true;
    currentTabId = tabDir.split('/').pop();

    const tabContent = document.getElementById('tab-content');
    const linkCount = document.getElementById('link-count');
    if (linkCount) linkCount.textContent = 'Обои вкладки';

    const listRes = await fetch(`/api/wallpapers/list?tabId=${encodeURIComponent(currentTabId)}`);
    wallpapers = listRes.ok ? await listRes.json() : [];

    activeIndex = 0;
    if (wpConfig.selectedFile && wallpapers.length > 0) {
      const found = wallpapers.indexOf(wpConfig.selectedFile);
      if (found !== -1) activeIndex = found;
    }

    renderPanel(tabContent);
  }

  function closePanel() {
    isOpen = false;
    const activeBtn = document.querySelector('.tab-btn.active');
    if (activeBtn) {
      activeBtn.click();
    } else {
      location.reload();
    }
  }

  function renderPanel(container) {
    if (!container) return;

    const currentFile = wallpapers[activeIndex] || '';
    const previewUrl = currentFile
      ? `/save-tabs/${encodeURIComponent(currentTabId)}/wallpapers/${encodeURIComponent(currentFile)}`
      : '';

    container.innerHTML = `
      <div class="hub-settings-shell">
        <div class="hub-settings-header">
          <div>
            <h2>🖼️ Обои и фон вкладки</h2>
            <div class="hub-settings-desc">Индивидуальный фон, прозрачность и размытие для текущей вкладки (<code>${currentTabId}</code>).</div>
          </div>
          <div style="display:flex; gap:8px;">
            <button type="button" class="hub-btn-primary" id="wp-add-btn">➕ Добавить обои</button>
            <button type="button" class="srv-btn" id="wp-close-btn">✕ Закрыть</button>
          </div>
        </div>

        <div class="hub-settings-card">
          <h3>🎞️ Галерея вкладки (${wallpapers.length})</h3>
          <div class="wp-carousel-wrap">
            <button type="button" class="wp-nav-btn" id="wp-prev-btn" title="Назад">◀</button>
            <div class="wp-carousel-track" id="wp-carousel-track"></div>
            <button type="button" class="wp-nav-btn" id="wp-next-btn" title="Вперёд">▶</button>
          </div>
          <div style="display:flex; justify-content:space-between; align-items:center; flex-wrap:wrap; gap:8px; margin-top:4px;">
            <label style="display:flex; align-items:center; gap:8px; font-size:13px; cursor:pointer;">
              <input type="checkbox" id="wp-random-chk" ${!wpConfig.selectedFile ? 'checked' : ''} style="width:16px; height:16px;">
              <span>Менять случайным образом при каждом открытии вкладки</span>
            </label>
            ${currentFile ? `<button type="button" class="srv-btn danger" id="wp-delete-btn" style="font-size:12px;">🗑️ Удалить выбранное фото</button>` : ''}
          </div>
        </div>

        <div class="hub-settings-grid">
          <div class="hub-settings-card">
            <h3>🌗 Прозрачность фона: <span id="wp-opacity-val">${Math.round((wpConfig.opacity ?? 0.35) * 100)}%</span></h3>
            <div class="hub-settings-desc">Регулирует яркость фоновой картинки относительно тёмной подложки темы.</div>
            <input type="range" id="wp-opacity-range" min="0" max="100" value="${Math.round((wpConfig.opacity ?? 0.35) * 100)}" class="wp-slider">
          </div>

          <div class="hub-settings-card">
            <h3>💧 Размытие (Blur): <span id="wp-blur-val">${wpConfig.blur ?? 0} px</span></h3>
            <div class="hub-settings-desc">Сглаживает детали на фоне, чтобы карточки и текст читались легче.</div>
            <input type="range" id="wp-blur-range" min="0" max="30" value="${wpConfig.blur ?? 0}" class="wp-slider">
          </div>
        </div>
      </div>
    `;

    renderCarouselTrack();

    document.getElementById('wp-close-btn').onclick = closePanel;

    document.getElementById('wp-add-btn').onclick = async () => {
      const btn = document.getElementById('wp-add-btn');
      btn.disabled = true;
      btn.textContent = 'Выбор файлов...';
      try {
        const res = await fetch('/api/wallpapers/pick-and-add', {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ tab_id: currentTabId })
        });
        const data = await res.json();
        if (data.status === 'ok' && data.files && data.files.length > 0) {
          wpConfig.selectedFile = data.files[0];
          await saveConfig();
          await openPanel();
          if (previewUrl || data.files[0]) {
            applyVisualStyle(`/save-tabs/${encodeURIComponent(currentTabId)}/wallpapers/${encodeURIComponent(data.files[0])}`);
          }
        }
      } finally {
        btn.disabled = false;
        btn.textContent = '➕ Добавить обои';
      }
    };

    document.getElementById('wp-prev-btn').onclick = () => {
      if (wallpapers.length === 0) return;
      activeIndex = (activeIndex - 1 + wallpapers.length) % wallpapers.length;
      selectCurrentSlide();
    };

    document.getElementById('wp-next-btn').onclick = () => {
      if (wallpapers.length === 0) return;
      activeIndex = (activeIndex + 1) % wallpapers.length;
      selectCurrentSlide();
    };

    const randomChk = document.getElementById('wp-random-chk');
    randomChk.onchange = async () => {
      wpConfig.selectedFile = randomChk.checked ? '' : (wallpapers[activeIndex] || '');
      await saveConfig();
    };

    const delBtn = document.getElementById('wp-delete-btn');
    if (delBtn) {
      delBtn.onclick = async () => {
        const fileToDelete = wallpapers[activeIndex];
        if (!fileToDelete) return;
        await fetch('/api/wallpapers/delete', {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ tab_id: currentTabId, file_name: fileToDelete })
        });
        if (wpConfig.selectedFile === fileToDelete) {
          wpConfig.selectedFile = '';
          await saveConfig();
        }
        await openPanel();
        await applyForTab(window.CURRENT_TAB_DIR);
      };
    }

    const opRange = document.getElementById('wp-opacity-range');
    const opVal = document.getElementById('wp-opacity-val');
    opRange.oninput = () => {
      wpConfig.opacity = Number(opRange.value) / 100;
      opVal.textContent = `${opRange.value}%`;
      const layer = ensureBackdropLayer();
      layer.style.opacity = String(wpConfig.opacity);
    };
    opRange.onchange = saveConfig;

    const blurRange = document.getElementById('wp-blur-range');
    const blurVal = document.getElementById('wp-blur-val');
    blurRange.oninput = () => {
      wpConfig.blur = Number(blurRange.value);
      blurVal.textContent = `${blurRange.value} px`;
      const layer = ensureBackdropLayer();
      layer.style.filter = wpConfig.blur > 0 ? `blur(${wpConfig.blur}px)` : 'none';
    };
    blurRange.onchange = saveConfig;
  }

  function selectCurrentSlide() {
    const file = wallpapers[activeIndex];
    if (!file) return;
    wpConfig.selectedFile = file;
    const randomChk = document.getElementById('wp-random-chk');
    if (randomChk) randomChk.checked = false;

    applyVisualStyle(`/save-tabs/${encodeURIComponent(currentTabId)}/wallpapers/${encodeURIComponent(file)}`);
    saveConfig();
    renderCarouselTrack();
  }

    function renderCarouselTrack() {
    const track = document.getElementById('wp-carousel-track');
    if (!track) return;

    if (wallpapers.length === 0) {
      track.innerHTML = '<div class="hub-settings-desc">В этой вкладке пока нет обоев. Нажмите «➕ Добавить обои».</div>';
      return;
    }

    const ordered = [];
    const total = wallpapers.length;
    const countToShow = Math.min(total, 5);
    const startOffset = -Math.floor(countToShow / 2);

    for (let i = 0; i < countToShow; i++) {
      const idx = (activeIndex + startOffset + i + total * 10) % total;
      ordered.push({ file: wallpapers[idx], idx });
    }

    track.innerHTML = '';
    ordered.forEach(({ file, idx }) => {
      const url = `/save-tabs/${encodeURIComponent(currentTabId)}/wallpapers/${encodeURIComponent(file)}`;
      const card = document.createElement('div');
      card.className = 'wp-slide-item' + (idx === activeIndex ? ' active' : '');
      card.innerHTML = `<img src="${url}" alt="${file}"><div class="wp-slide-caption">${file}</div>`;
      card.onclick = () => {
        activeIndex = idx;
        selectCurrentSlide();
      };
      track.appendChild(card);
    });
  }

  return {
    applyForTab,
    openPanel,
    closePanel,
    isOpen: () => isOpen
  };
})();
