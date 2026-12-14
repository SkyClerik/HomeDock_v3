using System;
using System.Collections.Generic;
using System.Text.Json;
using HomeDockUi;
using Tab_19_pet_cs.Core;
using Tab_19_pet_cs.Models;

namespace Tab_19_pet_cs.UiWidgets
{
    public class InventoryGridWidget : VisualElement
    {
        public InventoryGridWidget(PetRuntimeSession session, string imgBase, int iconSize = 42) : base("div")
        {
            AddToClassList("pet-bag-grid");
            SetAttribute("data-grid-container", "bag");

            foreach (var cell in session.BagGrid.Cells)
            {
                Add(BuildBagCellElement(session, cell, imgBase, iconSize));
            }
        }

        private VisualElement BuildBagCellElement(PetRuntimeSession session, InventoryCell cell, string imgBase, int iconSize)
        {
            var cellEl = new VisualElement("div");
            cellEl.AddToClassList("pet-bag-cell");
            cellEl.SetAttribute("data-grid", "bag");
            cellEl.SetAttribute("data-index", cell.Index.ToString());
            cellEl.SetAttribute("data-row", cell.Row.ToString());
            cellEl.SetAttribute("data-col", cell.Col.ToString());
            cellEl.SetAttribute("data-state", cell.State.ToString().ToLowerInvariant());

            if (cell.State == CellState.Locked)
            {
                cellEl.AddToClassList("locked");
                cellEl.SetAttribute("title", "Ячейка заблокирована (ПКМ — разблокировать)");
                var lockIcon = new Label("🔒");
                lockIcon.style.fontSize = 18;
                lockIcon.style.customCss = "opacity:0.45; pointer-events:none;";
                cellEl.Add(lockIcon);
                return cellEl;
            }

            if (cell.IsEmpty || cell.Item == null)
            {
                cellEl.AddToClassList("empty");
                cellEl.SetAttribute("title", $"Пустая ячейка [{cell.Row + 1}:{cell.Col + 1}] (ПКМ — заблокировать)");
                return cellEl;
            }

            var item = cell.Item;
            cellEl.SetAttribute("draggable", "true");
            cellEl.AddToClassList(GetRarityClass(session, item));

            string imgFile;
            string fallbackEmoji;
            string tip;
            string? tierText = null;
            string? enhText = null;
            bool isStackable = false;
            string? slotType = null;

            if (item.LootId != null)
            {
                var lCfg = EnhanceShopLogic.FindLootConfig(session, item.LootId);
                imgFile = $"loot_{item.LootId}.webp";
                fallbackEmoji = lCfg?.Icon ?? "🐟";
                tierText = lCfg != null ? $"T{lCfg.Tier}" : null;
                tip = lCfg != null ? $"{lCfg.Name} [Тир {lCfg.Tier}] ({lCfg.Price}💰)" : item.LootId;
                isStackable = true;
            }
            else
            {
                session.Items.TryGetValue(item.ItemId, out var iCfg);
                imgFile = $"item_{item.ItemId}.webp";
                fallbackEmoji = iCfg?.Icon ?? "📦";
                tip = iCfg?.Name ?? item.ItemId;
                isStackable = iCfg?.Stackable ?? false;
                slotType = iCfg?.Slot;

                if (iCfg != null && iCfg.Tier > 0) tierText = $"T{iCfg.Tier}";
                if (iCfg?.Type == "tool")
                {
                    enhText = $"+{item.Enhance}";
                    tip += $" +{item.Enhance} (Прочн: {item.Durability}/{iCfg.MaxDurability})";
                }
            }

            cellEl.SetAttribute("title", tip);
            cellEl.SetAttribute("data-drag-icon", imgBase + imgFile);
            cellEl.SetAttribute("data-drag-emoji", fallbackEmoji);
            if (!string.IsNullOrEmpty(slotType)) cellEl.SetAttribute("data-item-slot", slotType);
            cellEl.SetAttribute("data-inspector", BuildInspectorJson(session, item, imgBase, false, cell.Index));

            if (!string.IsNullOrEmpty(tierText))
            {
                var tierBadge = new Label(tierText);
                tierBadge.AddToClassList("pet-cell-tier");
                cellEl.Add(tierBadge);
            }
            if (isStackable && item.Count >= 2)
            {
                var cntBadge = new Label($"x{item.Count}");
                cntBadge.AddToClassList("pet-cell-count");
                cellEl.Add(cntBadge);
            }
            if (!string.IsNullOrEmpty(enhText))
            {
                var enhBadge = new Label(enhText);
                enhBadge.AddToClassList("pet-cell-enh");
                cellEl.Add(enhBadge);
            }

            cellEl.Add(BuildIconElement(imgBase + imgFile, fallbackEmoji, iconSize));
            return cellEl;
        }
        public static VisualElement BuildIconElement(string imgUrl, string fallbackEmoji, int sizePx)
        {
            var wrap = new VisualElement("span");
            wrap.style.customCss = $"display:inline-flex; align-items:center; justify-content:center; width:{sizePx}px; height:{sizePx}px; pointer-events:none; flex-shrink:0;";

            var img = new VisualElement("img");
            img.SetAttribute("src", imgUrl);
            img.SetAttribute("referrerpolicy", "no-referrer");
            img.SetAttribute("onerror", "this.style.display='none'; this.nextElementSibling.style.display='inline';");
            img.style.customCss = $"width:{sizePx}px; height:{sizePx}px; object-fit:contain; pointer-events:none;";

            var fb = new Label(fallbackEmoji);
            fb.style.fontSize = (int)(sizePx * 0.65);
            fb.style.customCss = "display:none; line-height:1; pointer-events:none;";

            wrap.Add(img);
            wrap.Add(fb);
            return wrap;
        }

