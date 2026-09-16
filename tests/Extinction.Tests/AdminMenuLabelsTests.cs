using Extinction.Debug;
using Extinction.World;
using Xunit;

namespace Extinction.Tests
{
    public class AdminMenuLabelsTests
    {
        [Fact]
        public void EventLabelCoversAllTypes()
        {
            Assert.Equal("Supply drop", AdminMenuLabels.EventLabel(WorldEventType.SupplyDrop));
            Assert.Equal("Surto", AdminMenuLabels.EventLabel(WorldEventType.Outbreak));
            Assert.Equal("Comboio", AdminMenuLabels.EventLabel(WorldEventType.Convoy));
            Assert.Equal("Helicoptero", AdminMenuLabels.EventLabel(WorldEventType.Helicopter));
            Assert.Equal("Saqueadores", AdminMenuLabels.EventLabel(WorldEventType.Looters));
            Assert.Equal("Resgate", AdminMenuLabels.EventLabel(WorldEventType.Rescue));
            Assert.Equal("Saqueadores de base", AdminMenuLabels.EventLabel(WorldEventType.Raiders));
            Assert.Equal("Caçadores", AdminMenuLabels.EventLabel(WorldEventType.Hunters));
        }

        [Fact]
        public void EventSuffixPrefersOffThenActiveThenCooldown()
        {
            Assert.Equal(" [OFF]", AdminMenuLabels.EventSuffix(new EventStatus
                { Type = WorldEventType.Rescue, Enabled = false, ActiveCount = 2, CooldownLeftMs = 90000 }));
            Assert.Equal(" (ativo 2)", AdminMenuLabels.EventSuffix(new EventStatus
                { Type = WorldEventType.Rescue, Enabled = true, ActiveCount = 2, CooldownLeftMs = 90000 }));
            Assert.Equal(" (90s)", AdminMenuLabels.EventSuffix(new EventStatus
                { Type = WorldEventType.Rescue, Enabled = true, ActiveCount = 0, CooldownLeftMs = 90000 }));
            Assert.Equal(string.Empty, AdminMenuLabels.EventSuffix(new EventStatus
                { Type = WorldEventType.Rescue, Enabled = true, ActiveCount = 0, CooldownLeftMs = 0 }));
        }

        [Fact]
        public void EventRowCombinesLabelAndSuffix()
        {
            Assert.Equal("Surto (ativo 1)", AdminMenuLabels.EventRow(WorldEventType.Outbreak,
                new EventStatus { Type = WorldEventType.Outbreak, Enabled = true, ActiveCount = 1 }));
        }

        [Fact]
        public void ZombieAndPlayerLinesFormat()
        {
            Assert.Equal("Zumbis: 12/40", AdminMenuLabels.ZombieLine(12, 40));
            Assert.Equal("H:80 T:65 F:10 Nv:3", AdminMenuLabels.PlayerLine(80.4, 64.6, 10.2, 3));
        }

        [Fact]
        public void ZoneLineFallsBack()
        {
            Assert.Equal("Zona: Downtown (High)", AdminMenuLabels.ZoneLine("Downtown", "High"));
            Assert.Equal("Zona: Wilderness (?)", AdminMenuLabels.ZoneLine(null, null));
        }
    }
}
