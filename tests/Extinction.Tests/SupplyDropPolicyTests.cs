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

        [Fact]
        public void SweptGroundZUsesHighestProbe()
        {
            Assert.Equal(80f, SupplyDropPolicy.SweptGroundZ(30f, 80f), 3);
            Assert.Equal(80f, SupplyDropPolicy.SweptGroundZ(80f, 30f), 3);
            Assert.Equal(30f, SupplyDropPolicy.SweptGroundZ(30f, 30f), 3);
        }

        [Theory]
        [InlineData(1.0f, 8f, 100f, 4f, 1.0f)]   // far above ground: unchanged
        [InlineData(1.0f, 8f, 10f, 4f, 0.5f)]    // near + fast: clamped to 4m step
        [InlineData(1.0f, 2f, 10f, 4f, 1.0f)]    // near but slow: unchanged
        [InlineData(1.0f, 8f, 0f, 4f, 1.0f)]     // already at ground: unchanged
        [InlineData(1.0f, 8f, 10f, 0f, 1.0f)]    // disabled knob: unchanged
        public void ClampFallDt(float dt, float fallSpeed, float dist, float maxStep, float expected)
        {
            Assert.Equal(expected, SupplyDropPolicy.ClampFallDt(dt, fallSpeed, dist, maxStep), 3);
        }
    }
}
