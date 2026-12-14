using System;
using System.Collections.Generic;
using System.Text;

namespace HomeDockUi
{
    public class Label : VisualElement
    {
        public Label(string labelText = "") : base("div")
        {
            text = labelText;
        }
    }

    public class Button : VisualElement
    {
        // Конструктор через прямую ссылку на метод (как в Unity UI Toolkit)
        public Button(string buttonText, Action onClick, string payloadJson = "{}") : base("button")
        {
            text = buttonText;
            SetAttribute("type", "button");
            SetAttribute("data-cs-action", onClick.Method.Name);
            SetAttribute("data-cs-payload", payloadJson);
            AddToClassList("srv-btn");
        }

        // Запасной конструктор на случай передачи имени через nameof(...)
        public Button(string buttonText, string actionName, string payloadJson = "{}") : base("button")
        {
            text = buttonText;
            SetAttribute("type", "button");
            SetAttribute("data-cs-action", actionName);
            SetAttribute("data-cs-payload", payloadJson);
            AddToClassList("srv-btn");
        }
    }

    public class GroupBox : VisualElement
    {
        public GroupBox(string title = "") : base("section")
        {
            AddToClassList("card");
            style.padding = 16;
            style.marginBottom = 12;

            if (!string.IsNullOrEmpty(title))
            {
                Label header = new Label(title);
                header.style.fontSize = 15;
                header.style.marginBottom = 10;
                header.style.customCss = "font-weight:600;";
                Add(header);
            }
        }
    }

    public class ProgressBar : VisualElement
    {
        public int value { get; set; }
        public int highValue { get; set; } = 100;
        public string title { get; set; } = string.Empty;
        public string barColor { get; set; } = "#2ecc71";

        public ProgressBar(int current, int max, string label = "", string color = "#2ecc71") : base("div")
        {
            value = current;
            highValue = max;
            title = label;
            barColor = color;
            style.marginTop = 6;
            style.marginBottom = 6;
        }

        public override void RenderTo(StringBuilder sb)
        {
            if (!visible) return;
            int pct = highValue > 0 ? Math.Clamp((int)((double)value / highValue * 100), 0, 100) : 0;

            sb.Append("<div style=\"").Append(style.ToInlineCss()).Append("\">");
            if (!string.IsNullOrEmpty(title))
            {
                sb.Append("<div style=\"font-size:12px;margin-bottom:4px;display:flex;justify-content:space-between;\"><span>")
                  .Append(title).Append("</span><span>").Append(value).Append(" / ").Append(highValue).Append("</span></div>");
            }
            sb.Append("<div style=\"background:rgba(255,255,255,0.1);border-radius:6px;height:10px;overflow:hidden;\">")
              .Append("<div style=\"width:").Append(pct).Append("%;background:").Append(barColor).Append(";height:100%;transition:width 0.2s;\"></div>")
              .Append("</div></div>");
        }
    }

    public class ScrollView : VisualElement
    {
        public ScrollView(int maxHeightPx = 180) : base("div")
        {
            style.padding = 10;
            style.borderRadius = 6;
            style.backgroundColor = "rgba(0,0,0,0.25)";
            style.fontSize = 12;
            style.customCss = "font-family:monospace;max-height:" + maxHeightPx + "px;overflow-y:auto;";
        }

        public void AddLines(List<string> lines)
        {
            Clear();
            if (lines == null || lines.Count == 0)
            {
                Label empty = new Label("Пусто");
                empty.style.customCss = "opacity:0.5;";
                Add(empty);
                return;
            }
            for (int i = 0; i < lines.Count; i++)
            {
                Label line = new Label(lines[i]);
                line.style.marginBottom = 4;
                Add(line);
            }
        }
    }
}
