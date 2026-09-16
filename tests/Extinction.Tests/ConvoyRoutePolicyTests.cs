using Extinction.World;
using Xunit;

namespace Extinction.Tests
{
    public class ConvoyRoutePolicyTests
    {
        [Fact]
        public void FormationSlotsTrailBehind()
        {
            var start = new Core.WorldPosition(0f, 0f, 0f);
            var s0 = ConvoyRoutePolicy.FormationSlot(start, 0f, 1f, 0, 15f);
            Assert.Equal(0f, s0.X, 4);
            Assert.Equal(0f, s0.Y, 4);
            var s2 = ConvoyRoutePolicy.FormationSlot(start, 0f, 1f, 2, 15f);
            Assert.Equal(0f, s2.X, 4);
            Assert.Equal(-30f, s2.Y, 4);
            var zero = ConvoyRoutePolicy.FormationSlot(start, 0f, 0f, 3, 15f);
            Assert.Equal(0f, zero.X, 4);
        }

        [Fact]
        public void HasArrivedUsesRadius()
        {
            Assert.True(ConvoyRoutePolicy.HasArrived(10f, 10f, 30f));
            Assert.False(ConvoyRoutePolicy.HasArrived(25f, 25f, 30f));
            Assert.False(ConvoyRoutePolicy.HasArrived(0f, 0f, 0f));
        }

        [Fact]
        public void AdvanceEndsRoute()
        {
            Assert.Equal(1, ConvoyRoutePolicy.Advance(0, 3));
            Assert.Equal(-1, ConvoyRoutePolicy.Advance(2, 3));
            Assert.Equal(-1, ConvoyRoutePolicy.Advance(0, 0));
        }

        [Fact]
        public void RoutesAndPickAreSane()
        {
            var routes = ConvoyRoutePolicy.Routes();
            Assert.Equal(3, routes.Length);
            foreach (var route in routes)
            {
                Assert.True(route.Length >= 2);
            }
            Assert.Equal(0, ConvoyRoutePolicy.PickRoute(0.0, 3));
            Assert.Equal(2, ConvoyRoutePolicy.PickRoute(0.99, 3));
            Assert.Equal(-1, ConvoyRoutePolicy.PickRoute(0.5, 0));
        }
    }
}
