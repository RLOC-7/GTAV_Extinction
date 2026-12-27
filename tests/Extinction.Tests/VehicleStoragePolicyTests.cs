using Extinction.Vehicles;
using Xunit;

namespace Extinction.Tests
{
    public class VehicleStoragePolicyTests
    {
        [Fact]
        public void IsWeaponAndAmmoDetection()
        {
            Assert.True(VehicleStoragePolicy.IsWeaponId("WEAPON_PISTOL"));
            Assert.True(VehicleStoragePolicy.IsWeaponId("WEAPON_CARBINERIFLE"));
            Assert.False(VehicleStoragePolicy.IsWeaponId("AMMO:WEAPON_PISTOL"));
            Assert.False(VehicleStoragePolicy.IsWeaponId("BANDAGE"));

            Assert.True(VehicleStoragePolicy.IsAmmoId("AMMO:WEAPON_PISTOL"));
            Assert.False(VehicleStoragePolicy.IsAmmoId("WEAPON_PISTOL"));
            Assert.False(VehicleStoragePolicy.IsAmmoId("BANDAGE"));

            Assert.Equal("WEAPON_PISTOL", VehicleStoragePolicy.WeaponIdFromAmmo("AMMO:WEAPON_PISTOL"));
            Assert.Null(VehicleStoragePolicy.WeaponIdFromAmmo("BANDAGE"));
        }

        [Fact]
        public void HasSpaceForWeaponAndItems()
        {
            var s = new VehicleStorage("t");
            Assert.True(VehicleStoragePolicy.HasSpace(s, "WEAPON_PISTOL", 1));
            Assert.True(VehicleStoragePolicy.HasSpace(s, "BANDAGE", 50));

            // Enche o storage.
            int added;
            for (int i = 0; i < 1000; i++)
                s.TryAddItem("ITEM" + i, 1, out added);

            Assert.False(VehicleStoragePolicy.HasSpace(s, "WEAPON_PISTOL", 1));
            Assert.False(VehicleStoragePolicy.HasSpace(s, "BANDAGE", 1));
        }

        [Fact]
        public void HasSpaceAccountsForExistingStacks()
        {
            var s = new VehicleStorage("t");
            int added;
            // Ja tem 1 pilha de 50 bandagens (1 slot).
            s.TryAddItem("BANDAGE", 50, out added);
            // Adicionar mais 50 (total 100) precisa de 2 slots totais (99+1), ja tem 1, precisa de 1 adicional.
            Assert.True(VehicleStoragePolicy.HasSpace(s, "BANDAGE", 50));
            s.TryAddItem("BANDAGE", 50, out added);
            Assert.Equal(2, s.UsedSlots); // 99 + 1 = 2 slots
        }

        [Fact]
        public void PlayerHasWeaponDetection()
        {
            var inventory = new Extinction.Loot.Inventory { MaxPerItem = 99 };
            inventory.Add("WEAPON_PISTOL", 1);
            var equipped = new[] { "WEAPON_KNIFE" };

            Assert.True(VehicleStoragePolicy.PlayerHasWeapon("WEAPON_PISTOL", inventory.Counts, equipped));
            Assert.True(VehicleStoragePolicy.PlayerHasWeapon("WEAPON_KNIFE", inventory.Counts, equipped));
            Assert.False(VehicleStoragePolicy.PlayerHasWeapon("WEAPON_CARBINERIFLE", inventory.Counts, equipped));
            Assert.False(VehicleStoragePolicy.PlayerHasWeapon(null, inventory.Counts, equipped));
        }

        [Fact]
        public void ResolveTransferQuantityClampsAndDefaultsToOne()
        {
            Assert.Equal(1, VehicleStoragePolicy.ResolveTransferQuantity("", 99));
            Assert.Equal(1, VehicleStoragePolicy.ResolveTransferQuantity(null, 99));
            Assert.Equal(1, VehicleStoragePolicy.ResolveTransferQuantity("0", 99));
            Assert.Equal(1, VehicleStoragePolicy.ResolveTransferQuantity("abc", 99));
            Assert.Equal(5, VehicleStoragePolicy.ResolveTransferQuantity("5", 99));
            Assert.Equal(45, VehicleStoragePolicy.ResolveTransferQuantity("45", 99));
            Assert.Equal(99, VehicleStoragePolicy.ResolveTransferQuantity("1900", 99));
            Assert.Equal(0, VehicleStoragePolicy.ResolveTransferQuantity("10", 0));
        }

        [Fact]
        public void AmmoStacksUpTo9999AndNeverLosesItems()
        {
            var storage = new VehicleStorage("ammo");
            Assert.True(storage.TryAddItem("AMMO:WEAPON_CARBINERIFLE", 9999, out int added));
            Assert.Equal(9999, added);
            Assert.Equal(1, storage.UsedSlots);
            Assert.Equal(9999, storage.GetItemCount("AMMO:WEAPON_CARBINERIFLE"));

            // Adiciona mais 1900 -> segunda pilha, sem perder nada.
            Assert.True(storage.TryAddItem("AMMO:WEAPON_CARBINERIFLE", 1900, out added));
            Assert.Equal(1900, added);
            Assert.Equal(2, storage.UsedSlots);
            Assert.Equal(11899, storage.GetItemCount("AMMO:WEAPON_CARBINERIFLE"));

            // Retira 1900 exatos: sobra exatamente 9999 na primeira pilha.
            Assert.True(storage.TryRemoveItem("AMMO:WEAPON_CARBINERIFLE", 1900, out int removed));
            Assert.Equal(1900, removed);
            Assert.Equal(9999, storage.GetItemCount("AMMO:WEAPON_CARBINERIFLE"));
            Assert.Equal(1, storage.UsedSlots);
        }

        [Fact]
        public void HasSpaceUsesAmmoStack9999()
        {
            var storage = new VehicleStorage("ammo-space");
            storage.TryAddItem("AMMO:WEAPON_PISTOL", 5000, out _);
            Assert.True(VehicleStoragePolicy.HasSpace(storage, "AMMO:WEAPON_PISTOL", 4999));
            // 5000 + 5000 = 10000 > 9999 -> precisa de uma nova pilha (ainda cabe).
            Assert.True(VehicleStoragePolicy.HasSpace(storage, "AMMO:WEAPON_PISTOL", 5000));
        }

        [Theory]
        [InlineData(false, false, 1000f, 1000f, true)]
        [InlineData(true, true, 1000f, 1000f, true)]
        [InlineData(true, false, -1000f, 500f, true)]
        [InlineData(true, false, -4000f, 0f, true)]
        [InlineData(true, false, 0f, 0f, true)]
        [InlineData(true, false, 0f, 200f, false)]
        [InlineData(true, false, 500f, 500f, false)]
        public void IsVehicleDestroyedBlocksWrecksOnly(bool exists, bool isDead, float engine, float body, bool expected)
        {
            Assert.Equal(expected, VehicleStoragePolicy.IsVehicleDestroyed(exists, isDead, engine, body));
        }
    }
}
