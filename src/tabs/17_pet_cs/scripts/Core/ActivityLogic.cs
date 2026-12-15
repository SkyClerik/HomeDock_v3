using System;
using System.Collections.Generic;
using HomeDockGlobal;
using HomeDockGlobal.Signals;
using Tab_19_pet_cs.Models;

namespace Tab_19_pet_cs.Core
{
    public static class ActivityLogic
    {
        private static readonly Random Rng = new();

        public static int GetNextLevelExp(int lvl) => lvl * 100 + (lvl - 1) * 50;

        public static LocationConfig? FindLocation(PetRuntimeSession session, string locId)
        {
            foreach (var loc in session.Locations)
            {
                if (loc.Id == locId) return loc;
            }
            return null;
        }

        public static void GainExp(PetRuntimeSession session, int amount)
        {
            var s = session.State;
            s.Exp += amount;
            while (s.Exp >= GetNextLevelExp(s.Level))
            {
                s.Exp -= GetNextLevelExp(s.Level);
                s.Level++;
                s.Energy = 100;
                s.CurrentArt = "happy";
                session.Log.AddLog($"⭐ Новый уровень: {s.Level}! Энергия восстановлена.");

                EventBus.Publish(new AssistantNotifySignal
                {
                    Title = $"⭐ Новый уровень: {s.Level}!",
                    Text = $"{s.Name} стала сильнее, энергия полностью восстановлена!",
                    Art = "happy",
                    DurationMs = 7000
                });
            }
        }

        public static double GetCastTimeSec(PetRuntimeSession session)
        {
            var s = session.State;
            var loc = FindLocation(session, s.ActiveLocation);
            if (loc == null || string.IsNullOrEmpty(loc.ToolType)) return 45.0;

            s.Equipment.TryGetValue(loc.ToolType, out var tool);
            int baseSec = 45;
            if (tool != null && session.Items.TryGetValue(tool.ItemId, out var cfg) && cfg.BaseSpeedSec > 0)
                baseSec = cfg.BaseSpeedSec;

            int enh = tool?.Enhance ?? 0;
            double reduction = enh * 1.5;
            return Math.Max(10.0, Math.Round(baseSec - reduction, 1));
        }

        public static int GetSuccessChance(PetRuntimeSession session)
        {
            var s = session.State;
            var loc = FindLocation(session, s.ActiveLocation);
            int enh = 0;
            if (loc != null && !string.IsNullOrEmpty(loc.ToolType) &&
                s.Equipment.TryGetValue(loc.ToolType, out var tool) && tool != null)
            {
                enh = tool.Enhance;
            }

            double chance = 55.0 + s.Level * 1.0 + enh * 1.5;
            return (int)Math.Min(95, Math.Round(chance));
        }

        public static void ReturnToBase(PetRuntimeSession session, string reasonText)
        {
            session.State.ActiveLocation = "base_camp";
            session.State.CastProgress = 0;
            session.State.CurrentArt = "tired";
            session.Log.AddLog($"🏕️ Возврат на Базу: {reasonText}");

            EventBus.Publish(new AssistantNotifySignal
            {
                Title = "🏕️ Возврат на Базу",
                Text = reasonText,
                Art = "tired",
                DurationMs = 7500
            });
            PublishPetStatus(session);
        }

        public static void PublishPetStatus(PetRuntimeSession session)
        {
            var s = session.State;
            var loc = FindLocation(session, s.ActiveLocation);
            bool isWorking = !s.IsSleeping && loc != null && loc.Activity != "idle";

            EventBus.Publish(new AssistantPetStatusSignal
            {
                Name = s.Name,
                Level = s.Level,
                Gold = s.Gold,
                Energy = s.Energy,
                LocationName = loc?.Name ?? "🏕️ Лагерь",
                IsSleeping = s.IsSleeping,
                IsWorking = isWorking,
                ProgressPct = (int)Math.Min(100, Math.Round(s.CastProgress)),
                CurrentArt = s.CurrentArt,
                SourceModuleKey = "19_pet_cs"
            });
        }

