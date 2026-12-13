using System.Collections.Generic;
using Extinction.Core;
using Extinction.World;
using Extinction.World.Events;
using Extinction.Zombies;
using GTA;
using Xunit;

namespace Extinction.Tests
{
    public class RescueEventTests
    {
        private sealed class FakeWorld : IRescueWorld
        {
            public bool HasServices = true;
            public WorldPosition? RingResult = new WorldPosition(10f, 20f, 30f);
            public int Headroom = 40;
            public bool SpawnFails;
            public bool QueueFails;
            public bool TargetAlive = true;
            public WorldPosition TargetPosResult = new WorldPosition(10f, 20f, 30f);
            public bool Threat;
            public int Queued;
            public int Screams;
            public int BlipsCreated;
            public int BlipsDeleted;
            public int RewardsGold;
            public int RewardsBandage;
            public int XpAwards;
            public int TargetsReleased;
            public int ThreatScans;
            public readonly List<string> Notified = new List<string>();
            public readonly List<string> Cues = new List<string>();

            bool IRescueWorld.HasServices => HasServices;

            WorldPosition? IRescueWorld.RingPoint(WorldPosition center, float minD, float maxD) => RingResult;

            int IRescueWorld.Headroom => Headroom;

            Ped IRescueWorld.SpawnTarget(WorldPosition pos, long nowMs)
            {
                if (SpawnFails) return null;
                return (Ped)System.Runtime.Serialization.FormatterServices
                    .GetUninitializedObject(typeof(Ped));
            }

            ZombieType IRescueWorld.PickThreatType() => ZombieType.Walker;

            bool IRescueWorld.QueueSpawn(ZombieType type, WorldPosition position)
            {
                if (!QueueFails) Queued++;
                return !QueueFails;
            }

            void IRescueWorld.Scream(WorldPosition position, float radius) => Screams++;

            Blip IRescueWorld.CreateBlip(WorldPosition pos)
            {
                BlipsCreated++;
                return (Blip)System.Runtime.Serialization.FormatterServices
                    .GetUninitializedObject(typeof(Blip));
            }

            void IRescueWorld.DeleteBlip(Blip blip) => BlipsDeleted++;

            bool IRescueWorld.TargetAlive(Ped target) => TargetAlive;

            WorldPosition IRescueWorld.TargetPos(Ped target) => TargetPosResult;

            bool IRescueWorld.HasConvertedThreat(WorldPosition around, float radius)
            {
                ThreatScans++;
                return Threat;
            }

            void IRescueWorld.Reward(int gold, int bandages)
            {
                RewardsGold += gold;
                RewardsBandage += bandages;
            }

            void IRescueWorld.AddRescueXp() => XpAwards++;

            void IRescueWorld.ReleaseTarget(Ped target) => TargetsReleased++;

            void IRescueWorld.Notify(string text) => Notified.Add(text);

            void IRescueWorld.Cue(string sound, string soundSet) => Cues.Add(sound + "@" + soundSet);
        }

        private static GameContext CreateContext()
        {
            var logger = new Logger(null, null, logToFile: false);
            var config = new Configuration();
            return new GameContext(logger, config);
        }

        private static RescueEvent Create(FakeWorld world, RescueConfig config = null)
        {
            return new RescueEvent(CreateContext(), config ?? new RescueConfig(), world);
        }

        private static RescueConfig TestConfig()
        {
            return new RescueConfig
            {
                RingMin = 50f,
                RingMax = 100f,
                AttackersMax = 4,
                AttackerRingMin = 5f,
                AttackerRingMax = 15f,
                ScreamRadius = 80f,
                LifeMs = 180000,
                ThreatScanM = 30f,
                RescueRadiusM = 30f,
                RewardGold = 10,
                RewardBandage = 2,
                NotifyAlert = "alert!",
                NotifyLost = "lost!",
                NotifySaved = "saved +{0}!"
            };
        }

        private static readonly WorldPosition PlayerPos = new WorldPosition(0f, 0f, 0f);

        [Fact]
        public void TypeIsRescue()
        {
            Assert.Equal(WorldEventType.Rescue, Create(new FakeWorld()).Type);
        }

        [Fact]
        public void NoServicesReturnsFalse()
        {
            var world = new FakeWorld { HasServices = false };
            var ev = Create(world, TestConfig());
            Assert.False(ev.Fire(null, PlayerPos, 0));
        }

        [Fact]
        public void NullRingReturnsFalse()
        {
            var world = new FakeWorld { RingResult = null };
            var ev = Create(world, TestConfig());
            Assert.False(ev.Fire(null, PlayerPos, 0));
        }

        [Fact]
        public void NoHeadroomReturnsFalse()
        {
            var world = new FakeWorld { Headroom = 0 };
            var ev = Create(world, TestConfig());
            Assert.False(ev.Fire(null, PlayerPos, 0));
        }

        [Fact]
        public void SpawnTargetNullReturnsFalse()
        {
            var world = new FakeWorld { SpawnFails = true };
            var ev = Create(world, TestConfig());
            Assert.False(ev.Fire(null, PlayerPos, 0));
            Assert.Equal(0, ev.ActiveCount);
        }

