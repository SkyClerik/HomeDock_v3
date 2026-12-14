using System.Collections.Generic;
using HomeDockUi;
using Tab_19_pet_cs.Core;
using Tab_19_pet_cs.UiWidgets;
using System.Linq;
using HomeDockGlobal;

namespace Tab_19_pet_cs.Views
{
    /// <summary>
    /// Экран «Экипировка и Рюкзак»: кукла персонажа с 5 слотами, окно заточки BDO и матрица рюкзака.
    /// </summary>
    public static class ViewGearInv
    {
        private static readonly (string Key, string Name, string Icon)[] SlotsMeta = new[]
        {
            ("rod", "Удочка", "🎣"),
            ("pickaxe", "Кирка", "⛏️"),
            ("axe", "Топор", "🪓"),
            ("sickle", "Серп", "🌿"),
            ("shovel", "Лопата", "🪏")
        };

        public static VisualElement Render(PetRuntimeSession session, PetGameModule module, string imgBase)
        {
            var s = session.State;
            var layout = new VisualElement("div");
            layout.AddToClassList("pet-bdo-layout");

            // === ЛЕВАЯ КОЛОНКА: КУКЛА ПЕРСОНАЖА + ОКНО ЗАТОЧКИ BDO ===
            var leftCol = new VisualElement("div");

            var stage = new VisualElement("div");
            stage.AddToClassList("pet-doll-stage");
            string locBgUrl = $"{imgBase}loc_{s.ActiveLocation}.webp";
            stage.style.customCss = $"background-image: linear-gradient(rgba(15,18,26,0.25), rgba(15,18,26,0.45)), url('{locBgUrl}'); background-size: cover; background-position: center;";

            var dollImg = new VisualElement("img");
            dollImg.AddToClassList("pet-doll-bg");
            dollImg.SetAttribute("src", AssistImages.GetAssistByKey(s.CurrentArt));
            dollImg.SetAttribute("onerror", $"this.onerror=null; this.src='{AssistImages.GetAssist(AssistEmotion.Default)}';");
            dollImg.style.customCss = "opacity: 1;";
            stage.Add(dollImg);

            foreach (var (key, name, icon) in SlotsMeta)
            {
                s.Equipment.TryGetValue(key, out var eq);
                bool isSelected = session.EnhanceSlot == key;

                var slotEl = new VisualElement("div");
                slotEl.AddToClassList("pet-equip-slot");
                slotEl.AddToClassList($"slot-pos-{key}");
                slotEl.SetAttribute("data-grid", "equip");
                slotEl.SetAttribute("data-slot-key", key);
                slotEl.SetAttribute("data-slot-type", key);

                if (isSelected)
                    slotEl.style.customCss = "border-color:#a855f7; box-shadow:0 0 12px rgba(168,85,247,0.6);";

                if (eq == null)
                {
                    slotEl.SetAttribute("title", $"Пустой слот: {name}");
                    var emptyIcon = new Label(icon);
                    emptyIcon.style.fontSize = 20;
                    emptyIcon.style.customCss = "opacity:0.3; pointer-events:none;";

                    var lbl = new Label(name);
                    lbl.AddToClassList("slot-label");

                    slotEl.Add(emptyIcon);
                    slotEl.Add(lbl);
                }
                else
                {
                    session.Items.TryGetValue(eq.ItemId, out var cfg);
                    string itemName = cfg?.Name ?? name;
                    string itemImg = $"{imgBase}item_{eq.ItemId}.webp";

                    slotEl.SetAttribute("draggable", "true");
                    slotEl.SetAttribute("data-drag-icon", itemImg);
                    slotEl.SetAttribute("data-drag-emoji", cfg?.Icon ?? icon);
                    slotEl.SetAttribute("data-item-slot", key);
                    slotEl.SetAttribute("title", $"{itemName} +{eq.Enhance} (Прочн: {eq.Durability}/100). ПКМ — меню");
                    slotEl.SetAttribute("data-inspector", InventoryGridWidget.BuildInspectorJson(session, eq, imgBase, isEquipped: true, slotKey: key));

                    var lvlBadge = new Label($"+{eq.Enhance}");
                    lvlBadge.AddToClassList("slot-lvl");

                    var durLbl = new Label($"{eq.Durability}%");
                    durLbl.AddToClassList("slot-label");

                    slotEl.Add(lvlBadge);
                    slotEl.Add(InventoryGridWidget.BuildIconElement(itemImg, cfg?.Icon ?? icon, 38));
                    slotEl.Add(durLbl);
                }

                stage.Add(slotEl);
            }

            leftCol.Add(stage);

            // Окно заточки BDO (если выбран слот)
            if (!string.IsNullOrEmpty(session.EnhanceSlot) &&
                s.Equipment.TryGetValue(session.EnhanceSlot, out var enhTool) && enhTool != null)
            {
                session.Items.TryGetValue(enhTool.ItemId, out var cfg);
                int enh = enhTool.Enhance;
                int stones = InventoryLogic.CountItem(session, "black_stone");
                int kits = InventoryLogic.CountItem(session, "repair_kit");
                int chance = EnhanceShopLogic.GetEnhanceChance(enh);

                var enhBox = new VisualElement("div");
                enhBox.AddToClassList("pet-enhance-box");

                var topBar = new VisualElement("div");
                topBar.style.flexDirection = FlexDirection.Row;
                topBar.style.justifyContent = Justify.SpaceBetween;
                topBar.style.alignItems = Align.Center;

                var enhTitle = new Label($"🔨 Усиление: {cfg?.Name ?? enhTool.ItemId} (+{enh})");
                enhTitle.style.customCss = "font-weight:bold;";
                var closeBtn = new Button("✕", module.ActionCloseEnhance);
                closeBtn.AddToClassList("srv-btn");
                closeBtn.style.customCss = "padding:2px 8px;";

                topBar.Add(enhTitle);
                topBar.Add(closeBtn);
                enhBox.Add(topBar);

                var chanceLbl = new Label($"Шанс успеха: {(enh >= 20 ? "МАКС" : chance + "%")}");
                chanceLbl.style.fontSize = 13;
                chanceLbl.style.marginTop = 8;
                chanceLbl.style.color = "#facc15";
                chanceLbl.style.customCss = "text-align:center; font-weight:bold;";
                enhBox.Add(chanceLbl);

                if (enh >= 15)
                {
                    var warn = new Label("⚠️ После +15 неудача снижает уровень на -1!");
                    warn.style.fontSize = 11;
                    warn.style.color = "#f87171";
                    warn.style.customCss = "text-align:center; margin-top:2px;";
                    enhBox.Add(warn);
                }

                var actRow = new VisualElement("div");
                actRow.style.flexDirection = FlexDirection.Row;
                actRow.style.justifyContent = Justify.Center;
                actRow.style.gap = 8;
                actRow.style.marginTop = 10;

                var btnEnh = new Button($"⚡ Точить ({stones} 🔮)", module.ActionRunEnhance);
                btnEnh.AddToClassList("srv-btn");
                if (enh >= 20) btnEnh.SetAttribute("disabled", "true");

                var btnRep = new Button($"🛠️ Чинить ({kits} 🛠️)", module.ActionRunRepair);
                btnRep.AddToClassList("srv-btn");

                actRow.Add(btnEnh);
                actRow.Add(btnRep);
                enhBox.Add(actRow);

                if (!string.IsNullOrEmpty(session.EnhanceBannerMsg))
                {
                    var banner = new Label(session.EnhanceBannerMsg);
                    banner.style.fontSize = 12;
                    banner.style.marginTop = 8;
                    banner.style.padding = 6;
                    banner.style.borderRadius = 6;
                    banner.style.backgroundColor = session.EnhanceBannerOk ? "rgba(34,197,94,0.2)" : "rgba(239,68,68,0.2)";
                    banner.style.color = session.EnhanceBannerOk ? "#4ade80" : "#f87171";
                    banner.style.customCss = "font-weight:bold; text-align:center;";
                    enhBox.Add(banner);
                }

                leftCol.Add(enhBox);
            }

            // === ПРАВАЯ КОЛОНКА: ИНВЕНТАРЬ (МАТРИЦА ЯЧЕЕК) ===
            var rightPanel = new VisualElement("div");
            rightPanel.AddToClassList("pet-panel");

            var bagHeader = new VisualElement("div");
            bagHeader.style.flexDirection = FlexDirection.Row;
            bagHeader.style.justifyContent = Justify.SpaceBetween;
            bagHeader.style.alignItems = Align.Center;

            var bagTitle = new Label($"🎒 Инвентарь ({session.BagGrid.Cells.Length} слота)");
            bagTitle.style.fontSize = 16;
            bagTitle.style.customCss = "font-weight:bold;";

            var hint = new Label("ЛКМ: перетащить • ПКМ: меню / блокировка ячейки");
            hint.style.fontSize = 11;
            hint.style.customCss = "opacity:0.75;";

            bagHeader.Add(bagTitle);
            bagHeader.Add(hint);
            rightPanel.Add(bagHeader);

            // Вставляем наш готовый C#-виджет сетки!
            rightPanel.Add(new InventoryGridWidget(session, imgBase, iconSize: 44));

            // Зона корзины
            var trashZone = new VisualElement("div");
            trashZone.AddToClassList("pet-trash-drop");
            trashZone.SetAttribute("data-grid", "trash");
            trashZone.text = "🗑️ Перетащите предмет сюда, чтобы выбросить";
            rightPanel.Add(trashZone);

            layout.Add(leftCol);
            layout.Add(rightPanel);
            return layout;
        }
    }
}
