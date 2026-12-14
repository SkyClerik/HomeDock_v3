using System.Collections.Generic;

namespace HomeDockGlobal
{
    public static class JsonHelper
    {
        public static string Escape(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "").Replace("\n", "\\n");
        }

        public static string StringArray(List<string> items)
        {
            List<string> quoted = new List<string>();
            for (int i = 0; i < items.Count; i++)
            {
                quoted.Add("\"" + Escape(items[i]) + "\"");
            }
            return "[" + string.Join(",", quoted) + "]";
        }
    }
}
