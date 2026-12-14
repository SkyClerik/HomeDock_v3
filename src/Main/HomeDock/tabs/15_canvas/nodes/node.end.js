(function () {
  const App = window.MachApp;
  if (!App) return;

  App.registerNodeType('end', {
    title: 'END CONDITION (КОНЕЦ ИГРЫ)',
    defaultLabel: 'End Condition',
    defaultProps: {
      operator: '>=',
      threshold: 50
    },

    renderInspector(node) {
      const op = node.operator || '>=';
      return `
        <div class="u-field-row">
          <label for="insp-end-op">Условие</label>
          <select id="insp-end-op" class="u-select">
            <option value=">=" ${op === '>=' ? 'selected' : ''}>Больше или равно (&gt;=)</option>
            <option value="<=" ${op === '<=' ? 'selected' : ''}>Меньше или равно (&lt;=)</option>
            <option value="==" ${op === '==' ? 'selected' : ''}>Равно (==)</option>
            <option value=">" ${op === '>' ? 'selected' : ''}>Строго больше (&gt;)</option>
            <option value="<" ${op === '<' ? 'selected' : ''}>Строго меньше (&lt;)</option>
          </select>
        </div>
        <div class="u-field-row">
          <label for="insp-end-val">Пороговое значение</label>
          <input type="number" id="insp-end-val" class="u-input" step="any" value="${Number(node.threshold) || 50}">
        </div>
        <div style="font-size:10.5px;color:#888;line-height:1.3;">
          Проведите пунктирную <b>State</b>-связь от проверяемого <b>Pool</b> или <b>FX</b> к этому узлу. При выполнении условия симуляция остановится.
        </div>
      `;
    },

    bindInspector(node, onChange) {
      const selOp = document.getElementById('insp-end-op');
      const inpVal = document.getElementById('insp-end-val');
      if (selOp) {
        selOp.addEventListener('change', () => {
          node.operator = selOp.value;
          onChange();
        });
      }
      if (inpVal) {
        inpVal.addEventListener('input', () => {
          node.threshold = Number(inpVal.value) || 0;
          onChange();
        });
      }
    },

    onTick(node, sim) {
      const stateLinks = App.project.links.filter(l => l.kind === 'state' && l.to === node.id);
      const targetVal = Number(node.threshold) || 0;
      const op = node.operator || '>=';

      for (const link of stateLinks) {
        const src = App.project.nodes.find(n => n.id === link.from);
        if (!src || !src._rt) continue;
        const cur = Number(src._rt.value) || 0;

        let matched = false;
        if (op === '>=' && cur >= targetVal) matched = true;
        else if (op === '<=' && cur <= targetVal) matched = true;
        else if (op === '==' && cur === targetVal) matched = true;
        else if (op === '>' && cur > targetVal) matched = true;
        else if (op === '<' && cur < targetVal) matched = true;

        if (matched) {
          sim.triggerGameOver(node, src.label + ' (' + cur + ') ' + op + ' ' + targetVal);
          return;
        }
      }
    }
  });
})();
