namespace Extinction.Survival
{
    /// <summary>
    /// Pure rolls for "modded weapon" loot (GTA-free so xUnit can cover it).
    /// A modded weapon is a bonus gun delivered with a suppressor component
    /// when compatible, otherwise a visible tint fallback.
    /// </summary>
    public static class WeaponModPolicy
    {
        public static double ClampChance(double chance)
        {
            if (chance < 0.0) return 0.0;
            if (chance > 1.0) return 1.0;
            return chance;
        }

        public static bool ShouldAttachMod(double roll, double chance)
        {
            double c = ClampChance(chance);
            if (c <= 0.0) return false;
            if (roll < 0.0 || roll >= 1.0) return false;
            return roll < c;
        }

        /// <summary>Visible tint index 1..7 derived from a 0..1 roll.</summary>
        public static int PickTintIndex(double roll)
        {
            if (roll < 0.0) roll = 0.0;
            if (roll >= 1.0) roll = 0.999999;
            int tint = (int)(roll * 7.0) + 1;
            if (tint < 1) return 1;
            if (tint > 7) return 7;
            return tint;
        }
    }
}
