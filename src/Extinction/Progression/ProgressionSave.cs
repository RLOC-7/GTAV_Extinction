using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Extinction.Progression
{
    public static class ProgressionSave
    {
        public static string Serialize(ProgressionState state)
        {
            var sb = new StringBuilder();
            sb.AppendLine("SaveVersion=" + Core.SaveFiles.SaveVersion);
            sb.AppendLine("[Progression]");
            sb.AppendLine("TotalXp=" + Math.Max(0, state.TotalXp));
            sb.AppendLine("Level=" + Math.Max(1, state.Level));
            sb.AppendLine("XpIntoLevel=" + Math.Max(0, state.XpIntoLevel));
            sb.AppendLine("FreePoints=" + Math.Max(0, state.FreePoints));
            sb.AppendLine("Kills=" + Math.Max(0, state.Kills));
            sb.AppendLine("Loots=" + Math.Max(0, state.Loots));
            sb.AppendLine("Crafts=" + Math.Max(0, state.Crafts));
            sb.AppendLine("ZonesDiscovered=" + Math.Max(0, state.ZonesDiscovered));
            sb.AppendLine("Rescues=" + Math.Max(0, state.Rescues));
            sb.AppendLine("[Skills]");
            if (state.Skills != null)
            {
                foreach (var kv in state.Skills)
                {
                    if (!string.IsNullOrEmpty(kv.Key) && kv.Value > 0) sb.AppendLine(kv.Key + "=" + kv.Value);
                }
            }
            sb.AppendLine("[Achievements]");
            if (state.Achievements != null)
            {
                foreach (var kv in state.Achievements)
                {
                    if (!string.IsNullOrEmpty(kv.Key)) sb.AppendLine(kv.Key + "=" + kv.Value);
                }
            }
            sb.AppendLine("[Discovered]");
            if (state.DiscoveredZones != null)
            {
                foreach (var zone in state.DiscoveredZones)
                {
                    if (!string.IsNullOrEmpty(zone)) sb.AppendLine(zone + "=1");
                }
            }
            return sb.ToString();
        }

        public static bool TryParse(string text, ProgressionState state)
        {
            if (string.IsNullOrEmpty(text) || state == null) return false;
            bool recognized = false;
            string section = string.Empty;
            foreach (var rawLine in text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";")) continue;
                if (line.StartsWith("[") && line.EndsWith("]"))
                {
                    section = line.Substring(1, line.Length - 2).Trim();
                    continue;
                }
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                var key = line.Substring(0, eq).Trim();
                var value = line.Substring(eq + 1).Trim();
                if (section.Equals("Progression", StringComparison.OrdinalIgnoreCase))
                {
                    if (TryReadInt(key, "TotalXp", value, v => state.TotalXp = v)) recognized = true;
                    else if (TryReadInt(key, "Level", value, v => state.Level = Math.Max(1, v))) recognized = true;
                    else if (TryReadInt(key, "XpIntoLevel", value, v => state.XpIntoLevel = v)) recognized = true;
                    else if (TryReadInt(key, "FreePoints", value, v => state.FreePoints = v)) recognized = true;
                    else if (TryReadInt(key, "Kills", value, v => state.Kills = v)) recognized = true;
                    else if (TryReadInt(key, "Loots", value, v => state.Loots = v)) recognized = true;
                    else if (TryReadInt(key, "Crafts", value, v => state.Crafts = v)) recognized = true;
                    else if (TryReadInt(key, "ZonesDiscovered", value, v => state.ZonesDiscovered = v)) recognized = true;
                    else if (TryReadInt(key, "Rescues", value, v => state.Rescues = v)) recognized = true;
                }
                else if (section.Equals("Skills", StringComparison.OrdinalIgnoreCase))
                {
                    if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var pts) && pts > 0)
                    {
                        state.Skills[key] = Math.Min(99, pts);
                        recognized = true;
                    }
                }
                else if (section.Equals("Achievements", StringComparison.OrdinalIgnoreCase))
                {
                    if (long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var at))
                    {
                        state.Achievements[key] = at;
                        recognized = true;
                    }
                }
                else if (section.Equals("Discovered", StringComparison.OrdinalIgnoreCase))
                {
                    state.DiscoveredZones.Add(key);
                    recognized = true;
                }
            }
            return recognized;
        }

        private static bool TryReadInt(string key, string expected, string value, Action<int> set)
        {
            if (!key.Equals(expected, StringComparison.OrdinalIgnoreCase)) return false;
            if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v)) return false;
            set(Math.Max(0, v));
            return true;
        }
    }
}
