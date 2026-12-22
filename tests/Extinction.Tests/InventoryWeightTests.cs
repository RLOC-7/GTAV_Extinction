using System.Collections.Generic;
using Extinction.Loot;
using Xunit;

namespace Extinction.Tests
{
    public class InventoryWeightTests
    {
        [Fact]
        public void UnitTableHasSensibleValues()
        {
            Assert.Equal(0.5, InventoryWeight.UnitKg("CannedFood"));
            Assert.Equal(0.5, InventoryWeight.UnitKg("WATERBOTTLE"));
            Assert.Equal(2.0, InventoryWeight.UnitKg("Medkit"));
            Assert.Equal(0.05, InventoryWeight.UnitKg("Gold"));
            Assert.Equal(0.02, InventoryWeight.UnitKg("AMMO:PISTOL"));
            Assert.Equal(3.0, InventoryWeight.UnitKg("WEAPON_KNIFE"));
            Assert.Equal(2.5, InventoryWeight.UnitKg("BUILD_WALL"));
            Assert.Equal(0.05, InventoryWeight.UnitKg("Nails"));
            Assert.Equal(0.6, InventoryWeight.UnitKg("BarbedWire"));
            Assert.Equal(0.5, InventoryWeight.UnitKg("UNKNOWN_ITEM"));
            Assert.Equal(0.0, InventoryWeight.UnitKg(null));
        }

        [Fact]
        public void TotalSumsCountsTimesUnits()
        {
            var counts = new Dictionary<string, int>(System.StringComparer.OrdinalIgnoreCase)
            {
                { "CannedFood", 4 },
                { "Gold", 100 }
            };

            Assert.Equal(4 * 0.5 + 100 * 0.05, InventoryWeight.TotalKg(counts), 6);
            Assert.Equal(0.0, InventoryWeight.TotalKg(null));
        }

        [Fact]
        public void TotalIncludesItemsMovedToEquipmentSlots()
        {
            var counts = new Dictionary<string, int> { { "CannedFood", 2 } };
            var equipment = new EquipmentSlots();
            equipment.Equip("WEAPON_CARBINERIFLE");

            Assert.Equal(4.0, InventoryWeight.TotalKg(counts, equipment.Slots), 6);
        }

        [Fact]
        public void CapacityGrowsWithBackpack()
        {
            Assert.Equal(30.0, InventoryWeight.CapacityKg(0));
            Assert.Equal(50.0, InventoryWeight.CapacityKg(200));
            Assert.Equal(30.0, InventoryWeight.CapacityKg(-10));
        }

        [Fact]
        public void FractionHandlesEdges()
        {
            Assert.Equal(0.5, InventoryWeight.Fraction(15.0, 30.0), 6);
            Assert.Equal(1.5, InventoryWeight.Fraction(45.0, 30.0), 6);
            Assert.Equal(0.0, InventoryWeight.Fraction(10.0, 0.0));
        }
    }
}
