using System;
using System.Collections.Generic;

namespace HomeDockGlobal
{
    public class DebugState
    {
        public DateTime StartTimeUtc { get; set; } = DateTime.UtcNow;
        public List<string> Logs { get; set; } = new List<string>();

        public void AddLog(string message)
        {
            string time = DateTime.Now.ToString("HH:mm:ss");
            Logs.Insert(0, "[" + time + "] " + message);
            if (Logs.Count > 15) Logs.RemoveAt(Logs.Count - 1);
        }
    }
}
