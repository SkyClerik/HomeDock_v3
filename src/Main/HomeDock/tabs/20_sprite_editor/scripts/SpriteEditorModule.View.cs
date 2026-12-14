using System;
using System.Text.Json;
using HomeDockGlobal;
using HomeDockServer;
using HomeDockUi;

namespace Tab_20_sprite_editor
{
    public partial class SpriteEditorModule
    {
        protected override string Render(TabScriptContext ctx)
        {
            var session = GetSession();
            var proj = session.Project;

            var root = new VisualElement("div");
            root.name = "sprite-editor-root";
            root.AddToClassList("se-shell");

            // Передаём состояние проекта в DOM-атрибут, чтобы tab.js мгновенно подхватил его для 60 FPS драга и скрубберов
            root.SetAttribute("data-se-state", JsonSerializer.Serialize(new
            {
                imageName = proj.ImageName,
                imageUrl = proj.ImageUrl,
                imageWidth = proj.ImageWidth,
                imageHeight = proj.ImageHeight,
                selectedIndex = session.SelectedIndex,
                sprites = proj.Sprites
            }));

            // === ВЕРХНЯЯ ПАНЕЛЬ ИНСТРУМЕНТОВ ===
            var toolbar = new VisualElement("div");
            toolbar.AddToClassList("se-toolbar");

            var leftTools = new VisualElement("div");
            leftTools.style.flexDirection = FlexDirection.Row;
            leftTools.style.alignItems = Align.Center;
            leftTools.style.gap = 10;

            var pickBtn = new VisualElement("button");
            pickBtn.AddToClassList("srv-btn");
            pickBtn.SetAttribute("id", "se-btn-pick-file");
            pickBtn.text = "📂 Выбрать картинку на ПК";
            leftTools.Add(pickBtn);

            var fileInput = new VisualElement("input");
            fileInput.SetAttribute("type", "file");
            fileInput.SetAttribute("id", "se-file-input");
            fileInput.SetAttribute("accept", "image/png,image/webp,image/jpeg,image/gif");
            fileInput.style.customCss = "display:none;";
            leftTools.Add(fileInput);

            var statusLbl = new Label(session.StatusMessage);
            statusLbl.style.fontSize = 12;
            statusLbl.style.color = "#cbd5e1";
            leftTools.Add(statusLbl);

            var rightTools = new VisualElement("div");
            rightTools.style.flexDirection = FlexDirection.Row;
            rightTools.style.alignItems = Align.Center;
            rightTools.style.gap = 8;

            var saveBtn = new VisualElement("button");
            saveBtn.AddToClassList("srv-btn");
            saveBtn.SetAttribute("id", "se-btn-save");
            saveBtn.style.customCss = "background:rgba(34,197,94,0.22); border-color:#4ade80; color:#86efac; font-weight:bold;";
            saveBtn.text = "💾 Сохранить атлас + .cs (enum)";
            rightTools.Add(saveBtn);

            toolbar.Add(leftTools);
            toolbar.Add(rightTools);
            root.Add(toolbar);

            // === ОСНОВНАЯ РАБОЧАЯ ОБЛАСТЬ (СЛЕВА ХОЛСТ, СПРАВА СПИСОК СПРАЙТОВ) ===
            var workspace = new VisualElement("div");
            workspace.AddToClassList("se-workspace");

            // --- ЛЕВАЯ ЧАСТЬ: ХОЛСТ + ПАНЕЛЬ НАРЕЗКИ ---
            var leftCol = new VisualElement("div");
            leftCol.AddToClassList("se-left-col");

            var canvasWrap = new VisualElement("div");
            canvasWrap.AddToClassList("se-canvas-viewport");
            canvasWrap.SetAttribute("id", "se-canvas-viewport");

            if (string.IsNullOrEmpty(proj.ImageUrl))
            {
                var placeholder = new Label("🖼️ Нажмите «Выбрать картинку на ПК» выше,\nчтобы открыть лист спрайтов или атлас");
                placeholder.style.customCss = "text-align:center; opacity:0.6; font-size:14px; white-space:pre-line;";
                canvasWrap.Add(placeholder);
            }
            else
            {
                // Контейнер с шахматным фоном, картинкой и слоем прямоугольников
                var stage = new VisualElement("div");
                stage.AddToClassList("se-checkerboard-stage");
                stage.SetAttribute("id", "se-stage");
                stage.style.customCss = $"width:{proj.ImageWidth}px; height:{proj.ImageHeight}px;";

                var imgEl = new VisualElement("img");
                imgEl.SetAttribute("src", $"{proj.ImageUrl}?v={DateTime.UtcNow.Ticks}");
                imgEl.SetAttribute("draggable", "false");
                imgEl.style.customCss = $"width:{proj.ImageWidth}px; height:{proj.ImageHeight}px; display:block; user-select:none; pointer-events:none;";
                stage.Add(imgEl);

                var boxesLayer = new VisualElement("div");
                boxesLayer.SetAttribute("id", "se-boxes-layer");
                boxesLayer.style.customCss = "position:absolute; inset:0;";
                stage.Add(boxesLayer);

                canvasWrap.Add(stage);
            }

            leftCol.Add(canvasWrap);

            // Панель нарезки под картинкой (Slice)
            var slicePanel = new VisualElement("div");
            slicePanel.AddToClassList("se-slice-panel");

            var sliceTitle = new Label("✂️ Авто-нарезка сетки (Slice) • Подсказка: тяните мышью по пустому месту картинки для нового прямоугольника");
            sliceTitle.style.fontSize = 12;
            sliceTitle.style.color = "#94a3b8";
            sliceTitle.style.marginBottom = 8;
            slicePanel.Add(sliceTitle);

            var sliceGrid = new VisualElement("div");
            sliceGrid.AddToClassList("se-slice-modes");

            // Режим 1: По размеру ячейки (Cell Size)
            var modeSizeBox = new VisualElement("div");
            modeSizeBox.AddToClassList("se-slice-box");
            var m1Title = new Label("Вариант 1: По размеру ячейки (px)");
            m1Title.style.fontSize = 12;
            m1Title.style.customCss = "font-weight:bold; margin-bottom:6px;";
            modeSizeBox.Add(m1Title);

            var m1Fields = new VisualElement("div");
            m1Fields.style.flexDirection = FlexDirection.Row;
            m1Fields.style.gap = 6;
            m1Fields.style.alignItems = Align.FlexEnd;
            m1Fields.Add(new IntegerField("Ширина (W)", "cellW", session.CellW));
            m1Fields.Add(new IntegerField("Высота (H)", "cellH", session.CellH));
            m1Fields.Add(new IntegerField("Отступ X", "offsetX", session.OffsetX));
            m1Fields.Add(new IntegerField("Отступ Y", "offsetY", session.OffsetY));

            var btnSliceSize = new Button("✂️ Нарезать (px)", OnSliceByCellSize);
            btnSliceSize.AddToClassList("srv-btn");
            m1Fields.Add(btnSliceSize);
            modeSizeBox.Add(m1Fields);

            // Режим 2: По количеству столбцов и строк (Grid Count)
            var modeCountBox = new VisualElement("div");
            modeCountBox.AddToClassList("se-slice-box");
            var m2Title = new Label("Вариант 2: По столбцам и строкам");
            m2Title.style.fontSize = 12;
            m2Title.style.customCss = "font-weight:bold; margin-bottom:6px;";
            modeCountBox.Add(m2Title);

            var m2Fields = new VisualElement("div");
            m2Fields.style.flexDirection = FlexDirection.Row;
            m2Fields.style.gap = 6;
            m2Fields.style.alignItems = Align.FlexEnd;
            m2Fields.Add(new IntegerField("Столбцы", "gridCols", session.GridCols));
            m2Fields.Add(new IntegerField("Строки", "gridRows", session.GridRows));

            var btnSliceGrid = new Button("✂️ Нарезать (сетка)", OnSliceByGridCount);
            btnSliceGrid.AddToClassList("srv-btn");
            m2Fields.Add(btnSliceGrid);
            modeCountBox.Add(m2Fields);

            sliceGrid.Add(modeSizeBox);
            sliceGrid.Add(modeCountBox);
            slicePanel.Add(sliceGrid);
            leftCol.Add(slicePanel);

            // --- ПРАВАЯ ЧАСТЬ: ЛИСТ СПРАЙТОВ (КАРТОЧКИ С ПРЕВЬЮ И РЫЧАГАМИ) ---
            var rightCol = new VisualElement("div");
            rightCol.AddToClassList("se-right-col");

            var listHeader = new VisualElement("div");
            listHeader.style.flexDirection = FlexDirection.Row;
            listHeader.style.justifyContent = Justify.SpaceBetween;
            listHeader.style.alignItems = Align.Center;
            listHeader.style.marginBottom = 8;

            var listTitle = new Label($"🧩 Спрайты ({proj.Sprites.Count}) • Рычаг: тяни ←/↓ (-) или →/↑ (+), Ctrl = ×0.5");
            listTitle.style.fontSize = 12;
            listTitle.style.customCss = "font-weight:bold;";

            var listBtns = new VisualElement("div");
            listBtns.style.flexDirection = FlexDirection.Row;
            listBtns.style.gap = 6;

            var addBtn = new VisualElement("button");
            addBtn.AddToClassList("srv-btn");
            addBtn.SetAttribute("id", "se-btn-add");
            addBtn.style.customCss = "font-size:12px; padding:4px 8px;";
            addBtn.text = "➕ Пустой";

            var clearBtn = new Button("🧹 Очистить", OnClearAllSprites);
            clearBtn.AddToClassList("srv-btn");
            clearBtn.style.customCss = "font-size:12px; padding:4px 8px;";

            listBtns.Add(addBtn);
            listBtns.Add(clearBtn);
            listHeader.Add(listTitle);
            listHeader.Add(listBtns);
            rightCol.Add(listHeader);

            // Контейнер карточек — заполняется и обновляется на 60 FPS через tab.js
            var cardsContainer = new VisualElement("div");
            cardsContainer.AddToClassList("se-cards-list");
            cardsContainer.SetAttribute("id", "se-cards-list");
            rightCol.Add(cardsContainer);

            workspace.Add(leftCol);
            workspace.Add(rightCol);
            root.Add(workspace);
            return root.BuildResponse();
        }
    }
}