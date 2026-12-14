using System;
using HomeDockGlobal;
using HomeDockServer;
using HomeDockUi;

namespace Tab_00_assistant_cs
{
    public partial class AssistantModule
    {
        protected override string Render(TabScriptContext ctx)
        {
            var s = GetSession();

            var root = new VisualElement("div");
            root.style.customCss = "display:flex; flex-direction:column; align-items:flex-end; gap:10px; pointer-events:none;";

            string avatarArt = s.PetStatus.CurrentArt;
            if (s.ActiveNotification.HasValue && !string.IsNullOrEmpty(s.ActiveNotification.Value.Art))
                avatarArt = s.ActiveNotification.Value.Art;

            if (s.ActiveNotification.HasValue)
            {
                var note = s.ActiveNotification.Value;
                root.Add(BuildPopupCard(
                    string.IsNullOrEmpty(note.Art) ? avatarArt : note.Art,
                    note.Title,
                    note.Text,
                    showClose: true
                ));
            }
            else if (s.StatusCardOpen)
            {
                root.Add(BuildStatusCard(s));
            }

            var avatarBtn = new VisualElement("div");
            avatarBtn.SetAttribute("data-cs-action", "OnToggleStatusCard");
            avatarBtn.SetAttribute("data-cs-payload", "{}");
            avatarBtn.style.customCss = "pointer-events:auto; width:60px; height:60px; border-radius:50%; background:#151820; border:2px solid rgba(168,85,247,0.7); box-shadow:0 6px 20px rgba(0,0,0,0.55); cursor:pointer; overflow:hidden; display:flex; align-items:center; justify-content:center;";

            var img = new VisualElement("img");
            img.SetAttribute("src", AssistImages.GetAssistByKey(avatarArt));
            img.SetAttribute("onerror", $"this.onerror=null; this.src='{AssistImages.GetAssist(AssistEmotion.Default)}';");
            img.style.customCss = "width:100%; height:100%; object-fit:cover; object-position:top center; display:block; pointer-events:none;";
            avatarBtn.Add(img);

            root.Add(avatarBtn);
            return root.BuildResponse("hd-assistant-host");
        }

        private VisualElement BuildPopupCard(string artKey, string title, string text, bool showClose)
        {
            var card = new VisualElement("div");
            card.style.customCss = "pointer-events:auto; width:380px; background:rgba(18,20,26,0.95); border:1px solid rgba(255,255,255,0.18); box-shadow:0 10px 30px rgba(0,0,0,0.6); backdrop-filter:blur(10px); padding:12px 14px; border-radius:14px 14px 4px 14px; display:flex; gap:12px; align-items:flex-start;";

            var portrait = new VisualElement("img");
            portrait.SetAttribute("src", AssistImages.GetAssistByKey(artKey));
            portrait.SetAttribute("onerror", $"this.onerror=null; this.src='{AssistImages.GetAssist(AssistEmotion.Default)}';");
            portrait.style.customCss = "width:70px; height:70px; border-radius:10px; object-fit:cover; object-position:top center; border:1px solid rgba(255,255,255,0.2); flex-shrink:0;";
            card.Add(portrait);

            var body = new VisualElement("div");
            body.style.customCss = "flex:1; min-width:0;";

            if (!string.IsNullOrEmpty(title))
            {
                var tLbl = new Label(title);
                tLbl.style.fontSize = 13;
                tLbl.style.color = "#ffffff";
                tLbl.style.customCss = "font-weight:700; margin-bottom:4px;";
                body.Add(tLbl);
            }

            var msgLbl = new Label(text);
            msgLbl.style.fontSize = 13;
            msgLbl.style.color = "#e5e7eb";
            msgLbl.style.customCss = "line-height:1.4;";
            body.Add(msgLbl);

            if (showClose)
            {
                var closeBtn = new Button("Понятно", OnDismissCard);
                closeBtn.AddToClassList("srv-btn");
                closeBtn.style.marginTop = 8;
                closeBtn.style.customCss = "font-size:11px; padding:4px 10px;";
                body.Add(closeBtn);
            }

            card.Add(body);
            return card;
        }

        private VisualElement BuildStatusCard(AssistantSession s)
        {
            var st = s.PetStatus;
            var card = new VisualElement("div");
            card.style.customCss = "pointer-events:auto; width:380px; background:rgba(18,20,26,0.95); border:1px solid rgba(255,255,255,0.18); box-shadow:0 10px 30px rgba(0,0,0,0.6); backdrop-filter:blur(10px); padding:12px 14px; border-radius:14px 14px 4px 14px; display:flex; gap:12px; align-items:flex-start;";

            var portrait = new VisualElement("img");
            portrait.SetAttribute("src", AssistImages.GetAssistByKey(st.CurrentArt));
            portrait.SetAttribute("onerror", $"this.onerror=null; this.src='{AssistImages.GetAssist(AssistEmotion.Default)}';");
            portrait.style.customCss = "width:70px; height:70px; border-radius:10px; object-fit:cover; object-position:top center; border:1px solid rgba(255,255,255,0.2); flex-shrink:0;";
            card.Add(portrait);

            var body = new VisualElement("div");
            body.style.customCss = "flex:1; min-width:0;";

            var head = new Label($"{st.Name} (Ур. {st.Level}) • 💰 {st.Gold}");
            head.style.fontSize = 13;
            head.style.color = "#ffffff";
            head.style.customCss = "font-weight:700; margin-bottom:6px;";
            body.Add(head);

            string taskText = st.IsSleeping
                ? "💤 Спит (восстановление сил)"
                : (st.IsWorking ? $"{st.LocationName} ({st.ProgressPct}%)" : st.LocationName);
            int barVal = st.IsSleeping ? st.Energy : st.ProgressPct;
            string barColor = st.IsSleeping ? "#3b82f6" : "#22c55e";

            body.Add(new ProgressBar(barVal, 100, $"{taskText} • ⚡ {st.Energy}%", barColor));

            var btnRow = new VisualElement("div");
            btnRow.style.flexDirection = FlexDirection.Row;
            btnRow.style.gap = 6;
            btnRow.style.marginTop = 8;

            var btnBase = new VisualElement("button");
            btnBase.AddToClassList("srv-btn");
            btnBase.text = "🏕️ На Базу";
            btnBase.style.customCss = "font-size:11px; padding:4px 8px;";
            btnBase.SetAttribute("onclick", $"window.runTabCSharp('OnSelectLocation', {{ locId: 'base_camp' }}, '{st.SourceModuleKey}'); window.mountCSharpUi('OnPoll', {{}}, '{ModuleKey}');");

            var btnSleep = new VisualElement("button");
            btnSleep.AddToClassList("srv-btn");
            btnSleep.text = st.IsSleeping ? "☀️ Разбудить" : "💤 Спать";
            btnSleep.style.customCss = "font-size:11px; padding:4px 8px;";
            btnSleep.SetAttribute("onclick", $"window.runTabCSharp('OnToggleSleep', {{}}, '{st.SourceModuleKey}'); window.mountCSharpUi('OnPoll', {{}}, '{ModuleKey}');");

            btnRow.Add(btnBase);
            btnRow.Add(btnSleep);
            body.Add(btnRow);

            card.Add(body);
            return card;
        }
    }
}
