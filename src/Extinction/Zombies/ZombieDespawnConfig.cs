namespace Extinction.Zombies
{
    /// <summary>
    /// Despawn tuning. Populated from the <c>[Despawn]</c> configuration
    /// section and consumed by <see cref="ZombieDespawnPolicy"/>.
    /// </summary>
    public sealed class ZombieDespawnConfig
    {
        /// <summary>
        /// Alive zombies farther than this from the player - and no longer
        /// engaged or visible - are removed to keep the population fresh.
        /// </summary>
        public float CullDistance = 120f;

        /// <summary>
        /// Milliseconds a dead zombie lingers before being cleaned up, even
        /// when still close to the player.
        /// </summary>
        public long DeadDespawnDelayMs = 60000;

        /// <summary>
        /// A corpse looted within this window stays even past the base delay.
        /// </summary>
        public long CorpseLootGraceMs = 30000;

        /// <summary>
        /// Hard cap: looted corpses still despawn after this long dead.
        /// </summary>
        public long CorpseLootCapMs = 300000;

        /// <summary>
        /// On-screen protection only applies within this distance; farther
        /// corpses clean up once grace and loot checks pass, even on screen.
        /// </summary>
        public float CorpseCullDistance = 100f;

        /// <summary>
        /// Alive zombies seen within this window are never culled.
        /// </summary>
        public long SeenGraceMs = 10000;

        /// <summary>
        /// Important actors (horde members) are exempt from distance culling,
        /// but after this many milliseconds without being seen by the player
        /// they may be culled too, so a horde abandoned off-map does not hold
        /// population slots forever.
        /// </summary>
        public long ImportantDespawnTimeoutMs = 300000;
    }
}