using System;
using System.Collections.Generic;
using System.IO;

namespace HomeDockServer
{
    public class TabScriptContext
    {
        public string TabDirectory { get; }
        public string Action { get; }
        public string PayloadJson { get; }
        public Dictionary<string, object> TabState { get; }

        public TabScriptContext(string tabDirectory, string action, string payloadJson, Dictionary<string, object> tabState)
        {
            TabDirectory = tabDirectory;
            Action = action;
            PayloadJson = payloadJson;
            TabState = tabState;
        }

        public T GetOrCreateState<T>(string key) where T : new()
        {
            if (TabState.ContainsKey(key) && TabState[key] is T existing)
            {
                return existing;
            }
            T created = new T();
            TabState[key] = created;
            return created;
        }

        public string ReadTabFile(string relativePath)
        {
            string fullPath = Path.Combine(TabDirectory, relativePath);
            if (!File.Exists(fullPath)) return string.Empty;
            return File.ReadAllText(fullPath);
        }

        public void WriteTabFile(string relativePath, string content)
        {
            string fullPath = Path.Combine(TabDirectory, relativePath);
            string? dir = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            File.WriteAllText(fullPath, content);
        }

        public List<string[]> ReadCsv(string relativePath)
        {
            List<string[]> rows = new List<string[]>();
            string raw = ReadTabFile(relativePath);
            if (string.IsNullOrEmpty(raw)) return rows;

            string[] lines = raw.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < lines.Length; i++)
            {
                rows.Add(lines[i].Split(';'));
            }
            return rows;
        }
    }
}
