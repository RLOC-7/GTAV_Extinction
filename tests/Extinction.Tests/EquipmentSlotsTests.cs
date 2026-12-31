using System.Collections.Generic;
using Extinction.Loot;
using Xunit;

namespace Extinction.Tests
{
    public class EquipmentSlotsTests
    {
        [Theory]
        [InlineData("WEAPON_CARBINERIFLE", 2)]
        [InlineData("WEAPON_PISTOL", 4)]
        [InlineData("WEAPON_HEAVYPISTOL", 4)]
        [InlineData("WEAPON_KNIFE", 5)]
        [InlineData("WEAPON_BAT", 5)]
        [InlineData("WEAPON_MACHETE", 5)]
        public void EquipChoosesTheMostSpecificSlot(string itemId, int expectedSlot)
        {
            var slots = new EquipmentSlots();

            Assert.Equal(expectedSlot, slots.Equip(itemId));
            Assert.Equal(itemId, slots.GetEquipped(expectedSlot));
        }

        [Fact]
        public void FullSlotDoesNotReplaceItsItem()
        {
            var slots = new EquipmentSlots();

            Assert.True(slots.EquipInSlot(2, "WEAPON_CARBINERIFLE"));
            Assert.False(slots.EquipInSlot(2, "WEAPON_ASSAULTRIFLE"));
            Assert.Equal("WEAPON_CARBINERIFLE", slots.GetEquipped(2));
        }

        [Fact]
        public void KnifeSlotCountsAsAnEquippedWeapon()
        {
            var slots = new EquipmentSlots();

            Assert.False(slots.HasWeapon);
            Assert.True(slots.EquipInSlot(5, "WEAPON_KNIFE"));

            Assert.Equal(1, slots.WeaponCount);
            Assert.True(slots.HasWeapon);
        }

        [Fact]
        public void WeaponCountIncludesAllWeaponWheelSlots()
        {
            var slots = new EquipmentSlots();
            Assert.True(slots.EquipInSlot(2, "WEAPON_CARBINERIFLE"));
            Assert.True(slots.EquipInSlot(3, "WEAPON_ASSAULTRIFLE"));
            Assert.True(slots.EquipInSlot(4, "WEAPON_PISTOL"));
            Assert.True(slots.EquipInSlot(5, "WEAPON_KNIFE"));

            Assert.Equal(4, slots.WeaponCount);
        }

        [Fact]
        public void SnapshotRestoresOnlyCompatibleSlots()
        {
            var original = new EquipmentSlots();
            original.Equip("WEAPON_PISTOL");
            original.Equip("WEAPON_KNIFE");
            original.Equip("WEAPON_CARBINERIFLE");

            var restored = new EquipmentSlots();
            restored.Restore(new Dictionary<string, string>(original.Snapshot())
            {
                ["Helmet"] = "WEAPON_PISTOL",
                ["Unknown"] = "RADIO"
            });

            Assert.Equal("WEAPON_CARBINERIFLE", restored.GetEquipped(2));
            Assert.Equal("WEAPON_PISTOL", restored.GetEquipped(4));
            Assert.Equal("WEAPON_KNIFE", restored.GetEquipped(5));
            Assert.Null(restored.GetEquipped(0));
            Assert.Equal(3, restored.EquippedCount);
        }
    }
}
