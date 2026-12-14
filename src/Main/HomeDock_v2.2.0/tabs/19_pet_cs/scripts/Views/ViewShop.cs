using System;
using System.Collections.Generic;
using System.Text.Json;
using HomeDockUi;
using Tab_19_pet_cs.Core;
using Tab_19_pet_cs.UiWidgets;

namespace Tab_19_pet_cs.Views
{
    public static class ViewShop
    {
        public static VisualElement Render(PetRuntimeSession session, PetGameModule module, string imgBase)
        {
            int gold = session.State.Gold;
            var split = new VisualElement("div");
            split.AddToClassList("pet-shop-split");

            // === ЛЕВАЯ КОЛОНКА: ПОКУПКА ===
            var buyPanel = new VisualElement("div");
            buyPanel.AddToClassList("pet-panel");

            var buyTop = new VisualElement("div");
            buyTop.style.flexDirection = FlexDirection.Row;
            buyTop.style.justifyContent = Justify.SpaceBetween;
            buyTop.style.alignItems = Align.Center;
            buyTop.style.marginBottom = 12;

            var buyTitle = new Label("🛒 Товары торговца");
            buyTitle.style.fontSize = 16;
            buyTitle.style.customCss = "font-weight:bold;";

            var goldLbl = new Label($"Баланс: {gold} 💰");
            goldLbl.style.color = "#facc15";
            goldLbl.style.customCss = "font-weight:bold;";

            buyTop.Add(buyTitle);
            buyTop.Add(goldLbl);
            buyPanel.Add(buyTop);

            var buyList = new VisualElement("div");
            buyList.style.flexDirection = FlexDirection.Column;
            buyList.style.gap = 8;

            int freeSlots = 0;
            foreach (var c in session.BagGrid.Cells)
            {
                if (c.CanInteract && c.IsEmpty) freeSlots++;
            }

            foreach (var item in session.Items.Values)
            {
                int inBag = InventoryLogic.CountItem(session, item.Id);
                var row = new VisualElement("div");
                row.style.flexDirection = FlexDirection.Row;
                row.style.justifyContent = Justify.SpaceBetween;
                row.style.alignItems = Align.Center;
                row.style.gap = 10;
                row.style.padding = 10;
                row.style.borderRadius = 8;
                row.style.backgroundColor = "rgba(0,0,0,0.28)";
                row.style.border = "1px solid rgba(255,255,255,0.1)";

                var leftInfo = new VisualElement("div");
                leftInfo.style.flexDirection = FlexDirection.Row;
                leftInfo.style.alignItems = Align.Center;
                leftInfo.style.gap = 10;

                leftInfo.Add(InventoryGridWidget.BuildIconElement($"{imgBase}item_{item.Id}.webp", item.Icon, 42));

                var textCol = new VisualElement("div");
                var titleLbl = new Label($"{item.Name} (в сумке: {inBag})");
                titleLbl.style.fontSize = 13;
                titleLbl.style.customCss = "font-weight:600;";

                var subLbl = new Label($"{item.Desc} • Цена: {item.Price} 💰");
                subLbl.style.fontSize = 11;
                subLbl.style.customCss = "opacity:0.75;";

                textCol.Add(titleLbl);
                textCol.Add(subLbl);
                leftInfo.Add(textCol);

                var btns = new VisualElement("div");
                btns.style.flexDirection = FlexDirection.Row;
                btns.style.gap = 4;

                foreach (int qty in new[] { 1, 10 })
                {
                    if (!item.Stackable && qty > 1) continue;
                    int cost = item.Price * qty;
                    bool canBuy = gold >= cost && (item.Stackable || freeSlots >= qty);

                    var b = new Button($"🛒 x{qty}", module.ActionBuyItem, JsonSerializer.Serialize(new { itemId = item.Id, qty }));
                    b.AddToClassList("srv-btn");
                    b.style.customCss = "white-space:nowrap; font-size:12px; padding:5px 8px;";
                    if (!canBuy) b.SetAttribute("disabled", "true");
                    btns.Add(b);
                }

                row.Add(leftInfo);
                row.Add(btns);
                buyList.Add(row);
            }

            buyPanel.Add(buyList);

            // === ПРАВАЯ КОЛОНКА: ПРОДАЖА ===
            var sellPanel = new VisualElement("div");
            sellPanel.AddToClassList("pet-panel");

            int totalLootValue = 0;
            int totalLootCount = 0;
            var sellRows = new List<VisualElement>();

            foreach (var cell in session.BagGrid.Cells)
            {
                if (!cell.CanInteract || cell.Item == null) continue;
                var slot = cell.Item;
                int unitPrice = EnhanceShopLogic.GetCellSellUnitPrice(session, slot);
                if (unitPrice <= 0) continue;

                string name;
                string emoji;
                string imgFile;

                if (slot.LootId != null)
                {
                    var lCfg = EnhanceShopLogic.FindLootConfig(session, slot.LootId);
                    name = $"{lCfg?.Name ?? slot.LootId} [T{lCfg?.Tier ?? 1}]";
                    emoji = lCfg?.Icon ?? "🐟";
                    imgFile = $"loot_{slot.LootId}.webp";
                    totalLootValue += unitPrice * slot.Count;
                    totalLootCount += slot.Count;
                }
                else
                {
                    session.Items.TryGetValue(slot.ItemId, out var iCfg);
                    name = (iCfg?.Name ?? slot.ItemId) + (iCfg?.Type == "tool" ? $" +{slot.Enhance}" : "");
                    emoji = iCfg?.Icon ?? "📦";
                    imgFile = $"item_{slot.ItemId}.webp";
                }

                var row = new VisualElement("div");
                row.style.flexDirection = FlexDirection.Row;
                row.style.justifyContent = Justify.SpaceBetween;
                row.style.alignItems = Align.Center;
                row.style.gap = 8;
                row.style.padding = 8;
                row.style.borderRadius = 8;
                row.style.backgroundColor = "rgba(0,0,0,0.28)";
                row.style.border = "1px solid rgba(255,255,255,0.1)";

                var left = new VisualElement("div");
                left.style.flexDirection = FlexDirection.Row;
                left.style.alignItems = Align.Center;
                left.style.gap = 8;

                left.Add(InventoryGridWidget.BuildIconElement($"{imgBase}{imgFile}", emoji, 40));

                var tCol = new VisualElement("div");
                string badge = slot.Count > 1 ? $" x{slot.Count}" : "";
                var nLbl = new Label($"{name}{badge}");
                nLbl.style.fontSize = 13;
                nLbl.style.customCss = "font-weight:600;";

                var pLbl = new Label($"Цена за 1 шт.: {unitPrice} 💰");
                pLbl.style.fontSize = 11;
                pLbl.style.customCss = "opacity:0.7;";

                tCol.Add(nLbl);
                tCol.Add(pLbl);
                left.Add(tCol);

                var actBtns = new VisualElement("div");
                actBtns.style.flexDirection = FlexDirection.Row;
                actBtns.style.gap = 4;

                var btnOne = new Button("💰 x1", module.ActionSellSlot, JsonSerializer.Serialize(new { index = cell.Index, qty = 1 }));
                btnOne.AddToClassList("srv-btn");
                btnOne.style.customCss = "font-size:12px; padding:5px 8px;";
                actBtns.Add(btnOne);

                if (slot.Count > 1)
                {
                    var btnAll = new Button($"Все (+{unitPrice * slot.Count})", module.ActionSellSlot, JsonSerializer.Serialize(new { index = cell.Index, qty = slot.Count }));
                    btnAll.AddToClassList("srv-btn");
                    btnAll.style.customCss = "font-size:12px; padding:5px 8px;";
                    actBtns.Add(btnAll);
                }

                row.Add(left);
                row.Add(actBtns);
                sellRows.Add(row);
            }

            var sellTop = new VisualElement("div");
            sellTop.style.flexDirection = FlexDirection.Row;
            sellTop.style.justifyContent = Justify.SpaceBetween;
            sellTop.style.alignItems = Align.Center;
            sellTop.style.gap = 8;
            sellTop.style.marginBottom = 12;

            var sellTitle = new Label("💰 Ваши предметы на продажу");
            sellTitle.style.fontSize = 16;
            sellTitle.style.customCss = "font-weight:bold;";

            var sellAllBtn = new Button($"💰 Продать всю добычу (+{totalLootValue})", module.ActionSellAllLoot);
            sellAllBtn.AddToClassList("srv-btn");
            if (totalLootCount <= 0) sellAllBtn.SetAttribute("disabled", "true");

            sellTop.Add(sellTitle);
            sellTop.Add(sellAllBtn);
            sellPanel.Add(sellTop);

            var sellList = new VisualElement("div");
            sellList.style.flexDirection = FlexDirection.Column;
            sellList.style.gap = 8;

            if (sellRows.Count == 0)
            {
                var emptyLbl = new Label("В рюкзаке нет предметов для продажи");
                emptyLbl.style.fontSize = 13;
                emptyLbl.style.padding = 24;
                emptyLbl.style.customCss = "text-align:center; opacity:0.6;";
                sellList.Add(emptyLbl);
            }
            else
            {
                foreach (var r in sellRows) sellList.Add(r);
            }

            sellPanel.Add(sellList);

            split.Add(buyPanel);
            split.Add(sellPanel);
            return split;
        }
    }
}