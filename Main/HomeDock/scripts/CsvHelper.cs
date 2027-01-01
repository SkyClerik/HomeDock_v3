using System;
using System.Collections.Generic;

namespace HomeDockGlobal
{
    public static class CsvHelper
    {
        public static List<string[]> ParseText(string rawCsv)
        {
            List<string[]> rows = new List<string[]>();
            if (string.IsNullOrEmpty(rawCsv)) return rows;

            string[] lines = rawCsv.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < lines.Length; i++)
            {
                rows.Add(lines[i].Split(';'));
            }
            return rows;
        }
    }
}
