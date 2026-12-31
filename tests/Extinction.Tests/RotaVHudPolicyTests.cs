using Extinction.RotaVHud;
using System.Drawing;
using System.Globalization;
using Xunit;

namespace Extinction.Tests
{
    public class RotaVHudPolicyTests
    {
        [Fact]
        public void BarColor_ReturnsLow_WhenBelowCritical()
        {
            var color = RotaVHudPolicy.BarColor(10f, 25f, 12f,
                Color.Green, Color.Yellow, Color.Red);
            Assert.Equal(Color.Red, color);
        }

        [Fact]
        public void BarColor_ReturnsMid_WhenBelowLow()
        {
            var color = RotaVHudPolicy.BarColor(20f, 25f, 12f,
                Color.Green, Color.Yellow, Color.Red);
            Assert.Equal(Color.Yellow, color);
        }

        [Fact]
        public void BarColor_ReturnsFull_WhenAboveLow()
        {
            var color = RotaVHudPolicy.BarColor(50f, 25f, 12f,
                Color.Green, Color.Yellow, Color.Red);
            Assert.Equal(Color.Green, color);
        }

        [Fact]
        public void BarColor_ReturnsLow_ExactlyAtCriticalThreshold()
        {
            var color = RotaVHudPolicy.BarColor(12f, 25f, 12f,
                Color.Green, Color.Yellow, Color.Red);
            Assert.Equal(Color.Red, color);
        }

        [Fact]
        public void BarColor_ReturnsMid_ExactlyAtLowThreshold()
        {
            var color = RotaVHudPolicy.BarColor(25f, 25f, 12f,
                Color.Green, Color.Yellow, Color.Red);
            Assert.Equal(Color.Yellow, color);
        }

        [Fact]
        public void FuelTitle_ReturnsReservaPrefix_WhenCritical()
        {
            Color textColor;
            var title = RotaVHudPolicy.FuelTitle(
                "Adder", true, true, 10f, 25f, 12f, Color.Red, out textColor);
            Assert.Equal("RESERVA • Adder", title);
            Assert.Equal(Color.Red, textColor);
        }

        [Fact]
        public void FuelTitle_ReturnsBaixoPrefix_WhenLow()
        {
            Color textColor;
            var title = RotaVHudPolicy.FuelTitle(
                "Adder", true, true, 20f, 25f, 12f, Color.Yellow, out textColor);
            Assert.Equal("BAIXO • Adder", title);
            Assert.Equal(Color.Yellow, textColor);
        }

        [Fact]
        public void FuelTitle_ReturnsNormal_WhenAboveLow()
        {
            Color textColor;
            var title = RotaVHudPolicy.FuelTitle(
                "Adder", true, true, 50f, 25f, 12f, Color.Green, out textColor);
            Assert.Equal("Adder", title);
            Assert.Equal(Color.White, textColor);
        }

        [Fact]
        public void FuelTitle_ReturnsDefaultLabel_WhenHideVehicleLabel()
        {
            Color textColor;
            var title = RotaVHudPolicy.FuelTitle(
                "Adder", false, true, 50f, 25f, 12f, Color.Green, out textColor);
            Assert.Equal("Combustível", title);
        }

        [Fact]
        public void EstimatedRange_ReturnsKm_WhenNotMph()
        {
            var range = RotaVHudPolicy.EstimatedRange(50f, false);
            // 50 * 4.2f = 209.999... -> (int) truncates to 209 due to float precision
            Assert.Equal(209, range);
        }

        [Fact]
        public void EstimatedRange_ReturnsMiles_WhenMph()
        {
            var range = RotaVHudPolicy.EstimatedRange(50f, true);
            // 50 * 4.2f = 209.999... -> (int) truncates to 209 km; 209 / 1.60934 = 129.8 -> 129
            Assert.Equal(129, range);
        }

        [Fact]
        public void Compass_ReturnsCorrectDirections()
        {
            // Segue a mesma lógica do RotaV original: deg = (360 - heading) % 360
            Assert.Equal("N", RotaVHudPolicy.Compass(0f));
            Assert.Equal("NO", RotaVHudPolicy.Compass(45f));
            Assert.Equal("O", RotaVHudPolicy.Compass(90f));
            Assert.Equal("SO", RotaVHudPolicy.Compass(135f));
            Assert.Equal("S", RotaVHudPolicy.Compass(180f));
            Assert.Equal("SE", RotaVHudPolicy.Compass(225f));
            Assert.Equal("L", RotaVHudPolicy.Compass(270f));
            Assert.Equal("NE", RotaVHudPolicy.Compass(315f));
        }

        [Fact]
        public void ResolveCity_ReturnsCorrectCities()
        {
            Assert.Equal("Paleto Bay", RotaVHudPolicy.ResolveCity(0f, 6000f));
            Assert.Equal("Grapeseed", RotaVHudPolicy.ResolveCity(1500f, 4000f));
            Assert.Equal("Sandy Shores", RotaVHudPolicy.ResolveCity(1200f, 3000f));
            Assert.Equal("Chumash", RotaVHudPolicy.ResolveCity(-2500f, 1500f));
            Assert.Equal("Blaine County", RotaVHudPolicy.ResolveCity(0f, 1500f));
            Assert.Equal("Los Santos", RotaVHudPolicy.ResolveCity(0f, 0f));
        }

        [Fact]
        public void FormatWaypointDistance_ReturnsMeters_WhenBelow1km()
        {
            var dist = RotaVHudPolicy.FormatWaypointDistance(500f, false);
            Assert.Equal("500 m", dist);
        }

        [Fact]
        public void FormatWaypointDistance_ReturnsKm_WhenAbove1km()
        {
            var dist = RotaVHudPolicy.FormatWaypointDistance(2500f, false);
            Assert.Equal("2.5 km", dist);
        }

        [Fact]
        public void FormatWaypointDistance_ReturnsMiles_WhenMph()
        {
            var dist = RotaVHudPolicy.FormatWaypointDistance(1609.34f, true);
            Assert.Equal("1.0 mi", dist);
        }
    }
}
