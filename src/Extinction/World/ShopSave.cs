using System;
using System.Collections.Generic;
using System.Text;

namespace Extinction.World
{
    /// <summary>
    /// Pure persistence for unlocked shop doors (sidecar extinction_shops.ini).
    /// No game API; unit-testable.
    /// </summary>
    public static class ShopSave
    {
        public static string Format(IEnumerable<string> unlocked)
        {
            var sb = new StringBuilder();
            sb.AppendLine("SaveVersion=" + Core.SaveFiles.SaveVersion);
            sb.AppendLine("[ShopsUnlocked]");
            var names = new List<string>();
            if (unlocked != null)
            {
                foreach (var key in unlocked)
                {
                    if (!string.IsNullOrWhiteSpace(key)) names.Add(key.Trim());
                }
            }
            names.Sort(StringComparer.OrdinalIgnoreCase);
            sb.AppendLine("unlocked=" + string.Join(",", names.ToArray()));
            return sb.ToString();
        }

        public static bool TryParse(string text, out HashSet<string> unlocked)
        {
            unlocked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(text)) return false;

            bool found = false;
            string section = string.Empty;
            foreach (var raw in text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";")) continue;
                if (line.StartsWith("[") && line.EndsWith("]"))
                {
                    section = line.Substring(1, line.Length - 2).Trim();
                    continue;
                }
                if (!section.Equals("ShopsUnlocked", StringComparison.OrdinalIgnoreCase)) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                if (!line.Substring(0, eq).Trim().Equals("unlocked", StringComparison.OrdinalIgnoreCase)) continue;
                found = true;
                foreach (var part in line.Substring(eq + 1).Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    var key = part.Trim();
                    if (key.Length > 0) unlocked.Add(key);
                }
            }

            return found;
        }
    }
}
