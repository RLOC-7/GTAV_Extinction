namespace Extinction.Core
{
    /// <summary>
    /// Marker interface for the <see cref="GameContext"/> lifecycle. Each
    /// system can hook into initialization, shutdown, and per-frame ticking.
    /// </summary>
    public interface IGameSystem
    {
        /// <summary>Called once when the mod starts.</summary>
        void Initialize();

        /// <summary>Called every tick; frequency is controlled by the game loop.</summary>
        void Tick();

        /// <summary>Called once when the mod shuts down; release resources here.</summary>
        void Shutdown();
    }
}
