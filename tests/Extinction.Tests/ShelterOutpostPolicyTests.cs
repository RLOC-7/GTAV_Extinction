using System.Collections.Generic;
using Extinction.Core;
using Extinction.Shelter;
using Xunit;

namespace Extinction.Tests
{
    public class ShelterOutpostPolicyTests
    {
        [Theory]
        [InlineData(0, 0)]
        [InlineData(1, 0)]
        [InlineData(2, 0)]
        [InlineData(3, 1)]
        [InlineData(4, 2)]
        [InlineData(5, 2)]
        public void MaxOutpostsForLevel_FollowsUnlockProgression(int level, int expected)
        {
            Assert.Equal(expected, ShelterOutpostPolicy.MaxOutpostsForLevel(level));
        }

        [Fact]
        public void CanCreateOutpost_RequiresMainShelterAndUnlockLevelAndSpareSlot()
        {
            Assert.False(ShelterOutpostPolicy.CanCreateOutpost(false, 4, 0));
            Assert.False(ShelterOutpostPolicy.CanCreateOutpost(true, 1, 0));
            Assert.False(ShelterOutpostPolicy.CanCreateOutpost(true, 2, 0));
            Assert.True(ShelterOutpostPolicy.CanCreateOutpost(true, 3, 0));
            Assert.False(ShelterOutpostPolicy.CanCreateOutpost(true, 3, 1));
            Assert.True(ShelterOutpostPolicy.CanCreateOutpost(true, 4, 1));
            Assert.False(ShelterOutpostPolicy.CanCreateOutpost(true, 4, 2));
        }

        [Fact]
        public void IsFarEnoughFromExisting_EnforcesSpacingFromMainAndOutposts()
        {
            var main = new WorldPosition(0f, 0f, 0f);
            var outposts = new List<WorldPosition> { new WorldPosition(100f, 0f, 0f) };

            Assert.False(ShelterOutpostPolicy.IsFarEnoughFromExisting(
                new WorldPosition(10f, 0f, 0f), true, main, outposts));
            Assert.False(ShelterOutpostPolicy.IsFarEnoughFromExisting(
                new WorldPosition(110f, 0f, 0f), true, main, outposts));
            Assert.True(ShelterOutpostPolicy.IsFarEnoughFromExisting(
                new WorldPosition(200f, 0f, 0f), true, main, outposts));
        }

        [Fact]
        public void IsInsideAnySafezone_DetectsMainBaseAndOutposts()
        {
            var main = new WorldPosition(0f, 0f, 0f);
            var outposts = new List<WorldPosition>
            {
                new WorldPosition(300f, 0f, 0f),
                new WorldPosition(-300f, 0f, 0f)
            };
            float mainRadius = 50f;
            float outpostRadius = ShelterOutpostPolicy.OutpostRadius(mainRadius);

            Assert.Equal(35f, outpostRadius);
            Assert.True(ShelterOutpostPolicy.IsInsideAnySafezone(
                new WorldPosition(20f, 0f, 0f), true, main, mainRadius, outposts, outpostRadius));
            Assert.True(ShelterOutpostPolicy.IsInsideAnySafezone(
                new WorldPosition(320f, 0f, 0f), true, main, mainRadius, outposts, outpostRadius));
            Assert.False(ShelterOutpostPolicy.IsInsideAnySafezone(
                new WorldPosition(150f, 0f, 0f), true, main, mainRadius, outposts, outpostRadius));
            Assert.False(ShelterOutpostPolicy.IsInsideAnySafezone(
                new WorldPosition(320f, 0f, 0f), false, main, mainRadius, outposts, outpostRadius));
        }

