using System.Collections.Generic;
using System.Text.Json;
using HomeDockUi;
using Tab_19_pet_cs.Core;
using Tab_19_pet_cs.UiWidgets;

namespace Tab_19_pet_cs.Views
{
    /// <summary>
    /// Экран «Локации и Добыча»: выбор локации промысла и энциклопедия улова.
    /// </summary>
    public static class ViewGeneral
    {
        public static VisualElement Render(PetRuntimeSession session, PetGameModule module, string imgBase)
        {
            var s = session.State;
            var root = new VisualElement("div");
            root.style.flexDirection = FlexDirection.Column;
            root.style.gap = 16;

            // 1. Панель локаций
            var locPanel = new VisualElement("div");
            locPanel.AddToClassList("pet-panel");

            var locHeader = new Label("🗺️ Локации и промысел");
            locHeader.style.fontSize = 16;
            locHeader.style.customCss = "font-weight:bold; margin-bottom:12px;";
            locPanel.Add(locHeader);

            var locsGrid = new VisualElement("div");
            locsGrid.AddToClassList("pet-grid-2");

            foreach (var loc in session.Locations)
            {
                bool isCurrent = s.ActiveLocation == loc.Id;
                var card = new VisualElement("div");
                card.AddToClassList("pet-loc-card");
                if (isCurrent) card.AddToClassList("active");

                var banner = new VisualElement("img");
                banner.SetAttribute("src", $"{imgBase}loc_{loc.Id}.webp");
                banner.SetAttribute("onerror", "this.style.display='none'");
                banner.style.customCss = "width:100%; height:90px; object-fit:cover; border-radius:8px; margin-bottom:8px; display:block;";
                card.Add(banner);

                var topRow = new VisualElement("div");
                topRow.style.flexDirection = FlexDirection.Row;
                topRow.style.justifyContent = Justify.SpaceBetween;
                topRow.style.alignItems = Align.Center;
                topRow.style.marginBottom = 6;

                var lName = new Label(loc.Name);
                lName.style.customCss = "font-weight:bold;";
                var reqLbl = new Label($"Ур.{loc.MinLevel}+ | +{loc.MinEnhance}");
                reqLbl.style.fontSize = 11;
                reqLbl.style.customCss = "opacity:0.7;";
                topRow.Add(lName);
                topRow.Add(reqLbl);
                card.Add(topRow);

                var desc = new Label(loc.Desc);
                desc.style.fontSize = 12;
                desc.style.marginBottom = 10;
                desc.style.customCss = "opacity:0.8;";
                card.Add(desc);

                Models.ItemStack? tool = null;
                if (!string.IsNullOrEmpty(loc.ToolType))
                    s.Equipment.TryGetValue(loc.ToolType, out tool);

                if (isCurrent)
                {
                    var activeLbl = new Label("✅ Персонаж здесь");
                    activeLbl.style.fontSize = 12;
                    activeLbl.style.color = "#4ade80";
                    activeLbl.style.customCss = "font-weight:bold;";
                    card.Add(activeLbl);
                }
                else if (loc.Activity == "idle")
                {
                    var btn = new Button("🏕️ Вернуться на Базу", module.ActionSelectLocation, JsonSerializer.Serialize(new { locId = loc.Id }));
                    btn.AddToClassList("srv-btn");
                    card.Add(btn);
                }
                else if (tool == null)
                {
                    var warn = new Label("❌ Не надет нужный инструмент");
                    warn.style.fontSize = 12;
                    warn.style.color = "#f87171";
                    card.Add(warn);
                }
                else if (tool.Durability <= 0)
                {
                    var warn = new Label("💥 Инструмент сломан (0 прочн.)");
                    warn.style.fontSize = 12;
                    warn.style.color = "#f87171";
                    card.Add(warn);
                }
                else if (s.Level < loc.MinLevel || tool.Enhance < loc.MinEnhance)
                {
                    var warn = new Label($"🔒 Нужен Ур.{loc.MinLevel} и инструмент +{loc.MinEnhance}");
                    warn.style.fontSize = 12;
                    warn.style.color = "#fbbf24";
                    card.Add(warn);
                }
                else
                {
                    var btn = new Button("🚀 Отправить сюда", module.ActionSelectLocation, JsonSerializer.Serialize(new { locId = loc.Id }));
                    btn.AddToClassList("srv-btn");
                    card.Add(btn);
                }

                locsGrid.Add(card);
            }

            locPanel.Add(locsGrid);
            root.Add(locPanel);

            // 2. Энциклопедия добычи
            var hist = s.CaughtHistory;
            int total = session.Loot.Count;
            int unlocked = 0;
            foreach (var x in session.Loot)
            {
                if (hist.TryGetValue(x.Id, out int v) && v > 0) unlocked++;
            }

            var encPanel = new VisualElement("div");
            encPanel.AddToClassList("pet-panel");

            var encHeader = new Label($"📖 Энциклопедия добычи ({unlocked} / {total})");
            encHeader.style.fontSize = 16;
            encHeader.style.customCss = "font-weight:bold;";
            encPanel.Add(encHeader);

            var lootGrid = new VisualElement("div");
            lootGrid.AddToClassList("pet-fish-grid");

            foreach (var item in session.Loot)
            {
                int count = hist.TryGetValue(item.Id, out int cVal) ? cVal : 0;
                bool isOpen = count > 0;

                var fCard = new VisualElement("div");
                fCard.AddToClassList("pet-fish-card");
                if (!isOpen) fCard.AddToClassList("locked");

                var iconWrap = new VisualElement("div");
                iconWrap.style.customCss = "margin:6px 0; display:flex; justify-content:center;";
                iconWrap.Add(InventoryGridWidget.BuildIconElement($"{imgBase}loot_{item.Id}.webp", item.Icon, 48));
                fCard.Add(iconWrap);

                var nameLbl = new Label(isOpen ? item.Name : "???");
                nameLbl.style.customCss = "font-weight:bold;";
                fCard.Add(nameLbl);

                var tierLbl = new Label($"Тир {item.Tier} • {item.RarityName}");
                tierLbl.style.fontSize = 11;
                tierLbl.style.customCss = "opacity:0.75;";
                fCard.Add(tierLbl);

                var placeNames = new List<string>();
                foreach (var lid in item.Habitats.Keys)
                {
                    var foundLoc = ActivityLogic.FindLocation(session, lid);
                    placeNames.Add(foundLoc != null ? foundLoc.Name : lid);
                }

                var placesLbl = new Label(string.Join(", ", placeNames));
                placesLbl.style.fontSize = 11;
                placesLbl.style.marginTop = 4;
                placesLbl.style.customCss = "opacity:0.7;";
                fCard.Add(placesLbl);

                var countLbl = new Label(isOpen ? $"Добыто: {count} шт. ({item.Price}💰)" : "Не изучено");
                countLbl.style.marginTop = 6;
                countLbl.style.color = isOpen ? "#60a5fa" : "#9ca3af";
                countLbl.style.customCss = "font-weight:600;";
                fCard.Add(countLbl);

                lootGrid.Add(fCard);
            }

            encPanel.Add(lootGrid);
            root.Add(encPanel);

            return root;
        }
    }
}