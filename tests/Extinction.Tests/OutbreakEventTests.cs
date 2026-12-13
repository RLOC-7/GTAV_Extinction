using System.Collections.Generic;
using Extinction.Core;
using Extinction.World;
using Extinction.World.Events;
using Extinction.Zombies;
using Xunit;

namespace Extinction.Tests
{
    public class OutbreakEventTests
    {
        private sealed class FakeSpawns : IOutbreakSpawns
        {
            public bool HasZombies = true;
            public int Headroom = 40;
            public bool QueueResult = true;
            public readonly List<WorldPosition> Queued = new List<WorldPosition>();
            public int Screams;

            public int QueuedCount => Queued.Count;

            bool IOutbreakSpawns.HasZombies => HasZombies;
            int IOutbreakSpawns.Headroom => Headroom;
            ZombieType IOutbreakSpawns.PickThreatType() => ZombieType.Walker;
            bool IOutbreakSpawns.QueueSpawn(ZombieType type, WorldPosition position)
            {
                if (QueueResult) Queued.Add(position);
                return QueueResult;
            }

            void IOutbreakSpawns.Scream(WorldPosition position, float radius) => Screams++;
        }

        private static GameContext CreateContext()
        {
            var logger = new Logger(null, null, logToFile: false);
            var config = new Configuration();
            return new GameContext(logger, config);
        }

        private static OutbreakEvent Create(
            FakeSpawns spawns,
            OutbreakConfig config,
            System.Random rng,
            System.Func<WorldPosition, float, float, WorldPosition?> ring = null,
            System.Func<bool> night = null,
            System.Func<WorldPosition, bool> prot = null,
            System.Action<string> notify = null)
        {
            return new OutbreakEvent(
                CreateContext(),
                config,
                rng,
                spawns,
                ring ?? ((c, min, max) => new WorldPosition(10f, 20f, 30f)),
                night ?? (() => false),
                prot ?? ((p) => false),
                notify ?? ((t) => { }));
        }

        private static int ExpectedCount(System.Random probe, OutbreakConfig config, bool night, int headroom)
        {
            int count = OutbreakPolicy.RollCount(probe.NextDouble(), config.CountMin, config.CountMax);
            count = OutbreakPolicy.ScaleForNight(count, night, config.NightCountMult);
            return OutbreakPolicy.ClampToHeadroom(count, headroom);
        }

        [Fact]
        public void TypeIsOutbreak()
        {
            var spawns = new FakeSpawns();
            var ev = Create(spawns, new OutbreakConfig(), new System.Random(1));
            Assert.Equal(WorldEventType.Outbreak, ev.Type);
        }

        [Fact]
        public void NoZombiesReturnsFalseWithoutSpawns()
        {
            var spawns = new FakeSpawns { HasZombies = false };
            var ev = Create(spawns, new OutbreakConfig(), new System.Random(1));
            Assert.False(ev.Fire(null, new WorldPosition(0f, 0f, 0f), 0));
            Assert.Equal(0, spawns.QueuedCount);
        }

        [Fact]
        public void NullRingReturnsFalse()
        {
            var spawns = new FakeSpawns();
            var ev = Create(spawns, new OutbreakConfig(), new System.Random(1),
                ring: (c, min, max) => null);
            Assert.False(ev.Fire(null, new WorldPosition(0f, 0f, 0f), 0));
        }

        [Fact]
        public void ProtectedSiteReturnsFalse()
        {
            var spawns = new FakeSpawns();
            var ev = Create(spawns, new OutbreakConfig(), new System.Random(1),
                prot: (p) => true);
            Assert.False(ev.Fire(null, new WorldPosition(0f, 0f, 0f), 0));
            Assert.Equal(0, spawns.QueuedCount);
        }

        [Fact]
        public void NoHeadroomReturnsFalse()
        {
            var spawns = new FakeSpawns { Headroom = 0 };
            var ev = Create(spawns, new OutbreakConfig(), new System.Random(1));
            Assert.False(ev.Fire(null, new WorldPosition(0f, 0f, 0f), 0));
        }

        [Fact]
        public void FiresPackWithScreamAndNotify()
        {
            var spawns = new FakeSpawns();
            var config = new OutbreakConfig();
            string notified = null;
            var ev = Create(spawns, config, new System.Random(42),
                notify: (t) => notified = t);

            bool fired = ev.Fire(null, new WorldPosition(0f, 0f, 0f), 1234);

            int expected = ExpectedCount(new System.Random(42), config, false, spawns.Headroom);
            Assert.True(expected > 0);
            Assert.True(fired);
            Assert.Equal(expected, spawns.QueuedCount);
            Assert.Equal(1, spawns.Screams);
            Assert.Equal(config.NotifyAlert, notified);
        }

        [Fact]
        public void NoScreamWhenRadiusZero()
        {
            var spawns = new FakeSpawns();
            var config = new OutbreakConfig { ScreamRadius = 0f };
            var ev = Create(spawns, config, new System.Random(7));
            Assert.True(ev.Fire(null, new WorldPosition(0f, 0f, 0f), 0));
            Assert.Equal(0, spawns.Screams);
        }

        [Fact]
        public void RefusedQueueReturnsFalse()
        {
            var spawns = new FakeSpawns { QueueResult = false };
            var ev = Create(spawns, new OutbreakConfig(), new System.Random(3));
            Assert.False(ev.Fire(null, new WorldPosition(0f, 0f, 0f), 0));
        }

        [Fact]
        public void ConstructorRejectsNulls()
        {
            var context = CreateContext();
            var config = new OutbreakConfig();
            var rng = new System.Random(1);
            var spawns = new FakeSpawns();
            System.Func<WorldPosition, float, float, WorldPosition?> ring = (c, min, max) => null;

            Assert.Throws<System.ArgumentNullException>(() => new OutbreakEvent(
                null, config, rng, spawns, ring, () => false, (p) => false, (t) => { }));
            Assert.Throws<System.ArgumentNullException>(() => new OutbreakEvent(
                context, null, rng, spawns, ring, () => false, (p) => false, (t) => { }));
            Assert.Throws<System.ArgumentNullException>(() => new OutbreakEvent(
                context, config, null, spawns, ring, () => false, (p) => false, (t) => { }));
            Assert.Throws<System.ArgumentNullException>(() => new OutbreakEvent(
                context, config, rng, null, ring, () => false, (p) => false, (t) => { }));
        }
    }
}
