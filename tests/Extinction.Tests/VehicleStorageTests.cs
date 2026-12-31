using Extinction.Vehicles;
using Xunit;

namespace Extinction.Tests
{
    public class VehicleStorageTests
    {
        private static VehicleStorage NewStorage() => new VehicleStorage("test-storage");

        [Fact]
        public void NewStorageIsEmptyAndNotFull()
        {
            var s = NewStorage();
            Assert.True(s.IsEmpty);
            Assert.False(s.IsFull);
            Assert.Equal(0, s.UsedSlots);
            Assert.Equal(1000, s.FreeSlots);
        }

        [Fact]
        public void AddItemConsumesOneSlotPerStack()
        {
            var s = NewStorage();
            int added;
            Assert.True(s.TryAddItem("BANDAGE", 50, out added));
            Assert.Equal(50, added);
            Assert.Equal(1, s.UsedSlots);
            Assert.Equal(50, s.GetItemCount("BANDAGE"));
        }

        [Fact]
        public void AddItemStacksUpToMaxThenNewSlot()
        {
            var s = NewStorage();
            int added;
            // Primeiro stack de 99.
            Assert.True(s.TryAddItem("BANDAGE", 99, out added));
            Assert.Equal(99, added);
            Assert.Equal(1, s.UsedSlots);
            // Mais 50: preenche o stack existente ate 99 (nao cabe, ja cheio),
            // cria novo stack.
            Assert.True(s.TryAddItem("BANDAGE", 50, out added));
            Assert.Equal(50, added);
            Assert.Equal(2, s.UsedSlots);
            Assert.Equal(149, s.GetItemCount("BANDAGE"));
        }

        [Fact]
        public void RemoveItemFreesSlotWhenEmpty()
        {
            var s = NewStorage();
            int added;
            s.TryAddItem("BANDAGE", 30, out added);
            Assert.Equal(1, s.UsedSlots);

            int removed;
            Assert.True(s.TryRemoveItem("BANDAGE", 30, out removed));
            Assert.Equal(30, removed);
            Assert.Equal(0, s.UsedSlots);
            Assert.True(s.IsEmpty);
        }

        [Fact]
        public void RemovePartialItemKeepsSlot()
        {
            var s = NewStorage();
            int added;
            s.TryAddItem("BANDAGE", 50, out added);
            Assert.Equal(1, s.UsedSlots);

            int removed;
            Assert.True(s.TryRemoveItem("BANDAGE", 20, out removed));
            Assert.Equal(20, removed);
            Assert.Equal(1, s.UsedSlots); // slot continua (stack remanescente)
            Assert.Equal(30, s.GetItemCount("BANDAGE"));
        }

        [Fact]
        public void WeaponTakesOneSlotEach()
        {
            var s = NewStorage();
            int slot;
            Assert.True(s.TryAddWeapon(new WeaponSnapshot { WeaponId = "WEAPON_PISTOL" }, out slot));
            Assert.Equal(0, slot);
            Assert.Equal(1, s.UsedSlots);
            Assert.True(s.HasWeapon("WEAPON_PISTOL"));

            // Segunda arma (mesmo ID, instancia diferente) ocupa outro slot.
            Assert.True(s.TryAddWeapon(new WeaponSnapshot { WeaponId = "WEAPON_PISTOL", TintIndex = 2 }, out slot));
            Assert.Equal(1, slot);
            Assert.Equal(2, s.UsedSlots);
            Assert.Equal(2, s.WeaponCount("WEAPON_PISTOL"));
        }

        [Fact]
        public void RemoveWeaponByIdFreesSlot()
        {
            var s = NewStorage();
            int slot;
            s.TryAddWeapon(new WeaponSnapshot { WeaponId = "WEAPON_PISTOL" }, out slot);
            Assert.Equal(1, s.UsedSlots);

            Assert.True(s.TryRemoveWeaponById("WEAPON_PISTOL", out var removed));
            Assert.NotNull(removed);
            Assert.Equal(0, s.UsedSlots);
            Assert.False(s.HasWeapon("WEAPON_PISTOL"));
        }

        [Fact]
        public void IsFullAt1000Slots()
        {
            var s = NewStorage();
            // Enche com 1000 itens distintos (1 slot cada).
            int added;
            for (int i = 0; i < 1000; i++)
                Assert.True(s.TryAddItem("ITEM" + i, 1, out added));
            Assert.True(s.IsFull);
            Assert.Equal(0, s.FreeSlots);

            // Nao cabe mais nada.
            Assert.False(s.TryAddItem("EXTRA", 1, out added));
            Assert.False(s.TryAddWeapon(new WeaponSnapshot { WeaponId = "WEAPON_KNIFE" }, out _));
        }

        [Fact]
        public void WeaponSnapshotRoundTrip()
        {
            var original = new WeaponSnapshot
            {
                WeaponId = "WEAPON_CARBINERIFLE",
                TintIndex = 3,
                Components = { 0x12345678, 0x87654321 }
            };
            var line = original.Serialize();
            Assert.True(WeaponSnapshot.TryDeserialize(line, out var clone));
            Assert.Equal("WEAPON_CARBINERIFLE", clone.WeaponId);
            Assert.Equal(3, clone.TintIndex);
            Assert.Equal(2, clone.Components.Count);
            Assert.Contains(0x12345678u, clone.Components);
            Assert.Contains(0x87654321u, clone.Components);
        }

        [Fact]
        public void WeaponSnapshotInvalidLineReturnsFalse()
        {
            Assert.False(WeaponSnapshot.TryDeserialize(null, out _));
            Assert.False(WeaponSnapshot.TryDeserialize("", out _));
            Assert.False(WeaponSnapshot.TryDeserialize("WEAPON_PISTOL", out _)); // sem tint
            Assert.False(WeaponSnapshot.TryDeserialize("|abc", out _)); // tint invalido
        }

        [Fact]
        public void AmmoIsSeparateGroupFromWeapon()
        {
            var s = NewStorage();
            int added;
            // Arma e muniçao ocupam slots separados.
            Assert.True(s.TryAddWeapon(new WeaponSnapshot { WeaponId = "WEAPON_PISTOL" }, out _));
            Assert.True(s.TryAddItem("AMMO:WEAPON_PISTOL", 30, out added));
            Assert.Equal(2, s.UsedSlots);
            Assert.Equal(30, s.GetItemCount("AMMO:WEAPON_PISTOL"));
        }
    }
}
