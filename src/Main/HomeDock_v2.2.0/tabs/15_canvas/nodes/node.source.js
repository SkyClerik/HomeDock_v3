(function () {
  const App = window.MachApp;
  if (!App) return;

  App.registerNodeType('source', {
    title: 'SOURCE (ИСТОЧНИК)',
    defaultLabel: 'Source',
    defaultProps: {
      rate: 1
    },

    renderInspector(node) {
      return `
        <div class="u-field-row">
          <label for="insp-src-rate">Базовая выработка</label>
          <input type="number" id="insp-src-rate" class="u-input" step="any" value="${Number(node.rate) || 1}">
        </div>
        <div style="font-size:10.5px;color:#888;line-height:1.3;">
          Отправляет ресурсы по всем исходящим <b>Resource</b>-связям. Поддерживает модификаторы от <b>FX / Pool</b> как на сам узел, так и на конкретные стрелки.
        </div>
      `;
    },

    bindInspector(node, onChange) {
      const inp = document.getElementById('insp-src-rate');
      if (inp) {
        inp.addEventListener('input', () => {
          node.rate = Number(inp.value) || 0;
          onChange();
        });
      }
    },

    onTick(node, sim) {
      const outLinks = App.project.links.filter(l => l.kind === 'resource' && l.from === node.id);
      let totalGenerated = 0;

      for (const link of outLinks) {
        const target = App.project.nodes.find(n => n.id === link.to);
        if (!target) continue;

        // Передаём link в evalFormula, чтобы учитывались модификаторы на самой стрелке и на Source
        const baseFormula = link.formula ? link.formula : String(Number(node.rate) || 1);
        const amount = sim.evalFormula(baseFormula, node, link);
        const sent = sim.transferResource(node, target, amount);
        totalGenerated += sent;
      }

      if (node._rt) {
        node._rt.value = Math.round((node._rt.value + totalGenerated) * 100) / 100;
      }
      sim.fireStateTriggers(node);
    }
  });
})();
