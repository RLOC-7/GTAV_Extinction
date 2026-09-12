using Extinction.Zombies;
using Xunit;

namespace Extinction.Tests
{
    public class ZombieSpawnBudgetTests
    {
        [Theory]
        [InlineData(40, 80)]
        [InlineData(4, 8)]
        [InlineData(0, 8)]
        public void MaxQueueLength(int maxGlobal, int expected)
        {
            Assert.Equal(expected, ZombieSpawnBudget.MaxQueueLength(maxGlobal));
        }

        [Theory]
        [InlineData(0, 0, false, 40, true)]
        [InlineData(39, 0, false, 40, true)]
        [InlineData(40, 0, false, 40, false)]
        [InlineData(30, 9, false, 40, true)]
        [InlineData(30, 10, false, 40, false)]
        [InlineData(39, 0, true, 40, false)]
        [InlineData(0, 80, false, 40, false)]
        [InlineData(0, 0, false, 0, false)]
        public void CanEnqueue(int global, int queued, bool pending, int max, bool expected)
        {
            Assert.Equal(expected, ZombieSpawnBudget.CanEnqueue(global, queued, pending, max));
        }
    }
}
