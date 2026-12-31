using System;

namespace Extinction.Debug
{
    /// <summary>
    /// Pure persistence for the F10 system menu toggles (global infection,
    /// blackout). Stored in a dedicated sidecar ini next to the main config;
    /// the main extinction.ini stays read-only. No game API; unit-testable.
    /// </summary>
    public static class SystemMenuSave
    {
        /// <summary>
        /// Parses a sidecar text. Missing keys keep the provided defaults;
        /// returns false when there is no usable [System] section.
        /// </summary>
        public static bool TryParse(string text, bool defaultInfection, bool defaultBlackout, out bool infection, out bool blackout)
        {
            return TryParse(text, defaultInfection, defaultBlackout, false, false, false, out infection, out blackout, out _, out _, out _);
        }

        public static bool TryParse(
            string text,
            bool defaultInfection,
            bool defaultBlackout,
            out bool infection,
            out bool blackout,
            out bool buildEditMode,
            out bool freemodeEnabled,
            out bool freemodeAutoRestore)
        {
            return TryParse(
                text, defaultInfection, defaultBlackout, false,
                false, false, out infection, out blackout, out buildEditMode, out freemodeEnabled, out freemodeAutoRestore);
        }

        public static bool TryParse(
            string text,
            bool defaultInfection,
            bool defaultBlackout,
            bool defaultBuildEditMode,
            out bool infection,
            out bool blackout,
            out bool buildEditMode,
            out bool freemodeEnabled,
            out bool freemodeAutoRestore)
        {
            return TryParse(
                text, defaultInfection, defaultBlackout, defaultBuildEditMode,
                false, false, out infection, out blackout, out buildEditMode, out freemodeEnabled, out freemodeAutoRestore);
        }

        public static bool TryParse(
            string text,
            bool defaultInfection,
            bool defaultBlackout,
            bool defaultBuildEditMode,
            out bool infection,
            out bool blackout,
            out bool buildEditMode)
        {
            return TryParse(
                text, defaultInfection, defaultBlackout, defaultBuildEditMode,
                false, false, out infection, out blackout, out buildEditMode, out _, out _);
        }

        public static bool TryParse(
            string text,
            bool defaultInfection,
            bool defaultBlackout,
            bool defaultBuildEditMode,
            bool defaultFreemodeEnabled,
            bool defaultFreemodeAutoRestore,
            out bool infection,
            out bool blackout,
            out bool buildEditMode,
            out bool freemodeEnabled,
            out bool freemodeAutoRestore)
        {
            infection = defaultInfection;
            blackout = defaultBlackout;
            buildEditMode = defaultBuildEditMode;
            freemodeEnabled = defaultFreemodeEnabled;
            freemodeAutoRestore = defaultFreemodeAutoRestore;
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

                if (!section.Equals("System", StringComparison.OrdinalIgnoreCase)) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                var key = line.Substring(0, eq).Trim();
                var value = line.Substring(eq + 1).Trim();
                if (key.Equals("Infection", StringComparison.OrdinalIgnoreCase))
                {
                    infection = ParseBool(value, infection);
                    found = true;
                }
                else if (key.Equals("Blackout", StringComparison.OrdinalIgnoreCase))
                {
                    blackout = ParseBool(value, blackout);
                    found = true;
                }
                else if (key.Equals("BuildEditMode", StringComparison.OrdinalIgnoreCase))
                {
                    buildEditMode = ParseBool(value, buildEditMode);
                    found = true;
                }
                else if (key.Equals("FreemodeEnabled", StringComparison.OrdinalIgnoreCase))
                {
                    freemodeEnabled = ParseBool(value, freemodeEnabled);
                    found = true;
                }
                else if (key.Equals("FreemodeAutoRestore", StringComparison.OrdinalIgnoreCase))
                {
                    freemodeAutoRestore = ParseBool(value, freemodeAutoRestore);
                    found = true;
                }
            }

            return found;
        }

        /// <summary>Formats the sidecar text (caller prepends the save version).</summary>
        public static string Format(bool infection, bool blackout)
        {
            return Format(infection, blackout, false, false, false);
        }

        public static string Format(bool infection, bool blackout, bool buildEditMode)
        {
            return Format(infection, blackout, buildEditMode, false, false);
        }

        public static string Format(bool infection, bool blackout, bool buildEditMode, bool freemodeEnabled, bool freemodeAutoRestore)
        {
            return "[System]\r\n"
                + "Infection=" + (infection ? "true" : "false") + "\r\n"
                + "Blackout=" + (blackout ? "true" : "false") + "\r\n"
                + "BuildEditMode=" + (buildEditMode ? "true" : "false") + "\r\n"
                + "FreemodeEnabled=" + (freemodeEnabled ? "true" : "false") + "\r\n"
                + "FreemodeAutoRestore=" + (freemodeAutoRestore ? "true" : "false") + "\r\n";
        }

        public static bool ParseBool(string raw, bool fallback)
        {
            if (string.IsNullOrWhiteSpace(raw)) return fallback;
            switch (raw.Trim().ToLowerInvariant())
            {
                case "true":
                case "1":
                case "on":
                case "yes": return true;
                case "false":
                case "0":
                case "off":
                case "no": return false;
                default: return fallback;
            }
        }
    }
}
