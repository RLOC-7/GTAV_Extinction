using Extinction.World;

namespace Extinction.Debug
{
    /// <summary>
    /// Pure label formatting for the admin submenu in the F10 menu (LemonUI). No GTA or
    /// LemonUI types; the HUD only consumes strings. Fully unit-testable.
    /// </summary>
    public static class AdminMenuLabels
    {
        public static string EventLabel(WorldEventType type)
        {
            switch (type)
            {
                case WorldEventType.SupplyDrop: return "Supply drop";
                case WorldEventType.Outbreak: return "Surto";
                case WorldEventType.Convoy: return "Comboio";
                case WorldEventType.Helicopter: return "Helicoptero";
                case WorldEventType.Looters: return "Saqueadores";
                case WorldEventType.Rescue: return "Resgate";
                case WorldEventType.Raiders: return "Saqueadores de base";
                case WorldEventType.Hunters: return "Caçadores";
                default: return type.ToString();
            }
        }

        /// <summary>Live suffix for an event row: [OFF], (ativo N) or (Ns).</summary>
        public static string EventSuffix(EventStatus status)
        {
            if (!status.Enabled) return " [OFF]";
            if (status.ActiveCount > 0) return $" (ativo {status.ActiveCount})";
            if (status.CooldownLeftMs > 0) return $" ({status.CooldownLeftMs / 1000}s)";
            return string.Empty;
        }

        public static string EventRow(WorldEventType type, EventStatus status)
        {
            return EventLabel(type) + EventSuffix(status);
        }

        public static string ZombieLine(int count, int max)
        {
            return $"Zumbis: {count}/{max}";
        }

        public static string PlayerLine(double hunger, double thirst, double fatigue, int level)
        {
            return $"H:{hunger:F0} T:{thirst:F0} F:{fatigue:F0} Nv:{level}";
        }

        public static string ZoneLine(string zoneName, string threat)
        {
            if (string.IsNullOrEmpty(zoneName)) zoneName = "Wilderness";
            if (string.IsNullOrEmpty(threat)) threat = "?";
            return $"Zona: {zoneName} ({threat})";
        }
    }
}