        public static string GetRarityClass(PetRuntimeSession session, ItemStack slot)
        {
            if (slot.LootId != null)
            {
                var lCfg = EnhanceShopLogic.FindLootConfig(session, slot.LootId);
                if (lCfg == null) return "rarity-common";
                if (lCfg.Tier >= 4) return "rarity-relic";
                if (lCfg.Tier == 3) return "rarity-rare";
                if (lCfg.Tier == 2) return "rarity-uncommon";
                return lCfg.Price <= 10 ? "rarity-trash" : "rarity-common";
            }
            if (session.Items.TryGetValue(slot.ItemId, out var iCfg))
            {
                if (!string.IsNullOrEmpty(iCfg.Rarity)) return "rarity-" + iCfg.Rarity;
                if (iCfg.Type == "enhance_stone") return "rarity-rare";
                if (iCfg.Type == "repair") return "rarity-uncommon";
            }
            return "rarity-common";
        }

        public static string BuildInspectorJson(PetRuntimeSession session, ItemStack item, string imgBase, bool isEquipped, int cellIndex = -1, string slotKey = "")
        {
            var stats = new List<object>();
            var actions = new List<object>();
            string name, iconUrl, emoji, typeLabel, desc;
            string rarityClass = GetRarityClass(session, item);

            if (item.LootId != null)
            {
                var lCfg = EnhanceShopLogic.FindLootConfig(session, item.LootId);
                name = lCfg?.Name ?? item.LootId;
                iconUrl = imgBase + $"loot_{item.LootId}.webp";
                emoji = lCfg?.Icon ?? "🐟";
                typeLabel = "Добыча • " + (lCfg?.RarityName ?? "Обычная");
                desc = "Можно продать в Торговой лавке за золото.";
                stats.Add(new { label = "Тир", value = "T" + (lCfg?.Tier ?? 1) });
                stats.Add(new { label = "Количество", value = item.Count + " шт." });
                stats.Add(new { label = "Цена продажи", value = (lCfg?.Price ?? 5) + " 💰 / шт." });
            }
            else
            {
                session.Items.TryGetValue(item.ItemId, out var cfg);
                iconUrl = imgBase + $"item_{item.ItemId}.webp";
                emoji = cfg?.Icon ?? "📦";
                desc = cfg?.Desc ?? "";

                if (cfg?.Type == "tool")
                {
                    name = $"{cfg.Name} +{item.Enhance}";
                    typeLabel = "Ремесленный инструмент";
                    int maxDur = cfg.MaxDurability > 0 ? cfg.MaxDurability : 100;
                    double speed = Math.Max(10.0, Math.Round(cfg.BaseSpeedSec - item.Enhance * 1.5, 1));
                    stats.Add(new { label = "Усиление", value = $"+{item.Enhance} / +20" });
                    stats.Add(new { label = "Прочность", value = $"{item.Durability} / {maxDur}" });
                    stats.Add(new { label = "Скорость цикла", value = $"{speed} сек." });
                    stats.Add(new { label = "Бонус удачи", value = $"+{item.Enhance * 5}%" });
                    stats.Add(new { label = "Статус", value = isEquipped ? "⚔️ Экипировано" : "🎒 В рюкзаке" });

                    if (isEquipped)
                    {
                        actions.Add(new { label = "🔨 Заточить (BDO)", action = "OnOpenEnhance", payload = new { slotKey } });
                        actions.Add(new { label = "🛠️ Починить ремнабором", action = "OnRunRepair", payload = new { slotKey } });
                        actions.Add(new { label = "🎒 Снять в рюкзак", action = "OnUnequipSlot", payload = new { slotKey } });
                    }
                    else
                    {
                        actions.Add(new { label = "⚔️ Надеть инструмент", action = "OnEquipBagCell", payload = new { index = cellIndex } });
                    }
                }
                else
                {
                    name = cfg?.Name ?? item.ItemId;
                    typeLabel = FillMiscInspector(session, item, cfg, isEquipped, cellIndex, stats, actions);
                }
            }

            if (!isEquipped && cellIndex >= 0)
            {
                if (item.Count > 1)
                    actions.Add(new { label = "✂️ Разделить стак пополам", action = "OnSplitBagCell", payload = new { index = cellIndex } });
                actions.Add(new { label = "🗑️ Выбросить", danger = true, action = "OnDropBagCell", payload = new { index = cellIndex } });
            }

            return JsonSerializer.Serialize(new { name, iconUrl, emoji, rarityClass, typeLabel, stats, desc, actions });
        }

