using System;
using HomeDockGlobal; // Подключаем EventBus и TabModuleBase
using Tab_19_pet_cs.Core;
using Tab_19_pet_cs.Models;

namespace Tab_19_pet_cs
{
    /// <summary>
    /// Часть модуля, отвечающая за приём команд от фронтенда (JS / UI Toolkit)
    /// и публикацию событий перетаскивания в шину EventBus.
    /// </summary>
    public partial class PetGameModule
    {
        /// <summary>
        /// Обработчик события из EventBus: выполняет перенос, экипировку или выброс предмета
        /// после отпускания кнопки мыши.
        /// </summary>
        private void OnItemDroppedEvent(ItemDropEvent ev)
        {
            var session = GetSession();

            if (ev.FromGrid == "bag" && ev.ToGrid == "bag")
            {
                InventoryLogic.MoveOrSwap(session, ev.FromIndex, ev.ToIndex);
            }
            else if (ev.FromGrid == "bag" && ev.ToGrid == "equip")
            {
                InventoryLogic.EquipFromBag(session, ev.FromIndex, ev.ToSlotKey);
            }
            else if (ev.FromGrid == "equip" && ev.ToGrid == "bag")
            {
                InventoryLogic.UnequipToBag(session, ev.FromSlotKey, ev.ToIndex);
            }
            else if (ev.FromGrid == "bag" && ev.ToGrid == "trash")
            {
                var cell = session.BagGrid.GetCell(ev.FromIndex);
                if (cell != null && cell.CanInteract && cell.Item != null)
                {
                    InventoryLogic.RemoveAt(session, ev.FromIndex, cell.Item.Count);
                    session.Log.AddLog("🗑️ Предмет выброшен из рюкзака.");
                }
            }

            SaveState(session);
        }

        /// <summary>
        /// Вызывается из tab.js при завершении Drag & Drop.
        /// Публичный модификатор убирает предупреждение IDE о неиспользуемом методе (вызов идёт через рефлексию).
        /// </summary>
        public void OnDropItem()
        {
            var ev = new ItemDropEvent
            {
                FromGrid = GetPayloadString("fromGrid"),
                FromIndex = GetPayloadInt("fromIndex"),
                FromSlotKey = GetPayloadString("fromSlotKey"),
                ToGrid = GetPayloadString("toGrid"),
                ToIndex = GetPayloadInt("toIndex"),
                ToSlotKey = GetPayloadString("toSlotKey")
            };
            EventBus.Publish(ev);
        }

        /// <summary>
        /// Фоновый тик авто-добычи и восстановления энергии (вызывается из tab.js раз в 3 секунды).
        /// </summary>
        public void OnGameTick()
        {
            var session = GetSession();
            int sec = Math.Max(1, GetPayloadInt("sec", 2));
            ActivityLogic.ProcessTick(session, sec);
            SaveState(session);
        }

        // --- Действия на вкладке Персонаж ---
        public void OnCharacterNameChanged(string newName)
        {
            var session = GetSession();
            if (!string.IsNullOrWhiteSpace(newName))
            {
                session.State.Name = newName.Trim();
                SaveState(session);
            }
        }

        public void OnToggleSleep()
        {
            var session = GetSession();
            session.State.IsSleeping = !session.State.IsSleeping;
            session.State.CurrentArt = session.State.IsSleeping ? "sleep" : "default";
            session.Log.AddLog(session.State.IsSleeping ? "💤 Персонаж лёг спать." : "☀️ Персонаж проснулся.");
            SaveState(session);
        }

        // --- Действия на вкладке Локации ---
        public void OnSelectLocation()
        {
            var session = GetSession();
            string locId = GetPayloadString("locId");
            if (!string.IsNullOrEmpty(locId))
            {
                session.State.ActiveLocation = locId;
                session.State.CastProgress = 0;
                session.Log.AddLog($"🚶 Переход на локацию: {locId}");
                SaveState(session);
            }
        }

        // --- Действия с ячейками рюкзака (контекстное меню ПКМ) ---
        public void OnEquipBagCell()
        {
            var session = GetSession();
            int idx = GetPayloadInt("index");
            if (InventoryLogic.EquipFromBag(session, idx))
                SaveState(session);
        }

        public void OnUseFoodCell()
        {
            var session = GetSession();
            int idx = GetPayloadInt("index");
            InventoryLogic.UseFoodFromBag(session, idx);
            SaveState(session);
        }

        public void OnSplitBagCell()
        {
            var session = GetSession();
            int idx = GetPayloadInt("index");
            InventoryLogic.SplitStack(session, idx);
            SaveState(session);
        }

        public void OnDropBagCell()
        {
            var session = GetSession();
            int idx = GetPayloadInt("index");
            var cell = session.BagGrid.GetCell(idx);
            if (cell != null && cell.CanInteract && cell.Item != null)
            {
                InventoryLogic.RemoveAt(session, idx, cell.Item.Count);
                session.Log.AddLog("🗑️ Предмет выброшен.");
                SaveState(session);
            }
        }

        public void OnToggleLockCell()
        {
            var session = GetSession();
            int idx = GetPayloadInt("index");
            InventoryLogic.ToggleCellLock(session, idx);
            SaveState(session);
        }

        // --- Действия с экипировкой и заточкой BDO ---
        public void OnUnequipSlot()
        {
            var session = GetSession();
            string slotKey = GetPayloadString("slotKey");
            if (InventoryLogic.UnequipToBag(session, slotKey))
                SaveState(session);
        }

        public void OnOpenEnhance()
        {
            var session = GetSession();
            session.EnhanceSlot = GetPayloadString("slotKey");
            session.EnhanceBannerMsg = string.Empty;
        }

        public void OnCloseEnhance()
        {
            GetSession().EnhanceSlot = null;
        }

        public void OnRunEnhance()
        {
            var session = GetSession();
            if (string.IsNullOrEmpty(session.EnhanceSlot)) return;
            var (ok, msg) = EnhanceShopLogic.EnhanceTool(session, session.EnhanceSlot);
            session.EnhanceBannerOk = ok;
            session.EnhanceBannerMsg = msg;
            SaveState(session);
        }

        public void OnRunRepair()
        {
            var session = GetSession();
            string slotKey = GetPayloadString("slotKey", session.EnhanceSlot ?? "");
            if (string.IsNullOrEmpty(slotKey)) return;
            if (EnhanceShopLogic.RepairTool(session, slotKey))
            {
                session.EnhanceBannerOk = true;
                session.EnhanceBannerMsg = "Прочность восстановлена!";
                SaveState(session);
            }
        }

        // --- Действия в Магазине ---
        public void OnBuyItem()
        {
            var session = GetSession();
            string itemId = GetPayloadString("itemId");
            int qty = Math.Max(1, GetPayloadInt("qty", 1));
            if (EnhanceShopLogic.BuyItem(session, itemId, qty))
                SaveState(session);
        }

        public void OnSellSlot()
        {
            var session = GetSession();
            int idx = GetPayloadInt("index");
            int qty = Math.Max(1, GetPayloadInt("qty", 1));
            EnhanceShopLogic.SellBagSlot(session, idx, qty);
            SaveState(session);
        }

        public void OnSellAllLoot()
        {
            var session = GetSession();
            EnhanceShopLogic.SellAllLoot(session);
            SaveState(session);
        }
    }
}
