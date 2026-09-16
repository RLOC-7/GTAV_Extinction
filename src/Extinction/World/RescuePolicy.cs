namespace Extinction.World
{
    /// <summary>
    /// Fase B1: tunable knobs for the rescue event ([Event.Rescue]).
    /// Defaults reproduce the legacy hardcoded behavior.
    /// </summary>
    public sealed class RescueConfig
    {
        public float RingMin = 50f;
        public float RingMax = 100f;
        public int AttackersMax = 4;
        public float AttackerRingMin = 5f;
        public float AttackerRingMax = 15f;
        public float ScreamRadius = 80f;
        public long LifeMs = 180000;
        public float ThreatScanM = 30f;
        public float RescueRadiusM = 30f;
        public int RewardGold = 5;
        public int RewardBandage = 1;
        // Fase C sensorial. NotifySaved formats {0} with the gold reward.
        public string BlipSprite = "Standard";
        public string BlipColor = "Green";
        public string BlipName = "Resgate";
        public string NotifyAlert = "Sobrevivente pedindo ajuda!";
        public string NotifyLost = "Nao resistiu...";
        public string NotifySaved = "Resgatado! +{0} ouro";
    }

    /// <summary>
    /// Pure rules for the rescue event: attacker cap and rescue-range check.
    /// No game API; unit-testable.
    /// </summary>
    public static class RescuePolicy
    {
        /// <summary>Attacker pack capped by the population headroom (floor 0).</summary>
        public static int AttackerLimit(int headroom, int max)
        {
            if (headroom < 0) headroom = 0;
            if (max < 0) max = 0;
            return headroom < max ? headroom : max;
        }

        /// <summary>Whether the player is close enough to complete the rescue.</summary>
        public static bool PlayerInRescueRange(float distToTarget, float radiusM)
        {
            if (radiusM <= 0) return false;
            return distToTarget <= radiusM;
        }
    }
}
