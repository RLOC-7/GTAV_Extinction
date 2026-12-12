using System;
using System.Collections.Generic;
using Extinction.World;
using Xunit;

namespace Extinction.Tests
{
    public class ActiveEventRegistryTests
    {
        [Fact]
        public void AddPreservesInsertionOrderAndSupportsIndexedAccess()
        {
            var registry = new ActiveEventRegistry<string>();

            registry.Add("supply-drop");
            registry.Add("convoy");

            Assert.Equal(2, registry.Count);
            Assert.Equal("supply-drop", registry[0]);
            Assert.Equal("convoy", registry[1]);
        }

        [Fact]
        public void RemoveAtPreservesRemainingOrder()
        {
            var registry = new ActiveEventRegistry<int>();
            registry.Add(10);
            registry.Add(20);
            registry.Add(30);

            registry.RemoveAt(1);

            Assert.Equal(2, registry.Count);
            Assert.Equal(10, registry[0]);
            Assert.Equal(30, registry[1]);
        }

        [Fact]
        public void EnumerationUsesInsertionOrder()
        {
            var registry = new ActiveEventRegistry<int>();
            registry.Add(3);
            registry.Add(1);
            registry.Add(2);

            Assert.Equal(new[] { 3, 1, 2 }, new List<int>(registry));
        }

        [Fact]
        public void ClearRemovesAllRegisteredItems()
        {
            var registry = new ActiveEventRegistry<int>();
            registry.Add(1);
            registry.Add(2);

            registry.Clear();

            Assert.Empty(registry);
            Assert.Equal(0, registry.Count);
        }

        [Fact]
        public void RemoveAtRejectsInvalidIndex()
        {
            var registry = new ActiveEventRegistry<int>();

            Assert.Throws<ArgumentOutOfRangeException>(() => registry.RemoveAt(0));
        }
    }
}
