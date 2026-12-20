using Extinction.Core;

namespace Extinction.Zombies
{
    /// <summary>
    /// Pure rules deciding when a tracked zombie should be removed from the
    /// world. Keeps despawn logic testable; the adapter feeds the runtime
    /// facts (engagement state, visibility, time since death).
    /// </summary>
    public static class ZombieDespawnPolicy
    {
        /// <summary>
        /// Decides whether the given zombie should be despawned now. Dead
        /// zombies are kept for a short grace period so corpses can be seen,
        /// while alive zombies only leave when they are far away and no longer
        /// relevant to the player (not engaged, not visible).
        /// </summary>
        public static bool ShouldDespawn(
            ZombieDespawnConfig config,
            long nowMs,
            ZombieStatus zombie,
            WorldPosition playerPosition,
            bool isEngaged,
            bool isVisible,
            bool isImportant = false)
        {
            return ShouldDespawn(config, nowMs, zombie, playerPosition, isEngaged, isVisible, isImportant, 0, 0);
        }

        public static bool ShouldDespawn(
            ZombieDespawnConfig config,
            long nowMs,
            ZombieStatus zombie,
            WorldPosition playerPosition,
            bool isEngaged,
            bool isVisible,
            bool isImportant,
            long lastSeenMs,
            long lastLootMs)
        {
            if (config == null || zombie == null)
            {
                return false;
            }

            if (zombie.State == ZombieState.Dead)
            {
                // A scheduled get-up owns the corpse until it fires.
                if (zombie.ReviveAtMs > 0) return false;
                long deadFor = Core.GameClock.ElapsedMs(nowMs, zombie.DeathTimeMs);
                if (deadFor < config.DeadDespawnDelayMs) return false;
                if (lastLootMs > 0 && Core.GameClock.ElapsedMs(nowMs, lastLootMs) < config.CorpseLootGraceMs
                    && deadFor < config.CorpseLootCapMs) return false;
                var distance = zombie.Position.DistanceTo(playerPosition);
                if (isVisible && deadFor < config.CorpseLootCapMs && distance <= config.CorpseCullDistance) return false;
                return true;
            }

            // Important actors (horde members) skip distance culling while
            // relevant, but after ImportantDespawnTimeoutMs without being
            // seen they may be culled too, so an abandoned off-map horde
            // does not hold population slots forever.
            if (isImportant)
            {
                long lastSeen = zombie.LastSeenMs > 0 ? zombie.LastSeenMs : zombie.SpawnTimeMs;
                if (Core.GameClock.ElapsedMs(nowMs, lastSeen) < config.ImportantDespawnTimeoutMs)
                {
                    return false;
                }
            }

            if (Core.GameClock.ElapsedMs(nowMs, zombie.ExemptUntilMs) < 0)
            {
                return false;
            }

            if (isEngaged || isVisible)
            {
                return false;
            }

            if (lastSeenMs > 0 && Core.GameClock.ElapsedMs(nowMs, lastSeenMs) < config.SeenGraceMs)
            {
                return false;
            }

            return zombie.Position.DistanceTo(playerPosition) > config.CullDistance;
        }
    }
}