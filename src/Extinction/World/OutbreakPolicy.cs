using System;

namespace Extinction.World
{
    /// <summary>
    /// Fase B1: tunable knobs for the outbreak event ([Event.Outbreak]).
    /// Defaults reproduce the legacy hardcoded behavior.
    /// </summary>
    public sealed class OutbreakConfig
    {
        public int CountMin = 6;
        public int CountMax = 10;
        public float RingMin = 60f;
        public float RingMax = 120f;
        public float ClusterRadius = 12f;
        public float ScreamRadius = 80f;
        public double NightCountMult = 1.0;
        // Fase C sensorial.
        public string NotifyAlert = "Surto proximo! Corra!";
    }

    /// <summary>
    /// Pure rules for the outbreak event: pack-size roll, night scaling and
    /// population-headroom clamp. No game API; unit-testable.
    /// </summary>
    public static class OutbreakPolicy
    {
        /// <summary>Pack size from a 0..1 roll within [min, max] (inclusive).</summary>
        public static int RollCount(double roll, int min, int max)
        {
            if (max < min) max = min;
            if (min < 0) min = 0;
            if (roll < 0) roll = 0;
            if (roll >= 1) roll = 0.999999;
            return min + (int)Math.Floor(roll * (max - min + 1));
        }

        /// <summary>Night scaling for the pack size (floor 0).</summary>
        public static int ScaleForNight(int count, bool isNight, double nightMult)
        {
            if (!isNight) return count;
            if (nightMult < 0) nightMult = 0;
            return (int)Math.Floor(count * nightMult);
        }

        /// <summary>Clamps the pack to the population headroom (floor 0).</summary>
        public static int ClampToHeadroom(int count, int headroom)
        {
            if (headroom < 0) headroom = 0;
            return Math.Min(count, headroom);
        }
    }
}
