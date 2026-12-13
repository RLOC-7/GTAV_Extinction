using Extinction.World;
using Xunit;

namespace Extinction.Tests
{
    public class AirdropPolicyTests
    {
        [Theory]
        [InlineData(499f, 500f, true)]
        [InlineData(500f, 500f, true)]
        [InlineData(501f, 500f, false)]
        [InlineData(10f, 0f, false)]
        public void ShouldPrepareGatesOnTrigger(float dist, float trigger, bool expected)
        {
            Assert.Equal(expected, AirdropPolicy.ShouldPrepare(dist, trigger));
        }

        [Theory]
        [InlineData(39f, 40f, true)]
        [InlineData(40f, 40f, true)]
        [InlineData(41f, 40f, false)]
        public void ShouldReleaseGatesOnRadius(float dist, float radius, bool expected)
        {
            Assert.Equal(expected, AirdropPolicy.ShouldRelease(dist, radius));
        }

        [Fact]
        public void AlongTrackIsNegativeBeforeTarget()
        {
            // Flying +X toward target at origin.
            float before = AirdropPolicy.AlongTrack(0f, 0f, -100f, 0f, 1f, 0f);
            float after = AirdropPolicy.AlongTrack(0f, 0f, 100f, 0f, 1f, 0f);

            Assert.True(before < 0f);
            Assert.True(after > 0f);
        }

        [Theory]
        [InlineData(-10f, 5f, true)]
        [InlineData(-0.1f, 0f, true)]
        [InlineData(5f, 10f, false)]
        [InlineData(0f, 10f, false)]
        public void HasPassedTargetDetectsCrossing(float prev, float curr, bool expected)
        {
            Assert.Equal(expected, AirdropPolicy.HasPassedTarget(prev, curr));
        }

        [Theory]
        [InlineData(49f, 50f, true)]
        [InlineData(50f, 50f, true)]
        [InlineData(51f, 50f, false)]
        public void BlipVisibleWithinRadius(float dist, float radius, bool expected)
        {
            Assert.Equal(expected, AirdropPolicy.BlipVisible(dist, radius));
        }

        [Theory]
        [InlineData(0.0, 3, 0)]
        [InlineData(0.5, 3, 1)]
        [InlineData(0.99, 3, 2)]
        [InlineData(0.0, 0, -1)]
        [InlineData(0.0, -2, -1)]
        public void SelectLocationIndexCoversList(double roll, int count, int expected)
        {
            Assert.Equal(expected, AirdropPolicy.SelectLocationIndex(roll, count));
        }

        [Theory]
        [InlineData(0, 4, 1000L, 0L, 60000L, true)]
        [InlineData(3, 4, 59000L, 1000L, 60000L, true)]
        [InlineData(4, 4, 2000L, 1000L, 60000L, false)]
        [InlineData(0, 4, 70000L, 1000L, 60000L, false)]
        [InlineData(0, 0, 1000L, 0L, 60000L, false)]
        public void ShouldRetryReleaseGatesAttemptsAndWindow(int attempts, int max, long now, long trigger, long window, bool expected)
        {
            Assert.Equal(expected, AirdropPolicy.ShouldRetryRelease(attempts, max, now, trigger, window));
        }

        [Theory]
        [InlineData(16000L, 1000L, 15000L, true)]
        [InlineData(15000L, 1000L, 15000L, false)]
        [InlineData(5000L, 0L, 15000L, true)]
        public void RetryDueSpacesAttempts(long now, long last, long interval, bool expected)
        {
            Assert.Equal(expected, AirdropPolicy.RetryDue(now, last, interval));
        }

        [Fact]
        public void EveryTierResolvesACrateModel()
        {
            Assert.NotEmpty(SupplyDropPolicy.CrateModels(SupplyDropTier.Military));
            Assert.NotEmpty(SupplyDropPolicy.CrateModels(SupplyDropTier.Medical));
            Assert.NotEmpty(SupplyDropPolicy.CrateModels(SupplyDropTier.Base));
        }

        [Theory]
        [InlineData(60f, 42f, 2520f)]
        [InlineData(60f, 0f, 0f)]
        [InlineData(-5f, 10f, 0f)]
        public void RouteTravelIsSpeedTimesElapsed(float speed, float elapsed, float expected)
        {
            Assert.Equal(expected, AirdropPolicy.RouteTravel(speed, elapsed), 3);
        }

        [Theory]
        [InlineData(2500f, 300f, true)]
        [InlineData(300f, 300f, false)]
        [InlineData(100f, 300f, false)]
        [InlineData(5000f, 0f, false)]
        public void ClampReleaseOriginBeyondMax(float dist, float max, bool expected)
        {
            Assert.Equal(expected, AirdropPolicy.ClampReleaseOrigin(dist, max));
        }

        [Fact]
        public void FilterLocationsByBandKeepsInBand()
        {
            var locs = new System.Collections.Generic.List<AirdropLocation>
            {
                new AirdropLocation { Name = "Near", Position = new Extinction.Core.WorldPosition(100f, 0f, 0f) },
                new AirdropLocation { Name = "Far", Position = new Extinction.Core.WorldPosition(5000f, 0f, 0f) }
            };

            var result = AirdropPolicy.FilterLocationsByBand(
                locs, new Extinction.Core.WorldPosition(0f, 0f, 0f), 400f, 2500f);

            Assert.Empty(result);

            var wide = AirdropPolicy.FilterLocationsByBand(
                locs, new Extinction.Core.WorldPosition(0f, 0f, 0f), 0f, 6000f);

            Assert.Equal(new System.Collections.Generic.List<int> { 0, 1 }, wide);
        }