        [Fact]
        public void FiresWithAttackersBlipCueAndNotify()
        {
            var world = new FakeWorld();
            var config = TestConfig();
            var ev = Create(world, config);

            Assert.True(ev.Fire(null, PlayerPos, 1000));
            Assert.Equal(1, ev.ActiveCount);
            Assert.Equal(4, world.Queued);
            Assert.Equal(1, world.Screams);
            Assert.Equal(1, world.BlipsCreated);
            Assert.Equal("alert!", world.Notified[0]);
            Assert.Contains("RANK_UP@", world.Cues[0]);
        }

        [Fact]
        public void RefusedQueueStillFiresWithoutAttackers()
        {
            var world = new FakeWorld { QueueFails = true };
            var ev = Create(world, TestConfig());
            Assert.True(ev.Fire(null, PlayerPos, 0));
            Assert.Equal(0, world.Queued);
            Assert.Equal(1, ev.ActiveCount);
        }

        [Fact]
        public void NoScreamWhenRadiusZero()
        {
            var world = new FakeWorld();
            var config = TestConfig();
            config.ScreamRadius = 0f;
            var ev = Create(world, config);
            Assert.True(ev.Fire(null, PlayerPos, 0));
            Assert.Equal(0, world.Screams);
        }

        [Fact]
        public void DeadTargetNotifiesLostAndExpiresNextSweep()
        {
            var world = new FakeWorld { TargetAlive = false };
            var ev = Create(world, TestConfig());
            Assert.True(ev.Fire(null, PlayerPos, 0));

            ev.Update(null, PlayerPos, 6000);
            Assert.Equal("lost!", world.Notified[1]);
            Assert.Equal(1, ev.ActiveCount);

            ev.Update(null, PlayerPos, 7000);
            Assert.Equal(0, ev.ActiveCount);
            Assert.Equal(1, world.BlipsDeleted);
            Assert.Equal(1, world.TargetsReleased);
        }

        [Fact]
        public void ThreatBlocksCompletion()
        {
            var world = new FakeWorld { Threat = true };
            var ev = Create(world, TestConfig());
            Assert.True(ev.Fire(null, PlayerPos, 0));

            ev.Update(null, new WorldPosition(10f, 20f, 30f), 6000);
            Assert.Equal(0, world.RewardsGold);
            Assert.Equal(0, world.XpAwards);
            Assert.Equal(1, ev.ActiveCount);
        }

        [Fact]
        public void ClearAreaAndClosePlayerCompletes()
        {
            var world = new FakeWorld { Threat = false };
            var config = TestConfig();
            var ev = Create(world, config);
            Assert.True(ev.Fire(null, PlayerPos, 0));

            ev.Update(null, new WorldPosition(10f, 20f, 30f), 6000);
            Assert.Equal(10, world.RewardsGold);
            Assert.Equal(2, world.RewardsBandage);
            Assert.Equal("saved +10!", world.Notified[1]);
            Assert.Contains("SELECT@", world.Cues[1]);
            Assert.Equal(1, world.XpAwards);

            ev.Update(null, new WorldPosition(10f, 20f, 30f), 7000);
            Assert.Equal(0, ev.ActiveCount);
            Assert.Equal(1, world.BlipsDeleted);
            Assert.Equal(1, world.TargetsReleased);
        }

        [Fact]
        public void FarPlayerWaits()
        {
            var world = new FakeWorld { Threat = false };
            var ev = Create(world, TestConfig());
            Assert.True(ev.Fire(null, PlayerPos, 0));

            ev.Update(null, new WorldPosition(500f, 500f, 30f), 6000);
            Assert.Equal(0, world.RewardsGold);
            Assert.Equal(1, ev.ActiveCount);
        }

        [Fact]
        public void ZeroThreatScanSkipsScan()
        {
            var world = new FakeWorld { Threat = false };
            var config = TestConfig();
            config.ThreatScanM = 0f;
            var ev = Create(world, config);
            Assert.True(ev.Fire(null, PlayerPos, 0));

            ev.Update(null, new WorldPosition(10f, 20f, 30f), 6000);
            Assert.Equal(0, world.ThreatScans);
            Assert.Equal(10, world.RewardsGold);
        }

        [Fact]
        public void ExpiredCaseIsReleased()
        {
            var world = new FakeWorld();
            var config = TestConfig();
            config.LifeMs = 1000;
            var ev = Create(world, config);
            Assert.True(ev.Fire(null, PlayerPos, 0));

            ev.Update(null, PlayerPos, 5000);
            Assert.Equal(0, ev.ActiveCount);
            Assert.Equal(1, world.BlipsDeleted);
            Assert.Equal(1, world.TargetsReleased);
        }

        [Fact]
        public void ResetReleasesAll()
        {
            var world = new FakeWorld();
            var ev = Create(world, TestConfig());
            Assert.True(ev.Fire(null, PlayerPos, 0));
            Assert.True(ev.Fire(null, PlayerPos, 0));

            ev.Reset();
            Assert.Equal(0, ev.ActiveCount);
            Assert.Equal(2, world.BlipsDeleted);
            Assert.Equal(2, world.TargetsReleased);
        }

        [Fact]
        public void ConstructorRejectsNulls()
        {
            var context = CreateContext();
            var config = new RescueConfig();
            var world = new FakeWorld();
            Assert.Throws<System.ArgumentNullException>(() => new RescueEvent(null, config, world));
            Assert.Throws<System.ArgumentNullException>(() => new RescueEvent(context, null, world));
            Assert.Throws<System.ArgumentNullException>(() => new RescueEvent(context, config, null));
        }
    }
}
