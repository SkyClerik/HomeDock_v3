(function () {
  const root = document.getElementById('soft-categories-root');
  if (!root) return;

  // Ждём инициализации фонового сервиса (на случай, если tab.js выполнился на миллисекунду раньше bg.js)
  function initView() {
    const service = window.BgTestService;
    if (!service) {
      root.innerHTML = `<div class="card" style="padding: 16px;">⏳ Ожидание запуска фонового скрипта (bg.js)...</div>`;
      setTimeout(initView, 200);
      return;
    }

    function render() {
      // Если пользователь переключился на другую вкладку — отключаем обновление DOM,
      // но сам BgTestService продолжает работать в фоне!
      if (!document.body.contains(root)) {
        service.onTick = null;
        return;
      }

      root.innerHTML = `
        <div class="section-header">
          <h2 class="section-title"><span>🔧 Отладка фонового режима</span></h2>
            <div style="display: flex; gap: 8px;">
              <button class="srv-btn" id="btn-test-welcome">👋 Приветствие</button>
              <button class="srv-btn" id="btn-test-update">🚀 Обновление</button>
              <button class="srv-btn" id="btn-bg-ping">🔔 Тест тоста</button>
              <button class="srv-btn danger" id="btn-bg-clear">🧹 Очистить лог</button>
            </div>
        </div>

        <div style="display: grid; grid-template-columns: repeat(auto-fit, minmax(300px, 1fr)); gap: 16px;">
          <section class="card" style="padding: 16px;">
            <h3>⏱ Состояние фонового процесса</h3>
            <p style="margin-top: 8px;">Статус: <strong style="color: #2ecc71;">Активен (работает на всех вкладках)</strong></p>
            <p style="margin-top: 8px;">Время жизни в фоне: <strong style="font-size: 22px;">${service.secondsAlive} сек.</strong></p>
            <p style="margin-top: 8px; font-size: 12px; opacity: 0.75;">
              Перейдите на любую другую вкладку: счётчик не сбросится, а каждые 15 секунд будет приходить фоновое уведомление.
            </p>
          </section>

          <section class="card" style="padding: 16px;">
            <h3>📜 Журнал фоновых событий</h3>
            <div style="margin-top: 8px; background: rgba(0,0,0,0.25); padding: 10px; border-radius: 6px; font-family: monospace; font-size: 12px; max-height: 180px; overflow-y: auto;">
              ${service.logs.length
          ? service.logs.map(line => `<div style="margin-bottom: 4px;">${line}</div>`).join('')
          : '<div style="opacity: 0.5;">Лог пуст</div>'}
            </div>
          </section>
        </div>
      `;

      // Кнопка ручного вызова уведомления из фонового сервиса
      document.getElementById('btn-bg-ping')?.addEventListener('click', () => {
        service.addLog('Ручной вызов уведомления со вкладки');
        if (typeof showToast === 'function') {
          showToast('🔧 Тест из Debug', `Фон живёт ${service.secondsAlive} сек.`);
        }
        render();
      });

      // Кнопка очистки лога
      document.getElementById('btn-bg-clear')?.addEventListener('click', () => {
        service.logs = [];
        render();
      });

      document.getElementById('btn-test-welcome')?.addEventListener('click', () => {
        window.openWelcomeModal?.();
      });

      document.getElementById('btn-test-update')?.addEventListener('click', () => {
        window.openWhatsNewModal?.();
      });

    } // <-- вот функция render()

    // Подписываем вкладку на тики фонового сервиса и сразу рисуем интерфейс
    service.onTick = render;
    render();
  }

  initView();
})();
