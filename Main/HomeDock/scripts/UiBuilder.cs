using System;
using System.Collections.Generic;
using System.Text;

namespace HomeDockGlobal
{
    public class UiBuilder
    {
        private readonly StringBuilder _sb = new StringBuilder();

        public UiBuilder Header(string title, string buttonsHtml = "")
        {
            _sb.Append("<div class=\"section-header\"><h2 class=\"section-title\"><span>")
               .Append(title)
               .Append("</span></h2><div style=\"display:flex;gap:8px;\">")
               .Append(buttonsHtml)
               .Append("</div></div>");
            return this;
        }

        public UiBuilder BeginCard(string extraStyle = "padding:16px;margin-bottom:12px;")
        {
            _sb.Append("<section class=\"card\" style=\"").Append(extraStyle).Append("\">");
            return this;
        }

        public UiBuilder EndCard()
        {
            _sb.Append("</section>");
            return this;
        }

        public UiBuilder Text(string htmlText, string style = "margin-bottom:8px;")
        {
            _sb.Append("<p style=\"").Append(style).Append("\">").Append(htmlText).Append("</p>");
            return this;
        }

        public UiBuilder ProgressBar(int current, int max, string color = "#2ecc71", string label = "")
        {
            int pct = max > 0 ? Math.Clamp((int)((double)current / max * 100), 0, 100) : 0;
            _sb.Append("<div style=\"margin:8px 0;\">");
            if (!string.IsNullOrEmpty(label))
            {
                _sb.Append("<div style=\"font-size:12px;margin-bottom:4px;display:flex;justify-content:space-between;\"><span>")
                   .Append(label).Append("</span><span>").Append(current).Append(" / ").Append(max).Append("</span></div>");
            }
            _sb.Append("<div style=\"background:rgba(255,255,255,0.1);border-radius:6px;height:10px;overflow:hidden;\">")
               .Append("<div style=\"width:").Append(pct).Append("%;background:").Append(color).Append(";height:100%;transition:width 0.2s;\"></div>")
               .Append("</div></div>");
            return this;
        }

        public UiBuilder Button(string text, string actionName, string payload = "{}", bool isDanger = false)
        {
            string cls = isDanger ? "srv-btn danger" : "srv-btn";
            string safePayload = payload.Replace("\"", "&quot;");
            _sb.Append("<button type=\"button\" class=\"").Append(cls)
               .Append("\" data-cs-action=\"").Append(actionName)
               .Append("\" data-cs-payload=\"").Append(safePayload).Append("\">")
               .Append(text).Append("</button>");
            return this;
        }

        public UiBuilder LogBox(List<string> lines)
        {
            _sb.Append("<div style=\"margin-top:10px;background:rgba(0,0,0,0.25);padding:10px;border-radius:6px;font-family:monospace;font-size:12px;max-height:180px;overflow-y:auto;\">");
            if (lines == null || lines.Count == 0)
            {
                _sb.Append("<div style=\"opacity:0.5;\">Лог пуст</div>");
            }
            else
            {
                for (int i = 0; i < lines.Count; i++)
                {
                    _sb.Append("<div style=\"margin-bottom:4px;\">").Append(lines[i]).Append("</div>");
                }
            }
            _sb.Append("</div>");
            return this;
        }

        public string BuildResponse(string targetElementId = "tab-content")
        {
            return "{\"renderHtml\":\"" + JsonHelper.Escape(_sb.ToString()) +
                   "\",\"targetId\":\"" + JsonHelper.Escape(targetElementId) + "\"}";
        }
    }
}
