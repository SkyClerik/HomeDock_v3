using System;
using System.Collections.Generic;
using System.Text;

namespace HomeDockUi
{
    // --- Поле ввода текста (аналог Unity TextField) ---
    public class TextField : VisualElement
    {
        public string label { get; set; }
        public string value { get; set; }
        public string placeholder { get; set; }
        public Action<string>? onValueChanged { get; set; }

        public TextField(string labelText, string fieldName, string initialValue = "", string placeholderText = "", Action<string>? onChanged = null) : base("div")
        {
            label = labelText;
            name = fieldName;
            value = initialValue;
            placeholder = placeholderText;
            onValueChanged = onChanged;
            style.marginBottom = 8;
        }

        protected virtual string GetInputAttributes()
        {
            return "type=\"text\"";
        }

        public override void RenderTo(StringBuilder sb)
        {
            if (!visible) return;
            sb.Append("<div style=\"").Append(style.ToInlineCss()).Append("\">");
            if (!string.IsNullOrEmpty(label))
            {
                sb.Append("<label style=\"display:block;font-size:12px;margin-bottom:4px;opacity:0.85;\">").Append(label).Append("</label>");
            }

            sb.Append("<input ").Append(GetInputAttributes())
              .Append(" data-cs-field=\"").Append(name).Append('"')
              .Append(" value=\"").Append((value ?? "").Replace("\"", "&quot;")).Append('"');

            if (!string.IsNullOrEmpty(placeholder))
            {
                sb.Append(" placeholder=\"").Append(placeholder.Replace("\"", "&quot;")).Append('"');
            }
            if (onValueChanged != null)
            {
                sb.Append(" data-cs-change=\"").Append(onValueChanged.Method.Name).Append('"');
            }

            sb.Append(" style=\"width:100%;padding:7px 10px;border-radius:6px;border:1px solid rgba(255,255,255,0.18);background:rgba(0,0,0,0.25);color:#fff;font-size:13px;\">");
            sb.Append("</div>");
        }
    }

    // --- Поле ввода только целых чисел (аналог Unity IntegerField) ---
    public class IntegerField : TextField
    {
        public int intValue { get; set; }
        public int? minValue { get; set; }
        public int? maxValue { get; set; }

        public IntegerField(string labelText, string fieldName, int initialValue = 0, Action<int>? onChanged = null)
            : base(labelText, fieldName, initialValue.ToString())
        {
            intValue = initialValue;
            if (onChanged != null)
            {
                SetAttribute("data-cs-change", onChanged.Method.Name);
            }
        }

        protected override string GetInputAttributes()
        {
            StringBuilder attr = new StringBuilder("type=\"number\" step=\"1\"");
            if (minValue.HasValue) attr.Append(" min=\"").Append(minValue.Value).Append('"');
            if (maxValue.HasValue) attr.Append(" max=\"").Append(maxValue.Value).Append('"');
            // Блокируем ввод точек, запятых и букв 'e' на уровне браузера
            attr.Append(" onkeydown=\"if(event.key==='.'||event.key===','||event.key==='e'||event.key==='E')event.preventDefault();\"");
            if (_attributes.TryGetValue("data-cs-change", out string? changeMethod))
            {
                attr.Append(" data-cs-change=\"").Append(changeMethod).Append('"');
            }
            return attr.ToString();
        }
    }

    // --- Выпадающий список (аналог Unity DropdownField) ---
    public class DropdownField : VisualElement
    {
        public string label { get; set; }
        public List<string> choices { get; set; }
        public string value { get; set; }
        public Action<string>? onValueChanged { get; set; }

        public DropdownField(string labelText, string fieldName, List<string> items, string selectedValue = "", Action<string>? onChanged = null) : base("div")
        {
            label = labelText;
            name = fieldName;
            choices = items ?? new List<string>();
            value = selectedValue;
            onValueChanged = onChanged;
            style.marginBottom = 8;
        }

