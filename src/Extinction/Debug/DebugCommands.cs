using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Extinction.Debug
{
    /// <summary>
    /// Parses slash-prefixed debug commands (e.g. "/extinction debug on") into
    /// a name and argument list. Pure logic, independent of any UI framework,
    /// kept testable.
    /// </summary>
    public static class DebugCommands
    {
        private const char Prefix = '/';

        /// <summary>
        /// Attempts to parse a raw chat/console input line. Returns true when
        /// the line is a command handled by the mod.
        /// </summary>
        public static bool TryParse(string text, out string command, out IReadOnlyList<string> args)
        {
            command = null;
            args = Array.Empty<string>();

            if (string.IsNullOrWhiteSpace(text) || text[0] != Prefix)
            {
                return false;
            }

            var tokens = text
                .Substring(1)
                .Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);

            if (tokens.Length == 0)
            {
                return false;
            }

            command = NormalizeAlias(tokens[0]);
            args = tokens.Skip(1).ToArray();
            return true;
        }

        private static string NormalizeAlias(string raw)
        {
            return raw.ToLowerInvariant();
        }

        /// <summary>Convenience typed access for boolean switch arguments.</summary>
        public static bool ParseFlag(IReadOnlyList<string> args, bool current)
        {
            if (args == null || args.Count == 0)
            {
                return !current;
            }

            if (string.Equals(args[0], "on", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(args[0], "1", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(args[0], "true", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (string.Equals(args[0], "off", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(args[0], "0", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(args[0], "false", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            return !current;
        }

        /// <summary>Convenience typed access for integer arguments.</summary>
        public static bool TryGetInt(IReadOnlyList<string> args, int index, out int value)
        {
            value = 0;
            if (args == null || index < 0 || index >= args.Count)
            {
                return false;
            }

            return int.TryParse(args[index], NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }
    }
}
