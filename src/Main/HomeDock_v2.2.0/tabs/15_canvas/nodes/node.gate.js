(function () {
  const App = window.MachApp;
  if (!App) return;

  App.registerNodeType('gate', {
    title: 'GATE (ШЛЮЗ / РАНДОМ)',
    defaultLabel: 'Gate',
    defaultProps: {
      gateMode: 'probabilistic' // 'probabilistic' | 'deterministic'
    },

    renderInspector(node) {
      const mode = node.gateMode || 'probabilistic';
      return `
        <div class="u-field-row">
          <label for="insp-gate-mode">Распределение</label>
          <select id="insp-gate-mode" class="u-select">
            <option value="probabilistic" ${mode === 'probabilistic' ? 'selected' : ''}>Случайно (по весам / %)</option>
            <option value="deterministic" ${mode === 'deterministic' ? 'selected' : ''}>По очереди (Round-Robin)</option>
          </select>
        </div>
        <div style="font-size:10.5px;color:#888;line-height:1.3;">
          Тянет ресурсы из входящей связи и направляет в одну из исходящих. Укажите на исходящих стрелках шансы (напр. <b>70%</b> и <b>30%</b>). Можно менять шансы через <b>FX</b>.
        </div>
      `;
    },

    bindInspector(node, onChange) {
      const sel = document.getElementById('insp-gate-mode');
      if (sel) {
        sel.addEventListener('change', () => {
          node.gateMode = sel.value;
          onChange();
        });
      }
    },

    onTick(node, sim) {
      const inLinks = App.project.links.filter(l => l.kind === 'resource' && l.to === node.id);
      const outLinks = App.project.links.filter(l => l.kind === 'resource' && l.from === node.id);
      if (inLinks.length === 0 || outLinks.length === 0) return;

      for (const inL of inLinks) {
        const src = App.project.nodes.find(n => n.id === inL.from);
        if (!src) continue;
        const req = sim.evalFormula(inL.formula || '1', node, inL);
        sim.transferResource(src, node, req);
      }

      if (!node._rt || node._rt.value <= 0) return;

      let chosenLink = null;
      if (node.gateMode === 'deterministic') {
        const idx = (node._rt._rrIndex || 0) % outLinks.length;
        node._rt._rrIndex = idx + 1;
        chosenLink = outLinks[idx];
      } else {
        // Учитываем динамические модификаторы вероятностей на каждой исходящей ветке
        const weights = outLinks.map(l => Math.max(0.01, sim.evalFormula(l.formula || '1', null, l)));
        const sumW = weights.reduce((a, b) => a + b, 0);
        let roll = Math.random() * sumW;
        for (let i = 0; i < outLinks.length; i++) {
          roll -= weights[i];
          if (roll <= 0) {
            chosenLink = outLinks[i];
            break;
          }
        }
        if (!chosenLink) chosenLink = outLinks[outLinks.length - 1];
      }

      const target = App.project.nodes.find(n => n.id === chosenLink.to);
      if (target && node._rt.value > 0) {
        sim.transferResource(node, target, node._rt.value);
        sim.fireStateTriggers(node);
      }
    }
  });
})();
