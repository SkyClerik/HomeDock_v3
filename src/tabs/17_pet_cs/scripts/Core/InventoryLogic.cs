using System;
using System.Collections.Generic;
using Tab_19_pet_cs.Models;

namespace Tab_19_pet_cs.Core
{
    /// <summary>
    /// Логика работы с матрицей инвентаря (стаки, перенос, деление, экипировка, блокировка ячеек).
    /// Написана без System.Linq для 100% совместимости с серверным компилятором.
    /// </summary>
    public static class InventoryLogic
    {
        public static int CountItem(PetRuntimeSession session, string itemId)
        {
            int total = 0;
            foreach (var cell in session.BagGrid.Cells)
            {
                if (cell.Item != null && cell.Item.LootId == null && cell.Item.ItemId == itemId)
                    total += cell.Item.Count;
            }
            return total;
        }

        public static bool HasFreeSpace(PetRuntimeSession session, string itemId, bool isLoot = false)
        {
            bool stackable = isLoot || (session.Items.TryGetValue(itemId, out var cfg) && cfg.Stackable);
            if (stackable)
            {
                foreach (var cell in session.BagGrid.Cells)
                {
                    if (cell.CanInteract && cell.Item != null && cell.Item.ItemId == itemId)
                        return true;
                }
            }

            foreach (var cell in session.BagGrid.Cells)
            {
                if (cell.CanInteract && cell.IsEmpty)
                    return true;
            }
            return false;
        }

        private static InventoryCell? FindFirstEmptyCell(PetRuntimeSession session)
        {
            foreach (var cell in session.BagGrid.Cells)
            {
                if (cell.CanInteract && cell.IsEmpty)
                    return cell;
            }
            return null;
        }

        public static bool AddItem(PetRuntimeSession session, string itemId, int count = 1, string? lootId = null, int enhance = 0, int durability = 100)
        {
            if (count <= 0) return true;
            bool isLoot = !string.IsNullOrEmpty(lootId);
            bool stackable = isLoot || (session.Items.TryGetValue(itemId, out var cfg) && cfg.Stackable);

            if (stackable)
            {
                foreach (var cell in session.BagGrid.Cells)
                {
                    if (cell.CanInteract && cell.Item != null &&
                        cell.Item.ItemId == itemId && cell.Item.LootId == lootId)
                    {
                        cell.Item.Count += count;
                        return true;
                    }
                }
            }

            int remaining = count;
            while (remaining > 0)
            {
                var emptyCell = FindFirstEmptyCell(session);
                if (emptyCell == null) return false;

                int putCount = stackable ? remaining : 1;
                emptyCell.Item = new ItemStack
                {
                    ItemId = itemId,
                    LootId = lootId,
                    Count = putCount,
                    Enhance = enhance,
                    Durability = durability
                };
                remaining -= putCount;
            }

            return true;
        }

        public static bool RemoveAt(PetRuntimeSession session, int index, int count = 1)
        {
            var cell = session.BagGrid.GetCell(index);
            if (cell == null || !cell.CanInteract || cell.Item == null) return false;

            cell.Item.Count -= count;
            if (cell.Item.Count <= 0)
                cell.Item = null;

            return true;
        }

        public static bool ConsumeItem(PetRuntimeSession session, string itemId, int count = 1)
        {
            if (CountItem(session, itemId) < count) return false;

            int left = count;
            foreach (var cell in session.BagGrid.Cells)
            {
                if (!cell.CanInteract || cell.Item == null || cell.Item.LootId != null || cell.Item.ItemId != itemId)
                    continue;

                int take = Math.Min(left, cell.Item.Count);
                cell.Item.Count -= take;
                left -= take;
                if (cell.Item.Count <= 0) cell.Item = null;
                if (left <= 0) break;
            }
            return true;
        }

        public static void MoveOrSwap(PetRuntimeSession session, int fromIdx, int toIdx)
        {
            if (fromIdx == toIdx) return;
            var fromCell = session.BagGrid.GetCell(fromIdx);
            var toCell = session.BagGrid.GetCell(toIdx);

            if (fromCell == null || toCell == null || !fromCell.CanInteract || !toCell.CanInteract)
                return;
            if (fromCell.Item == null) return;

            if (toCell.Item != null &&
                toCell.Item.ItemId == fromCell.Item.ItemId &&
                toCell.Item.LootId == fromCell.Item.LootId)
            {
                bool isLoot = toCell.Item.LootId != null;
                bool stackable = isLoot || (session.Items.TryGetValue(toCell.Item.ItemId, out var cfg) && cfg.Stackable);
                if (stackable)
                {
                    toCell.Item.Count += fromCell.Item.Count;
                    fromCell.Item = null;
                    return;
                }
            }

            var temp = toCell.Item;
            toCell.Item = fromCell.Item;
            fromCell.Item = temp;
        }

