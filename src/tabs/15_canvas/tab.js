(async function () {
  const TAB_DIR = window.CURRENT_TAB_DIR;
  if (!TAB_DIR) return;

  const root = document.getElementById('mach-unity-root');
  if (!root) return;

  function fitEditorToViewport() {
    if (!root || !document.body.contains(root)) return;
    const rect = root.getBoundingClientRect();
    const footerHeight = 32;
    const availH = Math.max(380, Math.floor(window.innerHeight - rect.top - footerHeight - 6));
    root.style.height = availH + 'px';
  }

  fitEditorToViewport();
  window.addEventListener('resize', fitEditorToViewport);

  function loadScript(relPath) {
    return new Promise((resolve) => {
      const s = document.createElement('script');
      s.src = TAB_DIR + '/' + relPath + '?v=' + Date.now();
      s.onload = resolve;
      s.onerror = () => {
        console.error('[Machinations] Ошибка загрузки файла: ' + relPath);
        resolve();
      };
      document.body.appendChild(s);
    });
  }

  await loadScript('core.state.js');
  await loadScript('core.canvas.js');
  await loadScript('core.inspector.js');
  await loadScript('core.sim.js');

  await loadScript('core.state.js');
  await loadScript('core.demo.js');
  await loadScript('core.canvas.js');
  await loadScript('core.inspector.js');
  await loadScript('core.sim.js');


  const App = window.MachApp;
  if (!App) return;

  const nodeFiles = [
    'nodes/node.source.js',
    'nodes/node.drain.js',
    'nodes/node.pool.js',
    'nodes/node.gate.js',
    'nodes/node.trader.js',
    'nodes/node.converter.js',
    'nodes/node.register.js',
    'nodes/node.delay.js',
    'nodes/node.end.js',
    'nodes/node.text.js'
  ];
  await App.loadModuleScripts(nodeFiles);

  await App.loadProjectData();

  const inpGlobalTick = document.getElementById('inp-global-tick-ms');
  if (inpGlobalTick) {
    inpGlobalTick.value = App.project.globalTickMs;
    inpGlobalTick.addEventListener('input', () => {
      App.project.globalTickMs = Math.max(50, Number(inpGlobalTick.value) || 1000);
      if (App.inspector) App.inspector.render();
    });
  }

  App.canvas.init();
  App.inspector.init();
  App.sim.updateStatusUI();
  fitEditorToViewport();

  // Функция спавна нового узла в заданных координатах холста
  function spawnNodeAt(type, worldX, worldY) {
    const def = App.nodeRegistry[type];
    const baseNode = {
      id: App.uid('n'),
      type,
      label: def ? def.defaultLabel : type,
      x: App.canvas.snap(worldX),
      y: App.canvas.snap(worldY),
      initialValue: 0,
      localMode: false,
      localIntervalMs: 1000,
      haltDurationMs: 0,
      ...(def && def.defaultProps ? JSON.parse(JSON.stringify(def.defaultProps)) : {})
    };

    baseNode._rt = {
      value: Number(baseNode.initialValue) || 0,
      localTimerMs: 0,
      pauseRemainingMs: 0,
      queue: [],
      triggered: false
    };

    App.project.nodes.push(baseNode);
    App.canvas.selectObject('node', baseNode.id);
  }

  // Привязка левой панели: поддержка и перетаскивания (Drag&Drop), и клика
  const viewportEl = document.getElementById('mach-viewport');
  let draggedNodeType = null;

  document.querySelectorAll('#mach-node-palette [data-create]').forEach(btn => {
    const type = btn.getAttribute('data-create');
    btn.setAttribute('draggable', 'true');

    btn.addEventListener('dragstart', (e) => {
      draggedNodeType = type;
      console.log('[MACH] dragstart:', type);
      if (e.dataTransfer) {
        e.dataTransfer.setData('text/plain', type);
        e.dataTransfer.effectAllowed = 'copy';
      }
    });

    btn.addEventListener('dragend', () => {
      console.log('[MACH] dragend');
      draggedNodeType = null;
    });

    btn.addEventListener('click', () => {
      const cam = App.runtime.camera;
      const wx = (-cam.x + 260) / cam.zoom;
      const wy = (-cam.y + 180) / cam.zoom;
      console.log('[MACH] click spawn:', type, { wx, wy });
      spawnNodeAt(type, wx, wy);
    });
  });

  if (viewportEl) {
    viewportEl.addEventListener('dragover', (e) => {
      e.preventDefault();
      if (e.dataTransfer) e.dataTransfer.dropEffect = 'copy';
    });

    viewportEl.addEventListener('drop', (e) => {
      e.preventDefault();
      const type = draggedNodeType || (e.dataTransfer ? e.dataTransfer.getData('text/plain') : null);
      const worldPt = App.canvas.screenToWorld(e.clientX, e.clientY);
      console.log('[MACH] drop:', { type, clientX: e.clientX, clientY: e.clientY, worldPt });
      if (!type) return;
      spawnNodeAt(type, worldPt.x, worldPt.y);
      draggedNodeType = null;
    });
  }


  // Режимы создания связей
  const toggleLinkMode = (mode) => {
    App.runtime.linkSourceId = null;
    App.runtime.linkCreateMode = App.runtime.linkCreateMode === mode ? null : mode;
    App.canvas.updateModeUI();
  };

  document.getElementById('btn-mode-res-link')?.addEventListener('click', () => toggleLinkMode('resource'));
  document.getElementById('btn-mode-state-link')?.addEventListener('click', () => toggleLinkMode('state'));

  // Удаление выделенного объекта
  const deleteSelected = () => {
    const { selectedKind, selectedId } = App.runtime;
    if (!selectedKind || !selectedId) return;

    if (selectedKind === 'node') {
      App.project.nodes = App.project.nodes.filter(n => n.id !== selectedId);
      App.project.links = App.project.links.filter(l => l.from !== selectedId && l.to !== selectedId);
    } else if (selectedKind === 'link') {
      App.project.links = App.project.links.filter(l => l.id !== selectedId);
    }
    App.canvas.selectObject(null, null);
  };

  document.getElementById('btn-toggle-help')?.addEventListener('click', () => {
    if (App.inspector) App.inspector.renderHelp();
  });

  document.getElementById('btn-delete-selected')?.addEventListener('click', deleteSelected);
  window.addEventListener('keydown', (e) => {
    if (e.key === 'Delete' && document.activeElement.tagName !== 'INPUT' && document.activeElement.tagName !== 'TEXTAREA') {
      deleteSelected();
    }
  });

  // Нижняя панель №1: Управление симуляцией
  document.getElementById('btn-sim-play')?.addEventListener('click', () => App.sim.toggle());
  document.getElementById('btn-sim-step')?.addEventListener('click', () => App.sim.stepOnce());
  document.getElementById('btn-sim-reset')?.addEventListener('click', () => App.sim.reset());

  // Нижняя панель №2: Управление холстом и сеткой
  document.getElementById('btn-zoom-in')?.addEventListener('click', () => App.canvas.setZoom(App.runtime.camera.zoom * 1.15));
  document.getElementById('btn-zoom-out')?.addEventListener('click', () => App.canvas.setZoom(App.runtime.camera.zoom * 0.85));
  document.getElementById('btn-center-view')?.addEventListener('click', () => App.canvas.centerView());

  document.getElementById('chk-snap-grid')?.addEventListener('change', (e) => {
    App.runtime.snapToGrid = e.target.checked;
  });

  const chkShowGrid = document.getElementById('chk-show-grid');
  const inpBgColor = document.getElementById('inp-bg-color');
  const inpGridColor = document.getElementById('inp-grid-color');

  if (chkShowGrid) {
    chkShowGrid.checked = App.project.canvasSettings.showGrid !== false;
    chkShowGrid.addEventListener('change', () => {
      App.project.canvasSettings.showGrid = chkShowGrid.checked;
      App.canvas.applyCanvasStyle();
    });
  }
  if (inpBgColor) {
    inpBgColor.value = App.project.canvasSettings.bgColor || '#161616';
    inpBgColor.addEventListener('input', () => {
      App.project.canvasSettings.bgColor = inpBgColor.value;
      App.canvas.applyCanvasStyle();
    });
  }
  if (inpGridColor) {
    inpGridColor.value = App.project.canvasSettings.gridColor || '#242424';
    inpGridColor.addEventListener('input', () => {
      App.project.canvasSettings.gridColor = inpGridColor.value;
      App.canvas.applyCanvasStyle();
    });
  }

  document.getElementById('btn-load-demo')?.addEventListener('click', () => {
    App.sim.pause();
    App.loadDemoScheme();
    if (inpGlobalTick) inpGlobalTick.value = App.project.globalTickMs;
    App.canvas.applyCanvasStyle();
    App.canvas.selectObject(null, null);
    App.sim.updateStatusUI();
  });

  document.getElementById('btn-clear-canvas')?.addEventListener('click', () => {
    App.sim.pause();
    App.project.nodes = [];
    App.project.links = [];
    App.resetSimulationState();
    App.canvas.selectObject(null, null);
    App.sim.updateStatusUI();
  });

    document.getElementById('btn-load-json')?.addEventListener('click', async () => {
    App.sim.pause();
    await App.loadProjectData();
    if (inpGlobalTick) inpGlobalTick.value = App.project.globalTickMs;
    App.canvas.applyCanvasStyle();
    App.canvas.selectObject(null, null);
    App.sim.updateStatusUI();
    if (typeof window.showDockToast === 'function') {
      window.showDockToast('Machinations', 'Схема загружена из data.json', 2500);
    }
  });

  document.getElementById('btn-save-json')?.addEventListener('click', () => App.saveProjectData());

})();