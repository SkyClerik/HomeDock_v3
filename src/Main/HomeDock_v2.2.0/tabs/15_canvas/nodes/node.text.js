(function () {
  const App = window.MachApp;
  if (!App) return;

  App.registerNodeType('text', {
    title: 'TEXT / GROUP (ЗАМЕТКА)',
    defaultLabel: 'Блок экономики',
    defaultProps: {
      boxWidth: 220,
      boxHeight: 140
    },

    renderInspector(node) {
      return `
        <div class="u-field-row">
          <label for="insp-txt-w">Ширина рамки</label>
          <input type="number" id="insp-txt-w" class="u-input" min="80" max="1200" step="20" value="${Number(node.boxWidth) || 220}">
        </div>
        <div class="u-field-row">
          <label for="insp-txt-h">Высота рамки</label>
          <input type="number" id="insp-txt-h" class="u-input" min="40" max="1200" step="20" value="${Number(node.boxHeight) || 140}">
        </div>
      `;
    },

    bindInspector(node, onChange) {
      const inpW = document.getElementById('insp-txt-w');
      const inpH = document.getElementById('insp-txt-h');
      if (inpW) {
        inpW.addEventListener('input', () => {
          node.boxWidth = Math.max(80, Number(inpW.value) || 220);
          onChange();
        });
      }
      if (inpH) {
        inpH.addEventListener('input', () => {
          node.boxHeight = Math.max(40, Number(inpH.value) || 140);
          onChange();
        });
      }
    }
  });
})();
