using System;
using HomeDockGlobal;
using HomeDockServer;
using HomeDockUi;
using Tab_19_pet_cs.Core;
using Tab_19_pet_cs.Views;

namespace Tab_19_pet_cs
{
    public partial class PetGameModule
    {
        public void ActionToggleSleep() => OnToggleSleep();
        public void ActionNameChanged(string val) => OnCharacterNameChanged(val);
        public void ActionSelectLocation() => OnSelectLocation();
        public void ActionCloseEnhance() => OnCloseEnhance();
        public void ActionRunEnhance() => OnRunEnhance();
        public void ActionRunRepair() => OnRunRepair();
        public void ActionBuyItem() => OnBuyItem();
        public void ActionSellSlot() => OnSellSlot();
        public void ActionSellAllLoot() => OnSellAllLoot();

        protected override string Render(TabScriptContext ctx)
        {
            try
            {
                var session = GetSession();
                var s = session.State;
                string imgBase = GetImagesBaseUrl();
                int progressPct = (int)Math.Round(s.CastProgress);

                var root = new VisualElement("div");
                root.name = "pet-app-root";
                root.AddToClassList("pet-shell");

                // === ВЕРХНЯЯ HUD-ПАНЕЛЬ ===
                var hud = new VisualElement("div");
                hud.AddToClassList("pet-hud");

                var statsRow = new VisualElement("div");
                statsRow.AddToClassList("pet-hud-stats");

                statsRow.Add(CreateHudBadge($"🦊 {s.Name} • Ур.{s.Level}"));
                statsRow.Add(CreateHudBadge($"💰 {s.Gold}"));
                statsRow.Add(CreateHudBadge($"⚡ {s.Energy}%"));

                var curLoc = ActivityLogic.FindLocation(session, s.ActiveLocation);
                string locName = curLoc?.Name ?? "🏕️ Лагерь";
                if (s.IsSleeping)
                    statsRow.Add(CreateHudBadge("💤 Спит"));
                else if (curLoc != null && curLoc.Activity != "idle")
                    statsRow.Add(CreateHudBadge($"{locName} ({progressPct}%)"));
                else
                    statsRow.Add(CreateHudBadge(locName));

                // Кнопки навигации справа
                var navRow = new VisualElement("div");
                navRow.AddToClassList("pet-hud-nav");

                navRow.Add(CreateNavBtn("🦊 Персонаж", "character", session.ActiveSubTab, OnNavCharacter));
                navRow.Add(CreateNavBtn("🗺️ Локации", "general", session.ActiveSubTab, OnNavGeneral));
                navRow.Add(CreateNavBtn("🎒 Экипировка", "gear_inv", session.ActiveSubTab, OnNavGearInv));
                navRow.Add(CreateNavBtn("🛒 Магазин", "shop", session.ActiveSubTab, OnNavShop));

                hud.Add(statsRow);
                hud.Add(navRow);
                root.Add(hud);

                // === ПРОГРЕСС-БАР ТЕКУЩЕЙ ДОБЫЧИ ===
                if (!s.IsSleeping && curLoc != null && curLoc.Activity != "idle")
                {
                    var progWrap = new VisualElement("div");
                    progWrap.AddToClassList("pet-panel");
                    progWrap.style.padding = 10;

                    int chance = ActivityLogic.GetSuccessChance(session);
                    double castSec = ActivityLogic.GetCastTimeSec(session);
                    var bar = new ProgressBar(progressPct, 100, $"⏳ Промысел ({locName}) • Цикл: {castSec}с • Шанс успеха: {chance}%", "#22c55e");
                    progWrap.Add(bar);
                    root.Add(progWrap);
                }

                // === ОСНОВНАЯ ОБЛАСТЬ ВЫБРАННОЙ ПОДВКЛАДКИ ===
                VisualElement body = session.ActiveSubTab switch
                {
                    "character" => ViewCharacter.Render(session, this, imgBase),
                    "general" => ViewGeneral.Render(session, this, imgBase),
                    "shop" => ViewShop.Render(session, this, imgBase),
                    _ => ViewGearInv.Render(session, this, imgBase)
                };

                root.Add(body);
                return root.BuildResponse();
            }
            catch (Exception ex)
            {
                var err = new VisualElement("div");
                err.style.padding = 20;
                err.style.color = "#f87171";
                err.style.backgroundColor = "rgba(127,29,29,0.35)";
                err.style.borderRadius = 8;
                err.text = $"❌ Ошибка рендера C#: {ex.Message}\n{ex.StackTrace}";
                return err.BuildResponse();
            }
        }

        private VisualElement CreateHudBadge(string text)
        {
            var badge = new VisualElement("div");
            badge.AddToClassList("pet-hud-badge");
            badge.text = text;
            return badge;
        }

        private Button CreateNavBtn(string label, string key, string activeKey, Action onClick)
        {
            var btn = new Button(label, onClick);
            btn.AddToClassList("pet-nav-btn");
            if (key == activeKey) btn.AddToClassList("active");
            return btn;
        }
    }
}
