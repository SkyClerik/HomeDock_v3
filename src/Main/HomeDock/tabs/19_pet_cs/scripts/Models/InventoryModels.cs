using System;
using System.Collections.Generic;
using System.Linq;

namespace Tab_19_pet_cs.Models
{
    public enum CellState
    {
        Normal = 0,
        Locked = 1,
        Frozen = 2
    }

    public class InventoryCell
    {
        public int Index { get; }
        public int Row { get; }
        public int Col { get; }
        public CellState State { get; set; } = CellState.Normal;
        public string? AllowedSlotType { get; set; }
        public ItemStack? Item { get; set; }

        public bool IsEmpty => Item == null;
        public bool CanInteract => State == CellState.Normal;

        public InventoryCell(int index, int cols = 6, string? allowedSlotType = null)
        {
            Index = index;
            Row = index / cols;
            Col = index % cols;
            AllowedSlotType = allowedSlotType;
        }

        public bool CanAccept(ItemStack incoming, Dictionary<string, ItemConfig> itemsDb)
        {
            if (State != CellState.Normal) return false;
            if (string.IsNullOrEmpty(AllowedSlotType)) return true;

            if (incoming.LootId != null) return false;
            if (!itemsDb.TryGetValue(incoming.ItemId, out var cfg)) return false;

            return cfg.Type == "tool" && cfg.Slot == AllowedSlotType;
        }
    }

    public class InventoryGrid
    {
        public string GridId { get; }
        public int Rows { get; }
        public int Cols { get; }
        public InventoryCell[] Cells { get; }

        public InventoryGrid(string gridId, int rows, int cols)
        {
            GridId = gridId;
            Rows = rows;
            Cols = cols;
            Cells = new InventoryCell[rows * cols];
            for (int i = 0; i < Cells.Length; i++)
            {
                Cells[i] = new InventoryCell(i, cols);
            }
        }

        public InventoryCell? GetCell(int index)
        {
            if (index < 0 || index >= Cells.Length) return null;
            return Cells[index];
        }

        public InventoryCell? GetCell(int row, int col)
        {
            if (row < 0 || row >= Rows || col < 0 || col >= Cols) return null;
            return Cells[row * Cols + col];
        }

        public void SyncFromState(GameState state)
        {
            while (state.Bag.Count < Cells.Length) state.Bag.Add(null);

            for (int i = 0; i < Cells.Length; i++)
            {
                Cells[i].Item = state.Bag[i];
                Cells[i].State = state.LockedSlots.Contains(i) ? CellState.Locked : CellState.Normal;
            }
        }

        public void FlushToState(GameState state)
        {
            state.Bag.Clear();
            state.LockedSlots.Clear();
            for (int i = 0; i < Cells.Length; i++)
            {
                state.Bag.Add(Cells[i].Item);
                if (Cells[i].State == CellState.Locked)
                    state.LockedSlots.Add(i);
            }
        }
    }

    public struct ItemDropEvent
    {
        public string FromGrid;
        public int FromIndex;
        public string FromSlotKey;
        public string ToGrid;
        public int ToIndex;
        public string ToSlotKey;
    }
}
