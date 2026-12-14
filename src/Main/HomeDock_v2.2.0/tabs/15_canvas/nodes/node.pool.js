(function () {
  const App = window.MachApp;
  if (!App) return;

  App.registerNodeType('pool', {
    title: 'POOL (ПУЛ РЕСУРСОВ)',
    defaultLabel: 'Pool',
    defaultProps: {
      initialValue: 0,
      capacity: 0,
      flowMode: 'passive' // 'passive' | 'push' | 'pull'
    },

    renderInspector(node) {
      const mode = node.flowMode || 'passive';
      return `
        <div class="u-field-row">
          <label for="insp-pool-cap">Вместимость (0=∞)</label>
          <input type="number" id="insp-pool-cap" class="u-input" min="0" value="${Number(node.capacity) || 0}">
        </div>
        <div class="u-field-row">
          <label for="insp-pool-mode">Режим потока</label>
          <select id="insp-pool-mode" class="u-select">
            <option value="passive" ${mode === 'passive' ? 'selected' : ''}>Passive (Хранение)</option>
            <option value="push" ${mode === 'push' ? 'selected' : ''}>Push (Сам отдаёт)</option>
            <option value="pull" ${mode === 'pull' ? 'selected' : ''}>Pull (Сам забирает)</option>
          </select>
        </div>
      `;
    },

    bindInspector(node, onChange) {
      const inpCap = document.getElementById('insp-pool-cap');
      const selMode = document.getElementById('insp-pool-mode');

      if (inpCap) {
        inpCap.addEventListener('input', () => {
          node.capacity = Math.max(0, Number(inpCap.value) || 0);
          onChange();
        });
      }
      if (selMode) {
        selMode.addEventListener('change', () => {
          node.flowMode = selMode.value;
          onChange();
        });
      }
    },

    onTick(node, sim) {
      if (!node._rt) return;

      if (node.flowMode === 'push') {
        const outLinks = App.project.links.filter(l => l.kind === 'resource' && l.from === node.id);
        for (const link of outLinks) {
          const target = App.project.nodes.find(n => n.id === link.to);
          if (!target) continue;
          const amount = sim.evalFormula(link.formula || '1', node, link);
          const sent = sim.transferResource(node, target, amount);
          if (sent > 0) sim.fireStateTriggers(node);
        }
      } else if (node.flowMode === 'pull') {
        const inLinks = App.project.links.filter(l => l.kind === 'resource' && l.to === node.id);
        for (const link of inLinks) {
          const source = App.project.nodes.find(n => n.id === link.from);
          if (!source) continue;
          const amount = sim.evalFormula(link.formula || '1', node, link);
          const pulled = sim.transferResource(source, node, amount);
          if (pulled > 0) sim.fireStateTriggers(node);
        }
      }
    }
  });
})();
