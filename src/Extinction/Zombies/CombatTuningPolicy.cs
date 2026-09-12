using System;

namespace Extinction.Zombies
{
    public static class CombatTuningPolicy
    {
        public static int ParseMovement(string name, int fallback)
        {
            if (string.IsNullOrWhiteSpace(name)) return fallback;
            switch (name.Trim().ToUpperInvariant())
            {
                case "STATIONARY": return 0;
                case "DEFENSIVE": return 1;
                case "OFFENSIVE": return 2;
                case "SUICIDAL": return 3;
                default: return fallback;
            }
        }

        public static int ParseRange(string name, int fallback)
        {
            if (string.IsNullOrWhiteSpace(name)) return fallback;
            switch (name.Trim().ToUpperInvariant())
            {
                case "NEAR": return 0;
                case "MEDIUM": return 1;
                case "FAR": return 2;
                default: return fallback;
            }
        }

        public static bool IsValidMovement(int value)
        {
            return value >= 0 && value <= 3;
        }

        public static bool IsValidRange(int value)
        {
            return value >= 0 && value <= 2;
        }
    }
}
