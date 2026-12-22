using System.Collections.Generic;
using Extinction.Loot;
using Xunit;

namespace Extinction.Tests
{
    public class QuickSlotBarTests
    {
        [Fact]
        public void AssignRequiresOwnedItemAndValidSlot()
        {
            var bar = new QuickSlotBar();
            var inventory = new Dictionary<string, int> { ["BANDAGE"] = 2 };

            Assert.False(bar.Assign(0, "WATERBOTTLE", inventory));
            Assert.False(bar.Assign(QuickSlotBar.SlotCount, "BANDAGE", inventory));
            Assert.True(bar.Assign(0, "BANDAGE", inventory));
            Assert.Equal("BANDAGE", bar.Get(0));
        }

        [Fact]
        public void RestoreAndSnapshotPreserveOnlyValidAssignments()
        {
            var bar = new QuickSlotBar();
            bar.Restore(new Dictionary<int, string>
            {
                [0] = "BANDAGE",
                [5] = "WATERBOTTLE",
                [2] = " "
            });

            var snapshot = bar.Snapshot();

            Assert.Single(snapshot);
            Assert.Equal("BANDAGE", snapshot[0]);
            Assert.Null(bar.Get(5));
        }

        [Fact]
        public void ClearRejectsInvalidSlotAndRemovesAssignment()
        {
            var bar = new QuickSlotBar();
            var inventory = new Dictionary<string, int> { ["BANDAGE"] = 1 };
            bar.Assign(1, "BANDAGE", inventory);

            Assert.False(bar.Clear(-1));
            Assert.True(bar.Clear(1));
            Assert.Null(bar.Get(1));
        }
    }
}
