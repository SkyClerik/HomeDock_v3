(function () {
  const App = window.MachApp;
  if (!App) return;

  App.registerNodeType('trader', {
    title: 'TRADER (ОБМЕННИК)',
    defaultLabel: 'Trader',
    defaultProps: {},

    renderInspector() {
      return `
        <div style="font-size:10.5px;color:#9ab8ba;line-height:1.35;">
          Выполняет одновременный (атомарный) обмен между 2 входящими и 2 исходящими <b>Resource</b>-связями. Сделка проходит только если в обоих источниках хватает ресурсов.
        </div>
      `;
    },

    onTick(node, sim) {
      const inLinks = App.project.links.filter(l => l.kind === 'resource' && l.to === node.id);
      const outLinks = App.project.links.filter(l => l.kind === 'resource' && l.from === node.id);

      if (inLinks.length < 2 || outLinks.length < 2) return;

      const srcA = App.project.nodes.find(n => n.id === inLinks[0].from);
      const srcB = App.project.nodes.find(n => n.id === inLinks[1].from);
      const dstA = App.project.nodes.find(n => n.id === outLinks[0].to);
      const dstB = App.project.nodes.find(n => n.id === outLinks[1].to);

      if (!srcA || !srcB || !dstA || !dstB) return;

      const costA = sim.evalFormula(inLinks[0].formula || '1', node, inLinks[0]);
      const costB = sim.evalFormula(inLinks[1].formula || '1', node, inLinks[1]);
      const outA = sim.evalFormula(outLinks[0].formula || String(costA), dstA, outLinks[0]);
      const outB = sim.evalFormula(outLinks[1].formula || String(costB), dstB, outLinks[1]);

      const hasA = srcA.type === 'source' || (srcA._rt && srcA._rt.value >= costA);
      const hasB = srcB.type === 'source' || (srcB._rt && srcB._rt.value >= costB);

      if (hasA && hasB) {
        if (srcA.type !== 'source') srcA._rt.value = Math.round((srcA._rt.value - costA) * 100) / 100;
        if (srcB.type !== 'source') srcB._rt.value = Math.round((srcB._rt.value - costB) * 100) / 100;

        if (dstA.type !== 'drain' && dstA._rt) {
          const capA = Number(dstA.capacity) || 0;
          const nextA = dstA._rt.value + outA;
          dstA._rt.value = Math.round((capA > 0 ? Math.min(capA, nextA) : nextA) * 100) / 100;
        }
        if (dstB.type !== 'drain' && dstB._rt) {
          const capB = Number(dstB.capacity) || 0;
          const nextB = dstB._rt.value + outB;
          dstB._rt.value = Math.round((capB > 0 ? Math.min(capB, nextB) : nextB) * 100) / 100;
        }

        if (App.canvas) {
          App.canvas.spawnTransferPulse(srcA, dstA, outA, 'resource');
          App.canvas.spawnTransferPulse(srcB, dstB, outB, 'resource');
        }
        sim.fireStateTriggers(node);
      }
    }
  });
})();
