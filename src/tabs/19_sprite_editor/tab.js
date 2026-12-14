(function () {
    if (window.__spriteEditorInit) return;
    window.__spriteEditorInit = true;

    let state = {
        imageName: '',
        imageUrl: '',
        imageWidth: 512,
        imageHeight: 512,
        selectedIndex: -1,
        sprites: []
    };

    let dragOp = null;

    function hydrateStateFromDom() {
        const root = document.getElementById('sprite-editor-root');
        if (!root) return false;
        const raw = root.getAttribute('data-se-state');
        if (!raw) return false;
        try {
            state = JSON.parse(raw);
            return true;
        } catch (e) {
            return false;
        }
    }

    function renderAllClient() {
        renderStageBoxes();
        renderCardsList();
    }

    function renderStageBoxes() {
        const layer = document.getElementById('se-boxes-layer');
        if (!layer) return;
        layer.innerHTML = '';

        state.sprites.forEach((sp, idx) => {
            const box = document.createElement('div');
            box.className = 'se-rect-box' + (idx === state.selectedIndex ? ' selected' : '');
            box.style.left = sp.x + 'px';
            box.style.top = sp.y + 'px';
            box.style.width = Math.max(2, sp.w) + 'px';
            box.style.height = Math.max(2, sp.h) + 'px';
            box.dataset.idx = idx;

            const tag = document.createElement('div');
            tag.className = 'se-rect-tag';
            tag.textContent = '[' + idx + '] ' + sp.name;
            box.appendChild(tag);

            const handle = document.createElement('div');
            handle.className = 'se-rect-handle';
            handle.dataset.idx = idx;
            box.appendChild(handle);

            layer.appendChild(box);
        });
    }

    function buildPreviewHtml(sp) {
        if (!state.imageUrl || sp.w <= 0 || sp.h <= 0) return '🖼️';
        const boxSize = 52;
        const scale = boxSize / Math.max(1, Math.max(sp.w, sp.h));
        const rw = Math.max(1, Math.round(sp.w * scale));
        const rh = Math.max(1, Math.round(sp.h * scale));
        const bgW = (state.imageWidth * scale).toFixed(2);
        const bgH = (state.imageHeight * scale).toFixed(2);
        const posX = (-sp.x * scale).toFixed(2);
        const posY = (-sp.y * scale).toFixed(2);

        return '<div style="width:' + rw + 'px; height:' + rh + 'px; ' +
            'background-image:url(\'' + state.imageUrl + '\'); background-repeat:no-repeat; ' +
            'background-size:' + bgW + 'px ' + bgH + 'px; background-position:' + posX + 'px ' + posY + 'px;"></div>';
    }

    function buildPropField(idx, label, propKey, val) {
        return '<div class="se-prop-cell">' +
            '<span class="se-prop-lbl">' + label + '</span>' +
            '<input type="number" step="1" class="se-num-input" data-prop-idx="' + idx + '" data-prop-key="' + propKey + '" value="' + Math.round(val) + '">' +
            '<div class="se-knob" data-knob-idx="' + idx + '" data-knob-key="' + propKey + '" title="Зажмите и тяните ←/↓ (-) или →/↑ (+). Удерживайте Ctrl для точности ×0.5"></div>' +
            '</div>';
    }

    function renderCardsList() {
        const listEl = document.getElementById('se-cards-list');
        if (!listEl) return;

        if (!state.sprites || state.sprites.length === 0) {
            listEl.innerHTML = '<div style="opacity:0.55; font-size:12px; text-align:center; padding:24px;">Список спрайтов пуст.<br>Используйте нарезку слева, кнопку «➕ Пустой» или выделите область мышью на картинке.</div>';
            return;
        }

        listEl.innerHTML = state.sprites.map((sp, idx) => {
            const selClass = idx === state.selectedIndex ? ' selected' : '';
            const safeName = String(sp.name || '').replace(/"/g, '&quot;');
            const upDis = idx === 0 ? 'disabled' : '';
            const downDis = idx === state.sprites.length - 1 ? 'disabled' : '';

            return '<div class="se-card' + selClass + '" data-card-idx="' + idx + '">' +
                '<div class="se-card-preview" data-select-idx="' + idx + '" title="Выделить на холсте">' +
                buildPreviewHtml(sp) +
                '</div>' +
                '<div class="se-card-body">' +
                '<div class="se-card-top">' +
                '<span class="se-idx-badge">#' + idx + '</span>' +
                '<input type="text" class="se-name-input" data-name-idx="' + idx + '" value="' + safeName + '">' +
                '<div class="se-card-actions">' +
                '<button type="button" class="se-mini-btn" data-move-up="' + idx + '" title="Переместить выше" ' + upDis + '>▲</button>' +
                '<button type="button" class="se-mini-btn" data-move-down="' + idx + '" title="Переместить ниже" ' + downDis + '>▼</button>' +
                '<button type="button" class="se-mini-btn danger" data-del-idx="' + idx + '" title="Удалить спрайт">✕</button>' +
                '</div>' +
                '</div>' +
                '<div class="se-rect-grid">' +
                buildPropField(idx, 'X', 'x', sp.x) +
                buildPropField(idx, 'Y', 'y', sp.y) +
                buildPropField(idx, 'W', 'w', sp.w) +
                buildPropField(idx, 'H', 'h', sp.h) +
                '</div>' +
                '</div>' +
                '</div>';
        }).join('');
    }

    function updateSingleSpriteVisuals(idx) {
        const sp = state.sprites[idx];
        if (!sp) return;

        const box = document.querySelector('.se-rect-box[data-idx="' + idx + '"]');
        if (box) {
            box.style.left = sp.x + 'px';
            box.style.top = sp.y + 'px';
            box.style.width = Math.max(2, sp.w) + 'px';
            box.style.height = Math.max(2, sp.h) + 'px';
        }

        const card = document.querySelector('.se-card[data-card-idx="' + idx + '"]');
        if (card) {
            ['x', 'y', 'w', 'h'].forEach(k => {
                const inp = card.querySelector('input[data-prop-key="' + k + '"]');
                if (inp) inp.value = Math.round(sp[k]);
            });
            const prev = card.querySelector('.se-card-preview');
            if (prev) prev.innerHTML = buildPreviewHtml(sp);
        }
    }

    function selectSprite(idx, scrollCard = false) {
        if (state.selectedIndex === idx) return;
        state.selectedIndex = idx;
        renderAllClient();

        if (scrollCard && idx >= 0) {
            const card = document.querySelector('.se-card[data-card-idx="' + idx + '"]');
            if (card) card.scrollIntoView({ behavior: 'smooth', block: 'nearest' });
        }
    }

    function clampSpriteRect(sp) {
        sp.x = Math.max(0, Math.min(state.imageWidth - 1, Math.round(sp.x)));
        sp.y = Math.max(0, Math.min(state.imageHeight - 1, Math.round(sp.y)));
        sp.w = Math.max(1, Math.min(state.imageWidth - sp.x, Math.round(sp.w)));
        sp.h = Math.max(1, Math.min(state.imageHeight - sp.y, Math.round(sp.h)));
    }

    document.addEventListener('click', async (e) => {
        const root = document.getElementById('sprite-editor-root');
        if (!root) return;

        if (e.target.closest('#se-btn-pick-file')) {
            document.getElementById('se-file-input')?.click();
            return;
        }

        if (e.target.closest('#se-btn-save')) {
            if (typeof window.mountCSharpUi === 'function') {
                await window.mountCSharpUi('OnSaveAtlas', {
                    spritesJson: JSON.stringify(state.sprites),
                    selectedIndex: state.selectedIndex
                });
                hydrateStateFromDom();
                renderAllClient();
            }
            return;
        }

        if (e.target.closest('#se-btn-add')) {
            if (typeof window.mountCSharpUi === 'function') {
                await window.mountCSharpUi('OnAddEmptySprite', {
                    spritesJson: JSON.stringify(state.sprites)
                });
                hydrateStateFromDom();
                renderAllClient();
            }
            return;
        }

        const upBtn = e.target.closest('[data-move-up]');
        if (upBtn) {
            const idx = parseInt(upBtn.dataset.moveUp, 10);
            await window.mountCSharpUi('OnMoveSpriteUp', { index: idx, spritesJson: JSON.stringify(state.sprites) });
            hydrateStateFromDom();
            renderAllClient();
            return;
        }

        const downBtn = e.target.closest('[data-move-down]');
        if (downBtn) {
            const idx = parseInt(downBtn.dataset.moveDown, 10);
            await window.mountCSharpUi('OnMoveSpriteDown', { index: idx, spritesJson: JSON.stringify(state.sprites) });
            hydrateStateFromDom();
            renderAllClient();
            return;
        }

        const delBtn = e.target.closest('[data-del-idx]');
        if (delBtn) {
            const idx = parseInt(delBtn.dataset.delIdx, 10);
            await window.mountCSharpUi('OnDeleteSprite', { index: idx, spritesJson: JSON.stringify(state.sprites) });
            hydrateStateFromDom();
            renderAllClient();
            return;
        }

        const cardEl = e.target.closest('[data-card-idx]');
        if (cardEl) {
            selectSprite(parseInt(cardEl.dataset.cardIdx, 10), false);
        }
    });

    document.addEventListener('change', (e) => {
        const input = e.target;
        if (input && input.id === 'se-file-input' && input.files && input.files[0]) {
            const file = input.files[0];
            const reader = new FileReader();
            reader.onload = function (ev) {
                const dataUrl = ev.target.result;
                const img = new Image();
                img.onload = async function () {
                    if (typeof window.mountCSharpUi === 'function') {
                        await window.mountCSharpUi('OnUploadAtlasImage', {
                            fileName: file.name,
                            base64Data: dataUrl,
                            width: img.naturalWidth,
                            height: img.naturalHeight
                        });
                        hydrateStateFromDom();
                        renderAllClient();
                    }
                };
                img.src = dataUrl;
            };
            reader.readAsDataURL(file);
        }
    });
    document.addEventListener('input', (e) => {
        const nameInp = e.target.closest('[data-name-idx]');
        if (nameInp) {
            const idx = parseInt(nameInp.dataset.nameIdx, 10);
            if (state.sprites[idx]) {
                state.sprites[idx].name = nameInp.value;
                const tag = document.querySelector('.se-rect-box[data-idx="' + idx + '"] .se-rect-tag');
                if (tag) tag.textContent = '[' + idx + '] ' + nameInp.value;
            }
            return;
        }

        const numInp = e.target.closest('[data-prop-idx]');
        if (numInp) {
            const idx = parseInt(numInp.dataset.propIdx, 10);
            const key = numInp.dataset.propKey;
            if (state.sprites[idx] && key) {
                state.sprites[idx][key] = parseInt(numInp.value || '0', 10);
                clampSpriteRect(state.sprites[idx]);
                updateSingleSpriteVisuals(idx);
            }
        }
    });

    document.addEventListener('mousedown', (e) => {
        if (e.button !== 0) return;

        const knob = e.target.closest('.se-knob');
        if (knob) {
            e.preventDefault();
            const idx = parseInt(knob.dataset.knobIdx, 10);
            const key = knob.dataset.knobKey;
            if (!state.sprites[idx]) return;

            selectSprite(idx, false);
            knob.classList.add('active');
            dragOp = {
                type: 'knob',
                knobEl: knob,
                idx,
                key,
                startX: e.clientX,
                startY: e.clientY,
                startVal: state.sprites[idx][key]
            };
            return;
        }

        const handle = e.target.closest('.se-rect-handle');
        if (handle) {
            e.preventDefault();
            e.stopPropagation();
            const idx = parseInt(handle.dataset.idx, 10);
            if (!state.sprites[idx]) return;

            selectSprite(idx, true);
            dragOp = {
                type: 'resize',
                idx,
                startX: e.clientX,
                startY: e.clientY,
                origW: state.sprites[idx].w,
                origH: state.sprites[idx].h
            };
            return;
        }

        const box = e.target.closest('.se-rect-box');
        if (box) {
            e.preventDefault();
            e.stopPropagation();
            const idx = parseInt(box.dataset.idx, 10);
            if (!state.sprites[idx]) return;

            selectSprite(idx, true);
            dragOp = {
                type: 'move',
                idx,
                startX: e.clientX,
                startY: e.clientY,
                origX: state.sprites[idx].x,
                origY: state.sprites[idx].y
            };
            return;
        }

        const stage = e.target.closest('#se-stage');
        if (stage && state.imageUrl) {
            e.preventDefault();
            const rect = stage.getBoundingClientRect();
            const localX = Math.max(0, Math.min(state.imageWidth - 1, Math.round(e.clientX - rect.left)));
            const localY = Math.max(0, Math.min(state.imageHeight - 1, Math.round(e.clientY - rect.top)));

            const basePrefix = (state.imageName || 'sprite').replace(/\.[^.]+$/, '');
            const newIdx = state.sprites.length;
            state.sprites.push({
                name: basePrefix + '_' + newIdx,
                x: localX,
                y: localY,
                w: 1,
                h: 1
            });
            state.selectedIndex = newIdx;
            renderAllClient();

            dragOp = {
                type: 'draw',
                idx: newIdx,
                originX: localX,
                originY: localY,
                stageRect: rect
            };
        }
    });

    document.addEventListener('mousemove', (e) => {
        if (!dragOp) return;

        if (dragOp.type === 'knob') {
            const dx = e.clientX - dragOp.startX;
            const dy = dragOp.startY - e.clientY;
            const rawDelta = dx + dy;
            const factor = e.ctrlKey ? 0.5 : 1.0;

            const sp = state.sprites[dragOp.idx];
            if (!sp) return;

            sp[dragOp.key] = dragOp.startVal + rawDelta * factor;
            clampSpriteRect(sp);
            updateSingleSpriteVisuals(dragOp.idx);
            return;
        }

        if (dragOp.type === 'move') {
            const sp = state.sprites[dragOp.idx];
            if (!sp) return;
            sp.x = Math.max(0, Math.min(state.imageWidth - sp.w, dragOp.origX + (e.clientX - dragOp.startX)));
            sp.y = Math.max(0, Math.min(state.imageHeight - sp.h, dragOp.origY + (e.clientY - dragOp.startY)));
            updateSingleSpriteVisuals(dragOp.idx);
            return;
        }

        if (dragOp.type === 'resize') {
            const sp = state.sprites[dragOp.idx];
            if (!sp) return;
            sp.w = Math.max(2, Math.min(state.imageWidth - sp.x, dragOp.origW + (e.clientX - dragOp.startX)));
            sp.h = Math.max(2, Math.min(state.imageHeight - sp.y, dragOp.origH + (e.clientY - dragOp.startY)));
            updateSingleSpriteVisuals(dragOp.idx);
            return;
        }

        if (dragOp.type === 'draw') {
            const sp = state.sprites[dragOp.idx];
            if (!sp) return;
            const curX = Math.max(0, Math.min(state.imageWidth, Math.round(e.clientX - dragOp.stageRect.left)));
            const curY = Math.max(0, Math.min(state.imageHeight, Math.round(e.clientY - dragOp.stageRect.top)));

            sp.x = Math.min(dragOp.originX, curX);
            sp.y = Math.min(dragOp.originY, curY);
            sp.w = Math.max(2, Math.abs(curX - dragOp.originX));
            sp.h = Math.max(2, Math.abs(curY - dragOp.originY));
            updateSingleSpriteVisuals(dragOp.idx);
        }
    });

    document.addEventListener('mouseup', () => {
        if (!dragOp) return;

        if (dragOp.knobEl) dragOp.knobEl.classList.remove('active');
        const wasDraw = dragOp.type === 'draw';
        dragOp = null;

        if (wasDraw) renderAllClient();

        if (typeof window.runTabCSharp === 'function') {
            window.runTabCSharp('OnSyncSprites', {
                spritesJson: JSON.stringify(state.sprites),
                selectedIndex: state.selectedIndex
            });
        }
    });

    const observer = new MutationObserver(() => {
        const root = document.getElementById('sprite-editor-root');
        if (root && !root.dataset.hydrated) {
            root.dataset.hydrated = '1';
            if (hydrateStateFromDom()) {
                renderAllClient();
            }
        }
    });

    observer.observe(document.body, { childList: true, subtree: true });

    if (hydrateStateFromDom()) {
        renderAllClient();
    }
})();
