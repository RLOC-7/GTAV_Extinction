using Extinction.Survival;
using Xunit;

namespace Extinction.Tests
{
    public class BloodPolicyTests
    {
        [Theory]
        [InlineData(19.9, true)]
        [InlineData(20.0, false)]
        [InlineData(100.0, false)]
        public void HealthDrainsBelowThreshold(double blood, bool expected)
        {
            Assert.Equal(expected, BloodPolicy.ShouldDrainHealth(blood, 20.0));
        }

        [Theory]
        [InlineData(49.9, true)]
        [InlineData(50.0, false)]
        [InlineData(100.0, false)]
        public void SprintLocksBelowThreshold(double blood, bool expected)
        {
            Assert.Equal(expected, BloodPolicy.ShouldLockSprint(blood, 50.0));
        }
    }
}
