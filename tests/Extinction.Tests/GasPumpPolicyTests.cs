using System.Collections.Generic;
using Extinction.Core;
using Extinction.World;
using Xunit;

namespace Extinction.Tests
{
    public class GasPumpPolicyTests
    {
        [Fact]
        public void PumpKey_RoundsXYConsistently()
        {
            Assert.Equal("120,-450", GasPumpPolicy.PumpKey(new WorldPosition(120.4f, -450.2f, 30.8f)));
            Assert.Equal("120,-450", GasPumpPolicy.PumpKey(new WorldPosition(119.6f, -449.7f, 12.1f)));
        }

        [Fact]
        public void TryDraw_TracksFiniteReserveAcrossDrawsUntilDry()
        {
            var reserves = new Dictionary<string, double>();
            string key = "250,360";

            Assert.Equal(GasPumpPolicy.DefaultPumpReserveLiters, GasPumpPolicy.GetReserve(reserves, key));

            Assert.True(GasPumpPolicy.TryDraw(reserves, key, 35.0, out double d1, out double rem1));
            Assert.Equal(35.0, d1, 6);
            Assert.Equal(70.0, rem1, 6);

            Assert.True(GasPumpPolicy.TryDraw(reserves, key, 35.0, out double d2, out double rem2));
            Assert.Equal(35.0, d2, 6);
            Assert.Equal(35.0, rem2, 6);

            Assert.True(GasPumpPolicy.TryDraw(reserves, key, 50.0, out double d3, out double rem3));
            Assert.Equal(35.0, d3, 6);
            Assert.Equal(0.0, rem3, 6);

            Assert.False(GasPumpPolicy.TryDraw(reserves, key, 10.0, out double d4, out _));
            Assert.Equal(0.0, d4, 6);
        }
    }
}
