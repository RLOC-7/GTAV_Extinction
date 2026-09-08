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
    }
}