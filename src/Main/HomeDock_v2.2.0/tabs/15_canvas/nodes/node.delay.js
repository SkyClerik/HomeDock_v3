(function () {
  const App = window.MachApp;
  if (!App) return;

  App.registerNodeType('delay', {
    title: 'DELAY (ЗАДЕРЖКА ПОТОКА)',
    defaultLabel: 'Delay',
    defaultProps: {
      delayTicks: 3
    },

    renderInspector(node) {
      const qLen = (node._rt && node._rt.queue) ? node._rt.queue.length : 0;
      return `
        <div class="u-field-row">
          <label for="insp-delay-ticks">Задержка (тиков)</label>
          <input type="number" id="insp-delay-ticks" class="u-input" min="1" max="100" value="${Number(node.delayTicks) || 3}">
        </div>
        <div class="u-field-row">
          <label>Пакетов в очереди</label>
          <span style="color:#f5c26b;font-weight:600;">${qLen}</span>
        </div>
        <div style="font-size:10.5px;color:#888;line-height:1.3;">
          Принимает ресурс, удерживает его указанное число тиков (кулдаун, время стройки или доставки) и выпускает дальше.
        </div>
      `;
    },

    bindInspector(node, onChange) {
      const inp = document.getElementById('insp-delay-ticks');
      if (inp) {
        inp.addEventListener('input', () => {
          node.delayTicks = Math.max(1, Number(inp.value) || 1);
          onChange();
        });
      }
    },

    onTick(node, sim) {
      if (!node._rt) return;
      if (!Array.isArray(node._rt.queue)) node._rt.queue = [];

      const mod = sim.getStateModifier(node.id);
      const delaySteps = Math.max(1, Math.round((Number(node.delayTicks) || 3) + mod));

      // 1. Забираем новые ресурсы со входа и ставим в очередь
      const inLinks = App.project.links.filter(l => l.kind === 'resource' && l.to === node.id);
      for (const link of inLinks) {
        const src = App.project.nodes.find(n => n.id === link.from);
        if (!src) continue;
        const req = sim.evalFormula(link.formula || '1', null, link);
        const pulled = sim.transferResource(src, node, req);
        if (pulled > 0) {
          node._rt.queue.push({ amount: pulled, ticksLeft: delaySteps });
        }
      }

      // 2. Уменьшаем таймер у пакетов в очереди и выпускаем готовые
      const outLinks = App.project.links.filter(l => l.kind === 'resource' && l.from === node.id);
      const stillWaiting = [];

      for (const item of node._rt.queue) {
        item.ticksLeft -= 1;
        if (item.ticksLeft <= 0) {
          if (outLinks.length > 0) {
            const outL = outLinks[0];
            const target = App.project.nodes.find(n => n.id === outL.to);
            if (target) {
              const mult = sim.evalFormula(outL.formula || '1', null, outL);
              // Списываем 1 единицу из очереди Delay и начисляем target с учётом курса стрелки
              node._rt.value = Math.max(0, Math.round((node._rt.value - item.amount) * 100) / 100);
              if (target.type !== 'drain' && target._rt) {
                const cap = Number(target.capacity) || 0;
                const gain = item.amount * mult;
                const nextV = target._rt.value + gain;
                target._rt.value = Math.round((cap > 0 ? Math.min(cap, nextV) : nextV) * 100) / 100;
              }
              if (App.canvas) App.canvas.spawnTransferPulse(node, target, item.amount * mult, 'resource');
              sim.fireStateTriggers(node);
            }
          }
        }
        else {
          stillWaiting.push(item);
        }
      }

      node._rt.queue = stillWaiting;
      node._rt.value = Math.round(stillWaiting.reduce((s, it) => s + it.amount, 0) * 100) / 100;
    }
  });
})();
