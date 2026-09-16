namespace Extinction.World
{
    /// <summary>
    /// Fase B2: tunable knobs for the base-raiders event ([Event.Raiders]).
    /// Loadout holds weapon names (WEAPON_*); empty keeps the legacy Mk2 set.
    /// CrateTables drives one loot crate per table. Defaults reproduce the
    /// legacy hardcoded behavior.
    /// </summary>
    public sealed class RaidersConfig
    {
        public string[] Models = new[] { "S_M_M_SECURITY_01", "S_M_M_MARINE_01" };
        public string[] Loadout = new string[0];
        public int Ammo = 300;
        public int Garrison = 8;
        public int SquadMin = 4;
        public int SquadMax = 4;
        public string Vehicle = "INSURGENT";
        public float GarrisonRingMin = 5f;
        public float GarrisonRingMax = 15f;
        public float CrateRingMin = 3f;
        public float CrateRingMax = 6f;
        public string CrateModel = "ch_prop_ch_crate_01a";
        public string[] CrateTables = new[] { "Military", "AirdropMedical" };
        public float CrateSpotRadius = 4f;
        public long RaidLifeMs = 600000;
        public float RaidSpeed = 20f;
        public float ArriveM = 30f;
        public long RetaskMs = 5000;
        public long BaseCheckMs = 60000;
        public float GarrisonRespawnM = 200f;
        // Fase C sensorial.
        public string BlipColor = "Red";
        public string BlipName = "Saqueadores";
        public string BaseBlipName = "Base saqueadora";
        public string NotifyRaid = "Saqueadores avistados!";
        public string NotifyBaseRaid = "Saqueadores a caminho da sua base!";
        public string NotifyArrived = "Saqueadores desembarcaram!";
    }

    /// <summary>
    /// Pure rules for the base-raiders event. No game API; unit-testable.
    /// </summary>
    public static class RaidersPolicy
    {
        /// <summary>Whether the raid force reached its target (2D distance).</summary>
        public static bool HasArrived(float dx, float dy, float radiusM)
        {
            if (radiusM <= 0) return false;
            return dx * dx + dy * dy <= radiusM * radiusM;
        }

        /// <summary>Raid squad size from a 0..1 roll within [min, max].</summary>
        public static int SquadSize(double roll, int min, int max)
        {
            if (max < min) max = min;
            if (min < 0) min = 0;
            if (roll < 0) roll = 0;
            if (roll >= 1) roll = 0.999999;
            return min + (int)System.Math.Floor(roll * (max - min + 1));
        }
    }
}
