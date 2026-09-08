namespace Extinction.Horde
{
    /// <summary>
    /// Pure decision maker controlling global difficulty, mirroring the project
    /// plan's <c>HordeDirector</c>. Phase 2 drives population and horde
    /// probability from the day/night cycle; later phases may feed combat,
    /// zones and progression into the same inputs.
    /// </summary>
    public sealed class HordeDirector
    {
        private readonly HordeDirectorConfig _config;

        /// <summary>Initializes the director with the given tuning.</summary>
        public HordeDirector(HordeDirectorConfig config)
        {
            _config = config ?? new HordeDirectorConfig();
        }

        /// <summary>True when the given hour of day is night (before sunrise or after sunset).</summary>
        public bool IsNight(float hour)
        {
            return hour >= _config.SunsetHour || hour < _config.SunriseHour;
        }

        /// <summary>Desired ambient population for the given hour of day.</summary>
        public int DesiredPopulation(float hour)
        {
            return IsNight(hour) ? _config.PopulationNight : _config.PopulationDay;
        }

        /// <summary>Chance of spawning a horde on this director tick.</summary>
        public double HordeChance(float hour)
        {
            return IsNight(hour) ? _config.NightHordeChance : _config.DayHordeChance;
        }

        /// <summary>
        /// Decides whether a horde should be spawned now, given the time of day
        /// and a roll in [0,1).
        /// </summary>
        public bool ShouldSpawnHorde(float hour, double roll)
        {
            return roll >= 0 && roll < HordeChance(hour);
        }
    }
}