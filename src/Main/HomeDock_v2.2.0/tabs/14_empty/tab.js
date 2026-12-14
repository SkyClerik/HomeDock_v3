(function () {
  const TAB_DIR = window.CURRENT_TAB_DIR;
  if (!TAB_DIR) return;

  const root = document.getElementById('soft-categories-root');
  if (!root) return;

  let refreshTimer = null;

  function renderProgressBar(percent, color = 'var(--accent, #0078d4)') {
    return `
      <div style="background: rgba(255,255,255,0.1); border-radius: 6px; height: 8px; width: 100%; overflow: hidden; margin-top: 6px;">
        <div style="background: ${color}; width: ${Math.min(percent, 100)}%; height: 100%; transition: width 0.3s ease;"></div>
      </div>
    `;
  }

  async function loadSystemInfo() {
    // Останавливаем опрос, если пользователь переключился на другую вкладку
    if (!document.body.contains(root)) {
      if (refreshTimer) clearInterval(refreshTimer);
      return;
    }

    try {
      const res = await fetch('/api/system-info');
      if (!res.ok) throw new Error('Ошибка сервера');
      const data = await res.json();

      // GPU и драйверы
      const gpusHtml = (data.gpus || []).map(g => `
        <div style="margin-bottom: 10px; padding-bottom: 8px; border-bottom: 1px solid rgba(255,255,255,0.08);">
          <div><strong>${g.name}</strong> (${g.vramGb} ГБ)</div>
          <div style="font-size: 12px; opacity: 0.8;">Драйвер: <code>${g.driverVersion}</code> от ${g.driverDate}</div>
          <div style="font-size: 12px; opacity: 0.8;">Экран: ${g.resolution}</div>
        </div>
      `).join('');

      // Диски
      const drivesHtml = (data.drives || []).map(d => `
        <div style="margin-bottom: 12px;">
          <div style="display: flex; justify-content: space-between; font-size: 13px;">
            <span><strong>${d.name}</strong> (${d.label}) [${d.format}]</span>
            <span>Свободно ${d.freeGb} ГБ из ${d.totalGb} ГБ (${d.usedPercent}%)</span>
          </div>
          ${renderProgressBar(d.usedPercent, d.usedPercent > 90 ? '#e53935' : '#2ecc71')}
        </div>
      `).join('');

      // Оценка системы (WinSAT)
      const winsatHtml = data.winsat ? `
        <div style="display: grid; grid-template-columns: repeat(3, 1fr); gap: 8px; text-align: center;">
          <div class="card" style="padding: 8px;"><div style="font-size: 11px; opacity: 0.7;">Общий балл</div><strong style="font-size: 18px;">${data.winsat.baseScore}</strong></div>
          <div class="card" style="padding: 8px;"><div style="font-size: 11px; opacity: 0.7;">Процессор</div><strong>${data.winsat.cpu}</strong></div>
          <div class="card" style="padding: 8px;"><div style="font-size: 11px; opacity: 0.7;">Память (RAM)</div><strong>${data.winsat.memory}</strong></div>
          <div class="card" style="padding: 8px;"><div style="font-size: 11px; opacity: 0.7;">Графика</div><strong>${data.winsat.graphics}</strong></div>
          <div class="card" style="padding: 8px;"><div style="font-size: 11px; opacity: 0.7;">Игры (3D)</div><strong>${data.winsat.gamingGraphics}</strong></div>
          <div class="card" style="padding: 8px;"><div style="font-size: 11px; opacity: 0.7;">Диск</div><strong>${data.winsat.disk}</strong></div>
        </div>
      ` : '<p style="opacity: 0.7;">Оценка производительности Windows не проводилась (выполните <code>winsat formal</code> в cmd).</p>';

      // Проблемные драйверы
      const problemsHtml = (data.problemDevices && data.problemDevices.length > 0)
        ? data.problemDevices.map(p => `<div style="color: #ff6b6b;">⚠️ ${p.name} (Код ошибки: ${p.errorCode})</div>`).join('')
        : '<div style="color: #2ecc71;">✅ Все устройства и драйверы работают исправно</div>';

      root.innerHTML = `
        <div class="section-header">
          <h2 class="section-title"><span>Мониторинг и конфигурация ПК</span></h2>
          <button class="srv-btn" id="btn-refresh-sys">🔄 Обновить</button>
        </div>

        <div style="display: grid; grid-template-columns: repeat(auto-fit, minmax(340px, 1fr)); gap: 16px;">
          
          <section class="card" style="padding: 16px;">
            <h3>⚡ Быстродействие в реальном времени</h3>
            <div style="margin-bottom: 14px;">
              <div style="display: flex; justify-content: space-between;">
                <span>Процессор (CPU)</span>
                <strong>${data.cpu?.loadPercent ?? 0}%</strong>
              </div>
              ${renderProgressBar(data.cpu?.loadPercent ?? 0, '#3498db')}
            </div>
            <div>
              <div style="display: flex; justify-content: space-between;">
                <span>Оперативная память (RAM)</span>
                <strong>${data.os?.usedRamGb} / ${data.os?.totalRamGb} ГБ (${data.os?.ramLoadPercent}%)</strong>
              </div>
              ${renderProgressBar(data.os?.ramLoadPercent ?? 0, '#9b59b6')}
            </div>
            <p style="margin-top: 12px; font-size: 12px; opacity: 0.75;">⏱ Время работы системы (Uptime): <strong>${data.os?.uptime}</strong></p>
          </section>

          <section class="card" style="padding: 16px;">
            <h3>🖥️ Система и Процессор</h3>
            <p><strong>ОС:</strong> ${data.os?.name} (${data.os?.arch})</p>
            <p><strong>Сборка:</strong> ${data.os?.version}</p>
            <p><strong>Плата:</strong> ${data.motherboard || 'Не определена'}</p>
            <p><strong>CPU:</strong> ${data.cpu?.name}</p>
            <p><strong>Конфигурация:</strong> ${data.cpu?.cores} ядер / ${data.cpu?.threads} потоков (до ${data.cpu?.maxClockMhz} МГц)</p>
          </section>

          <section class="card" style="padding: 16px;">
            <h3>🎮 Видеосистема и драйверы</h3>
            ${gpusHtml}
            <div style="margin-top: 10px; font-size: 13px;">
              <strong>Состояние диспетчера устройств:</strong>
              <div style="margin-top: 4px;">${problemsHtml}</div>
            </div>
          </section>

          <section class="card" style="padding: 16px;">
            <h3>🏆 Индекс производительности (WinSAT)</h3>
            ${winsatHtml}
          </section>

          <section class="card" style="padding: 16px; grid-column: 1 / -1;">
            <h3>💾 Накопители и разделы</h3>
            ${drivesHtml}
          </section>

        </div>
      `;

      document.getElementById('btn-refresh-sys')?.addEventListener('click', loadSystemInfo);
    } catch (err) {
      root.innerHTML = `<div class="card" style="padding: 16px; color: #ff6b6b;">Не удалось получить данные от сервера: ${err.message}</div>`;
    }
  }

  loadSystemInfo();
  refreshTimer = setInterval(loadSystemInfo, 3000);
})();
