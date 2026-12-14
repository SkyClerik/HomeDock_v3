(function () {
    const App = window.MachApp;
    if (!App) return;

    const TYPE_COLORS = {
        source: '#5ec97a',
        drain: '#e06666',
        pool: '#5eb5ff',
        gate: '#b882eb',
        trader: '#69c2c9',
        converter: '#e5984b',
        register: '#e5a93b',
        delay: '#d9a05b',
        end: '#e05252'
    };

    App.canvas = {
        viewport: null,
        htmlWorld: null,
        fxWorld: null,
        dragState: null,

        init() {
            this.viewport = document.getElementById('mach-viewport');
            if (!this.viewport) return;

            const oldSvg = document.getElementById('mach-svg');
            if (oldSvg) oldSvg.style.display = 'none';

            let hw = document.getElementById('mach-html-world');
            if (!hw) {
                hw = document.createElement('div');
                hw.id = 'mach-html-world';
                this.viewport.appendChild(hw);
            }
            this.htmlWorld = hw;

            let fw = document.getElementById('mach-fx-world');
            if (!fw) {
                fw = document.createElement('div');
                fw.id = 'mach-fx-world';
                fw.style.cssText = 'position:absolute; left:0; top:0; width:0; height:0; transform-origin:0 0; z-index:8; pointer-events:none;';
                this.viewport.appendChild(fw);
            }
            this.fxWorld = fw;

            this.bindEvents();
            this.updateCameraTransform();
            this.applyCanvasStyle();
            this.render();
        },

        applyCanvasStyle() {
            const cfg = App.project.canvasSettings || {};
            const vp = this.viewport || document.getElementById('mach-viewport');
            if (!vp) return;

            const bgCol = cfg.bgColor || '#161616';
            const lineCol = cfg.gridColor || '#242424';
            const showGrid = cfg.showGrid !== false;

            vp.style.setProperty('background-color', bgCol, 'important');

            if (!showGrid) {
                vp.style.setProperty('background-image', 'none', 'important');
                return;
            }

            const cam = App.runtime.camera;
            const step = 20 * cam.zoom;
            const bigStep = 100 * cam.zoom;

            vp.style.setProperty(
                'background-image',
                'linear-gradient(to right, ' + lineCol + ' 1px, transparent 1px), ' +
                'linear-gradient(to bottom, ' + lineCol + ' 1px, transparent 1px), ' +
                'linear-gradient(to right, ' + lineCol + ' 1.5px, transparent 1.5px), ' +
                'linear-gradient(to bottom, ' + lineCol + ' 1.5px, transparent 1.5px)',
                'important'
            );
            vp.style.backgroundSize =
                step + 'px ' + step + 'px, ' +
                step + 'px ' + step + 'px, ' +
                bigStep + 'px ' + bigStep + 'px, ' +
                bigStep + 'px ' + bigStep + 'px';
            vp.style.backgroundPosition =
                cam.x + 'px ' + cam.y + 'px, ' +
                cam.x + 'px ' + cam.y + 'px, ' +
                cam.x + 'px ' + cam.y + 'px, ' +
                cam.x + 'px ' + cam.y + 'px';
        },

        screenToWorld(clientX, clientY) {
            const rect = this.viewport.getBoundingClientRect();
            const cam = App.runtime.camera;
            return {
                x: (clientX - rect.left - cam.x) / cam.zoom,
                y: (clientY - rect.top - cam.y) / cam.zoom
            };
        },

        snap(val) {
            if (!App.runtime.snapToGrid) return Math.round(val);
            return Math.round(val / 20) * 20;
        },

        updateCameraTransform() {
            const cam = App.runtime.camera;
            if (this.htmlWorld) {
                this.htmlWorld.style.transform = 'translate(' + cam.x + 'px, ' + cam.y + 'px) scale(' + cam.zoom + ')';
            }
            if (this.fxWorld) {
                this.fxWorld.style.transform = 'translate(' + cam.x + 'px, ' + cam.y + 'px) scale(' + cam.zoom + ')';
            }
            const zoomLbl = document.getElementById('lbl-zoom');
            if (zoomLbl) zoomLbl.textContent = Math.round(cam.zoom * 100) + '%';
            this.applyCanvasStyle();
        },

        setZoom(newZoom, pivotScreenX, pivotScreenY) {
            const cam = App.runtime.camera;
            const clamped = Math.max(0.3, Math.min(2.5, newZoom));
            if (pivotScreenX != null && pivotScreenY != null && this.viewport) {
                const rect = this.viewport.getBoundingClientRect();
                const mx = pivotScreenX - rect.left;
                const my = pivotScreenY - rect.top;
                cam.x = mx - (mx - cam.x) * (clamped / cam.zoom);
                cam.y = my - (my - cam.y) * (clamped / cam.zoom);
            }
            cam.zoom = clamped;
            this.updateCameraTransform();
        },

        centerView() {
            App.runtime.camera = { x: 80, y: 60, zoom: 1 };
            this.updateCameraTransform();
        },

        bindEvents() {
            this.viewport.addEventListener('wheel', (e) => {
                e.preventDefault();
                const factor = e.deltaY < 0 ? 1.1 : 0.9;
                this.setZoom(App.runtime.camera.zoom * factor, e.clientX, e.clientY);
            }, { passive: false });

            this.viewport.addEventListener('mousedown', (e) => {
                if (e.button === 1 || (e.button === 0 && e.shiftKey)) {
                    e.preventDefault();
                    this.dragState = {
                        mode: 'pan',
                        startX: e.clientX,
                        startY: e.clientY,
                        origX: App.runtime.camera.x,
                        origY: App.runtime.camera.y
                    };
                    return;
                }

                if (e.target === this.viewport) {
                    if (App.runtime.linkCreateMode) {
                        App.runtime.linkCreateMode = null;
                        App.runtime.linkSourceId = null;
                        this.updateModeUI();
                    }
                    this.selectObject(null, null);
                }
            });

            window.addEventListener('mousemove', (e) => {
                if (!this.dragState) return;

                if (this.dragState.mode === 'pan') {
                    App.runtime.camera.x = this.dragState.origX + (e.clientX - this.dragState.startX);
                    App.runtime.camera.y = this.dragState.origY + (e.clientY - this.dragState.startY);
                    this.updateCameraTransform();
                } else if (this.dragState.mode === 'node') {
                    const node = App.project.nodes.find(n => n.id === this.dragState.nodeId);
                    if (!node) return;
                    const dx = (e.clientX - this.dragState.startX) / App.runtime.camera.zoom;
                    const dy = (e.clientY - this.dragState.startY) / App.runtime.camera.zoom;
                    node.x = this.snap(this.dragState.origX + dx);
                    node.y = this.snap(this.dragState.origY + dy);
                    this.render();
                    if (App.inspector && App.runtime.selectedId === node.id) {
                        App.inspector.syncPositionFields(node);
                    }
                }
            });

            window.addEventListener('mouseup', () => {
                this.dragState = null;
            });
        },

        selectObject(kind, id) {
            App.runtime.selectedKind = kind;
            App.runtime.selectedId = id;
            this.render();
            if (App.inspector) App.inspector.render();
        },

        // Умный подбор формулы по умолчанию для новой связи
        suggestLinkFormula(kind, fromNode, targetObj) {
            if (kind === 'resource') return '1';
            if (!targetObj) return '+1';

            // Если State-связь идёт в узел FX (Register) — автоматически даём имя переменной a, b, c, d...
            if (targetObj.type === 'register') {
                const existingCount = App.project.links.filter(l => l.kind === 'state' && l.to === targetObj.id).length;
                const letters = ['a', 'b', 'c', 'd', 'e', 'f'];
                return letters[existingCount] || ('v' + (existingCount + 1));
            }

            // Если в End Condition — условие проверки
            if (targetObj.type === 'end') {
                return '>=';
            }

            // Если от FX или Pool к другому узлу или стрелке — динамическое прибавление значения (+)
            if (fromNode && (fromNode.type === 'register' || fromNode.type === 'pool')) {
                return '+';
            }

            return '+1';
        },

        handleNodeClick(node, e) {
            e.stopPropagation();

            if (App.runtime.linkCreateMode) {
                if (!App.runtime.linkSourceId) {
                    App.runtime.linkSourceId = node.id;
                    const hint = App.runtime.linkCreateMode === 'state'
                        ? 'Выберите целевой узел или плашку другой стрелки от «' + node.label + '»...'
                        : 'Выберите второй узел для передачи ресурсов от «' + node.label + '»...';
                    this.updateModeUI(hint);
                } else if (App.runtime.linkSourceId !== node.id) {
                    const kind = App.runtime.linkCreateMode;
                    const fromNode = App.project.nodes.find(n => n.id === App.runtime.linkSourceId);
                    const defFormula = this.suggestLinkFormula(kind, fromNode, node);

                    const newLink = {
                        id: App.uid('lnk'),
                        kind: kind,
                        from: App.runtime.linkSourceId,
                        to: node.id,
                        formula: defFormula,
                        label: defFormula
                    };
                    App.project.links.push(newLink);
                    App.runtime.linkCreateMode = null;
                    App.runtime.linkSourceId = null;
                    this.updateModeUI();
                    this.selectObject('link', newLink.id);
                }
                return;
            }

            this.selectObject('node', node.id);
        },

        // Обработка клика по существующей стрелке (позволяет привязать State-связь прямо к стрелке!)
        handleLinkClick(link, e) {
            e.stopPropagation();

            if (App.runtime.linkCreateMode === 'state' && App.runtime.linkSourceId && App.runtime.linkSourceId !== link.id) {
                const fromNode = App.project.nodes.find(n => n.id === App.runtime.linkSourceId);
                const defFormula = this.suggestLinkFormula('state', fromNode, link);
                const newLink = {
                    id: App.uid('lnk'),
                    kind: 'state',
                    from: App.runtime.linkSourceId,
                    to: link.id, // целевой ID — сама стрелка!
                    formula: defFormula,
                    label: defFormula
                };
                App.project.links.push(newLink);
                App.runtime.linkCreateMode = null;
                App.runtime.linkSourceId = null;
                this.updateModeUI();
                this.selectObject('link', newLink.id);
                return;
            }
            this.selectObject('link', link.id);
        },
        updateModeUI(customHint) {
            const hintEl = document.getElementById('mach-mode-hint');
            const btnRes = document.getElementById('btn-mode-res-link');
            const btnState = document.getElementById('btn-mode-state-link');
            if (btnRes) btnRes.classList.toggle('active', App.runtime.linkCreateMode === 'resource');
            if (btnState) btnState.classList.toggle('active', App.runtime.linkCreateMode === 'state');
            if (!hintEl) return;
            if (customHint) {
                hintEl.textContent = customHint;
            } else if (App.runtime.linkCreateMode === 'resource') {
                hintEl.textContent = 'Режим связи ресурсов (сплошная): кликните по исходному узлу';
            } else if (App.runtime.linkCreateMode === 'state') {
                hintEl.textContent = 'Режим связи состояния (пунктир): кликните по источнику, затем по узлу или плашке стрелки';
            } else {
                hintEl.textContent = 'Режим: Выбор и перемещение (Перетащите узел на холст, Колесо — зум, СКМ — сдвиг)';
            }
        },
        getNodeDisplayValue(node) {
            const rtVal = node._rt ? node._rt.value : (Number(node.initialValue) || 0);
            if (node.type === 'source') {
                const mod = App.sim ? App.sim.getStateModifier(node.id) : 0;
                const total = Math.max(0, (Number(node.rate) || 1) + mod);
                return '+' + total;
            }
            if (node.type === 'converter') {
                const mod = App.sim ? App.sim.getStateModifier(node.id) : 0;
                const out = Math.max(0, (Number(node.outputAmount) || 1) + mod);
                return (node.inputCost ?? 2) + '→' + out;
            }
            if (node.type === 'gate') return node.gateMode === 'deterministic' ? '1→N' : '%';
            if (node.type === 'trader') return '⇄';
            if (node.type === 'end') return (node.operator || '>=') + ' ' + (node.threshold ?? 50);
            if (node.type === 'delay') {
                const q = (node._rt && Array.isArray(node._rt.queue)) ? node._rt.queue.reduce((s, i) => s + i.amount, 0) : 0;
                return q > 0 ? '[' + q + ']' : (node.delayTicks ?? 3) + 't';
            }
            return String(rtVal);
        },
        // Вычисление экранных координат плашки любой стрелки (нужно для State-связей, подключённых к стрелкам)
        getLinkMidpoint(link) {
            const fromNode = App.project.nodes.find(n => n.id === link.from);
            const toNode = App.project.nodes.find(n => n.id === link.to);
            if (!fromNode || !toNode) return null;
            const geom = this.calcLinkGeometry(fromNode, toNode);
            return { x: geom.midX, y: geom.midY };
        },
        render() {
            if (!this.htmlWorld) return;
            this.htmlWorld.innerHTML = '';

            for (const link of App.project.links) {
                this.renderSingleLink(link);
            }
            for (const node of App.project.nodes) {
                if (node.type === 'text') this.renderGroupNode(node);
                else this.renderRegularNode(node);
            }
        },

        renderSingleLink(link) {
            const fromNode = App.project.nodes.find(n => n.id === link.from);
            if (!fromNode) return;

            const toNode = App.project.nodes.find(n => n.id === link.to);
            const toLink = !toNode ? App.project.links.find(l => l.id === link.to) : null;
            const targetPoint = toNode
                ? { x: toNode.x, y: toNode.y, isNode: true }
                : (toLink ? { ...this.getLinkMidpoint(toLink), isNode: false } : null);

            if (!targetPoint || targetPoint.x == null) return;

            const isSel = App.runtime.selectedKind === 'link' && App.runtime.selectedId === link.id;
            const isState = link.kind === 'state';
            const geom = this.calcLinkGeometry(fromNode, targetPoint, targetPoint.isNode ? 46 : 16);
            const length = Math.hypot(geom.x2 - geom.x1, geom.y2 - geom.y1);

            if (length > 4) {
                const lineEl = document.createElement('div');
                lineEl.className = 'u-graph-link' + (isState ? ' state-link' : '') + (isSel ? ' selected' : '');
                lineEl.style.left = geom.x1 + 'px';
                lineEl.style.top = geom.y1 + 'px';
                lineEl.style.width = length + 'px';
                lineEl.style.transform = 'rotate(' + (Math.atan2(geom.y2 - geom.y1, geom.x2 - geom.x1) * 180 / Math.PI) + 'deg)';
                lineEl.innerHTML = '<div class="u-link-arrow"></div>';
                lineEl.addEventListener('mousedown', (e) => this.handleLinkClick(link, e));
                this.htmlWorld.appendChild(lineEl);
            }

            const labelText = this.getLinkDisplayLabel(link);
            if (labelText) {
                const badgeEl = document.createElement('div');
                badgeEl.className = 'u-link-badge' + (isState ? ' state-badge' : '') + (isSel ? ' selected' : '');
                badgeEl.style.left = geom.midX + 'px';
                badgeEl.style.top = geom.midY + 'px';
                badgeEl.textContent = labelText;
                badgeEl.addEventListener('mousedown', (e) => this.handleLinkClick(link, e));
                this.htmlWorld.appendChild(badgeEl);
            }
        },

        getLinkDisplayLabel(link) {
            let text = link.formula || link.label || '';
            if (link.kind === 'resource' && App.sim && text && !text.endsWith('%')) {
                const mod = App.sim.getStateModifier(link.id);
                if (mod !== 0) {
                    const base = Number(text);
                    text = !Number.isNaN(base) ? String(Math.max(0, base + mod)) : (text + (mod > 0 ? '+' + mod : mod));
                }
            }
            return text;
        },

        renderGroupNode(node) {
            const isSel = App.runtime.selectedKind === 'node' && App.runtime.selectedId === node.id;
            const grp = document.createElement('div');
            grp.className = 'u-graph-group' + (isSel ? ' selected' : '');
            grp.style.cssText = `left:${node.x}px; top:${node.y}px; width:${Number(node.boxWidth) || 220}px; height:${Number(node.boxHeight) || 140}px; z-index:${node.zIndex ?? 0};`;

            const header = document.createElement('div');
            header.className = 'u-group-header';
            header.textContent = node.label || 'Группа';
            this.attachNodeDrag(header, node);

            grp.appendChild(header);
            this.htmlWorld.appendChild(grp);
        },

        renderRegularNode(node) {
            const isSel = App.runtime.selectedKind === 'node'
                && App.runtime.selectedId === node.id;
            const isPaused = node._rt && node._rt.pauseRemainingMs > 0;
            const color = TYPE_COLORS[node.type] || '#666666';

            const el = document.createElement('div');
            el.className = 'u-graph-node'
                + (isSel ? ' selected' : '')
                + (isPaused ? ' paused-delay' : '');
            el.style.left = node.x + 'px';
            el.style.top = node.y + 'px';
            el.style.borderColor = color;
            el.style.zIndex = String(node.zIndex ?? 4);

            if (node.localMode) {
                const lb = document.createElement('div');
                lb.className = 'u-node-badge-top';
                lb.textContent = '⏱ ' + node.localIntervalMs + 'ms';
                el.appendChild(lb);
            }

            if (isPaused) {
                const pb = document.createElement('div');
                pb.className = 'u-node-badge-pause';
                pb.textContent = '⏸ ' + (node._rt.pauseRemainingMs / 1000).toFixed(1) + 's';
                el.appendChild(pb);
            }

            const hdr = document.createElement('div');
            hdr.className = 'u-node-header';
            hdr.style.color = color;
            hdr.textContent = node.label || node.type;
            el.appendChild(hdr);

            const iconBox = document.createElement('div');
            iconBox.className = 'u-node-icon-box';
            const sel = '#mach-node-palette [data-create="' + node.type + '"] svg';
            const srcSvg = document.querySelector(sel);
            if (srcSvg) {
                const clone = srcSvg.cloneNode(true);
                clone.style.color = color;
                iconBox.appendChild(clone);
            }
            el.appendChild(iconBox);

            const valBox = document.createElement('div');
            valBox.className = 'u-node-val';
            valBox.textContent = this.getNodeDisplayValue(node);
            el.appendChild(valBox);

            if (node.activationMode === 'interactive') {
                const actBtn = document.createElement('button');
                actBtn.type = 'button';
                actBtn.className = 'u-node-act-btn';
                actBtn.textContent = '⚡ Клик';
                actBtn.addEventListener('mousedown', (e) => {
                    if (e.button !== 0) return;
                    e.stopPropagation();
                    if (App.sim && typeof App.sim.triggerInteractive === 'function') {
                        App.sim.triggerInteractive(node.id);
                    }
                });
                el.appendChild(actBtn);
            }

            this.attachNodeDrag(el, node);
            this.htmlWorld.appendChild(el);
        },

        attachNodeDrag(el, node) {
            el.addEventListener('mousedown', (e) => {
                if (e.button !== 0 || e.shiftKey) return;
                e.stopPropagation();
                this.handleNodeClick(node, e);
                if (!App.runtime.linkCreateMode) {
                    this.dragState = {
                        mode: 'node',
                        nodeId: node.id,
                        startX: e.clientX,
                        startY: e.clientY,
                        origX: node.x,
                        origY: node.y
                    };
                }
            });
        },
        calcLinkGeometry(fromNode, toPoint, endPad = 46) {
            const dx = toPoint.x - fromNode.x;
            const dy = toPoint.y - fromNode.y;
            const dist = Math.hypot(dx, dy) || 1;
            const startPad = 46;
            const ux = dx / dist;
            const uy = dy / dist;
            const x1 = fromNode.x + ux * startPad;
            const y1 = fromNode.y + uy * startPad;
            const x2 = toPoint.x - ux * endPad;
            const y2 = toPoint.y - uy * endPad;
            return {
                x1: x1, y1: y1, x2: x2, y2: y2,
                midX: (x1 + x2) / 2,
                midY: (y1 + y2) / 2
            };
        },
        spawnTransferPulse(fromNode, toNode, amount, kind) {
            const layer = this.fxWorld || this.htmlWorld;
            if (!layer || !fromNode || !toNode) return;
            const dot = document.createElement('div');
            dot.className = 'u-link-pulse';
            const col = kind === 'state' ? '#f5c26b' : '#4da3ff';
            dot.style.background = col;
            dot.style.color = '#111';
            dot.style.width = '16px';
            dot.style.height = '16px';
            dot.style.fontSize = '9.5px';
            dot.style.fontWeight = '700';
            dot.style.display = 'flex';
            dot.style.alignItems = 'center';
            dot.style.justifyContent = 'center';
            dot.style.boxShadow = '0 0 8px ' + col;
            dot.textContent = amount != null ? String(amount) : '';
            dot.style.left = fromNode.x + 'px';
            dot.style.top = fromNode.y + 'px';
            layer.appendChild(dot);
            const start = performance.now();
            const dur = 420;
            const animate = (now) => {
                const t = Math.min(1, (now - start) / dur);
                dot.style.left = (fromNode.x + (toNode.x - fromNode.x) * t) + 'px';
                dot.style.top = (fromNode.y + (toNode.y - fromNode.y) * t) + 'px';
                if (t > 0.75) {
                    dot.style.opacity = String((1 - t) / 0.25);
                }
                if (t < 1) {
                    requestAnimationFrame(animate);
                } else if (dot.parentNode) {
                    dot.parentNode.removeChild(dot);
                }
            };
            requestAnimationFrame(animate);
        }
    };
})();