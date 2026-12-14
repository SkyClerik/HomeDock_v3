(function () {
  const App = window.MachApp;
  if (!App) return;

  App.registerNodeType('register', {
    title: 'REGISTER (ФУНКЦИЯ FX)',
    defaultLabel: 'fx',
    defaultProps: {
      expression: 'a + b'
    },

    renderInspector(node) {
      return `
        <div class="u-field-row">
          <label for="insp-reg-expr">Формула</label>
          <input type="text" id="insp-reg-expr" class="u-input" value="${App.inspector.escapeAttr(node.expression || 'a + b')}"
                 placeholder="Напр: floor(a / 10) + b">
        </div>
        <div style="font-size:10.5px;color:#888;line-height:1.35;">
          Входящие пунктирные связи (<b>State</b>) автоматически получают имена <b>a</b>, <b>b</b>, <b>c</b>, <b>d</b>.<br>
          Доступны функции: <code>floor()</code>, <code>ceil()</code>, <code>round()</code>, <code>min(a,b)</code>, <code>max(a,b)</code>.<br>
          Исходящая пунктирная связь со знаком <b>+</b> или <b>-</b> меняет скорость любого узла или стрелки!
        </div>
      `;
    },

    bindInspector(node, onChange) {
      const inp = document.getElementById('insp-reg-expr');
      if (inp) {
        inp.addEventListener('input', () => {
          node.expression = inp.value;
          if (App.sim) App.sim.executeNode(node, 0);
          onChange();
        });
      }
    },

    onTick(node) {
      if (!node._rt) return;
      const inStateLinks = App.project.links.filter(l => l.kind === 'state' && l.to === node.id);

      const vars = { a: 0, b: 0, c: 0, d: 0, e: 0, f: 0 };
      const fallbackNames = ['a', 'b', 'c', 'd', 'e', 'f'];

      inStateLinks.forEach((link, idx) => {
        const src = App.project.nodes.find(n => n.id === link.from);
        if (!src || !src._rt) return;
        const rawName = String(link.formula || '').trim();
        const varName = /^[a-zA-Z_]\w*$/.test(rawName)
          ? rawName
          : (fallbackNames[idx] || ('v' + (idx + 1)));
        vars[varName] = Number(src._rt.value) || 0;
      });

      let expr = String(node.expression || '0');
      for (const [k, v] of Object.entries(vars)) {
        expr = expr.replace(new RegExp('\\b' + k + '\\b', 'g'), '(' + v + ')');
      }

      // Подставляем безопасные математические функции
      const safeExpr = expr
        .replace(/\bfloor\s*\(/gi, 'Math.floor(')
        .replace(/\bceil\s*\(/gi, 'Math.ceil(')
        .replace(/\bround\s*\(/gi, 'Math.round(')
        .replace(/\bmin\s*\(/gi, 'Math.min(')
        .replace(/\bmax\s*\(/gi, 'Math.max(')
        .replace(/\babs\s*\(/gi, 'Math.abs(');

      // Проверяем, что в выражении остались только числа, операторы и Math.*
      const stripped = safeExpr.replace(/Math\.(floor|ceil|round|min|max|abs)/g, '');
      if (/^[0-9+\-*/().,\s]+$/.test(stripped)) {
        try {
          const res = Function('"use strict"; return (' + safeExpr + ');')();
          if (typeof res === 'number' && Number.isFinite(res)) {
            node._rt.value = Math.round(res * 100) / 100;
          }
        } catch (e) {
          // Игнорируем промежуточный синтаксис во время ввода формулы
        }
      }
    }
  });
})();
