window.DockModal = (() => {
  // Словарь картинок (как enum на клиенте)
  const IMAGES = {
    error: 'assets/assistant/d_error.webp',
    warning: 'assets/assistant/d_warning.webp',
    folderLock: 'assets/assistant/d_error.webp', // можно заменить на свою картинку папки с замком
    info: 'assets/assistant/d_info.webp'
  };

  function resolveImage(imageKeyOrUrl) {
    if (!imageKeyOrUrl) return '';
    return IMAGES[imageKeyOrUrl] || imageKeyOrUrl;
  }

  /**
   * Универсальное модальное окно
   * @param {Object} opts
   * @param {string} [opts.image] - ключ из IMAGES ('error', 'warning', 'folderLock') или прямой URL
   * @param {string} [opts.title] - заголовок окна
   * @param {string} [opts.text] - текст сообщения
   * @param {Array<{text: string, variant?: 'primary'|'danger'|'secondary', onClick?: Function, value?: any}>} [opts.buttons]
   */
  function show({ image = 'error', title = 'Внимание', text = '', buttons = null } = {}) {
    return new Promise((resolve) => {
      document.getElementById('dock-modal-backdrop')?.remove();

      const backdrop = document.createElement('div');
      backdrop.id = 'dock-modal-backdrop';
      backdrop.className = 'tab-del-backdrop open'; // используем твой существующий стиль бэкдропа или свой
      backdrop.style.zIndex = '10000';

      const imgUrl = resolveImage(image);
      const btns = Array.isArray(buttons) && buttons.length > 0
        ? buttons
        : [{ text: 'Окей', variant: 'primary', value: true }];

      backdrop.innerHTML = `
        <div class="tab-del-modal" role="dialog" aria-modal="true" style="max-width: 440px;">
          <div style="display: flex; gap: 14px; align-items: flex-start;">
            ${imgUrl ? `
              <img src="${imgUrl}" alt="" onerror="this.style.display='none'"
                   style="width: 84px; height: 84px; border-radius: 10px; object-fit: cover; flex-shrink: 0; border: 1px solid rgba(255,255,255,0.12);">
            ` : ''}
            <div style="min-width: 0; flex: 1;">
              <h3 style="margin: 0 0 8px 0;"></h3>
              <div class="dock-modal-text" style="font-size: 13px; color: #cbd5e1; line-height: 1.45; white-space: pre-line;"></div>
            </div>
          </div>
          <div class="dock-modal-actions" style="display: flex; justify-content: flex-end; gap: 8px; margin-top: 16px;"></div>
        </div>
      `;

      // Безопасная вставка текста (без XSS)
      backdrop.querySelector('h3').textContent = title;
      backdrop.querySelector('.dock-modal-text').textContent = text;

      const actionsBox = backdrop.querySelector('.dock-modal-actions');

      const close = (resultValue) => {
        document.removeEventListener('keydown', onKeyDown);
        backdrop.remove();
        resolve(resultValue);
      };

      const onKeyDown = (e) => {
        if (e.key === 'Escape') close(null);
      };

      btns.forEach((btnCfg) => {
        const btn = document.createElement('button');
        btn.type = 'button';
        btn.textContent = btnCfg.text || 'Окей';

        if (btnCfg.variant === 'primary') btn.className = 'hub-btn-primary';
        else if (btnCfg.variant === 'danger') btn.className = 'tab-del-btn-perm';
        else btn.className = 'srv-btn';

        btn.onclick = async () => {
          const val = btnCfg.value !== undefined ? btnCfg.value : btnCfg.text;
          close(val);
          if (typeof btnCfg.onClick === 'function') {
            await btnCfg.onClick();
          }
        };

        actionsBox.appendChild(btn);
      });

      backdrop.addEventListener('click', (e) => {
        if (e.target === backdrop) close(null);
      });

      document.addEventListener('keydown', onKeyDown);
      document.body.appendChild(backdrop);
      actionsBox.querySelector('button')?.focus();
    });
  }

  // Подписка на шину событий (если сервер решит открыть модалку сам)
  if (window.DockEvents) {
    window.DockEvents.on('ui:modal', (payload) => {
      if (payload) show(payload);
    });
  }

  return { show, IMAGES };
})();
