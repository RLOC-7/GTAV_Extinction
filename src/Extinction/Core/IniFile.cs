using System;

namespace Extinction.Core
{
    /// <summary>
    /// Comment-preserving INI edits for live settings (HUD position):
    /// replaces or appends a single key without touching anything else.
    /// Pure string operation, unit-testable; callers handle file IO.
    /// </summary>
    public static class IniFile
    {
        /// <summary>
        /// Returns the content with Section/Key set to value. Matching is
        /// case-insensitive; comments, blanks and ordering are preserved.
        /// </summary>
        public static string SetValue(string content, string section, string key, string value)
        {
            if (content == null) content = string.Empty;
            string newline = content.Contains("\r\n") ? "\r\n" : "\n";
            var lines = content.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i].EndsWith("\r", StringComparison.Ordinal))
                    lines[i] = lines[i].Substring(0, lines[i].Length - 1);
            }

            string current = null;
            int headerIndex = -1;
            for (int i = 0; i < lines.Length; i++)
            {
                string trimmed = lines[i].Trim();
                if (trimmed.StartsWith("[", StringComparison.Ordinal) && trimmed.EndsWith("]", StringComparison.Ordinal))
                {
                    current = trimmed.Substring(1, trimmed.Length - 2).Trim();
                    if (string.Equals(current, section, StringComparison.OrdinalIgnoreCase) && headerIndex < 0)
                        headerIndex = i;
                    continue;
                }
                if (headerIndex >= 0 && string.Equals(current, section, StringComparison.OrdinalIgnoreCase))
                {
                    int equals = trimmed.IndexOf('=');
                    if (equals > 0 && string.Equals(trimmed.Substring(0, equals).Trim(), key, StringComparison.OrdinalIgnoreCase))
                    {
                        lines[i] = key + "=" + value;
                        return string.Join(newline, lines);
                    }
                }
                if (headerIndex >= 0 && trimmed.StartsWith("[", StringComparison.Ordinal) && trimmed.EndsWith("]", StringComparison.Ordinal))
                    break;
            }

            var result = new System.Collections.Generic.List<string>(lines);
            if (headerIndex >= 0)
            {
                result.Insert(headerIndex + 1, key + "=" + value);
            }
            else
            {
                if (result.Count > 0 && result[result.Count - 1].Trim().Length > 0) result.Add(string.Empty);
                result.Add("[" + section + "]");
                result.Add(key + "=" + value);
            }
            return string.Join(newline, result);
        }
    }
}
