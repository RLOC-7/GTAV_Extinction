namespace Extinction.Horde
{
    /// <summary>
    /// Difficulty tuning for the <see cref="HordeDirector"/>. Populated from
    /// the <c>[Director]</c> configuration section.
    /// </summary>
    public sealed class HordeDirectorConfig
    {
        /// <summary>Hour at which day starts (night ends).</summary>
        public int SunriseHour = 6;

        /// <summary>Hour at which night starts (day ends).</summary>
        public int SunsetHour = 18;

        /// <summary>Target ambient population during the day.</summary>
        public int PopulationDay = 20;

        /// <summary>Target ambient population during the night.</summary>
        public int PopulationNight = 40;

        /// <summary>Chance per director tick of spawning a horde during the day.</summary>
        public double DayHordeChance = 0.02;

        /// <summary>Chance per director tick of spawning a horde during the night.</summary>
        public double NightHordeChance = 0.15;
    }
}