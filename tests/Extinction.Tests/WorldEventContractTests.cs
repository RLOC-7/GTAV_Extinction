using Extinction.World.Events;
using Xunit;

namespace Extinction.Tests
{
    /// <summary>
    /// The scheduler updates/resets events through <see cref="ITickableWorldEvent"/>
    /// instead of per-event fields, so the contract is pinned here: a new
    /// stateful event must opt in, and the fire-and-forget one must not.
    /// </summary>
    public class WorldEventContractTests
    {
        private static readonly System.Type[] Stateful =
        {
            typeof(SupplyDropEvent),
            typeof(ConvoyEvent),
            typeof(RaidersEvent),
            typeof(HuntersEvent),
            typeof(HelicopterEvent),
            typeof(LootersEvent),
            typeof(RescueEvent)
        };

        [Fact]
        public void StatefulEventsImplementTheTickableContract()
        {
            foreach (var type in Stateful)
            {
                Assert.True(typeof(ITickableWorldEvent).IsAssignableFrom(type), type.Name);
                Assert.True(typeof(IWorldEvent).IsAssignableFrom(type), type.Name);
            }
        }

        [Fact]
        public void OutbreakIsFireAndForgetOnly()
        {
            Assert.True(typeof(IWorldEvent).IsAssignableFrom(typeof(OutbreakEvent)));
            Assert.False(typeof(ITickableWorldEvent).IsAssignableFrom(typeof(OutbreakEvent)));
        }
    }
}