        private static string FillMiscInspector(PetRuntimeSession session, ItemStack item, ItemConfig? cfg, bool isEquipped, int cellIndex, List<object> stats, List<object> actions)
        {
            if (item.Count > 1) stats.Add(new { label = "В наличии", value = $"{item.Count} шт." });
            if (cfg?.RepairAmount > 0) stats.Add(new { label = "Восстановление", value = $"+{cfg.RepairAmount} прочн." });
            if (cfg?.EnergyRestore > 0) stats.Add(new { label = "Восст. энергии", value = $"+{cfg.EnergyRestore}%" });
            if (cfg?.Price > 0) stats.Add(new { label = "Цена продажи", value = $"{cfg.Price / 2} 💰" });

            if (!isEquipped)
            {
                if (cfg?.Type == "food")
                    actions.Add(new { label = $"🥧 Съесть (+{cfg.EnergyRestore}% энергии)", action = "OnUseFoodCell", payload = new { index = cellIndex } });
                else if (cfg?.Type == "repair")
                {
                    foreach (var kv in session.State.Equipment)
                        if (kv.Value != null)
                            actions.Add(new { label = $"🛠️ Починить слот: {kv.Key}", action = "OnRunRepair", payload = new { slotKey = kv.Key } });
                }
                else if (cfg?.Type == "enhance_stone")
                {
                    foreach (var kv in session.State.Equipment)
                        if (kv.Value != null)
                        {
                            actions.Add(new { label = "🔨 Открыть окно заточки", action = "OnOpenEnhance", payload = new { slotKey = kv.Key } });
                            break;
                        }
                }
            }

            if (cfg?.Type == "enhance_stone") return "Материал усиления";
            if (cfg?.Type == "repair") return "Ремонтный комплект";
            if (cfg?.Type == "food") return "Провизия";
            return "Предмет";
        }
    }
}
