using System.Collections.Generic;
using Extinction.Vehicles;
using Xunit;

namespace Extinction.Tests
{
    public class VehicleStorageCompoundSaveTests
    {
        [Fact]
        public void CompoundRoundTripPreservesItemsWeaponsAndMaps()
        {
            var s1 = new VehicleStorage("sid-1") { ModelHash = 0x1234, ModelName = "Sultan", Plate = "EXT123" };
            s1.TryAddItem("BANDAGE", 50, out _);
            s1.TryAddItem("AMMO:WEAPON_CARBINERIFLE", 1900, out _);
            s1.TryAddWeapon(new WeaponSnapshot
            {
                WeaponId = "WEAPON_PISTOL",
                TintIndex = 3,
                Components = { 0xAAAA, 0xBBBB }
            }, out _);

            var s2 = new VehicleStorage("sid-2") { ModelHash = 0x5678, ModelName = "Infernus", Plate = "ABC999" };
            s2.TryAddItem("WATERBOTTLE", 12, out _);

            var storages = new List<KeyValuePair<string, VehicleStorage>>
            {
                new KeyValuePair<string, VehicleStorage>("sid-1", s1),
                new KeyValuePair<string, VehicleStorage>("sid-2", s2)
            };
            var plateMap = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("EXT123|4661", "sid-1")
            };
            var garageMap = new List<KeyValuePair<int, string>>
            {
                new KeyValuePair<int, string>(2, "sid-1")
            };

            var text = VehicleStorageCompoundSave.Format(storages, plateMap, garageMap);

            Assert.True(VehicleStorageCompoundSave.TryParse(
                text, out var loadedStorages, out var loadedPlateMap, out var loadedGarageMap));

            Assert.Equal(2, loadedStorages.Count);
            Assert.True(loadedStorages.ContainsKey("sid-1"));
            Assert.Equal(50, loadedStorages["sid-1"].GetItemCount("BANDAGE"));
            Assert.Equal(1900, loadedStorages["sid-1"].GetItemCount("AMMO:WEAPON_CARBINERIFLE"));
            Assert.Equal(12, loadedStorages["sid-2"].GetItemCount("WATERBOTTLE"));
            Assert.Equal("EXT123", loadedStorages["sid-1"].Plate);

            Assert.Single(loadedStorages["sid-1"].Weapons);
            var wp = loadedStorages["sid-1"].Weapons[0];
            Assert.Equal("WEAPON_PISTOL", wp.WeaponId);
            Assert.Equal(3, wp.TintIndex);
            Assert.Equal(2, wp.Components.Count);

            Assert.Equal("sid-1", loadedPlateMap["EXT123|4661"]);
            Assert.Equal("sid-1", loadedGarageMap[2]);
        }

        [Fact]
        public void PlateKeyWithEqualsAndPipeIsEscaped()
        {
            var plateMap = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("A|B=C|1234", "sid-x")
            };
            var text = VehicleStorageCompoundSave.Format(
                new List<KeyValuePair<string, VehicleStorage>>(), plateMap, null);

            Assert.True(VehicleStorageCompoundSave.TryParse(text, out _, out var loaded, out _));
            Assert.Equal("sid-x", loaded["A|B=C|1234"]);
        }

        [Fact]
        public void FutureVersionIsRefused()
        {
            var text = "SaveVersion=999999\r\n[PlateModelMap]\r\nEXT123|1=sid-1\r\n";
            Assert.False(VehicleStorageCompoundSave.TryParse(text, out _, out _, out _));
        }

        [Fact]
        public void MultipleReloadCyclesPreserveItemsAndPlateLink()
        {
            var s = new VehicleStorage("sid-1") { ModelHash = 4661, ModelName = "Sultan", Plate = "EXT123" };
            s.TryAddItem("AMMO:WEAPON_PISTOL", 500, out _);
            s.TryAddItem("BANDAGE", 20, out _);
            s.TryAddWeapon(new WeaponSnapshot { WeaponId = "WEAPON_PISTOL", TintIndex = 1 }, out _);

            string text = null;
            for (int reload = 0; reload < 3; reload++)
            {
                var storages = new List<KeyValuePair<string, VehicleStorage>>
                {
                    new KeyValuePair<string, VehicleStorage>("sid-1", s)
                };
                var plateMap = new List<KeyValuePair<string, string>>
                {
                    new KeyValuePair<string, string>("EXT123|4661", "sid-1")
                };
                text = VehicleStorageCompoundSave.Format(storages, plateMap, null);

                Assert.True(VehicleStorageCompoundSave.TryParse(text, out var loaded, out var plates, out _));
                Assert.Equal("sid-1", plates["EXT123|4661"]);
                s = loaded["sid-1"];
                Assert.Equal(500, s.GetItemCount("AMMO:WEAPON_PISTOL"));
                Assert.Equal(20, s.GetItemCount("BANDAGE"));
                Assert.Single(s.Weapons);
            }
        }

        [Fact]
        public void EmptyOrCorruptSaveIsRefused()
        {
            Assert.False(VehicleStorageCompoundSave.TryParse("", out _, out _, out _));
            Assert.False(VehicleStorageCompoundSave.TryParse("SaveVersion=1\r\n[Storage.sid-1]\r\ncorrupt", out var storages, out _, out _));
            Assert.Empty(storages);
        }
    }
}