        public override void RenderTo(StringBuilder sb)
        {
            if (!visible) return;
            sb.Append("<div style=\"").Append(style.ToInlineCss()).Append("\">");
            if (!string.IsNullOrEmpty(label))
            {
                sb.Append("<label style=\"display:block;font-size:12px;margin-bottom:4px;opacity:0.85;\">").Append(label).Append("</label>");
            }

            sb.Append("<select data-cs-field=\"").Append(name).Append('"');
            if (onValueChanged != null)
            {
                sb.Append(" data-cs-change=\"").Append(onValueChanged.Method.Name).Append('"');
            }
            sb.Append(" style=\"width:100%;padding:7px 10px;border-radius:6px;border:1px solid rgba(255,255,255,0.18);background:#1e293b;color:#fff;font-size:13px;\">");

            for (int i = 0; i < choices.Count; i++)
            {
                string opt = choices[i];
                string sel = opt == value ? " selected" : "";
                sb.Append("<option value=\"").Append(opt.Replace("\"", "&quot;")).Append('"').Append(sel).Append('>')
                  .Append(opt).Append("</option>");
            }

            sb.Append("</select></div>");
        }
    }

    // --- Ползунок (аналог Unity Slider) ---
    public class Slider : VisualElement
    {
        public string label { get; set; }
        public int lowValue { get; set; }
        public int highValue { get; set; }
        public int value { get; set; }
        public Action<int>? onValueChanged { get; set; }

        public Slider(string labelText, string fieldName, int min, int max, int currentValue, Action<int>? onChanged = null) : base("div")
        {
            label = labelText;
            name = fieldName;
            lowValue = min;
            highValue = max;
            value = currentValue;
            onValueChanged = onChanged;
            style.marginBottom = 8;
        }

        public override void RenderTo(StringBuilder sb)
        {
            if (!visible) return;
            sb.Append("<div style=\"").Append(style.ToInlineCss()).Append("\">");
            if (!string.IsNullOrEmpty(label))
            {
                sb.Append("<div style=\"font-size:12px;margin-bottom:4px;display:flex;justify-content:space-between;\"><span>")
                  .Append(label).Append("</span><strong>").Append(value).Append("</strong></div>");
            }

            sb.Append("<input type=\"range\" data-cs-field=\"").Append(name).Append('"')
              .Append(" min=\"").Append(lowValue).Append('"')
              .Append(" max=\"").Append(highValue).Append('"')
              .Append(" value=\"").Append(value).Append('"');

            if (onValueChanged != null)
            {
                sb.Append(" data-cs-change=\"").Append(onValueChanged.Method.Name).Append('"');
            }

            sb.Append(" style=\"width:100%;cursor:pointer;\"></div>");
        }
    }

    // --- Переключатель / Чекбокс (аналог Unity Toggle) ---
    public class Toggle : VisualElement
    {
        public string label { get; set; }
        public bool value { get; set; }
        public Action<bool>? onValueChanged { get; set; }

        public Toggle(string labelText, string fieldName, bool isChecked = false, Action<bool>? onChanged = null) : base("label")
        {
            label = labelText;
            name = fieldName;
            value = isChecked;
            onValueChanged = onChanged;
            style.flexDirection = FlexDirection.Row;
            style.alignItems = Align.Center;
            style.gap = 8;
            style.marginBottom = 8;
            style.customCss = "display:flex;align-items:center;gap:8px;cursor:pointer;font-size:13px;";
        }

        public override void RenderTo(StringBuilder sb)
        {
            if (!visible) return;
            sb.Append("<label style=\"").Append(style.ToInlineCss()).Append("\">");
            sb.Append("<input type=\"checkbox\" data-cs-field=\"").Append(name).Append('"');
            if (value) sb.Append(" checked");
            if (onValueChanged != null)
            {
                sb.Append(" data-cs-change=\"").Append(onValueChanged.Method.Name).Append('"');
            }
            sb.Append(" style=\"width:16px;height:16px;\"><span>").Append(label).Append("</span></label>");
        }
    }
}
