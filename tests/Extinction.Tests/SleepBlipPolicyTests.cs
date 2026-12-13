using Extinction.Shelter;
using Xunit;

namespace Extinction.Tests
{
    public class SleepBlipPolicyTests
    {
        [Theory]
        [InlineData(true, 3, true)]
        [InlineData(true, 1, true)]
        [InlineData(true, 0, false)]
        [InlineData(false, 5, false)]
        [InlineData(false, 0, false)]
        public void ShouldWarnBlip(bool enabled, int foes, bool expected)
        {
            Assert.Equal(expected, SleepBlipPolicy.ShouldWarnBlip(enabled, foes));
        }
    }
}