        public static void ProcessTick(PetRuntimeSession session, int elapsedSec = 1)
        {
            var s = session.State;

            if (s.IsSleeping)
            {
                s.CurrentArt = "sleep";
                int regen = (2 + s.Level / 3) * Math.Max(1, elapsedSec / 5);
                if (regen > 0)
                    s.Energy = Math.Min(100, s.Energy + regen);

                if (s.Energy >= 100)
                {
                    s.IsSleeping = false;
                    s.CurrentArt = "happy";
                    session.Log.AddLog("☀️ Персонаж выспался и готов к работе!");

                    EventBus.Publish(new AssistantNotifySignal
                    {
                        Title = "☀️ Доброе утро!",
                        Text = "Энергия 100%, я готова к работе!",
                        Art = "happy",
                        DurationMs = 6000
                    });
                }
                PublishPetStatus(session);
                return;
            }

            var loc = FindLocation(session, s.ActiveLocation);
            if (loc == null || loc.Activity == "idle" || string.IsNullOrEmpty(loc.ToolType))
            {
                s.CastProgress = 0;
                PublishPetStatus(session);
                return;
            }

            if (!s.Equipment.TryGetValue(loc.ToolType, out var tool) || tool == null)
            {
                ReturnToBase(session, "Инструмент снят.");
                return;
            }

            if (tool.Durability <= 0)
            {
                ReturnToBase(session, "Инструмент сломан!");
                return;
            }

            if (s.Energy <= 2)
            {
                ReturnToBase(session, "Закончилась энергия — пора отдохнуть!");
                return;
            }

            double castSec = GetCastTimeSec(session);
            int stepPct = (int)Math.Max(1, Math.Round((elapsedSec / castSec) * 100.0));
            s.CastProgress += stepPct;
            s.CurrentArt = "work";

            if (s.CastProgress >= 100)
            {
                s.CastProgress = 0;
                PerformGather(session, loc, tool);
            }

            PublishPetStatus(session);
        }

        public static void PerformGather(PetRuntimeSession session, LocationConfig loc, ItemStack tool)
        {
            var s = session.State;

            tool.Durability = Math.Max(0, tool.Durability - 1);
            int energyCost = Math.Max(1, loc.MinLevel);
            s.Energy = Math.Max(0, s.Energy - energyCost);

            int successChance = GetSuccessChance(session);
            if (Rng.Next(100) >= successChance)
            {
                GainExp(session, 2);
                session.Log.AddLog("💨 Добыча сорвалась! (+2 XP)");
                return;
            }

            var candidates = new List<LootConfig>();
            foreach (var l in session.Loot)
            {
                if (l.Habitats.TryGetValue(loc.Id, out int w) && w > 0)
                    candidates.Add(l);
            }

            if (candidates.Count == 0) return;

            int luckBonus = s.Level * 3 + tool.Enhance * 5;
            var weightedItems = new List<LootConfig>();
            var weights = new List<int>();
            int totalWeight = 0;

            foreach (var item in candidates)
            {
                int w = item.Habitats[loc.Id];
                if (item.Tier >= 2)
                    w = (int)Math.Round(w * (1.0 + luckBonus / 100.0));

                weightedItems.Add(item);
                weights.Add(w);
                totalWeight += w;
            }

            int roll = Rng.Next(totalWeight);
            LootConfig chosen = weightedItems[0];
            for (int i = 0; i < weightedItems.Count; i++)
            {
                if (roll < weights[i])
                {
                    chosen = weightedItems[i];
                    break;
                }
                roll -= weights[i];
            }

            if (!InventoryLogic.HasFreeSpace(session, "loot_" + chosen.Id, isLoot: true))
            {
                ReturnToBase(session, "Рюкзак переполнен!");
                return;
            }

            InventoryLogic.AddItem(session, "loot_" + chosen.Id, 1, lootId: chosen.Id);
            int prevCount = s.CaughtHistory.TryGetValue(chosen.Id, out var c) ? c : 0;
            s.CaughtHistory[chosen.Id] = prevCount + 1;

            GainExp(session, chosen.Exp);
            session.Log.AddLog($"{chosen.Icon} Добыто: {chosen.Name} [T{chosen.Tier}] (+{chosen.Exp} XP)");

            if (chosen.Tier >= 3)
            {
                EventBus.Publish(new AssistantNotifySignal
                {
                    Title = $"{chosen.Icon} Редкая добыча!",
                    Text = $"Поймано: {chosen.Name} [Тир {chosen.Tier}]!",
                    Art = "happy",
                    DurationMs = 6000
                });
            }

            if (loc.StoneChance > 0 && Rng.Next(100) < loc.StoneChance)
            {
                if (InventoryLogic.AddItem(session, "black_stone", 1))
                {
                    session.Log.AddLog("🔮 Редкая находка: Камень заточки!");
                    EventBus.Publish(new AssistantNotifySignal
                    {
                        Title = "🔮 Редкая находка!",
                        Text = "Найден Камень заточки!",
                        Art = "happy",
                        DurationMs = 6000
                    });
                }
            }
        }
    }
}
