using Extinction.World;
using Xunit;

namespace Extinction.Tests
{
    public class EventPolicyTests
    {
        [Theory]
        [InlineData(10000, null, 60000, 0.001, 0.004, true)]
        [InlineData(10000, 9000L, 60000, 0.001, 0.004, false)]
        [InlineData(100000, null, 60000, 0.001, 0.004, true)]
        [InlineData(100000, null, 60000, 0.5, 0.004, false)]
        [InlineData(100000, null, 60000, 0.001, 0.0, false)]
        [InlineData(-5000, -10000L, 6000, 0.001, 0.004, false)]
        [InlineData(-5000, -12000L, 6000, 0.001, 0.004, true)]
        public void TriggerRespectsCooldownAndChance(long now, long? last, long cooldown, double roll, double chance, bool expected)
        {
            Assert.Equal(expected, EventPolicy.ShouldTrigger(now, last, cooldown, roll, chance));
        }

        [Theory]
        [InlineData(0.05, "AirdropMedical")]
        [InlineData(0.20, "AirdropBase")]
        [InlineData(0.70, "Military")]
        public void SupplyTierRolls(double roll, string expected)
        {
            var cfg = new SupplyDropConfig();
            var tier = SupplyDropPolicy.TierForRoll(roll, cfg.MedicalWeight, cfg.BaseWeight);

            Assert.Equal(expected, SupplyDropPolicy.TierTable(tier));
        }

        [Fact]
        public void ExpiryChecksDeadline()
        {
            Assert.False(EventPolicy.IsExpired(999, 1000));
            Assert.True(EventPolicy.IsExpired(1000, 1000));
            Assert.False(EventPolicy.IsExpired(99999, null));
            Assert.False(EventPolicy.IsExpired(-6000, -5000));
            Assert.True(EventPolicy.IsExpired(-5000, -6000));
        }

        [Theory]
        [InlineData(22f, 6, 18, true)]
        [InlineData(3.9f, 6, 18, true)]
        [InlineData(4f, 6, 18, true)]
        [InlineData(6f, 6, 18, false)]
        [InlineData(12f, 6, 18, false)]
        [InlineData(18f, 6, 18, true)]
        [InlineData(12f, 12, 12, false)]
        public void DirectorNightFollowsSunriseSunset(float hour, int sunrise, int sunset, bool expected)
        {
            Assert.Equal(expected, EventDirectorPolicy.IsNight(hour, sunrise, sunset));
        }

        [Theory]
        [InlineData(22f, 2.0, 2.0)]
        [InlineData(12f, 2.0, 1.0)]
        [InlineData(22f, -1.0, 0.0)]
        public void DirectorNightFactor(float hour, double mult, double expected)
        {
            Assert.Equal(expected, EventDirectorPolicy.NightFactor(hour, 6, 18, mult));
        }

        [Theory]
        [InlineData("High", true, 1.5)]
        [InlineData("high", true, 1.5)]
        [InlineData("Safe", true, 0.0)]
        [InlineData("Low", true, 1.0)]
        [InlineData("Extreme", true, 9.0)]
        [InlineData("Extreme", false, 2.0)]
        [InlineData("Bogus", true, 2.0)]
        public void DirectorThreatFactor(string threat, bool inZone, double expected)
        {
            var cfg = new EventDirectorConfig
            {
                ThreatMultSafe = 0.0,
                ThreatMultLow = 1.0,
                ThreatMultMedium = 1.0,
                ThreatMultHigh = 1.5,
                ThreatMultExtreme = 9.0,
                ThreatMultWilderness = 2.0
            };
            Assert.Equal(expected, EventDirectorPolicy.ThreatFactor(threat, inZone, cfg));
        }

        [Theory]
        [InlineData(0.004, 2.0, 1.5, 0.012)]
        [InlineData(0.004, 1.0, 1.0, 0.004)]
        [InlineData(0.9, 2.0, 2.0, 1.0)]
        [InlineData(0.0, 2.0, 2.0, 0.0)]
        [InlineData(0.004, 0.0, 1.5, 0.0)]
        public void DirectorEffectiveChanceClamps(double baseChance, double night, double threat, double expected)
        {
            Assert.Equal(expected, EventDirectorPolicy.EffectiveChance(baseChance, night, threat), 9);
        }

        [Theory]
        [InlineData(0f, 0f, true)]
        [InlineData(0f, 2f, false)]
        [InlineData(2f, 2f, true)]
        [InlineData(5f, 2f, true)]
        public void DirectorSpeedGate(float speed, float min, bool expected)
        {
            Assert.Equal(expected, EventDirectorPolicy.SpeedGatePass(speed, min));
        }
    }
}
