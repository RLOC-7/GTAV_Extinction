using Extinction.World;
using GTA.Math;
using Xunit;

namespace Extinction.Tests
{
    public class SupplyDropPolicyTests
    {
        [Fact]
        public void DampReleaseVelocityScalesHorizontalOnly()
        {
            var v = SupplyDropPolicy.DampReleaseVelocity(new Vector3(60f, 0f, -5f), 0.15);

            Assert.Equal(9f, v.X, 3);
            Assert.Equal(0f, v.Y, 3);
            Assert.Equal(-5f, v.Z, 3);
        }

        [Fact]
        public void DampReleaseVelocityZeroKillsHorizontal()
        {
            var v = SupplyDropPolicy.DampReleaseVelocity(new Vector3(60f, 40f, -5f), 0.0);

            Assert.Equal(0f, v.X, 3);
            Assert.Equal(0f, v.Y, 3);
            Assert.Equal(-5f, v.Z, 3);
        }

        [Theory]
        [InlineData(-1.0)]
        [InlineData(2.0)]
        public void DampReleaseVelocityClampsFactor(double factor)
        {
            var lo = SupplyDropPolicy.DampReleaseVelocity(new Vector3(60f, 0f, 0f), factor);
            var hi = SupplyDropPolicy.DampReleaseVelocity(new Vector3(60f, 0f, 0f), factor);

            if (factor < 0)
            {
                Assert.Equal(0f, lo.X, 3);
            }
            else
            {
                Assert.Equal(60f, hi.X, 3);
            }
        }
    }
}