        [Fact]
        public void NearestAnchor_ReturnsClosestBaseOrOutpost()
        {
            var main = new WorldPosition(0f, 0f, 0f);
            var outpost = new WorldPosition(500f, 0f, 0f);
            var outposts = new List<WorldPosition> { outpost };

            var nearMain = ShelterOutpostPolicy.NearestAnchor(new WorldPosition(20f, 5f, 0f), main, outposts);
            var nearOutpost = ShelterOutpostPolicy.NearestAnchor(new WorldPosition(480f, 0f, 0f), main, outposts);

            Assert.Equal(main.X, nearMain.X);
            Assert.Equal(outpost.X, nearOutpost.X);
        }

        [Fact]
        public void FindNearestOutpostIndex_ReturnsClosestWithinMaxDist()
        {
            var outposts = new List<WorldPosition>
            {
                new WorldPosition(100f, 0f, 0f),
                new WorldPosition(103f, 0f, 0f)
            };

            Assert.Equal(-1, ShelterOutpostPolicy.FindNearestOutpostIndex(new WorldPosition(0f, 0f, 0f), outposts, 5f));
            Assert.Equal(1, ShelterOutpostPolicy.FindNearestOutpostIndex(new WorldPosition(104f, 0f, 0f), outposts, 5f));
        }

        [Fact]
        public void UpgradeUnlockMessage_HighlightsOutpostLevelsOnly()
        {
            Assert.Equal(string.Empty, ShelterOutpostPolicy.UpgradeUnlockMessage(2));
            Assert.Contains("max 1", ShelterOutpostPolicy.UpgradeUnlockMessage(3));
            Assert.Contains("max 2", ShelterOutpostPolicy.UpgradeUnlockMessage(4));
        }

        [Fact]
        public void OutpostStorage_Enforces100SlotCapAndExistingSlotUpdates()
        {
            var storage = new Dictionary<string, int>();
            for (int i = 0; i < ShelterOutpostPolicy.OutpostStorageMaxSlots; i++)
                storage["ITEM_" + i] = 1;

            Assert.False(ShelterOutpostPolicy.CanAcceptOutpostSlot(storage, "NEW_ITEM"));
            Assert.True(ShelterOutpostPolicy.CanAcceptOutpostSlot(storage, "ITEM_0"));
            Assert.Equal(100, ShelterOutpostPolicy.OutpostSlotCapForItem("Bandage"));
            Assert.Equal(9999, ShelterOutpostPolicy.OutpostSlotCapForItem("AMMO:9MM"));
            Assert.Equal(9999, ShelterOutpostPolicy.OutpostSlotCapForItem("WEAPON_PISTOL"));
        }

        [Fact]
        public void ParseForeignShelterData_ReadsTentWorkbenchBuildablesAndOutposts()
        {
            string ini =
                "SaveVersion=1\n" +
                "[Shelter]\n" +
                "HasShelter=true\n" +
                "Level=3\n" +
                "Pos=100,200,30\n" +
                "HasWorkbench=true\n" +
                "WorkbenchPos=102,201,30\n" +
                "[Buildable.0]\n" +
                "Id=BUILD_WALL\n" +
                "Heading=90\n" +
                "Locked=false\n" +
                "Pos=105,205,30\n" +
                "[Outpost.0]\n" +
                "Pos=500,600,40\n" +
                "[Outpost.1]\n" +
                "Pos=900,900,50\n";

            var parsed = ShelterOutpostPolicy.ParseForeignShelterData(ini);

            Assert.True(parsed.HasShelter);
            Assert.Equal(3, parsed.Level);
            Assert.Equal(100f, parsed.Pos.X);
            Assert.True(parsed.HasWorkbench);
            Assert.Equal(102f, parsed.WorkbenchPos.X);
            Assert.Single(parsed.Buildables);
            Assert.Equal("BUILD_WALL", parsed.Buildables[0].BuildId);
            Assert.False(parsed.Buildables[0].Locked);
            Assert.Single(parsed.Outposts); // Level 3 permits at most 1 outpost
            Assert.Equal(500f, parsed.Outposts[0].X);
        }
    }
}
