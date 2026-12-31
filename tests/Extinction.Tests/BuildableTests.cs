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
        public void CatalogHasTwentyPieces()
        {
            Assert.Equal(20, Buildables.All.Length);
            Assert.Equal("prop_mb_sandblock_01", Buildables.ById("BUILD_SANDBLOCK_1").PropCandidates[0]);
            Assert.False(Buildables.ById("BUILD_SANDBLOCK_3").IsDoor);
            Assert.NotNull(Buildables.ById("BUILD_WALL"));
            Assert.NotNull(Buildables.ById("build_door"));
            Assert.Null(Buildables.ById("BUILD_NOPE"));
            Assert.True(Buildables.ById("BUILD_DOOR").IsDoor);
            Assert.False(Buildables.ById("BUILD_WALL").IsDoor);
        }

        [Fact]
        public void PrisonGateReplacesIronGateObject()
        {
            var gate = Buildables.ById("BUILD_IRONGATE");
            Assert.NotNull(gate);
            Assert.True(gate.IsDoor);
            Assert.Equal("prop_gate_prison_01", gate.PropCandidates[0]);
        }

        [Fact]
        public void SandyFenceIsSeparateItem()
        {
            var cerca = Buildables.ById("BUILD_SANDYFENCE");
            Assert.NotNull(cerca);
            Assert.True(cerca.IsDoor);
            Assert.Equal("prop_fnclink_03c", cerca.PropCandidates[0]);
            Assert.Equal("Cerca", Loot.InventoryLabels.DisplayName("BUILD_SANDYFENCE"));
            Assert.Equal("Cerca de madeira", Loot.InventoryLabels.DisplayName("BUILD_FENCE"));
            Assert.Equal("prop_fncwood_01a", Buildables.ById("BUILD_FENCE").PropCandidates[0]);
            Assert.Equal("cs6_01_247_market_railing", Buildables.ById("BUILD_STAIRS").PropCandidates[0]);
        }

        [Fact]
        public void NewFenceAndBridgePiecesResolve()
        {
            var fenceGate = Buildables.ById("BUILD_FENCEGATE");
            Assert.NotNull(fenceGate);
            Assert.True(fenceGate.IsDoor);
            Assert.Equal("prop_fnclink_09gate1", fenceGate.PropCandidates[0]);
            var wire = Buildables.ById("BUILD_WIREFENCE");
            Assert.NotNull(wire);
            Assert.False(wire.IsDoor);
            Assert.Equal("prop_fnclink_02gate5", wire.PropCandidates[0]);

            var bridge = Buildables.ById("BUILD_WOODENBRIDGE");
            Assert.NotNull(bridge);
            Assert.False(bridge.IsDoor);
            Assert.Equal("bkr_prop_coke_pallet_01a", bridge.PropCandidates[0]);
        }

        [Fact]
        public void NewItemsHaveDisplayNames()
        {
            Assert.Equal("Pregos", Loot.InventoryLabels.DisplayName("Nails"));
            Assert.Equal("Arame farpado", Loot.InventoryLabels.DisplayName("BarbedWire"));
            Assert.Equal("Portao de cerca", Loot.InventoryLabels.DisplayName("BUILD_FENCEGATE"));
            Assert.Equal("Cerca de arame", Loot.InventoryLabels.DisplayName("BUILD_WIREFENCE"));
            Assert.Equal("Ponte de madeira", Loot.InventoryLabels.DisplayName("BUILD_WOODENBRIDGE"));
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
        public void IronGateIsEngineAnimatedSlider()
        {
            var gate = Buildables.ById("BUILD_IRONGATE");
            Assert.True(gate.SlideMeters > 0f);
            Assert.True(gate.IsDoor);
            var fenceGate = Buildables.ById("BUILD_FENCEGATE");
            Assert.Equal(0f, fenceGate.SlideMeters);
            Assert.Equal(0f, fenceGate.ZOffset);
            Assert.True(fenceGate.IsDoor);
            Assert.Equal(0f, Buildables.ById("BUILD_FENCE").SlideMeters);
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

        [Fact]
        public void NudgeStepsHaveNormalAndMicroTiers()
        {
            PlacementPolicy.NudgeSteps(false, out float move, out float rot, out float height);
            Assert.Equal(0.5f, move);
            Assert.Equal(15f, rot);
            Assert.Equal(0.5f, height);
            PlacementPolicy.NudgeSteps(true, out float mmove, out float mrot, out float mheight);
            Assert.Equal(0.02f, mmove);
            Assert.Equal(1f, mrot);
            Assert.Equal(0.02f, mheight);
        }

        [Fact]
        public void NudgeHeadingFollowsPieceFrame()
        {
            var p = new WorldPosition(0f, 0f, 0f);
            var fwd = PlacementPolicy.NudgeHeading(p, 0f, 0f, 1f);
            Assert.Equal(0f, fwd.X, 5);
            Assert.Equal(1f, fwd.Y, 5);
            var right = PlacementPolicy.NudgeHeading(p, 0f, 1f, 0f);
            Assert.Equal(1f, right.X, 5);
            Assert.Equal(0f, right.Y, 5);
            var fwd90 = PlacementPolicy.NudgeHeading(p, 90f, 0f, 2f);
            Assert.Equal(2f, fwd90.X, 4);
            Assert.Equal(0f, fwd90.Y, 4);
            var right90 = PlacementPolicy.NudgeHeading(p, 90f, 1f, 0f);
            Assert.Equal(0f, right90.X, 4);
            Assert.Equal(-1f, right90.Y, 4);
            var keepZ = PlacementPolicy.NudgeHeading(new WorldPosition(1f, 2f, 3f), 45f, 1f, 1f);
            Assert.Equal(3f, keepZ.Z, 5);
        }

        [Fact]
        public void GhostStatusFormatsReadout()
        {
            Assert.Equal("(-1015.78, -1131.01, 1.15) H120° peça | Shift=fino",
                PlacementPolicy.GhostStatus(-1015.78, -1131.01, 1.15, 119.5f, true));
            Assert.Equal("(0.00, 0.00, 0.00) H0° mundo | Shift=fino",
                PlacementPolicy.GhostStatus(0, 0, 0, 0f, false));
        }
    }
}
