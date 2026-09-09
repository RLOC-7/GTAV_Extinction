using System.Collections.Generic;
using Extinction.Core;
using Extinction.Shelter;
using Xunit;

namespace Extinction.Tests
{
    public class BuildableTests
    {
        private static WorldPosition P(float x, float y, float z = 0f)
        {
            return new WorldPosition(x, y, z);
        }

        [Fact]
        public void CatalogHasSixteenPieces()
        {
            Assert.Equal(16, Buildables.All.Length);
            Assert.Equal("prop_mb_sandblock_01", Buildables.ById("BUILD_SANDBLOCK_1").PropCandidates[0]);
            Assert.False(Buildables.ById("BUILD_SANDBLOCK_3").IsDoor);
            Assert.NotNull(Buildables.ById("BUILD_WALL"));
            Assert.NotNull(Buildables.ById("build_door"));
            Assert.Null(Buildables.ById("BUILD_NOPE"));
            Assert.True(Buildables.ById("BUILD_DOOR").IsDoor);
            Assert.False(Buildables.ById("BUILD_WALL").IsDoor);
        }

        [Fact]
        public void PlacementRespectsCapAndRange()
        {
            var shelter = P(0, 0);
            Assert.True(PlacementPolicy.IsValidSpot(P(10, 0), shelter, 100f, 0, 20));
            Assert.False(PlacementPolicy.IsValidSpot(P(10, 0), shelter, 100f, 20, 20));
            Assert.False(PlacementPolicy.IsValidSpot(P(200, 0), shelter, 100f, 0, 20));
        }

        [Fact]
        public void RotateWraps()
        {
            Assert.Equal(10f, PlacementPolicy.Rotate(350f, 20f), 3);
            Assert.Equal(350f, PlacementPolicy.Rotate(10f, -20f), 3);
        }

        [Fact]
        public void GhostHeightClampsToGroundBand()
        {
            Assert.Equal(10f, PlacementPolicy.ClampGhostZ(10f, 5f));
            Assert.Equal(15f, PlacementPolicy.ClampGhostZ(10f, 15f));
            Assert.Equal(20f, PlacementPolicy.ClampGhostZ(10f, 99f));
        }

        [Fact]
        public void PickupRefundsHalfMinOne()
        {
            var refund = PlacementPolicy.PickupRefund(new Dictionary<string, int> { { "Cloth", 6 }, { "Scrap", 4 } });
            Assert.Equal(3, refund["Cloth"]);
            Assert.Equal(2, refund["Scrap"]);
            var tiny = PlacementPolicy.PickupRefund(new Dictionary<string, int> { { "Cloth", 1 } });
            Assert.Equal(1, tiny["Cloth"]);
        }
    }
}
