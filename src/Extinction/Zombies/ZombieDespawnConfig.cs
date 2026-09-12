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
        /// Fresh ex-horde members keep horde exemption this long.
        /// </summary>
        public long ExHordeGraceMs = 60000;
    }
}