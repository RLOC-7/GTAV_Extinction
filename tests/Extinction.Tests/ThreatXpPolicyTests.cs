using Extinction.Progression;
using Xunit;

namespace Extinction.Tests
{
    public class ThreatXpPolicyTests
    {
        [Theory]
        [InlineData("Extreme", true, 1.5)]
        [InlineData("EXTREME", true, 1.5)]
        [InlineData("High", true, 1.25)]
        [InlineData("Medium", true, 1.0)]
        [InlineData("Low", true, 1.0)]
        [InlineData("Safe", true, 1.0)]
        [InlineData("Wilderness", true, 1.0)]
        [InlineData("Extreme", false, 1.0)]
        [InlineData(null, true, 1.0)]
        [InlineData("", true, 1.0)]
        public void MultiplierForThreat(string threat, bool inZone, double expected)
        {
            Assert.Equal(expected, ThreatXpPolicy.MultiplierForThreat(threat, inZone), 9);
        }

        [Theory]
        [InlineData(10, 1.5, 15)]
        [InlineData(10, 1.25, 12)]
        [InlineData(10, 1.0, 10)]
        [InlineData(0, 1.5, 0)]
        [InlineData(-5, 1.5, 0)]
        public void ScaleXp(int baseXp, double mult, int expected)
        {
            Assert.Equal(expected, ThreatXpPolicy.ScaleXp(baseXp, mult));
        }
    }
}
