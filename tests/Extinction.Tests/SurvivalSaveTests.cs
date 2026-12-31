using System.Collections.Generic;
using Extinction.Survival;
using Xunit;

namespace Extinction.Tests
{
    public class SurvivalSaveTests
    {
        [Fact]
        public void RoundTripPreservesVitalsAndItems()
        {
            var stats = new SurvivalStats { Hunger = 82.5, Thirst = 64, Fatigue = 12, Blood = 45.5, IsImmune = true, InfectionStage = InfectionStage.Symptomatic };
            stats.BleedExpiries.AddRange(new[] { 1000L, 2000L });
            var items = new Dictionary<string, int> { { "Bandage", 3 }, { "AMMO:WEAPON_PISTOL", 120 } };
            string text = SurvivalSave.Serialize(stats, items, 50);

            var data = new SurvivalSaveData();
            Assert.True(SurvivalSave.TryParse(text, data));
            Assert.Equal(82.5, data.Hunger);
            Assert.Equal(64, data.Thirst);
            Assert.Equal(12, data.Fatigue);
            Assert.Equal(45.5, data.Blood);
            Assert.Equal(2, data.BleedStacks);
            Assert.Equal(InfectionStage.Symptomatic, data.InfectionStage);
            Assert.True(data.IsImmune);
            Assert.Equal(3, data.Items["Bandage"]);
            Assert.Equal(120, data.Items["AMMO:WEAPON_PISTOL"]);
            Assert.Equal(50, data.BackpackBonus);
            string withSpawn = text + "[Spawn]\nX=100.5\nY=-200.25\nZ=30.0\n";
            var spawnData = new SurvivalSaveData();
            Assert.True(SurvivalSave.TryParse(withSpawn, spawnData));
            Assert.True(spawnData.HasSpawn);
            Assert.Equal(100.5f, spawnData.SpawnX);
        }

        [Fact]
        public void RoundTripPreservesArsenal()
        {
            var stats = new SurvivalStats();
            var items = new Dictionary<string, int>();
            var arsenal = new Dictionary<string, int> { { "WEAPON_PISTOL", 60 }, { "WEAPON_CARBINERIFLE", 120 } };
            string text = SurvivalSave.Serialize(stats, items, 0, 0, 0, 0, false, arsenal);

            var data = new SurvivalSaveData();
            Assert.True(SurvivalSave.TryParse(text, data));
            Assert.Equal(60, data.Arsenal["WEAPON_PISTOL"]);
            Assert.Equal(120, data.Arsenal["WEAPON_CARBINERIFLE"]);
        }

        [Fact]
        public void RoundTripPreservesWeaponTintsAndComponents()
        {
            var loadouts = new Dictionary<string, WeaponLoadoutSaveData>
            {
                {
                    "WEAPON_CARBINERIFLE",
                    new WeaponLoadoutSaveData
                    {
                        TintIndex = 5,
                        Components = new List<uint> { 0xC6C7E581, 0x7BC4CDDC }
                    }
                }
            };
            string text = SurvivalSave.Serialize(
                new SurvivalStats(),
                new Dictionary<string, int>(),
                weaponLoadouts: loadouts);

            var data = new SurvivalSaveData();
            Assert.True(SurvivalSave.TryParse(text, data));
            Assert.Equal(5, data.WeaponLoadouts["WEAPON_CARBINERIFLE"].TintIndex);
            Assert.Equal(new uint[] { 0xC6C7E581, 0x7BC4CDDC }, data.WeaponLoadouts["WEAPON_CARBINERIFLE"].Components);
        }

        [Fact]
        public void RoundTripPreservesEquippedItems()
        {
            var stats = new SurvivalStats();
            var items = new Dictionary<string, int>();
            var equipment = new Dictionary<string, string>
            {
                { "Pistol", "WEAPON_PISTOL" },
                { "Weapon1", "WEAPON_CARBINERIFLE" }
            };
            string text = SurvivalSave.Serialize(stats, items, equipment: equipment);

            var data = new SurvivalSaveData();
            Assert.True(SurvivalSave.TryParse(text, data));
            Assert.Equal("WEAPON_PISTOL", data.Equipment["Pistol"]);
            Assert.Equal("WEAPON_CARBINERIFLE", data.Equipment["Weapon1"]);
        }

        [Fact]
        public void RoundTripPreservesArmorAndVestEquipment()
        {
            var equipment = new Dictionary<string, string>
            {
                { "Vest", "VEST" },
                { "Backpack", "BACKPACK" }
            };
            string text = SurvivalSave.Serialize(
                new SurvivalStats(),
                new Dictionary<string, int>(),
                equipment: equipment,
                armor: 72);

            var data = new SurvivalSaveData();
            Assert.True(SurvivalSave.TryParse(text, data));
            Assert.Equal(72, data.Armor);
            Assert.Equal("VEST", data.Equipment["Vest"]);
            Assert.Equal("BACKPACK", data.Equipment["Backpack"]);
        }

        [Fact]
        public void RoundTripPreservesQuickSlotAssignments()
        {
            var stats = new SurvivalStats();
            var quickSlots = new Dictionary<int, string>
            {
                { 0, "BANDAGE" },
                { 4, "WEAPON_PISTOL" }
            };
            string text = SurvivalSave.Serialize(stats, new Dictionary<string, int>(), quickSlots: quickSlots);

            var data = new SurvivalSaveData();
            Assert.True(SurvivalSave.TryParse(text, data));
            Assert.Equal("BANDAGE", data.QuickSlots[0]);
            Assert.Equal("WEAPON_PISTOL", data.QuickSlots[4]);
        }

        [Fact]
        public void ArsenalSectionRejectsNonWeapons()
        {
            var data = new SurvivalSaveData();
            Assert.True(SurvivalSave.TryParse(
                "[Arsenal]\nWEAPON_PISTOL=60\nCannedFood=3\nWEAPON_X=-5\n", data));
            Assert.Equal(60, data.Arsenal["WEAPON_PISTOL"]);
            Assert.False(data.Arsenal.ContainsKey("CannedFood"));
            Assert.False(data.Arsenal.ContainsKey("WEAPON_X"));
        }

        [Fact]
        public void RoundTripPreservesInfectionLeftMs()
        {
            var stats = new SurvivalStats { InfectionStage = InfectionStage.Incubating };
            string text = SurvivalSave.Serialize(stats, new Dictionary<string, int>(), 0, 0, 0, 0, false, null, 42500);
            var data = new SurvivalSaveData();
            Assert.True(SurvivalSave.TryParse(text, data));
            Assert.Equal(InfectionStage.Incubating, data.InfectionStage);
            Assert.Equal(42500, data.InfectionStageLeftMs);
        }

        [Fact]
        public void TolerantParseIgnoresGarbage()
        {
            var data = new SurvivalSaveData();
            Assert.True(SurvivalSave.TryParse("[Survival]\nHunger=abc\nThirst=50\n???\n[Inventory]\nBandage=2\nBadLine\n", data));
            Assert.Equal(100, data.Hunger);
            Assert.Equal(50, data.Thirst);
            Assert.Equal(2, data.Items["Bandage"]);
            Assert.False(SurvivalSave.TryParse("", data));
            Assert.False(SurvivalSave.TryParse(null, data));
        }
    }
}
