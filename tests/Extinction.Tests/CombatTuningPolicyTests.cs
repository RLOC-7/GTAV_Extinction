using Extinction.Zombies;
using Xunit;

namespace Extinction.Tests
{
    public class CombatTuningPolicyTests
    {
        [Theory]
        [InlineData("Stationary", 0)]
        [InlineData("Defensive", 1)]
        [InlineData("Offensive", 2)]
        [InlineData("Suicidal", 3)]
        [InlineData("bogus", 1)]
        [InlineData("", 2)]
        public void ParseMovement(string name, int expected)
        {
            Assert.Equal(expected, CombatTuningPolicy.ParseMovement(name, name == "" ? 2 : 1));
        }

        [Theory]
        [InlineData("Near", 0)]
        [InlineData("Medium", 1)]
        [InlineData("Far", 2)]
        [InlineData("bogus", 0)]
        public void ParseRange(string name, int expected)
        {
            Assert.Equal(expected, CombatTuningPolicy.ParseRange(name, 0));
        }

        [Fact]
        public void ValidityRanges()
        {
            Assert.True(CombatTuningPolicy.IsValidMovement(0));
            Assert.True(CombatTuningPolicy.IsValidMovement(3));
            Assert.False(CombatTuningPolicy.IsValidMovement(4));
            Assert.True(CombatTuningPolicy.IsValidRange(2));
            Assert.False(CombatTuningPolicy.IsValidRange(3));
        }
    }
}
