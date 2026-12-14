using System;
using System.Collections.Generic;
using Tab_19_pet_cs.Models;

namespace Tab_19_pet_cs.Core
{
    /// <summary>
    /// Логика заточки BDO (+0..+20), ремонта ремнаборами и торговли в магазине.
    /// </summary>
    public static class EnhanceShopLogic
    {
        private static readonly Random Rng = new();

        public static LootConfig? FindLootConfig(PetRuntimeSession session, string lootId)
        {
            foreach (var item in session.Loot)
            {
                if (item.Id == lootId) return item;
            }
            return null;
        }

        public static int GetEnhanceChance(int lvl)
        {
            if (lvl < 5) return 100;
            if (lvl < 10) return 70 - (lvl - 5) * 6;
            if (lvl < 15) return 40 - (lvl - 10) * 5;
            return Math.Max(5, 15 - (lvl - 15) * 2);
        }

        public static (bool success, string msg) EnhanceTool(PetRuntimeSession session, string slotKey)
        {
            if (!session.State.Equipment.TryGetValue(slotKey, out var tool) || tool == null)
                return (false, "Инструмент не надет!");

            if (tool.Enhance >= 20)
                return (false, "Достигнут максимальный уровень +20!");

            if (tool.Durability <= 10)
                return (false, "Слишком низкая прочность! Сначала почините.");

            if (!InventoryLogic.ConsumeItem(session, "black_stone", 1))
                return (false, "Недостаточно Камней заточки (🔮)!");

            int chance = GetEnhanceChance(tool.Enhance);
            bool ok = Rng.Next(100) < chance;

            if (ok)
            {
                tool.Enhance++;
                string msg = $"✨ Успех! Усилено до +{tool.Enhance}!";
                session.Log.AddLog(msg);
                return (true, msg);
            }
            else
            {
                tool.Durability = Math.Max(0, tool.Durability - 10);
                if (tool.Enhance >= 15)
                {
                    tool.Enhance--;
                    string msg = $"💥 Неудача! Уровень снизился до +{tool.Enhance} (-10 прочн.)";
                    session.Log.AddLog(msg);
                    return (false, msg);
                }

                string failMsg = "💨 Неудача! Прочность снижена на -10.";
                session.Log.AddLog(failMsg);
                return (false, failMsg);
            }
        }

        public static bool RepairTool(PetRuntimeSession session, string slotKey)
        {
            if (!session.State.Equipment.TryGetValue(slotKey, out var tool) || tool == null)
                return false;

            int maxDur = session.Items.TryGetValue(tool.ItemId, out var cfg) ? cfg.MaxDurability : 100;
            if (tool.Durability >= maxDur) return false;

            if (!InventoryLogic.ConsumeItem(session, "repair_kit", 1))
            {
                session.Log.AddLog("⚠️ Нет Рем. наборов в рюкзаке!");
                return false;
            }

            int amount = session.Items.TryGetValue("repair_kit", out var kitCfg) ? kitCfg.RepairAmount : 40;
            tool.Durability = Math.Min(maxDur, tool.Durability + amount);
            session.Log.AddLog($"🛠️ Инструмент починен (+{amount} прочности).");
            return true;
        }

        public static bool BuyItem(PetRuntimeSession session, string itemId, int qty = 1)
        {
            if (qty <= 0 || !session.Items.TryGetValue(itemId, out var cfg)) return false;

            int totalCost = cfg.Price * qty;
            if (session.State.Gold < totalCost)
            {
                session.Log.AddLog("⚠️ Недостаточно золота!");
                return false;
            }

            if (!cfg.Stackable)
            {
                int free = 0;
                foreach (var cell in session.BagGrid.Cells)
                {
                    if (cell.CanInteract && cell.IsEmpty) free++;
                }
                if (free < qty)
                {
                    session.Log.AddLog("⚠️ Недостаточно свободных ячеек в рюкзаке!");
                    return false;
                }
            }

            if (!InventoryLogic.AddItem(session, itemId, qty, durability: cfg.MaxDurability))
                return false;

            session.State.Gold -= totalCost;
            session.Log.AddLog($"🛒 Куплено: {cfg.Name} x{qty} (-{totalCost} 💰)");
            return true;
        }

        public static int GetCellSellUnitPrice(PetRuntimeSession session, ItemStack stack)
        {
            if (stack.LootId != null)
            {
                var lCfg = FindLootConfig(session, stack.LootId);
                if (lCfg == null || lCfg.Sellable == false || lCfg.Price <= 0) return 0;
                return lCfg.Price;
            }

            if (session.Items.TryGetValue(stack.ItemId, out var iCfg))
            {
                if (iCfg.Sellable == false || iCfg.Price <= 0) return 0;
                return iCfg.Price / 2;
            }

            return 0;
        }

        public static void SellBagSlot(PetRuntimeSession session, int bagIdx, int sellQty = 1)
        {
            var cell = session.BagGrid.GetCell(bagIdx);
            if (cell == null || !cell.CanInteract || cell.Item == null) return;

            int unitPrice = GetCellSellUnitPrice(session, cell.Item);
            if (unitPrice <= 0) return;

            int actualQty = Math.Min(sellQty, cell.Item.Count);
            int earned = unitPrice * actualQty;

            InventoryLogic.RemoveAt(session, bagIdx, actualQty);
            session.State.Gold += earned;
            session.Log.AddLog($"💰 Продано ({actualQty} шт.) за +{earned} 💰");
        }

        public static void SellAllLoot(PetRuntimeSession session)
        {
            int totalEarned = 0;
            for (int i = 0; i < session.BagGrid.Cells.Length; i++)
            {
                var cell = session.BagGrid.Cells[i];
                if (!cell.CanInteract || cell.Item == null || cell.Item.LootId == null) continue;

                int unitPrice = GetCellSellUnitPrice(session, cell.Item);
                if (unitPrice <= 0) continue;

                totalEarned += unitPrice * cell.Item.Count;
                cell.Item = null;
            }

            if (totalEarned > 0)
            {
                session.State.Gold += totalEarned;
                session.Log.AddLog($"💰 Вся добыча продана за +{totalEarned} 💰");
            }
        }
    }
}
