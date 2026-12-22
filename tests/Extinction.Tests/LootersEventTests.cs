using System.Collections.Generic;
using Extinction.Core;
using Extinction.World;
using Extinction.World.Events;
using GTA;
using Xunit;

namespace Extinction.Tests
{
    public class LootersEventTests
    {
        private sealed class FakeWorld : ILootersWorld
        {
            public WorldPosition? Spot;
            public WorldPosition? RingResult = new WorldPosition(60f, 0f, 30f);
            public readonly Queue<WorldPosition?> RingSequence = new Queue<WorldPosition?>();
            public WorldPosition LastSpawnPosition = new WorldPosition(0f, 0f, 30f);
            public bool SpawnFails;
            public System.Func<Ped, bool> Alive = (p) => true;
            public System.Func<Ped, WorldPosition> PosOf = (p) => new WorldPosition(0f, 0f, 0f);
            public System.Func<WorldPosition, bool> HasLineOfSightResult = (p) => false;
            public System.Func<WorldPosition, bool> IsSafePositionResult = (p) => false;
            public bool StripResult = true;
            public WorldPosition LastStripTarget;
            public readonly List<WorldPosition> RingCenters = new List<WorldPosition>();
            public readonly List<string> Notified = new List<string>();
            public int Combats;
            public int Goes;
            public int Wanders;
            public int Releases;
            public int Strips;
            public int Missions;

            public WorldPosition? NearestSpot(WorldPosition playerPos, float radius) => Spot;

            public WorldPosition? RingPoint(WorldPosition center, float minD, float maxD)
            {
                RingCenters.Add(center);
                var result = RingSequence.Count > 0 ? RingSequence.Dequeue() : RingResult;
                if (result.HasValue) LastSpawnPosition = result.Value;
                return result;
            }

            public Ped SpawnPed(string model, WorldPosition pos)
            {
                if (SpawnFails) return null;
                // No game here: an uninitialized token is enough, as every
                // ped interaction flows through the fake seam above.
                return (Ped)System.Runtime.Serialization.FormatterServices
                    .GetUninitializedObject(typeof(Ped));
            }

            public void MakeMission(Ped ped) => Missions++;

            public bool IsAlive(Ped ped) => Alive(ped);

            public WorldPosition PedPos(Ped ped) => LastSpawnPosition;

            public void OrderCombat(Ped ped, Ped player) => Combats++;

            public void OrderGo(Ped ped, WorldPosition target, float speed) => Goes++;

            public void Wander(Ped ped) => Wanders++;

            public void Release(Ped ped) => Releases++;

            public bool StripSpot(WorldPosition target, long nowMs, float radius)
            {
                Strips++;
                LastStripTarget = target;
                return StripResult;
            }

            public void Notify(string text) => Notified.Add(text);

            public bool HasLineOfSight(WorldPosition from, WorldPosition to) => HasLineOfSightResult(to);
            public bool IsSafePosition(WorldPosition pos) => IsSafePositionResult(pos);
        }

        private static GameContext CreateContext()
        {
            var logger = new Logger(null, null, logToFile: false);
            var config = new Configuration();
            return new GameContext(logger, config);
        }

        private static LootersEvent Create(FakeWorld world, LootersConfig config = null)
        {
            return new LootersEvent(CreateContext(), config ?? new LootersConfig(), world);
        }

        private static readonly WorldPosition PlayerPos = new WorldPosition(0f, 0f, 0f);

        [Fact]
        public void TypeIsLooters()
        {
            Assert.Equal(WorldEventType.Looters, Create(new FakeWorld()).Type);
        }

        [Fact]
        public void ZeroCountReturnsFalse()
        {
            var world = new FakeWorld();
            var ev = Create(world, new LootersConfig { Count = 0 });
            Assert.False(ev.Fire(null, PlayerPos, 0));
            Assert.Equal(0, ev.ActiveCount);
        }

        [Fact]
        public void AllSpawnsFailReturnsFalse()
        {
            var world = new FakeWorld { SpawnFails = true };
            var ev = Create(world, new LootersConfig { Count = 3 });
            Assert.False(ev.Fire(null, PlayerPos, 0));
            Assert.Equal(0, ev.ActiveCount);
        }

        [Fact]
        public void FireUsesSpotAnchorAndNotifies()
        {
            var world = new FakeWorld { Spot = new WorldPosition(100f, 200f, 30f) };
            var config = new LootersConfig { Count = 2 };
            var ev = Create(world, config);

            Assert.True(ev.Fire(null, PlayerPos, 0));
            Assert.Equal(1, ev.ActiveCount);
            Assert.Equal(2, world.Missions);
            Assert.Equal(world.Spot.Value, world.RingCenters[0]);
            Assert.Equal(config.NotifyAlert, world.Notified[0]);
        }

