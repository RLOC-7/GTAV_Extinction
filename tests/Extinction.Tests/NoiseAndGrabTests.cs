using Extinction.Noise;
using Extinction.Zombies;
using Xunit;

namespace Extinction.Tests
{
    public class NoiseAndGrabTests
    {
        [Theory]
        [InlineData("WEAPON_PISTOL", 60.0)]
        [InlineData("WEAPON_SMG", 80.0)]
        [InlineData("WEAPON_CARBINERIFLE", 120.0)]
        [InlineData("WEAPON_PUMPSHOTGUN", 100.0)]
        [InlineData("WEAPON_SNIPERRIFLE", 150.0)]
        [InlineData("WEAPON_RPG", 200.0)]
        [InlineData("WEAPON_KNIFE", 10.0)]
        [InlineData("WEAPON_UNARMED", 10.0)]
        [InlineData("WEAPON_NOPE", 90.0)]
        public void GunshotRadiusByCaliber(string weapon, double expected)
        {
            Assert.Equal(expected, WeaponNoisePolicy.GunshotRadius(weapon, 90.0));
        }

        [Theory]
        [InlineData(15.0, 15.0)]
        [InlineData(0.0, 0.0)]
        [InlineData(-5.0, 0.0)]
        public void SuppressedRadius(double configured, double expected)
        {
            Assert.Equal(expected, WeaponNoisePolicy.SuppressedRadius(configured));
        }

        [Fact]
        public void MovementRadiusLevels()
        {
            Assert.Equal(40.0, WeaponNoisePolicy.MovementRadius(true, false, false));
            Assert.Equal(25.0, WeaponNoisePolicy.MovementRadius(false, true, false));
            Assert.Equal(10.0, WeaponNoisePolicy.MovementRadius(false, false, true));
            Assert.Equal(0.0, WeaponNoisePolicy.MovementRadius(false, false, false));
        }

        [Fact]
        public void BruteGrabsByDefault()
        {
            var brute = ZombieTypeConfigParser.Build(null, ZombieType.Brute);
            Assert.Equal(0.3, brute.GrabChance);
            var walker = ZombieTypeConfigParser.Build(null, ZombieType.Walker);
            Assert.Equal(0.0, walker.GrabChance);
        }
    }
}
