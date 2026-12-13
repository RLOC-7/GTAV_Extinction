using System;

namespace Extinction.Zones
{
    public static class DensityPolicy
    {
        public static int DesiredPopulation(int basePopulation, double zoneDensity, int maxGlobal)
        {
            if (maxGlobal <= 0) return 0;
            int desired = (int)Math.Round(Math.Max(0, basePopulation) * Math.Max(0, zoneDensity));
            if (desired < 0) desired = 0;
            if (desired > maxGlobal) desired = maxGlobal;
            return desired;
        }

        public static double HordeChance(double baseChance, double zoneHordeChance)
        {
            return Math.Max(Math.Max(0, baseChance), Math.Max(0, zoneHordeChance));
        }

        public static int ScaleBudget(int budget, double zoneDensity)
        {
            if (budget <= 0) return 0;
            // No floor: low density may suppress conversions entirely.
            return Math.Max(0, (int)Math.Round(budget * Math.Max(0, zoneDensity)));
        }

        public static double ThreatTypeMultiplier(ZoneThreat threat, string typeName)
        {
            if (threat != ZoneThreat.Extreme || string.IsNullOrEmpty(typeName)) return 1.0;
            if (typeName.Equals("Runner", StringComparison.OrdinalIgnoreCase)
                || typeName.Equals("Brute", StringComparison.OrdinalIgnoreCase)
                || typeName.Equals("Soldier", StringComparison.OrdinalIgnoreCase)) return 1.5;
            return 1.0;
        }
    }
}
