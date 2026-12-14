(function () {
  const App = window.MachApp;
  if (!App) return;

  App.registerNodeType('drain', {
    title: 'DRAIN (СТОК)',
    defaultLabel: 'Drain',
    defaultProps: {
      pullRate: 1
    },

    renderInspector(node) {
      return `
        <div class="u-field-row">
          <label for="insp-drain-rate">Забор за тик</label>
          <input type="number" id="insp-drain-rate" class="u-input" step="any" value="${Number(node.pullRate) || 1}">
        </div>
        <div style="font-size:10.5px;color:#888;line-height:1.3;">
          Забирает ресурсы из входящих <b>Resource</b>-связей и безвозвратно удаляет их из системы.
        </div>
      `;
    },

    bindInspector(node, onChange) {
      const inp = document.getElementById('insp-drain-rate');
      if (inp) {
        inp.addEventListener('input', () => {
          node.pullRate = Number(inp.value) || 0;
          onChange();
        });
      }
    },

    onTick(node, sim) {
      const inLinks = App.project.links.filter(l => l.kind === 'resource' && l.to === node.id);
      let totalDrained = 0;

      for (const link of inLinks) {
        const source = App.project.nodes.find(n => n.id === link.from);
        if (!source) continue;

        const baseFormula = link.formula ? link.formula : String(Number(node.pullRate) || 1);
        const amount = sim.evalFormula(baseFormula, node, link);
        const taken = sim.transferResource(source, node, amount);
        totalDrained += taken;
      }

      if (node._rt && totalDrained > 0) {
        node._rt.value = Math.round((node._rt.value + totalDrained) * 100) / 100;
        sim.fireStateTriggers(node);
      }
    }
  });
})();
