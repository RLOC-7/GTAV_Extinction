using System;
using Extinction.Loot;
using Xunit;

namespace Extinction.Tests
{
    public class LootTableTests
    {
        private static LootTable Table()
        {
            var table = new LootTable("Corpse");
            table.Items.Add(new LootItem("Bandage", LootKind.Item, 35));
            table.Items.Add(new LootItem("WEAPON_PISTOL", LootKind.Weapon, 10));
            table.Items.Add(new LootItem("AMMO:WEAPON_PISTOL", LootKind.Ammo, 20));
            return table;
        }

        [Fact]
        public void ClassifyDetectsKinds()
        {
            Assert.Equal(LootKind.Weapon, LootItem.Classify("WEAPON_PISTOL"));
            Assert.Equal(LootKind.Ammo, LootItem.Classify("AMMO:WEAPON_PISTOL"));
            Assert.Equal(LootKind.Item, LootItem.Classify("Bandage"));
            Assert.Equal("WEAPON_PISTOL", LootItem.AmmoWeaponName("AMMO:WEAPON_PISTOL"));
        }

        [Fact]
        public void RollRespectsWeights()
        {
            var table = Table();
            var rng = new Random(42);
            int bandages = 0;
            for (int i = 0; i < 650; i++)
            {
                if (table.Roll(rng)?.Id == "Bandage") bandages++;
            }
            Assert.InRange(bandages, 250, 400);
        }

        [Fact]
        public void RollCountScalesWithMultiplier()
        {
            var rng = new Random(7);
            int total = 0;
            for (int i = 0; i < 1000; i++) total += LootTable.RollCount(rng, 1.8);
            Assert.InRange(total, 1500, 2100);
            int poor = 0;
            for (int i = 0; i < 1000; i++) poor += LootTable.RollCount(rng, 0.6);
            Assert.InRange(poor, 400, 800);
        }

        [Fact]
        public void InventoryAddsConsumesCaps()
        {
            var inv = new Inventory { MaxPerItem = 5 };
            Assert.Equal(3, inv.Add("Bandage", 3));
            Assert.Equal(5, inv.Add("Bandage", 5));
            Assert.True(inv.Consume("Bandage", 2));
            Assert.Equal(3, inv.Get("Bandage"));
            Assert.False(inv.Consume("Bandage", 4));
            Assert.True(inv.Consume("Bandage", 3));
            Assert.Equal(0, inv.Get("Bandage"));
        }

        [Fact]
        public void InventoryCanStoreWeaponAmmoAboveTheGeneralItemCap()
        {
            var inv = new Inventory { MaxPerItem = 5 };

            Assert.Equal(12, inv.AddWithMaximum("AMMO:WEAPON_PISTOL", 12, 9999));
            Assert.Equal(9999, inv.AddWithMaximum("AMMO:WEAPON_PISTOL", 10000, 9999));
            Assert.Equal(5, inv.Add("Bandage", 10));
        }
    }
}
