using Extinction.Zombies;
using Xunit;

namespace Extinction.Tests
{
    public class PopulationGateTests
    {
        [Theory]
        [InlineData(20, 40, 20)]
        [InlineData(40, 40, 40)]
        [InlineData(100, 40, 40)]
        [InlineData(0, 40, 40)]
        [InlineData(-5, 40, 40)]
        [InlineData(20, 0, 0)]
        [InlineData(20, 10, 10)]
        public void ResolveCeilingHonorsDirectorAndCap(int directorDesired, int maxGlobal, int expected)
        {
            Assert.Equal(expected, PopulationGate.ResolveCeiling(directorDesired, maxGlobal));
        }
    }
}