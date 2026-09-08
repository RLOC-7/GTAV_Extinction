namespace Extinction.Horde
{
    /// <summary>
    /// Contract consumed by the spawner to know how many zombies may be active.
    /// Implemented by <see cref="HordeManager"/> so population is driven by the
    /// <see cref="HordeDirector"/> instead of a fixed cap.
    /// </summary>
    public interface IPopulationDirector
    {
        /// <summary>Current desired zombie population.</summary>
        int DesiredPopulation { get; }
    }
}