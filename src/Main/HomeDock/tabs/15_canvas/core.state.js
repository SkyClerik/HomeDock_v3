(function () {
  const TAB_DIR = window.CURRENT_TAB_DIR;
  if (!TAB_DIR) return;

  // Инициализируем общий неймспейс приложения
  window.MachApp = {
    TAB_DIR,
    nodeRegistry: {}, // Сюда каждый файл из nodes/*.js регистрирует свой класс/описание

    // Состояние схемы (сохраняется в data.json)
    project: {
      globalTickMs: 1000,
      canvasSettings: {
        showGrid: true,
        bgColor: '#161616',
        gridColor: '#242424'
      },
      nodes: [],
      links: []
    },

    // Состояние редактора и симуляции (runtime)
    runtime: {
      isRunning: false,
      tickCount: 0,
      elapsedMs: 0,
      lastFrameTime: 0,
      globalAccumulatorMs: 0,
      rafId: null,

      selectedId: null,     // ID выбранного узла или связи
      selectedKind: null,   // 'node' | 'link'
      linkCreateMode: null, // null | 'resource' | 'state'
      linkSourceId: null,   // первый узел при протягивании связи

      camera: { x: 80, y: 60, zoom: 1 },
      snapToGrid: true
    },

    // Генератор уникальных ID
    uid(prefix = 'id') {
      return `${prefix}_${Math.random().toString(36).slice(2, 8)}`;
    },

    // Регистрация типа узла из отдельного файла nodes/*.js
    registerNodeType(typeKey, definition) {
      this.nodeRegistry[typeKey] = definition;
    },

    // Динамическая загрузка всех 10 файлов узлов + остальных 3 частей ядра
    async loadModuleScripts(scriptPaths) {
      for (const relPath of scriptPaths) {
        await new Promise((resolve, reject) => {
          const s = document.createElement('script');
          s.src = `${TAB_DIR}/${relPath}?v=${Date.now()}`;
          s.onload = resolve;
          s.onerror = () => {
            console.error(`[Machinations] Не удалось загрузить модуль: ${relPath}`);
            resolve(); // не роняем загрузку остальных файлов
          };
          document.body.appendChild(s);
        });
      }
    },

    // Загрузка сохраненной схемы из data.json (если файла нет — создаем его с демо-схемой)
    async loadProjectData() {
      try {
        const res = await fetch(`${TAB_DIR}/data.json`, { cache: 'no-store' });
        if (res.ok) {
          const parsed = await res.json();
          if (parsed && Array.isArray(parsed.nodes) && Array.isArray(parsed.links)) {
            this.project.globalTickMs = Number(parsed.globalTickMs) || 1000;
            if (parsed.canvasSettings) {
              this.project.canvasSettings = {
                ...this.project.canvasSettings,
                ...parsed.canvasSettings
              };
            }
            this.project.nodes = parsed.nodes;
            this.project.links = parsed.links;
            this.resetSimulationState();
            return true;
          }
        }
      } catch (e) {
        // Игнорируем сетевую ошибку при отсутствии файла
      }

      // Если data.json ещё не существовал (404) — загружаем демо и сразу создаём файл на диске
      this.loadDemoScheme();
      await this.saveProjectData(true);
      return false;
    },

    // Сохранение схемы через глобальный хелпер HomeDockServer
    async saveProjectData(silent = false) {
      this.syncRuntimeToInitialIfStopped();
      const payload = {
        globalTickMs: this.project.globalTickMs,
        canvasSettings: { ...this.project.canvasSettings },
        nodes: this.project.nodes.map(n => {
          const copy = { ...n };
          delete copy._rt;
          return copy;
        }),
        links: this.project.links.map(l => ({ ...l }))
      };

      if (typeof window.saveTabData === 'function') {
        const ok = await window.saveTabData(`${TAB_DIR}/data.json`, payload);
        if (ok && !silent && typeof window.showDockToast === 'function') {
          window.showDockToast('Machinations', 'Схема и настройки холста сохранены в data.json', 3000);
        }
      }
    },

    // Подготовка runtime-полей (_rt) для каждого узла перед стартом
    resetSimulationState() {
      this.runtime.isRunning = false;
      this.runtime.tickCount = 0;
      this.runtime.elapsedMs = 0;
      this.runtime.globalAccumulatorMs = 0;

      for (const node of this.project.nodes) {
        node._rt = {
          value: Number(node.initialValue) || 0,
          localTimerMs: 0,       // накопленное время для локального тика
          pauseRemainingMs: 0,   // оставшееся время принудительной задержки (паузы узла)
          queue: [],             // очередь задержки для узла Delay
          triggered: false       // флаг срабатывания State-триггера
        };
      }
    },

    syncRuntimeToInitialIfStopped() {
      if (this.runtime.tickCount === 0) {
        for (const n of this.project.nodes) {
          if (n._rt) n.initialValue = n._rt.value;
        }
      }
    },

    // Демонстрационная схема по умолчанию (Добыча -> Золото -> Крафт с локальным тиком)
    loadDemoScheme() {
      this.project.globalTickMs = 1000;
      this.project.nodes = [
        {
          id: 'n_src1', type: 'source', label: 'Шахта', x: 120, y: 140,
          initialValue: 0, rate: 2,
          localMode: false, localIntervalMs: 1000,
          haltDurationMs: 0
        },
        {
          id: 'n_pool1', type: 'pool', label: 'Руда', x: 300, y: 140,
          initialValue: 5, capacity: 100,
          localMode: false, localIntervalMs: 1000,
          haltDurationMs: 0
        },
        {
          id: 'n_conv1', type: 'converter', label: 'Плавильня', x: 480, y: 140,
          initialValue: 0, inputCost: 3, outputAmount: 1,
          localMode: true, localIntervalMs: 2500, // работает по своему локальному тику 2.5с!
          haltDurationMs: 0
        },
        {
          id: 'n_pool2', type: 'pool', label: 'Слитки', x: 660, y: 140,
          initialValue: 0, capacity: 50,
          localMode: false, localIntervalMs: 1000,
          haltDurationMs: 0
        }
      ];
      this.project.links = [
        { id: 'l_1', kind: 'resource', from: 'n_src1', to: 'n_pool1', formula: '2', label: '2' },
        { id: 'l_2', kind: 'resource', from: 'n_pool1', to: 'n_conv1', formula: '3', label: '3' },
        { id: 'l_3', kind: 'resource', from: 'n_conv1', to: 'n_pool2', formula: '1', label: '1' }
      ];
      this.resetSimulationState();
    }
  };
})();
