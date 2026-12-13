using System.Collections.Generic;
using Extinction.Core;
using Extinction.World.Events;
using Xunit;

namespace Extinction.Tests
{
    public class DropGroundTests
    {
        private sealed class FakeProbes : IDropProbes
        {
            public System.Func<float, float, float, WorldPosition> OpenLanding =
                (x, y, z) => new WorldPosition(x, y, 30f);
            public System.Func<float, float, float, WorldPosition?> Ground =
                (x, y, z) => new WorldPosition(x, y, 30f);
            public System.Func<float, float, float, WorldPosition?> Outdoor =
                (x, y, z) => new WorldPosition(x, y, 30f);
            public System.Func<float, float, float, WorldPosition> Clamp =
                (x, y, z) => new WorldPosition(x, y, 30f);
            public bool Water;

            public readonly List<string> Infos = new List<string>();
            public readonly List<string> Warns = new List<string>();

            WorldPosition IDropProbes.OpenLanding(float x, float y, float z) => OpenLanding(x, y, z);
            WorldPosition? IDropProbes.Ground(float x, float y, float z) => Ground(x, y, z);
            WorldPosition? IDropProbes.OutdoorGround(float x, float y, float z) => Outdoor(x, y, z);
            WorldPosition IDropProbes.GroundClamp(float x, float y, float z) => Clamp(x, y, z);
            bool IDropProbes.IsWaterAt(WorldPosition pos) => Water;

            public void Info(string f, object[] a) => Infos.Add(f);
            public void Warn(string f, object[] a) => Warns.Add(f);
        }

        [Fact]
        public void SlopeSpreadHandlesNullAndValues()
        {
            Assert.Equal(0f, DropGround.SlopeSpread(10f, null));
            Assert.Equal(3f, DropGround.SlopeSpread(10f, new[] { 10f, 12f, 7f }));
        }

        [Fact]
        public void BuriedLandingNeedsPositiveReading()
        {
            var probes = new FakeProbes();
            Assert.False(DropGround.IsBuriedLanding(probes, 0f, 0f, 30f));
            probes.Outdoor = (x, y, z) => new WorldPosition(x, y, 90f);
            Assert.True(DropGround.IsBuriedLanding(probes, 0f, 0f, 30f));
            probes.Outdoor = (x, y, z) => null;
            probes.Ground = (x, y, z) => null;
            Assert.False(DropGround.IsBuriedLanding(probes, 0f, 0f, 30f));
        }

        [Fact]
        public void ValidTargetNeedsNearFlatDryGround()
        {
            var probes = new FakeProbes();
            var req = new WorldPosition(0f, 0f, 30f);
            Assert.True(DropGround.IsValidDropTarget(probes, new WorldPosition(10f, 0f, 30f), req, 3f));
            Assert.False(DropGround.IsValidDropTarget(probes, new WorldPosition(100f, 0f, 30f), req, 3f));
            Assert.False(DropGround.IsValidDropTarget(probes, new WorldPosition(10f, 0f, 0.5f), req, 3f));
            probes.Water = true;
            Assert.False(DropGround.IsValidDropTarget(probes, new WorldPosition(10f, 0f, 30f), req, 3f));
        }

        [Fact]
        public void ValidTargetRejectsSlope()
        {
            var probes = new FakeProbes();
            probes.Clamp = (x, y, z) => new WorldPosition(x, y, x);
            var req = new WorldPosition(0f, 0f, 50f);
            Assert.False(DropGround.IsValidDropTarget(probes, new WorldPosition(0f, 0f, 50f), req, 3f));
        }

        [Fact]
        public void FlatLandingReturnedDirectly()
        {
            var probes = new FakeProbes();
            var spot = DropGround.FindFlatLanding(probes, probes.Info, probes.Warn, 0f, 0f, 30f, 3f);
            Assert.Equal(new WorldPosition(0f, 0f, 30f), spot);
            Assert.Empty(probes.Warns);
        }

        [Fact]
        public void FlatLandingSearchesSpiral()
        {
            var probes = new FakeProbes();
            probes.OpenLanding = (x, y, z) => new WorldPosition(x, y, x > 50f ? 30f : x);
            probes.Clamp = (x, y, z) => new WorldPosition(x, y, x > 50f ? 30f : x);
            var spot = DropGround.FindFlatLanding(probes, probes.Info, probes.Warn, 0f, 0f, 30f, 3f);
            Assert.True(spot.X > 50f);
            Assert.Single(probes.Infos);
        }

        [Fact]
        public void ProbeFallGroundValidatesRealProbes()
        {
            var probes = new FakeProbes();
            float z = DropGround.ProbeFallGround(probes, 0f, 0f, 99f, out bool valid);
            Assert.True(valid);
            Assert.Equal(30f, z);
            probes.Outdoor = (x, y, z) => null;
            probes.Ground = (x, y, z) => null;
            z = DropGround.ProbeFallGround(probes, 0f, 0f, 99f, out valid);
            Assert.False(valid);
            Assert.Equal(99f, z);
        }
    }
}