        [Fact]
        public void ActualLooterSpawnsAreRevalidatedAgainstSafeZones()
        {
            var world = new FakeWorld
            {
                IsSafePositionResult = p => p.X >= 70f && p.X <= 90f
            };
            world.RingSequence.Enqueue(new WorldPosition(100f, 0f, 30f));
            world.RingSequence.Enqueue(new WorldPosition(80f, 0f, 30f));
            var safeSpawn = new WorldPosition(105f, 5f, 30f);
            world.RingSequence.Enqueue(safeSpawn);

            var ev = Create(world, new LootersConfig { Count = 1 });

            Assert.True(ev.Fire(null, PlayerPos, 0));
            Assert.Equal(safeSpawn, world.LastSpawnPosition);
        }

        [Fact]
        public void LootersTargetTheSelectedLootSpot()
        {
            var spot = new WorldPosition(100f, 200f, 30f);
            var world = new FakeWorld { Spot = spot };
            var config = new LootersConfig { Count = 1, AggroM = 0f, ArriveM = 300f };
            var ev = Create(world, config);

            Assert.True(ev.Fire(null, PlayerPos, 0));
            ev.Update(null, new WorldPosition(1000f, 1000f, 30f), 6000);

            Assert.Equal(1, world.Strips);
            Assert.Equal(spot, world.LastStripTarget);
        }

        [Fact]
        public void FireWithoutSpotUsesPlayerPos()
        {
            var world = new FakeWorld { Spot = null };
            var ev = Create(world, new LootersConfig { Count = 1 });

            Assert.True(ev.Fire(null, PlayerPos, 0));
            Assert.Equal(PlayerPos, world.RingCenters[0]);
        }

        [Fact]
        public void UpdateAttacksWhenCloseAndThrottles()
        {
            var world = new FakeWorld();
            var config = new LootersConfig { Count = 1, AggroM = 100f };
            var ev = Create(world, config);
            Assert.True(ev.Fire(null, PlayerPos, 0));

            ev.Update(null, PlayerPos, 6000);
            Assert.Equal(1, world.Combats);
            Assert.Equal(0, world.Goes);

            ev.Update(null, PlayerPos, 7000);
            Assert.Equal(1, world.Combats);
        }

        [Fact]
        public void AggroZeroNeverAttacks()
        {
            var world = new FakeWorld();
            var config = new LootersConfig { Count = 1, AggroM = 0f };
            var ev = Create(world, config);
            Assert.True(ev.Fire(null, PlayerPos, 0));

            ev.Update(null, PlayerPos, 6000);
            Assert.Equal(0, world.Combats);
            Assert.Equal(1, world.Goes);
        }

        [Fact]
        public void ArrivalStripsOnceThenWanders()
        {
            // Aggro off (never attacks), ped standing on the anchor.
            var world = new FakeWorld();
            var config = new LootersConfig { Count = 1, AggroM = 0f, ArriveM = 100f };
            var ev = Create(world, config);
            Assert.True(ev.Fire(null, PlayerPos, 0));

            ev.Update(null, new WorldPosition(500f, 500f, 30f), 6000);
            Assert.Equal(1, world.Strips);
            Assert.Equal(1, world.Wanders);
            Assert.Equal(config.NotifyStrip, world.Notified[1]);

            ev.Update(null, new WorldPosition(500f, 500f, 30f), 12000);
            Assert.Equal(1, world.Strips);
        }

        [Fact]
        public void DeadPedIsSkipped()
        {
            var world = new FakeWorld { Alive = (p) => false };
            var ev = Create(world, new LootersConfig { Count = 2 });
            Assert.True(ev.Fire(null, PlayerPos, 0));

            ev.Update(null, PlayerPos, 6000);
            Assert.Equal(0, world.Combats);
            Assert.Equal(0, world.Goes);
        }

        [Fact]
        public void ExpiredPartyIsReleased()
        {
            var world = new FakeWorld();
            var ev = Create(world, new LootersConfig { Count = 2, LifeMs = 1000 });
            Assert.True(ev.Fire(null, PlayerPos, 0));

            ev.Update(null, PlayerPos, 5000);
            Assert.Equal(0, ev.ActiveCount);
            Assert.Equal(2, world.Releases);
        }

        [Fact]
        public void ResetReleasesAll()
        {
            var world = new FakeWorld();
            var ev = Create(world, new LootersConfig { Count = 2 });
            Assert.True(ev.Fire(null, PlayerPos, 1000));
            Assert.True(ev.Fire(null, PlayerPos, 1000));

            ev.Reset();
            Assert.Equal(0, ev.ActiveCount);
            Assert.Equal(4, world.Releases);
        }

        [Fact]
        public void ConstructorRejectsNulls()
        {
            var context = CreateContext();
            var config = new LootersConfig();
            var world = new FakeWorld();
            Assert.Throws<System.ArgumentNullException>(() => new LootersEvent(null, config, world));
            Assert.Throws<System.ArgumentNullException>(() => new LootersEvent(context, null, world));
            Assert.Throws<System.ArgumentNullException>(() => new LootersEvent(context, config, null));
        }
    }
}
