using System.Collections.Generic;
using Extinction.Core;
using Extinction.Zombies;
using Xunit;

namespace Extinction.Tests
{
    public class ZombieSpawnPipelineTests
    {
        private sealed class FakeModel : IPendingModel
        {
            public bool InCdImage = true;
            public bool Loaded;
            public int Requests;
            public int Releases;

            public bool IsInCdImage => InCdImage;
            public bool IsLoaded => Loaded;
            public void Request() { Requests++; }
            public void Release() { Releases++; }
            public GTA.Model NativeModel => default(GTA.Model);
        }

        private static WorldPosition P(float x, float y)
        {
            return new WorldPosition(x, y, 0f);
        }

        private static ZombieTypeConfig Cfg()
        {
            return new ZombieTypeConfig
            {
                Type = ZombieType.Walker,
                PedModels = new[] { "a", "b" }
            };
        }

        private static ZombieSpawnPipeline Pipe(
            Dictionary<string, FakeModel> models,
            List<int> failed,
            bool rejected = false)
        {
            var pipe = new ZombieSpawnPipeline(
                name => models.TryGetValue(name, out var m) ? m : null,
                hash => null,
                pos => rejected,
                null);
            if (failed != null) pipe.SpawnFailed += failed.Add;
            return pipe;
        }

        [Fact]
        public void EnqueueRefusesOverCapAndNotifiesHorde()
        {
            var failed = new List<int>();
            var pipe = Pipe(new Dictionary<string, FakeModel>(), failed);
            Assert.False(pipe.Enqueue(Cfg(), P(10, 0), false, 7, 40, 40));
            Assert.Equal(new List<int> { 7 }, failed);
            Assert.Equal(0, pipe.QueuedCount);
        }

        [Fact]
        public void EnqueueRefusesWithoutNotifyWhenNoHorde()
        {
            var failed = new List<int>();
            var pipe = Pipe(new Dictionary<string, FakeModel>(), failed);
            Assert.False(pipe.Enqueue(Cfg(), P(10, 0), false, -1, 40, 40));
            Assert.Empty(failed);
        }

        [Fact]
        public void EnqueueRefusesRejectedPosition()
        {
            var failed = new List<int>();
            var pipe = Pipe(new Dictionary<string, FakeModel>(), failed, rejected: true);
            Assert.False(pipe.Enqueue(Cfg(), P(10, 0), false, 3, 0, 40));
            Assert.Equal(new List<int> { 3 }, failed);
        }

        [Fact]
        public void EnqueueRefusesInvalidConfig()
        {
            var failed = new List<int>();
            var pipe = Pipe(new Dictionary<string, FakeModel>(), failed);
            Assert.False(pipe.Enqueue(new ZombieTypeConfig(), P(10, 0), false, 5, 0, 40));
            Assert.Equal(new List<int> { 5 }, failed);
        }

        [Fact]
        public void QueueBoundedByCap()
        {
            var failed = new List<int>();
            var pipe = Pipe(new Dictionary<string, FakeModel>(), failed);
            for (int i = 0; i < 4; i++)
            {
                Assert.True(pipe.Enqueue(Cfg(), P(i, 0), false, -1, 0, 4));
            }
            Assert.Equal(4, pipe.QueuedCount);
            Assert.False(pipe.Enqueue(Cfg(), P(99, 0), false, 9, 0, 4));
            Assert.Equal(new List<int> { 9 }, failed);
            Assert.Equal(4, pipe.QueuedCount);
        }

        [Fact]
        public void PendingSlotCountsTowardCap()
        {
            var models = new Dictionary<string, FakeModel> { { "a", new FakeModel() } };
            var failed = new List<int>();
            var pipe = Pipe(models, failed);
            Assert.True(pipe.BeginPending(Cfg(), P(10, 0), false, -1, 0));
            Assert.False(pipe.Enqueue(Cfg(), P(11, 0), false, 8, 1, 2));
            Assert.Equal(new List<int> { 8 }, failed);
        }

        [Fact]
        public void PendingSlotRejectsSecondBegin()
        {
            var models = new Dictionary<string, FakeModel> { { "a", new FakeModel() } };
            var pipe = Pipe(models, null);
            Assert.True(pipe.BeginPending(Cfg(), P(10, 0), false, -1, 0));
            Assert.True(pipe.HasPending);
            Assert.False(pipe.BeginPending(Cfg(), P(20, 0), false, -1, 0));
        }

        [Fact]
        public void FinishSucceedsWhenLoadedAndReleasesModel()
        {
            var fake = new FakeModel { Loaded = true };
            var models = new Dictionary<string, FakeModel> { { "a", fake } };
            var pipe = Pipe(models, null);
            Assert.True(pipe.BeginPending(Cfg(), P(10, 0), true, 4, 1000));
            Assert.Equal(1, fake.Requests);

            Assert.True(pipe.TryFinish(1100, out var spawn));
            Assert.Equal(P(10, 0), spawn.Position);
            Assert.Equal(ZombieType.Walker, spawn.TypeConfig.Type);
            Assert.True(spawn.IsHordeMember);
            Assert.Equal(4, spawn.HordeId);
            Assert.Equal(1, fake.Releases);
            Assert.False(pipe.HasPending);
        }

        [Fact]
        public void FinishWaitsWhileLoading()
        {
            var fake = new FakeModel { Loaded = false };
            var models = new Dictionary<string, FakeModel> { { "a", fake } };
            var pipe = Pipe(models, null);
            Assert.True(pipe.BeginPending(Cfg(), P(10, 0), false, -1, 1000));

            Assert.False(pipe.TryFinish(2000, out var spawn));
            Assert.True(pipe.HasPending);
            Assert.Equal(2, fake.Requests);
        }

        [Fact]
        public void FinishTimesOutAndNotifies()
        {
            var failed = new List<int>();
            var fake = new FakeModel { Loaded = false };
            var models = new Dictionary<string, FakeModel> { { "a", fake } };
            var pipe = Pipe(models, failed);
            Assert.True(pipe.BeginPending(Cfg(), P(10, 0), true, 6, 1000));

            Assert.False(pipe.TryFinish(1000 + 15001, out var spawn));
            Assert.Equal(new List<int> { 6 }, failed);
            Assert.False(pipe.HasPending);
            Assert.Equal(1, fake.Releases);
        }

        [Fact]
        public void ClearNotifiesQueuedAndPending()
        {
            var failed = new List<int>();
            var fake = new FakeModel { Loaded = false };
            var models = new Dictionary<string, FakeModel> { { "a", fake } };
            var pipe = Pipe(models, failed);
            pipe.Enqueue(Cfg(), P(1, 0), true, 1, 0, 40);
            pipe.Enqueue(Cfg(), P(2, 0), false, -1, 0, 40);
            pipe.Enqueue(Cfg(), P(3, 0), true, 2, 0, 40);
            pipe.BeginPending(Cfg(), P(4, 0), true, 3, 0);

            pipe.Clear();

            Assert.Equal(new List<int> { 3, 1, 2 }, failed);
            Assert.Equal(0, pipe.QueuedCount);
            Assert.False(pipe.HasPending);
            Assert.Equal(1, fake.Releases);
        }
    }
}
