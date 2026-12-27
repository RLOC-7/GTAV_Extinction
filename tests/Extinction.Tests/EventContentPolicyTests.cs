using Extinction.World;
using Xunit;

namespace Extinction.Tests
{
    public class EventContentPolicyTests
    {
        [Theory]
        [InlineData(true, true, true)]
        [InlineData(true, false, false)]
        [InlineData(false, true, false)]
        [InlineData(false, false, false)]
        public void RaidersBaseRequiresBothEventToggles(bool eventsEnabled, bool raidersEnabled, bool expected)
        {
            Assert.Equal(expected, RaidersPolicy.ShouldStartBase(eventsEnabled, raidersEnabled));
        }

        [Theory]
        [InlineData(0.0, 6, 10, 6)]
        [InlineData(0.999999, 6, 10, 10)]
        [InlineData(0.5, 6, 10, 8)]
        [InlineData(0.3, 10, 6, 10)]
        public void OutbreakRollCount(double roll, int min, int max, int expected)
        {
            Assert.Equal(expected, OutbreakPolicy.RollCount(roll, min, max));
        }

        [Theory]
        [InlineData(8, true, 1.5, 12)]
        [InlineData(8, false, 1.5, 8)]
        [InlineData(8, true, 0.0, 0)]
        public void OutbreakNightScale(int count, bool isNight, double mult, int expected)
        {
            Assert.Equal(expected, OutbreakPolicy.ScaleForNight(count, isNight, mult));
        }

        [Theory]
        [InlineData(10, 3, 3)]
        [InlineData(2, 10, 2)]
        [InlineData(5, -1, 0)]
        public void OutbreakHeadroomClamp(int count, int headroom, int expected)
        {
            Assert.Equal(expected, OutbreakPolicy.ClampToHeadroom(count, headroom));
        }

        [Theory]
        [InlineData(10f, 25f, true)]
        [InlineData(25f, 25f, false)]
        [InlineData(10f, 0f, false)]
        public void LootersAggro(float dist, float aggro, bool expected)
        {
            Assert.Equal(expected, LootersPolicy.ShouldAttack(dist, aggro));
        }

        [Theory]
        [InlineData(3f, 0f, 0f, 4f, true)]
        [InlineData(4f, 0f, 0f, 4f, true)]
        [InlineData(4.1f, 0f, 0f, 4f, false)]
        [InlineData(0f, 0f, 0f, 0f, false)]
        public void LootersArrival(float dx, float dy, float dz, float radius, bool expected)
        {
            Assert.Equal(expected, LootersPolicy.HasArrived(dx, dy, dz, radius));
        }

        [Fact]
        public void LootersModelsCycleAndParse()
        {
            var models = new[] { "A", "B" };
            Assert.Equal("A", LootersPolicy.ModelForSlot(models, 0, "F"));
            Assert.Equal("B", LootersPolicy.ModelForSlot(models, 1, "F"));
            Assert.Equal("A", LootersPolicy.ModelForSlot(models, 2, "F"));
            Assert.Equal("F", LootersPolicy.ModelForSlot(null, 0, "F"));
            Assert.Equal(new[] { "X", "Y" }, LootersPolicy.ParseModels("X, Y", models));
            Assert.Equal(models, LootersPolicy.ParseModels("  ", models));
        }

        [Theory]
        [InlineData(10, 4, 4)]
        [InlineData(2, 4, 2)]
        [InlineData(-1, 4, 0)]
        public void RescueAttackerLimit(int headroom, int max, int expected)
        {
            Assert.Equal(expected, RescuePolicy.AttackerLimit(headroom, max));
        }

        [Theory]
        [InlineData(30f, 30f, true)]
        [InlineData(30.1f, 30f, false)]
        [InlineData(5f, 0f, false)]
        public void RescueRange(float dist, float radius, bool expected)
        {
            Assert.Equal(expected, RescuePolicy.PlayerInRescueRange(dist, radius));
        }

        [Theory]
        [InlineData(0.0, 4, 4, 4)]
        [InlineData(0.999999, 4, 4, 4)]
        [InlineData(0.0, 2, 5, 2)]
        [InlineData(0.999999, 2, 5, 4)]
        [InlineData(0.5, 5, 2, 4)]
        [InlineData(0.5, 1, 100, 3)]
        public void RaidersSquadSize(double roll, int min, int max, int expected)
        {
            Assert.Equal(expected, RaidersPolicy.SquadSize(roll, min, max));
        }

        [Theory]
        [InlineData(0.0, 2, 5, 2)]
        [InlineData(0.999999, 2, 100, 4)]
        [InlineData(0.5, 8, 2, 4)]
        [InlineData(0.5, -2, 0, 1)]
        public void HuntersSquadSizeIsBoundedByVehicleSeats(double roll, int min, int max, int expected)
        {
            Assert.Equal(expected, HuntersPolicy.SquadSize(roll, min, max));
        }

        [Theory]
        [InlineData("Hi {0}", "Hi {0}", new object[] { "X" }, "Hi X")]
        [InlineData("Sem args {0}", "Sem args {0}", new object[0], "Sem args {0}")]
        [InlineData("{0", "Fallback", new object[] { "X" }, "Fallback")]
        [InlineData(null, "Fallback", new object[] { "X" }, "Fallback")]
        [InlineData("  ", "Fallback", new object[] { "X" }, "Fallback")]
        [InlineData("{1}", "Só {0}", new object[] { "X" }, "Só {0}")]
        public void EventTextFormatsSafely(string template, string fallback, object[] args, string expected)
        {
            Assert.Equal(expected, EventText.SafeFormat(template, fallback, args));
        }

        [Theory]
        [InlineData("  texto  ", "F", "  texto  ")]
        [InlineData(null, "F", "F")]
        [InlineData("", "F", "F")]
        public void EventTextDefaults(string value, string fallback, string expected)
        {
            Assert.Equal(expected, EventText.OrDefault(value, fallback));
        }

        [Theory]
        [InlineData("0,2", 3, new[] { 0, 2 })]
        [InlineData("0, 2, 9, -1, x, 2", 3, new[] { 0, 2 })]
        [InlineData("", 3, new int[0])]
        [InlineData("1", 0, new int[0])]
        public void ConvoyRouteWhitelistParses(string raw, int count, int[] expected)
        {
            Assert.Equal(expected, ConvoyRoutePolicy.ParseRouteIds(raw, count));
        }

        [Theory]
        [InlineData(0.0, new int[0], 3, 0)]
        [InlineData(0.999999, new int[0], 3, 2)]
        [InlineData(0.0, new[] { 2 }, 3, 2)]
        [InlineData(0.999999, new[] { 0, 2 }, 3, 2)]
        [InlineData(0.0, new[] { 9 }, 3, 0)]
        [InlineData(0.5, null, 0, -1)]
        public void ConvoyRoutePickRespectsWhitelist(double roll, int[] ids, int count, int expected)
        {
            Assert.Equal(expected, ConvoyRoutePolicy.PickRouteFrom(roll, ids, count));
        }
    }
}
