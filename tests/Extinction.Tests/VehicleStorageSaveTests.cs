using Extinction.Vehicles;
using Xunit;

namespace Extinction.Tests
{
    public class VehicleStorageSaveTests
    {
        [Fact]
        public void FormatAndParseRoundTrip()
        {
            var s = new VehicleStorage("storage-1")
            {
                ModelHash = 0x12345678,
                ModelName = "Sultan",
                Plate = "EXT123"
            };
            int added;
            s.TryAddItem("BANDAGE", 50, out added);
            s.TryAddItem("WATERBOTTLE", 10, out added);
            s.TryAddWeapon(new WeaponSnapshot
            {
                WeaponId = "WEAPON_PISTOL",
                TintIndex = 2,
                Components = { 0xAAAA, 0xBBBB }
            }, out _);

            var text = VehicleStorageSave.Format(s);
            Assert.True(VehicleStorageSave.TryParse(text, out var parsed));
            Assert.NotNull(parsed);
            Assert.Equal("storage-1", parsed.StorageId);
            Assert.Equal(0x12345678u, parsed.ModelHash);
            Assert.Equal("Sultan", parsed.ModelName);
            Assert.Equal("EXT123", parsed.Plate);
            Assert.Equal(50, parsed.GetItemCount("BANDAGE"));
            Assert.Equal(10, parsed.GetItemCount("WATERBOTTLE"));
            Assert.True(parsed.HasWeapon("WEAPON_PISTOL"));
            Assert.Equal(3, parsed.UsedSlots); // 1 pilha BANDAGE + 1 pilha WATERBOTTLE + 1 arma = 3
        }

        [Fact]
        public void EmptyTextReturnsFalse()
        {
            Assert.False(VehicleStorageSave.TryParse(null, out _));
            Assert.False(VehicleStorageSave.TryParse("", out _));
            Assert.False(VehicleStorageSave.TryParse("   ", out _));
        }

        [Fact]
        public void MissingStorageIdStillParses()
        {
            var text = "SaveVersion=1\r\n[Item.0]\r\nId=BANDAGE\r\nCount=5\r\n";
            Assert.True(VehicleStorageSave.TryParse(text, out var parsed));
            Assert.NotNull(parsed);
            Assert.Equal(5, parsed.GetItemCount("BANDAGE"));
        }

        [Fact]
        public void WeaponSerializeDeserializeInFormat()
        {
            var s = new VehicleStorage("w");
            s.TryAddWeapon(new WeaponSnapshot
            {
                WeaponId = "WEAPON_CARBINERIFLE",
                TintIndex = 1,
                Components = { 1u, 2u, 3u }
            }, out _);

            var text = VehicleStorageSave.Format(s);
            Assert.True(VehicleStorageSave.TryParse(text, out var parsed));
            Assert.True(parsed.HasWeapon("WEAPON_CARBINERIFLE"));
        }
    }
}