        public static void SplitStack(PetRuntimeSession session, int index)
        {
            var cell = session.BagGrid.GetCell(index);
            if (cell == null || !cell.CanInteract || cell.Item == null || cell.Item.Count < 2)
                return;

            var emptyCell = FindFirstEmptyCell(session);
            if (emptyCell == null)
            {
                session.Log.AddLog("⚠️ Нет свободной ячейки для разделения стака.");
                return;
            }

            int half = cell.Item.Count / 2;
            cell.Item.Count -= half;

            var splitPart = cell.Item.Clone();
            splitPart.Count = half;
            emptyCell.Item = splitPart;
        }

        public static bool EquipFromBag(PetRuntimeSession session, int bagIdx, string? targetSlotKey = null)
        {
            var cell = session.BagGrid.GetCell(bagIdx);
            if (cell == null || !cell.CanInteract || cell.Item == null || cell.Item.LootId != null)
                return false;

            if (!session.Items.TryGetValue(cell.Item.ItemId, out var cfg) || cfg.Type != "tool" || string.IsNullOrEmpty(cfg.Slot))
                return false;

            string slotKey = targetSlotKey ?? cfg.Slot;
            if (cfg.Slot != slotKey || !session.State.Equipment.ContainsKey(slotKey))
                return false;

            var prevEquipped = session.State.Equipment[slotKey];
            session.State.Equipment[slotKey] = cell.Item.Clone();
            cell.Item = prevEquipped;

            session.Log.AddLog($"⚔️ Экипировано: {cfg.Name} +{session.State.Equipment[slotKey]!.Enhance}");
            return true;
        }

        public static bool UnequipToBag(PetRuntimeSession session, string slotKey, int? targetBagIdx = null)
        {
            if (!session.State.Equipment.TryGetValue(slotKey, out var eqItem) || eqItem == null)
                return false;

            InventoryCell? targetCell = null;
            if (targetBagIdx.HasValue)
            {
                var candidate = session.BagGrid.GetCell(targetBagIdx.Value);
                if (candidate != null && candidate.CanInteract && candidate.IsEmpty)
                    targetCell = candidate;
            }

            targetCell ??= FindFirstEmptyCell(session);
            if (targetCell == null)
            {
                session.Log.AddLog("⚠️ В рюкзаке нет свободного места!");
                return false;
            }

            targetCell.Item = eqItem;
            session.State.Equipment[slotKey] = null;
            session.Log.AddLog("🎒 Инструмент снят в рюкзак.");
            return true;
        }

        public static void UseFoodFromBag(PetRuntimeSession session, int bagIdx)
        {
            var cell = session.BagGrid.GetCell(bagIdx);
            if (cell == null || !cell.CanInteract || cell.Item == null) return;
            if (!session.Items.TryGetValue(cell.Item.ItemId, out var cfg) || cfg.Type != "food") return;

            RemoveAt(session, bagIdx, 1);
            int restore = cfg.EnergyRestore > 0 ? cfg.EnergyRestore : 25;
            session.State.Energy = Math.Min(100, session.State.Energy + restore);
            session.State.Hunger = Math.Min(100, session.State.Hunger + cfg.HungerRestore);
            session.Log.AddLog($"🥧 Съедено: {cfg.Name} (+{restore}% энергии)");
        }

        public static void ToggleCellLock(PetRuntimeSession session, int bagIdx)
        {
            var cell = session.BagGrid.GetCell(bagIdx);
            if (cell == null) return;
            cell.State = cell.State == CellState.Locked ? CellState.Normal : CellState.Locked;
            session.Log.AddLog(cell.State == CellState.Locked
                ? $"🔒 Ячейка #{bagIdx + 1} заблокирована."
                : $"🔓 Ячейка #{bagIdx + 1} разблокирована.");
        }
    }
}
