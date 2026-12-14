using System.Collections.Generic;
using System.Text;
using HomeDockGlobal;

namespace HomeDockUi
{
    public class VisualElement
    {
        protected readonly string _tagName;
        protected readonly List<string> _classes = new List<string>();
        protected readonly Dictionary<string, string> _attributes = new Dictionary<string, string>();
        protected readonly List<VisualElement> _children = new List<VisualElement>();

        public string name { get; set; } = string.Empty;
        public string text { get; set; } = string.Empty;
        public bool visible { get; set; } = true;
        public StyleSheet style { get; } = new StyleSheet();

        public VisualElement(string tagName = "div")
        {
            _tagName = tagName;
        }

        public VisualElement Add(VisualElement child)
        {
            if (child != null) _children.Add(child);
            return this;
        }

        public void Clear()
        {
            _children.Clear();
        }

        public VisualElement AddToClassList(string className)
        {
            if (!string.IsNullOrWhiteSpace(className) && !_classes.Contains(className))
            {
                _classes.Add(className);
            }
            return this;
        }

        public void SetAttribute(string key, string value)
        {
            _attributes[key] = value;
        }

        public virtual void RenderTo(StringBuilder sb)
        {
            if (!visible) return;

            sb.Append('<').Append(_tagName);

            if (!string.IsNullOrEmpty(name))
            {
                sb.Append(" id=\"").Append(name).Append('"');
            }
            if (_classes.Count > 0)
            {
                sb.Append(" class=\"").Append(string.Join(" ", _classes)).Append('"');
            }

            foreach (KeyValuePair<string, string> kv in _attributes)
            {
                sb.Append(' ').Append(kv.Key).Append("=\"").Append(kv.Value.Replace("\"", "&quot;")).Append('"');
            }

            string inlineCss = style.ToInlineCss();
            if (!string.IsNullOrEmpty(inlineCss))
            {
                sb.Append(" style=\"").Append(inlineCss).Append('"');
            }

            sb.Append('>');

            if (!string.IsNullOrEmpty(text))
            {
                sb.Append(text);
            }

            for (int i = 0; i < _children.Count; i++)
            {
                _children[i].RenderTo(sb);
            }

            sb.Append("</").Append(_tagName).Append('>');
        }

        public string BuildResponse(string targetElementId = "tab-content")
        {
            StringBuilder sb = new StringBuilder();
            RenderTo(sb);
            return "{\"renderHtml\":\"" + JsonHelper.Escape(sb.ToString()) +
                   "\",\"targetId\":\"" + JsonHelper.Escape(targetElementId) + "\"}";
        }
    }
}
