using Extinction.Horde;
using Xunit;

namespace Extinction.Tests
{
    public class HordeDirectorTests
    {
        private static HordeDirectorConfig Config()
        {
            return new HordeDirectorConfig
            {
                SunriseHour = 6,
                SunsetHour = 18,
                PopulationDay = 20,
                PopulationNight = 40,
                DayHordeChance = 0.02,
                NightHordeChance = 0.15
            };
        }

        [Fact]
        public void IsNightRespectsSunriseAndSunset()
        {
            var director = new HordeDirector(Config());

            Assert.True(director.IsNight(4f));
            Assert.False(director.IsNight(6f));
            Assert.False(director.IsNight(12f));
            Assert.False(director.IsNight(17.9f));
            Assert.True(director.IsNight(18f));
            Assert.True(director.IsNight(23f));
        }

        [Fact]
        public void DesiredPopulationScalesWithDayNight()
        {
            var director = new HordeDirector(Config());

            Assert.Equal(20, director.DesiredPopulation(12f));
            Assert.Equal(40, director.DesiredPopulation(22f));
        }

        [Fact]
        public void HordeChanceIsHigherAtNight()
        {
            var director = new HordeDirector(Config());

            Assert.Equal(0.02, director.HordeChance(12f));
            Assert.Equal(0.15, director.HordeChance(22f));
        }

        [Fact]
        public void ShouldSpawnUsesChanceRange()
        {
            var director = new HordeDirector(Config());

            Assert.True(director.ShouldSpawnHorde(12f, 0.01));
            Assert.False(director.ShouldSpawnHorde(12f, 0.03));

            Assert.True(director.ShouldSpawnHorde(22f, 0.10));
            Assert.False(director.ShouldSpawnHorde(22f, 0.20));
        }

        [Fact]
        public void RollsOutsideRangeNeverSpawn()
        {
            var director = new HordeDirector(Config());

            Assert.False(director.ShouldSpawnHorde(22f, -0.1));
            Assert.False(director.ShouldSpawnHorde(22f, 1.0));
        }

        [Fact]
        public void NullConfigFallsBackToDefaults()
        {
            var director = new HordeDirector(null);

            Assert.False(director.IsNight(12f));
            Assert.True(director.IsNight(23f));
        }
    }
}