(function () {
  const App = window.MachApp;
  if (!App) return;

  App.inspector = {
    container: null,

    init() {
      this.container = document.getElementById('mach-inspector-body');
      this.render();
    },

    syncPositionFields(node) {
      const inpX = document.getElementById('insp-node-x');
      const inpY = document.getElementById('insp-node-y');
      if (inpX) inpX.value = node.x;
      if (inpY) inpY.value = node.y;
    },

    render() {
      if (!this.container) return;
      const { selectedKind, selectedId } = App.runtime;
      if (!selectedKind || !selectedId) {
        this.container.innerHTML = '<div class="u-empty-state">Выберите узел или связь на холсте для настройки параметров</div>';
        return;
      }
      if (selectedKind === 'node') {
        const node = App.project.nodes.find(n => n.id === selectedId);
        if (node) this.renderNodeInspector(node);
      } else if (selectedKind === 'link') {
        const link = App.project.links.find(l => l.id === selectedId);
        if (link) this.renderLinkInspector(link);
      }
    },

    renderHelp() {
      if (!this.container) return;
      this.container.innerHTML =
        '<div class="u-insp-section">' +
        '<div class="u-insp-title"><span>СПРАВКА</span><button type="button" id="btn-close-help" class="u-btn-xs">✕</button></div>' +
        '<div style="font-size:11px;color:#ccc;line-height:1.45;display:flex;flex-direction:column;gap:6px;">' +
        '<div><b>Холст:</b> перетаскивайте узлы мышью, колесо — зум, СКМ / Shift+ЛКМ — сдвиг, Del — удалить.</div>' +
        '<div><b>Узлы:</b> Source (источник), Drain (сток), Pool (хранилище), Convert (конвертер), Gate (шансы %), Trader (обмен), Func fx (формула), Delay (очередь), End (стоп-условие), Text (рамка группы).</div>' +
        '<div><b>Связи:</b> Res Link — ресурсы; State — переменные (a, b), бонус (+, -), условие (>= 100) или триггер (*).</div>' +
        '</div>' +
        '</div>';
      document.getElementById('btn-close-help')?.addEventListener('click', () => this.render());
    },

    renderNodeInspector(node) {
      const def = App.nodeRegistry[node.type] || {};
      this.container.innerHTML = [
        this.buildTransformSection(node, def),
        this.buildCustomParamsSection(node, def),
        node.type !== 'text' ? this.buildLocalTickSection(node) : '',
        node.type !== 'text' ? this.buildDelayHaltSection(node) : ''
      ].join('');

      this.bindTransformEvents(node);
      if (node.type !== 'text') {
        this.bindLocalTickEvents(node);
        this.bindDelayHaltEvents(node);
      }
      if (typeof def.bindInspector === 'function') {
        def.bindInspector(node, () => App.canvas?.render());
      }
    },

    buildTransformSection(node, def) {
      const typeTitle = def.title || node.type.toUpperCase();
      const zVal = node.zIndex != null ? node.zIndex : (node.type === 'text' ? 0 : 4);
      const rtVal = node._rt ? node._rt.value : (node.initialValue || 0);
      const rtLabel = node.type === 'source' ? 'Всего произведено' : (node.type === 'drain' ? 'Всего поглощено' : 'В хранилище');
      const valRows = (node.type !== 'text' && node.type !== 'end')
        ? '<div class="u-field-row"><label>Начальное знач.</label><input type="number" id="insp-node-init" class="u-input" value="' + (Number(node.initialValue) || 0) + '"></div>' +
        '<div class="u-field-row"><label>' + rtLabel + '</label><input type="text" class="u-input" value="' + rtVal + '" disabled style="opacity:0.75;"></div>'
        : '';

      return '<div class="u-insp-section">' +
        '<div class="u-insp-title"><span>' + typeTitle + '</span><span style="color:#777;">#' + node.id + '</span></div>' +
        '<div class="u-field-row"><label>Название</label><input type="text" id="insp-node-label" class="u-input" value="' + this.escapeAttr(node.label || '') + '"></div>' +
        '<div class="u-field-row"><label>Позиция X / Y</label><div style="display:flex;gap:4px;width:130px;">' +
        '<input type="number" id="insp-node-x" class="u-input" style="width:63px;" value="' + node.x + '">' +
        '<input type="number" id="insp-node-y" class="u-input" style="width:63px;" value="' + node.y + '">' +
        '</div></div>' +
        '<div class="u-field-row"><label>Слой (Z-Index)</label><input type="number" id="insp-node-z" class="u-input" step="1" value="' + zVal + '"></div>' +
        valRows + '</div>';
    },
    buildCustomParamsSection(node, def) {
      if (typeof def.renderInspector !== 'function') return '';
      return '<div class="u-insp-section"><div class="u-insp-title"><span>ПАРАМЕТРЫ УЗЛА</span></div><div id="insp-custom-fields">' + def.renderInspector(node) + '</div></div>';
    },

    buildLocalTickSection(node) {
      const actMode = node.activationMode || 'auto';
      const isInteractive = actMode === 'interactive';
      const hideTimers = isInteractive ? 'display:none;' : '';

      return '<div class="u-insp-section u-local-box">' +
        '<div class="u-insp-title" style="border-color:#354457;color:#7ec0ff;"><span>РЕЖИМ АКТИВАЦИИ</span></div>' +
        '<div class="u-field-row"><label for="insp-act-mode">Запуск узла</label>' +
        '<select id="insp-act-mode" class="u-select">' +
        '<option value="auto" ' + (!isInteractive ? 'selected' : '') + '>Авто (по тикам)</option>' +
        '<option value="interactive" ' + (isInteractive ? 'selected' : '') + '>По клику (Interactive)</option>' +
        '</select>' +
        '</div>' +
        '<div class="u-field-row" style="' + hideTimers + '"><label for="insp-local-mode">Локальный тик</label>' +
        '<input type="checkbox" id="insp-local-mode" ' + (node.localMode ? 'checked' : '') + '>' +
        '</div>' +
        '<div class="u-field-row" style="' + hideTimers + (node.localMode ? '' : 'opacity:0.45;') + '">' +
        '<label for="insp-local-ms">Интервал (мс)</label>' +
        '<input type="number" id="insp-local-ms" class="u-input" min="50" max="60000" step="50" value="' + (Number(node.localIntervalMs) || 1000) + '" ' + (node.localMode ? '' : 'disabled') + '>' +
        '</div></div>';
    },

    buildDelayHaltSection(node) {
      return '<div class="u-insp-section u-delay-box">' +
        '<div class="u-insp-title" style="border-color:#5c492e;color:#f5c26b;"><span>ЗАДЕРЖКА / ОСТАНОВКА</span></div>' +
        '<div class="u-field-row"><label for="insp-halt-ms">Время паузы (мс)</label><input type="number" id="insp-halt-ms" class="u-input" min="0" max="60000" step="100" value="' + (Number(node.haltDurationMs) || 2000) + '"></div>' +
        '<div style="display:flex;gap:6px;margin-top:2px;">' +
        '<button type="button" id="btn-trigger-halt" class="u-btn" style="flex:1;background:#4a3b26;border-color:#785c36;color:#ffe0ad;">⏸ Остановить</button>' +
        '<button type="button" id="btn-resume-halt" class="u-btn-xs" title="Снять паузу">▶</button>' +
        '</div></div>';
    },

    bindTransformEvents(node) {
      const bind = (id, prop, isNum) => {
        const el = document.getElementById(id);
        if (!el) return;
        el.addEventListener('input', () => {
          node[prop] = isNum ? (Number(el.value) || 0) : el.value;
          if (prop === 'initialValue' && App.runtime.tickCount === 0 && node._rt) node._rt.value = node.initialValue;
          App.canvas?.render();
        });
      };
      bind('insp-node-label', 'label', false);
      bind('insp-node-x', 'x', true);
      bind('insp-node-y', 'y', true);
      bind('insp-node-z', 'zIndex', true);
      bind('insp-node-init', 'initialValue', true);
    },

    bindLocalTickEvents(node) {
      document.getElementById('insp-act-mode')?.addEventListener('change', (e) => {
        node.activationMode = e.target.value;
        this.renderNodeInspector(node);
        App.canvas?.render();
      });
      document.getElementById('insp-local-mode')?.addEventListener('change', (e) => {
        node.localMode = e.target.checked;
        if (node._rt) node._rt.localTimerMs = 0;
        this.renderNodeInspector(node);
        App.canvas?.render();
      });
      document.getElementById('insp-local-ms')?.addEventListener('input', (e) => {
        node.localIntervalMs = Math.max(50, Number(e.target.value) || 1000);
        App.canvas?.render();
      });
    },

    bindDelayHaltEvents(node) {
      document.getElementById('insp-halt-ms')?.addEventListener('input', (e) => {
        node.haltDurationMs = Number(e.target.value) || 0;
      });
      document.getElementById('btn-trigger-halt')?.addEventListener('click', () => {
        const ms = Math.max(0, Number(node.haltDurationMs) || 0);
        if (node._rt && ms > 0) { node._rt.pauseRemainingMs = ms; App.canvas?.render(); }
      });
      document.getElementById('btn-resume-halt')?.addEventListener('click', () => {
        if (node._rt) { node._rt.pauseRemainingMs = 0; App.canvas?.render(); }
      });
    },

    renderLinkInspector(link) {
      const fromNode = App.project.nodes.find(n => n.id === link.from);
      const toNode = App.project.nodes.find(n => n.id === link.to);
      const toLink = !toNode ? App.project.links.find(l => l.id === link.to) : null;
      const isState = link.kind === 'state';
      const toLabel = toNode ? this.escapeAttr(toNode.label) : (toLink ? 'Стрелка (' + this.escapeAttr(toLink.formula || toLink.id) + ')' : link.to);

      this.container.innerHTML = '<div class="u-insp-section">' +
        '<div class="u-insp-title"><span>' + (isState ? 'STATE CONNECTION' : 'RESOURCE CONNECTION') + '</span></div>' +
        '<div class="u-field-row"><label>Откуда</label><span style="color:#e0e0e0;">' + (fromNode ? this.escapeAttr(fromNode.label) : link.from) + '</span></div>' +
        '<div class="u-field-row"><label>Куда</label><span style="color:#e0e0e0;">' + toLabel + '</span></div>' +
        '<div class="u-field-row"><label>Тип связи</label><select id="insp-link-kind" class="u-select">' +
        '<option value="resource" ' + (!isState ? 'selected' : '') + '>Resource</option>' +
        '<option value="state" ' + (isState ? 'selected' : '') + '>State</option></select></div>' +
        '<div class="u-field-row"><label>Формула</label><input type="text" id="insp-link-formula" class="u-input" value="' + this.escapeAttr(link.formula || '1') + '"></div></div>';

      document.getElementById('insp-link-kind')?.addEventListener('change', (e) => {
        link.kind = e.target.value; this.renderLinkInspector(link); App.canvas?.render();
      });
      document.getElementById('insp-link-formula')?.addEventListener('input', (e) => {
        link.formula = e.target.value; link.label = e.target.value; App.canvas?.render();
      });
    },

    escapeAttr(str) {
      return String(str).replace(/&/g, '&amp;').replace(/"/g, '&quot;').replace(/</g, '&lt;').replace(/>/g, '&gt;');
    }
  };
})();
