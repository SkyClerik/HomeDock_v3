(function () {
  const App = window.MachApp;
  if (!App) return;

  App.registerNodeType('converter', {
    title: 'CONVERTER (КОНВЕРТЕР)',
    defaultLabel: 'Converter',
    defaultProps: {
      inputCost: 2,
      outputAmount: 1
    },

    renderInspector(node) {
      return `
        <div class="u-field-row">
          <label for="insp-conv-in">Требуется на вход</label>
          <input type="number" id="insp-conv-in" class="u-input" min="0" step="any" value="${Number(node.inputCost) || 2}">
        </div>
        <div class="u-field-row">
          <label for="insp-conv-out">Выдает на выход</label>
          <input type="number" id="insp-conv-out" class="u-input" min="0" step="any" value="${Number(node.outputAmount) || 1}">
        </div>
        <div style="font-size:10.5px;color:#888;line-height:1.3;">
          Списывает ресурсы по всем входящим <b>Resource</b>-связям и создает продукт на выход. Модификаторы <b>FX / Pool</b> меняют выход или стоимость на стрелках.
        </div>
      `;
    },

    bindInspector(node, onChange) {
      const inpIn = document.getElementById('insp-conv-in');
      const inpOut = document.getElementById('insp-conv-out');
      if (inpIn) {
        inpIn.addEventListener('input', () => {
          node.inputCost = Math.max(0, Number(inpIn.value) || 0);
          onChange();
        });
      }
      if (inpOut) {
        inpOut.addEventListener('input', () => {
          node.outputAmount = Math.max(0, Number(inpOut.value) || 0);
          onChange();
        });
      }
    },

    onTick(node, sim) {
      const inLinks = App.project.links.filter(l => l.kind === 'resource' && l.to === node.id);
      const outLinks = App.project.links.filter(l => l.kind === 'resource' && l.from === node.id);
      if (inLinks.length === 0 || outLinks.length === 0) return;

      const plan = [];
      for (const link of inLinks) {
        const src = App.project.nodes.find(n => n.id === link.from);
        if (!src) return;
        const baseNeed = link.formula ? link.formula : String(Number(node.inputCost) || 1);
        const need = sim.evalFormula(baseNeed, null, link);
        const available = src.type === 'source' ? Infinity : (src._rt ? src._rt.value : 0);
        if (available < need) return;
        plan.push({ src, need });
      }

      for (const item of plan) {
        if (item.src.type !== 'source') {
          item.src._rt.value = Math.round((item.src._rt.value - item.need) * 100) / 100;
        }
        if (App.canvas) App.canvas.spawnTransferPulse(item.src, node, item.need, 'resource');
      }

      for (const link of outLinks) {
        const dst = App.project.nodes.find(n => n.id === link.to);
        if (!dst || !dst._rt) continue;
        const baseOut = link.formula ? link.formula : String(Number(node.outputAmount) || 1);
        const outAmt = sim.evalFormula(baseOut, node, link);

        if (dst.type !== 'drain') {
          const cap = Number(dst.capacity) || 0;
          const nextVal = dst._rt.value + outAmt;
          dst._rt.value = Math.round((cap > 0 ? Math.min(cap, nextVal) : nextVal) * 100) / 100;
        }
        if (App.canvas) App.canvas.spawnTransferPulse(node, dst, outAmt, 'resource');
      }

      sim.fireStateTriggers(node);
    }
  });
})();
