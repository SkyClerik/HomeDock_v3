using System;
using System.Collections.Generic;
using HomeDockGlobal;
using HomeDockUi;
using Tab_19_pet_cs.Core;

namespace Tab_19_pet_cs.Views
{
    public static class ViewCharacter
    {
        public static VisualElement Render(PetRuntimeSession session, PetGameModule module, string imgBase)
        {
            var s = session.State;
            int nextExp = ActivityLogic.GetNextLevelExp(s.Level);
            double castTime = ActivityLogic.GetCastTimeSec(session);

            var grid = new VisualElement("div");
            grid.AddToClassList("pet-grid-2");

            // Левая колонка: Профиль
            var profilePanel = new VisualElement("div");
            profilePanel.AddToClassList("pet-panel");

            var title = new Label("🦊 Профиль персонажа");
            title.style.fontSize = 16;
            title.style.customCss = "font-weight:bold;";
            profilePanel.Add(title);

            var heroRow = new VisualElement("div");
            heroRow.style.flexDirection = FlexDirection.Row;
            heroRow.style.alignItems = Align.Center;
            heroRow.style.gap = 14;
            heroRow.style.marginTop = 12;
            heroRow.style.marginBottom = 12;

            var avatar = new VisualElement("img");
            avatar.SetAttribute("src", AssistImages.GetAssistByKey(s.CurrentArt));
            avatar.SetAttribute("onerror", $"this.onerror=null; this.src='{AssistImages.GetAssist(AssistEmotion.Default)}';");
            avatar.style.customCss = "width:80px; height:80px; border-radius:12px; object-fit:cover; border:1px solid rgba(255,255,255,0.2);";
            heroRow.Add(avatar);

            var infoCol = new VisualElement("div");
            var nameLbl = new Label($"{s.Name} (Ур. {s.Level})");
            nameLbl.style.fontSize = 17;
            nameLbl.style.customCss = "font-weight:bold;";
            infoCol.Add(nameLbl);

            var speedLbl = new Label($"⏱ Скорость цикла добычи: {castTime} сек.");
            speedLbl.style.fontSize = 12;
            speedLbl.style.marginTop = 4;
            speedLbl.style.customCss = "opacity:0.85;";
            infoCol.Add(speedLbl);

            var luckLbl = new Label($"🍀 Бонус удачи от уровня: +{s.Level * 3}%");
            luckLbl.style.fontSize = 12;
            luckLbl.style.customCss = "opacity:0.85;";
            infoCol.Add(luckLbl);

            heroRow.Add(infoCol);
            profilePanel.Add(heroRow);

            // Прогресс-бары Опыта и Энергии
            profilePanel.Add(new ProgressBar(s.Exp, nextExp, $"⭐ Опыт: {s.Exp} / {nextExp} XP", "#a855f7"));

            int regenAwake = 1 + s.Level / 5;
            int regenSleep = 2 + s.Level / 3;
            var energyBar = new ProgressBar(s.Energy, 100, $"⚡ Энергия: {s.Energy}% (+{regenAwake}/60с, во сне +{regenSleep}/10с)", "#3b82f6");
            energyBar.style.marginTop = 10;
            profilePanel.Add(energyBar);

            var btnRow = new VisualElement("div");
            btnRow.style.flexDirection = FlexDirection.Row;
            btnRow.style.gap = 8;
            btnRow.style.marginTop = 14;

            var sleepBtn = new Button(s.IsSleeping ? "☀️ Разбудить" : "💤 Уложить спать", module.ActionToggleSleep);
            sleepBtn.AddToClassList("srv-btn");
            btnRow.Add(sleepBtn);

            profilePanel.Add(btnRow);

            // Правая колонка: Настройки и Дневник
            var rightPanel = new VisualElement("div");
            rightPanel.AddToClassList("pet-panel");

            var settingsTitle = new Label("⚙️ Настройки персонажа");
            settingsTitle.style.fontSize = 16;
            settingsTitle.style.customCss = "font-weight:bold; margin-bottom:10px;";
            rightPanel.Add(settingsTitle);

            var nameField = new TextField("Имя персонажа:", "charName", s.Name, "Введите имя...", module.ActionNameChanged);
            rightPanel.Add(nameField);

            var logTitle = new Label("📜 Дневник приключений");
            logTitle.style.fontSize = 16;
            logTitle.style.marginTop = 18;
            logTitle.style.marginBottom = 8;
            logTitle.style.customCss = "font-weight:bold;";
            rightPanel.Add(logTitle);

            var logScroll = new ScrollView(180);
            var reversedLogs = new List<string>(session.Log.Logs);
            reversedLogs.Reverse();
            logScroll.AddLines(reversedLogs);
            rightPanel.Add(logScroll);

            grid.Add(profilePanel);
            grid.Add(rightPanel);
            return grid;
        }
    }
}
