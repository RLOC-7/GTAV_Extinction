namespace Extinction.World
{
    public enum WorldEventType
    {
        SupplyDrop = 0,
        Outbreak = 1,
        Convoy = 2,
        Helicopter = 3,
        Looters = 4,
        Rescue = 5,
        Raiders = 6,
        Hunters = 7,
        FriendlySurvivors = 8,
        Merryweather = 9
    }

    public struct EventStatus
    {
        public WorldEventType Type;
        public bool Enabled;
        public int ActiveCount;
        public long CooldownLeftMs;
    }

    public static class EventPolicy
    {
        public static bool ShouldTrigger(long nowMs, long? lastMs, long cooldownMs, double roll, double chance)
        {
            if (chance <= 0) return false;
            if (roll < 0 || roll >= chance) return false;
            if (lastMs.HasValue && !Core.GameClock.HasElapsed(nowMs, lastMs.Value, cooldownMs)) return false;
            return true;
        }

        public static bool IsExpired(long nowMs, long? expireMs)
        {
            return expireMs.HasValue && Core.GameClock.HasElapsed(nowMs, expireMs.Value, 0);
        }
    }

    /// <summary>
    /// Fase A: global immersive director knobs ([Events]). Pure data, no game
    /// API. Every default reproduces the legacy behavior, so an old ini keeps
    /// working unchanged.
    /// </summary>
    public sealed class EventDirectorConfig
    {
        public bool NotifyEnabled = true;
        public bool EventAudioEnabled = true;
        public bool SafeAllowsRescue = false;
        public double NightChanceMult = 1.0;
        public int SunriseHour = 6;
        public int SunsetHour = 18;
        public float MinPlayerSpeedMps = 0f;
        public double ThreatMultSafe = 1.0;
        public double ThreatMultLow = 1.0;
        public double ThreatMultMedium = 1.0;
        public double ThreatMultHigh = 1.0;
        public double ThreatMultExtreme = 1.0;
        public double ThreatMultWilderness = 1.0;
    }

    /// <summary>
    /// Pure rules for the global event director: night gating (Director
    /// sunrise/sunset convention), per-threat chance scaling, AFK speed gate
    /// and factor composition. No game API; unit-testable.
    /// </summary>
    public static class EventDirectorPolicy
    {
        /// <summary>Night when hour is past sunset or before sunrise (Director convention).</summary>
        public static bool IsNight(float hour, int sunriseHour, int sunsetHour)
        {
            if (sunriseHour < 0 || sunriseHour > 23) sunriseHour = 6;
            if (sunsetHour < 0 || sunsetHour > 23) sunsetHour = 18;
            if (sunriseHour == sunsetHour) return false;
            float h = hour % 24f;
            if (h < 0) h += 24f;
            return h >= sunsetHour || h < sunriseHour;
        }

        /// <summary>Night multiplier at night, 1 by day. Negative values clamp to 0.</summary>
        public static double NightFactor(float hour, int sunriseHour, int sunsetHour, double nightMult)
        {
            if (nightMult < 0) nightMult = 0;
            return IsNight(hour, sunriseHour, sunsetHour) ? nightMult : 1.0;
        }

        /// <summary>Per-threat chance multiplier; outside any zone uses Wilderness.</summary>
        public static double ThreatFactor(string threatName, bool inZone, EventDirectorConfig config)
        {
            if (config == null) return 1.0;
            if (!inZone) return ClampFactor(config.ThreatMultWilderness);
            if (string.IsNullOrEmpty(threatName)) return ClampFactor(config.ThreatMultWilderness);
            string name = threatName.Trim().ToLowerInvariant();
            if (name == "safe") return ClampFactor(config.ThreatMultSafe);
            if (name == "low") return ClampFactor(config.ThreatMultLow);
            if (name == "medium") return ClampFactor(config.ThreatMultMedium);
            if (name == "high") return ClampFactor(config.ThreatMultHigh);
            if (name == "extreme") return ClampFactor(config.ThreatMultExtreme);
            return ClampFactor(config.ThreatMultWilderness);
        }

        /// <summary>Base chance scaled by night and threat factors, clamped to 0..1.</summary>
        public static double EffectiveChance(double baseChance, double nightFactor, double threatFactor)
        {
            if (baseChance <= 0.0) return 0.0;
            if (baseChance >= 1.0) return 1.0;
            if (nightFactor < 0) nightFactor = 0;
            if (threatFactor < 0) threatFactor = 0;
            double scaled = baseChance * nightFactor * threatFactor;
            if (scaled > 1.0) scaled = 1.0;
            return scaled;
        }

        /// <summary>
        /// AFK speed gate: passes when disabled (min &lt;= 0) or the player
        /// moves at least min m/s. Suppresses event rolls while idle in menus.
        /// </summary>
        public static bool SpeedGatePass(float speedMps, float minSpeedMps)
        {
            if (minSpeedMps <= 0f) return true;
            if (speedMps < 0f) speedMps = 0f;
            return speedMps >= minSpeedMps;
        }

        private static double ClampFactor(double value)
        {
            return value < 0 ? 0 : value;
        }
    }
}