        [Theory]
        [InlineData(30f, new float[] { 30f, 31f, 29f }, 3f, true)]
        [InlineData(30f, new float[] { 30f, 34f }, 3f, false)]
        [InlineData(30f, new float[] { 30f, 26f }, 3f, false)]
        public void IsFlatEnoughRejectsSteep(float center, float[] samples, float maxDz, bool expected)
        {
            Assert.Equal(expected, AirdropPolicy.IsFlatEnough(center, samples, maxDz));
        }

        [Theory]
        [InlineData(34f, 30f, 0.5f, true)]
        [InlineData(30.2f, 30f, 0.5f, false)]
        [InlineData(29f, 30f, 0.5f, true)]
        public void NeedsSettleDetectsFloatingOrBuried(float crateZ, float groundZ, float tol, bool expected)
        {
            Assert.Equal(expected, AirdropPolicy.NeedsSettle(crateZ, groundZ, tol));
        }

        [Fact]
        public void EvacDestinationRunsAwayFromPlayer()
        {
            AirdropPolicy.EvacDestination(100f, 100f, 100f, 200f, 400f, out float x, out float y);

            Assert.Equal(100f, x, 3);
            Assert.Equal(-300f, y, 3);
        }

        [Fact]
        public void EvacDestinationFallsBackEastOnOverlap()
        {
            AirdropPolicy.EvacDestination(50f, 50f, 50f, 50f, 400f, out float x, out float y);

            Assert.Equal(450f, x, 3);
            Assert.Equal(50f, y, 3);
        }

        [Theory]
        [InlineData(360f, 1000L, 2000L, 350f, true)]
        [InlineData(100f, 1000L, 2000L, 350f, false)]
        [InlineData(100f, 2000L, 2000L, 350f, true)]
        [InlineData(100f, 1000L, 0L, 350f, false)]
        public void ShouldFinishEvacOnDistanceOrTimeout(float dist, long now, long until, float finishM, bool expected)
        {
            Assert.Equal(expected, AirdropPolicy.ShouldFinishEvac(dist, now, until, finishM));
        }

        [Theory]
        [InlineData(180f, 100f, true, 80f, 180f)]   // above clearance: keeps route
        [InlineData(180f, 150f, true, 80f, 230f)]   // hillside: lifted above rock
        [InlineData(180f, 0f, false, 80f, 180f)]    // blind probe: keeps route
        [InlineData(180f, 150f, true, 0f, 180f)]    // disabled clearance: keeps route
        public void FlySafeZ(float routeZ, float terrainZ, bool valid, float clearance, float expected)
        {
            Assert.Equal(expected, AirdropPolicy.FlySafeZ(routeZ, terrainZ, valid, clearance), 3);
        }

        [Theory]
        [InlineData(200f, 150f, true, 30f, false)]  // clear above: release ok
        [InlineData(170f, 150f, true, 30f, true)]   // only 20m over rock: unsafe
        [InlineData(150f, 150f, true, 30f, true)]   // inside rock level: unsafe
        [InlineData(100f, 150f, true, 30f, true)]   // below terrain: unsafe
        [InlineData(100f, 150f, false, 30f, false)] // blind probe: not punished
        public void ReleaseAltUnsafe(float planeZ, float terrainZ, bool valid, float margin, bool expected)
        {
            Assert.Equal(expected, AirdropPolicy.ReleaseAltUnsafe(planeZ, terrainZ, valid, margin));
        }

        [Theory]
        [InlineData(0f, 0f, 3f, 4f, 5f)]
        [InlineData(10f, 10f, 10f, 10f, 0f)]
        [InlineData(-3f, -4f, 0f, 0f, 5f)]
        public void Distance2DIsEuclidean(float x1, float y1, float x2, float y2, float expected)
        {
            Assert.Equal(expected, AirdropPolicy.Distance2D(x1, y1, x2, y2), 3);
        }

        [Fact]
        public void Distance3DIncludesHeight()
        {
            Assert.Equal(13f, AirdropPolicy.Distance3D(0f, 0f, 0f, 3f, 4f, 12f), 3);
        }

        [Theory]
        [InlineData(200f, 0f, 350f, true)]    // inside
        [InlineData(350f, 0f, 350f, true)]    // exactly on the radius
        [InlineData(350.1f, 0f, 350f, false)] // just outside
        [InlineData(0f, 0f, 0f, true)]        // zero radius: same spot only
        [InlineData(1f, 0f, 0f, false)]       // zero radius, 1m away
        public void Within2DIsInclusive(float px, float py, float radius, bool expected)
        {
            Assert.Equal(expected, AirdropPolicy.Within2D(0f, 0f, px, py, radius));
        }

        [Theory]
        [InlineData(900f, 0f, 1f, 0f, 500f, true)]    // 900m past target, limit 500
        [InlineData(400f, 0f, 1f, 0f, 500f, false)]   // still inside the limit
        [InlineData(-900f, 0f, 1f, 0f, 500f, false)]  // behind the target
        [InlineData(0f, 900f, 0f, 1f, 500f, true)]    // any heading direction
        [InlineData(900f, 0f, 0f, 0f, 500f, false)]   // no heading: never past
        public void PassedRouteLimitUsesHeading(
            float posX, float posY, float dirX, float dirY, float limitM, bool expected)
        {
            Assert.Equal(expected, AirdropPolicy.PassedRouteLimit(posX, posY, 0f, 0f, dirX, dirY, limitM));
        }
    }
}
