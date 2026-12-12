using System;
using System.Collections.Generic;
using Extinction.World;
using Xunit;

namespace Extinction.Tests
{
    public class ActiveEventLifecycleTests
    {
        [Fact]
        public void ProcessUpdatesNewestItemsFirst()
        {
            var registry = new ActiveEventRegistry<int>();
            registry.Add(1);
            registry.Add(2);
            registry.Add(3);
            var updated = new List<int>();

            CreateLifecycle(registry).Process(
                item => false,
                item => false,
                item => throw new InvalidOperationException("Unexpected expiration."),
                item => { updated.Add(item); return false; },
                ex => throw ex);

            Assert.Equal(new[] { 3, 2, 1 }, updated);
        }

        [Fact]
        public void ProcessRemovesUpdatedItemsWhenUpdateRequestsRemoval()
        {
            var registry = new ActiveEventRegistry<int>();
            registry.Add(1);
            registry.Add(2);
            registry.Add(3);

            CreateLifecycle(registry).Process(
                item => false,
                item => false,
                item => { },
                item => item % 2 == 1,
                ex => throw ex);

            Assert.Equal(1, registry.Count);
            Assert.Equal(2, registry[0]);
        }

        [Fact]
        public void ExpiredItemsCanBeRetainedByOwner()
        {
            var registry = new ActiveEventRegistry<int>();
            registry.Add(1);
            registry.Add(2);
            var expired = new List<int>();

            CreateLifecycle(registry).Process(
                item => true,
                item => item == 2,
                item => expired.Add(item),
                item => throw new InvalidOperationException("Expired item must not update."),
                ex => throw ex);

            Assert.Equal(new[] { 1 }, expired);
            Assert.Equal(1, registry.Count);
            Assert.Equal(2, registry[0]);
        }

        [Fact]
        public void UpdateFailureIsReportedAndItemRemainsRegistered()
        {
            var registry = new ActiveEventRegistry<int>();
            registry.Add(7);
            Exception reported = null;

            CreateLifecycle(registry).Process(
                item => false,
                item => false,
                item => { },
                item => throw new InvalidOperationException("update failed"),
                ex => reported = ex);

            Assert.IsType<InvalidOperationException>(reported);
            Assert.Equal(1, registry.Count);
            Assert.Equal(7, registry[0]);
        }

        [Fact]
        public void RemoveExpiredCleansAndRemovesOnlyExpiredItemsInReverseOrder()
        {
            var registry = new ActiveEventRegistry<int>();
            registry.Add(1);
            registry.Add(2);
            registry.Add(3);
            var cleaned = new List<int>();

            CreateLifecycle(registry).RemoveExpired(
                item => item != 2,
                item => cleaned.Add(item));

            Assert.Equal(new[] { 3, 1 }, cleaned);
            Assert.Equal(1, registry.Count);
            Assert.Equal(2, registry[0]);
        }

        [Fact]
        public void ClearCleansEveryItemInReverseOrder()
        {
            var registry = new ActiveEventRegistry<int>();
            registry.Add(1);
            registry.Add(2);
            registry.Add(3);
            var cleaned = new List<int>();

            CreateLifecycle(registry).Clear(item => cleaned.Add(item));

            Assert.Equal(new[] { 3, 2, 1 }, cleaned);
            Assert.Empty(registry);
        }

        private static ActiveEventLifecycle<T> CreateLifecycle<T>(ActiveEventRegistry<T> registry)
        {
            return new ActiveEventLifecycle<T>(registry);
        }
    }
}
