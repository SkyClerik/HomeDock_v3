(function () {
  // ============================================================================
  // ⚠️ ВАЖНО! ПРАВИЛО УНИКАЛЬНОСТИ ИМЁН:
  // Все файлы bg.js из разных вкладок загружаются в одно общее окно (window).
  // Если вы копируете этот файл в новую вкладку — ОБЯЗАТЕЛЬНО переименуйте
  // `BgTestService` во что-то уникальное (например: `SysInfoService`, `TimerService`)
  // как здесь в bg.js, так и в tab.js этой вкладки! Иначе вкладки сломают друг друга.
  // ============================================================================
  const SERVICE_NAME = 'BgTestService';

  if (window[SERVICE_NAME]) {
    console.warn(`[Home DOCK] Сервис window.${SERVICE_NAME} уже запущен! Проверьте уникальность имён в bg.js.`);
    return;
  }

  // Хранилище состояния тестовой вкладки
  window[SERVICE_NAME] = {
    secondsAlive: 0,
    logs: [],
    onTick: null,

    start() {
      if (this._timer) return;
      this.addLog('Фоновый скрипт успешно запущен!');

      this._timer = setInterval(() => {
        this.secondsAlive++;

        // Пример фонового события каждые 15 секунд
        if (this.secondsAlive % 15 === 0) {
          this.addLog(`Фон работает уже ${this.secondsAlive} сек.`);
          if (typeof showToast === 'function') {
            showToast('🧪 Фоновая вкладка', `Тик в фоне: ${this.secondsAlive} сек.`);
          }
        }

        // Если вкладка сейчас открыта на экране — обновляем её интерфейс
        if (typeof this.onTick === 'function') {
          this.onTick();
        }
      }, 1000);
    },

    addLog(msg) {
      const time = new Date().toLocaleTimeString();
      this.logs.unshift(`[${time}] ${msg}`);
      if (this.logs.length > 10) this.logs.pop();
    }
  };

  window[SERVICE_NAME].start();
})();
