(function () {
  const App = window.MachApp;
  if (!App) return;

  App.sim = {
    start() {
      if (App.runtime.isRunning) return;
      App.runtime.isRunning = true;
      App.runtime.lastFrameTime = performance.now();
      this.updateStatusUI();
      const loop = (now) => {
        if (!App.runtime.isRunning) return;
        const dt = Math.min(250, now - App.runtime.lastFrameTime);
        App.runtime.lastFrameTime = now;
        this.update(dt);
        App.runtime.rafId = requestAnimationFrame(loop);
      };
      App.runtime.rafId = requestAnimationFrame(loop);
    },

    pause() {
      App.runtime.isRunning = false;
      if (App.runtime.rafId) {
        cancelAnimationFrame(App.runtime.rafId);
        App.runtime.rafId = null;
      }
      this.updateStatusUI();
    },

    toggle() {
      if (App.runtime.isRunning) this.pause();
      else this.start();
    },

    reset() {
      this.pause();
      App.resetSimulationState();
      this.updateStatusUI();
      if (App.canvas) App.canvas.render();
      if (App.inspector) App.inspector.render();
    },

    stepOnce() {
      this.pause();
      const stepMs = Math.max(50, Number(App.project.globalTickMs) || 1000);
      this.update(stepMs, true);
    },

    triggerInteractive(nodeId) {
      const node = App.project.nodes.find(n => n.id === nodeId);
      if (!node || !node._rt || node._rt.pauseRemainingMs > 0) return;

      if (this.isNodeEnabledByState(node)) {
        this.executeNode(node, 0);
        for (const n of App.project.nodes) {
          if (n.type === 'register') this.executeNode(n, 0);
        }
        this.updateStatusUI();
        if (App.canvas) App.canvas.render();
        if (App.inspector && App.runtime.selectedKind === 'node') {
          App.inspector.render();
        }
      }
    },

    update(dt, isManualStep = false) {
      App.runtime.elapsedMs += dt;
      App.runtime.globalAccumulatorMs += dt;

      const globalTickMs = Math.max(50, Number(App.project.globalTickMs) || 1000);
      let globalTickFired = false;

      if (isManualStep || App.runtime.globalAccumulatorMs >= globalTickMs) {
        App.runtime.globalAccumulatorMs = isManualStep ? 0 : (App.runtime.globalAccumulatorMs % globalTickMs);
        App.runtime.tickCount += 1;
        globalTickFired = true;
      }

      // 1. Сначала пересчитываем все узлы FX (Register), чтобы их актуальные значения были готовы для формул
      for (const node of App.project.nodes) {
        if (node.type === 'register') {
          this.executeNode(node, dt);
        }
      }

      // 2. Определяем узлы, у которых наступил тик (глобальный или локальный)
      const nodesToExecute = [];
      for (const node of App.project.nodes) {
        if (!node._rt || node.type === 'register' || node.type === 'text' || node.activationMode === 'interactive') continue;

        if (node._rt.pauseRemainingMs > 0) {
          node._rt.pauseRemainingMs = Math.max(0, node._rt.pauseRemainingMs - dt);
          continue;
        }

        if (node.localMode) {
          const localInt = Math.max(50, Number(node.localIntervalMs) || 1000);
          node._rt.localTimerMs += dt;
          if (node._rt.localTimerMs >= localInt) {
            node._rt.localTimerMs %= localInt;
            nodesToExecute.push(node);
          }
        } else if (globalTickFired) {
          nodesToExecute.push(node);
        }
      }

      // 3. Выполняем активные узлы (с проверкой условий State-связей)
      for (const node of nodesToExecute) {
        if (this.isNodeEnabledByState(node)) {
          this.executeNode(node, dt);
        }
      }

      // 4. Повторно обновляем FX после изменения ресурсов в пулах, чтобы цифры на экране не отставали на 1 тик
      for (const node of App.project.nodes) {
        if (node.type === 'register') {
          this.executeNode(node, dt);
        }
      }

      this.updateStatusUI();
      if (App.canvas) App.canvas.render();
      if (App.inspector && App.runtime.selectedKind === 'node') {
        App.inspector.render();
      }
    },

    executeNode(node, dt) {
      const def = App.nodeRegistry[node.type];
      if (def && typeof def.onTick === 'function') {
        def.onTick(node, this, dt);
      }
    },

    // Проверка: не заблокирован ли узел входящим условием State-связи (например: "> 10", "<= 5", "== 0")
    isNodeEnabledByState(node) {
      const condLinks = App.project.links.filter(l => l.kind === 'state' && l.to === node.id);
      for (const link of condLinks) {
        const expr = String(link.formula || '').trim();
        const match = expr.match(/^(>=|<=|==|!=|>|<)\s*(-?\d+(?:\.\d+)?)$/);
        if (!match) continue;

        const src = App.project.nodes.find(n => n.id === link.from);
        if (!src || !src._rt) continue;
        const val = Number(src._rt.value) || 0;
        const targetNum = Number(match[2]);
        const op = match[1];

        if (op === '>' && !(val > targetNum)) return false;
        if (op === '<' && !(val < targetNum)) return false;
        if (op === '>=' && !(val >= targetNum)) return false;
        if (op === '<=' && !(val <= targetNum)) return false;
        if (op === '==' && !(val === targetNum)) return false;
        if (op === '!=' && !(val !== targetNum)) return false;
      }
      return true;
    },

    // Вычисление динамических модификаторов от входящих State-связей на узел или конкретную стрелку
    getStateModifier(targetId) {
      const stateLinks = App.project.links.filter(l => l.kind === 'state' && l.to === targetId);
      let delta = 0;

      for (const sl of stateLinks) {
        const expr = String(sl.formula || '').trim();
        // Пропускаем триггеры (*), условия (>5) и имена переменных (a, b)
        if (!expr || expr === '*' || /^(>=|<=|==|!=|>|<)/.test(expr) || /^[a-zA-Z_]\w*$/.test(expr)) {
          continue;
        }

        const srcNode = App.project.nodes.find(n => n.id === sl.from);
        const srcVal = srcNode && srcNode._rt ? (Number(srcNode._rt.value) || 0) : 0;

        // Если на стрелке написано "+" или "-" — прибавляем/вычитаем значение из подключённого узла (например, из FX или Pool)
        if (expr === '+') {
          delta += srcVal;
        } else if (expr === '-') {
          delta -= srcVal;
        } else if (/^[+-]\d+(?:\.\d+)?$/.test(expr)) {
          // Фиксированный модификатор (+2, -1)
          delta += Number(expr);
        } else if (/^[+-]\*$/.test(expr)) {
          // Явное указание "+*" или "-*" — берём значение из источника
          delta += expr.startsWith('-') ? -srcVal : srcVal;
        }
      }
      return delta;
    },

    // Главный вычислитель формулы связи/узла с учётом кубиков (1d6) и динамических модификаторов
    evalFormula(formulaStr, targetNode = null, linkObj = null) {
      let expr = String(formulaStr ?? '1').trim();
      if (!expr || expr === '*') return 0;

      if (expr.endsWith('%')) {
        expr = expr.slice(0, -1).trim();
      }

      // Бросок кубиков NdM (например 1d6, 2d10)
      expr = expr.replace(/(\d+)d(\d+)/gi, (_, count, sides) => {
        let sum = 0;
        const c = Math.min(100, Number(count) || 1);
        const s = Math.max(1, Number(sides) || 6);
        for (let i = 0; i < c; i++) {
          sum += Math.floor(Math.random() * s) + 1;
        }
        return String(sum);
      });

      let baseVal = Number(expr);
      if (Number.isNaN(baseVal)) {
        // Попытка вычислить простое арифметическое выражение в формуле стрелки (например "2 * 3")
        if (/^[0-9+\-*/().\s]+$/.test(expr)) {
          try {
            baseVal = Number(Function('"use strict"; return (' + expr + ');')()) || 0;
          } catch (e) {
            baseVal = 1;
          }
        } else {
          baseVal = 1;
        }
      }

      // Применяем модификаторы от State-связей, подключённых к самой стрелке и к целевому узлу
      const linkMod = linkObj ? this.getStateModifier(linkObj.id) : 0;
      const nodeMod = targetNode ? this.getStateModifier(targetNode.id) : 0;

      return Math.max(0, Math.round((baseVal + linkMod + nodeMod) * 100) / 100);
    },

    // Передача ресурсов от узла к узлу
    transferResource(fromNode, toNode, amount) {
      if (!fromNode || !toNode || !fromNode._rt || !toNode._rt || amount <= 0) return 0;

      let allowed = amount;
      if (toNode.type === 'pool' && Number(toNode.capacity) > 0) {
        const freeSpace = Math.max(0, Number(toNode.capacity) - toNode._rt.value);
        allowed = Math.min(allowed, freeSpace);
      }

      if (allowed <= 0) return 0;

      if (fromNode.type !== 'source') {
        allowed = Math.min(allowed, fromNode._rt.value);
        if (allowed <= 0) return 0;
        fromNode._rt.value = Math.round((fromNode._rt.value - allowed) * 100) / 100;
      }

      if (toNode.type !== 'drain') {
        toNode._rt.value = Math.round((toNode._rt.value + allowed) * 100) / 100;
      }

      if (App.canvas) {
        App.canvas.spawnTransferPulse(fromNode, toNode, allowed, 'resource');
      }
      return allowed;
    },

    // Активация связанных узлов по триггеру (*)
    fireStateTriggers(sourceNode, depth = 0) {
      if (depth > 8) return; // защита от бесконечной рекурсии циклов
      const triggers = App.project.links.filter(
        l => l.kind === 'state' && l.from === sourceNode.id && String(l.formula).trim() === '*'
      );
      for (const tr of triggers) {
        const target = App.project.nodes.find(n => n.id === tr.to);
        if (target && target._rt && this.isNodeEnabledByState(target)) {
          if (App.canvas) App.canvas.spawnTransferPulse(sourceNode, target, '*', 'state');
          this.executeNode(target, 0);
        }
      }
    },

    triggerGameOver(endNode, reasonText) {
      this.pause();
      if (typeof window.showDockToast === 'function') {
        window.showDockToast('Симуляция завершена (End Condition)', 'Узел «' + endNode.label + '»: ' + reasonText, 6000);
      }
      const badge = document.getElementById('mach-sim-status');
      if (badge) {
        badge.textContent = 'ENDED (' + endNode.label + ') | Tick: ' + App.runtime.tickCount;
        badge.classList.remove('running');
      }
    },

    updateStatusUI() {
      const badge = document.getElementById('mach-sim-status');
      const playBtn = document.getElementById('btn-sim-play');
      const tickLbl = document.getElementById('lbl-tick-count');
      const secLbl = document.getElementById('lbl-elapsed-sec');

      if (badge) {
        badge.textContent = (App.runtime.isRunning ? 'RUNNING' : 'STOPPED') + ' | Tick: ' + App.runtime.tickCount;
        badge.classList.toggle('running', App.runtime.isRunning);
      }
      if (playBtn) {
        playBtn.textContent = App.runtime.isRunning ? '⏸ Pause' : '▶ Play';
        playBtn.classList.toggle('active', App.runtime.isRunning);
      }
      if (tickLbl) tickLbl.textContent = String(App.runtime.tickCount);
      if (secLbl) secLbl.textContent = (App.runtime.elapsedMs / 1000).toFixed(1) + 's';
    }
  };
})();