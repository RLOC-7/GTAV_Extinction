using System.IO;
using System.Linq;
using Extinction.Core;
using Extinction.World;
using Extinction.World.Events;
using GTA;
using Xunit;

namespace Extinction.Tests
{
    public class EventConfigLoaderTests
    {
        private static readonly Logger Silent = new Logger(null, null, logToFile: false);

        private static Configuration Ini(string contents)
        {
            var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".ini");
            File.WriteAllText(path, contents);
            try
            {
                var config = new Configuration(path);
                config.Load();
                return config;
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public void MissingKeysFallBackToHardcodedDefaults()
        {
            var config = EventConfigLoader.Load(new Configuration(), Silent);

            Assert.True(config.Enabled);
            Assert.True(config.RaidersEnabled);
            Assert.Equal(250f, config.Drop.RingMin);
            Assert.Equal(600f, config.Drop.RingMax);
            Assert.Equal("TITAN", config.Drop.PlaneModel);
            Assert.Equal("MESA3", config.Drop.JeepModel);
            Assert.Equal(200f, config.Helicopter.RingMin);
            Assert.Equal("Military", config.Helicopter.WreckLootTable);
            Assert.Equal(1800000L, config.RaidersRestockMs);
            Assert.Equal(4, config.RaiderGuns.Length);
            Assert.Equal(3, config.ConvoyGuns.Length);
            Assert.Empty(config.AirdropLocations);
            Assert.True(config.HostileBlipEnabled);
            Assert.Equal(6, config.HostilePedGroupMax);
            Assert.Equal("EXT_HOSTILES", config.HostileRelationshipGroup);
            Assert.Equal(600f, config.Hunters.HostileDeleteRangeM);
            Assert.Equal(600f, config.Raiders.HostileDeleteRangeM);
            Assert.Equal(800f, config.Convoy.HostileDeleteRangeM);
        }

        [Fact]
        public void HostileMotorizedKeysAreParsedAndClamped()
        {
            var config = EventConfigLoader.Load(Ini(
                "[Events]\n" +
                "HostileBlipEnabled=false\n" +
                "HostilePedGroupMax=99\n" +
                "HostileRelationshipGroup= CUSTOM_HOSTILES \n" +
                "[Event.Hunters]\n" +
                "HostileDeleteRangeM=-10\n" +
                "[Event.Raiders]\n" +
                "HostileDeleteRangeM=450\n" +
                "[Event.Convoy]\n" +
                "HostileDeleteRangeM=0\n"), Silent);

            Assert.False(config.HostileBlipEnabled);
            Assert.Equal(12, config.HostilePedGroupMax);
            Assert.Equal("CUSTOM_HOSTILES", config.HostileRelationshipGroup);
            Assert.Equal(0f, config.Hunters.HostileDeleteRangeM);
            Assert.Equal(450f, config.Raiders.HostileDeleteRangeM);
            Assert.Equal(0f, config.Convoy.HostileDeleteRangeM);
        }

        [Fact]
        public void HostilePedGroupMaxZeroDisablesGroup()
        {
            var config = EventConfigLoader.Load(Ini(
                "[Events]\n" +
                "HostilePedGroupMax=0\n"), Silent);

            Assert.Equal(0, config.HostilePedGroupMax);
        }

        [Fact]
        public void EventsEnabledIsParsed()
        {
            var config = EventConfigLoader.Load(Ini("[Events]\nEnabled=false\n"), Silent);

            Assert.False(config.Enabled);
        }

        [Fact]
        public void RaidersEnabledIsParsed()
        {
            var config = EventConfigLoader.Load(Ini("[Events]\nRaidersEnabled=false\n"), Silent);

            Assert.False(config.RaidersEnabled);
        }

        [Fact]
        public void RaiderSquadRangeIsClampedToVehicleSeats()
        {
            var config = EventConfigLoader.Load(Ini(
                "[Event.Raiders]\nSquadMin=8\nSquadMax=20\n"), Silent);

            Assert.Equal(RaidersPolicy.MaxVehicleCrew, config.Raiders.SquadMin);
            Assert.Equal(RaidersPolicy.MaxVehicleCrew, config.Raiders.SquadMax);
        }

        [Fact]
        public void InvertedRangesAreClampedInsteadOfRejected()
        {
            var config = EventConfigLoader.Load(Ini(
                "[Events]\n" +
                "DropRingMin=600\n" +
                "DropRingMax=100\n" +
                "DropHostileMin=5\n" +
                "DropHostileMax=1\n" +
                "DropWeaponMin=7\n" +
                "DropWeaponMax=2\n" +
                "DropLocateMinM=900\n" +
                "DropLocateMaxM=100\n" +
                "[Event.Outbreak]\n" +
                "RingMin=500\n" +
                "RingMax=100\n" +
                "[Event.Convoy]\n" +
                "CrewPerVehicle=9\n"), Silent);

            Assert.Equal(610f, config.Drop.RingMax);
            Assert.Equal(5, config.Drop.HostileMax);
            Assert.Equal(7, config.Drop.DropWeaponMax);
            Assert.Equal(900f, config.Drop.LocateMaxM);
            Assert.Equal(501f, config.Outbreak.RingMax);
            Assert.Equal(4, config.Convoy.CrewPerVehicle);
        }

        [Fact]
        public void BlankModelNamesFallBackToDefaults()
        {
            var config = EventConfigLoader.Load(Ini(
                "[Events]\n" +
                "DropJeepModel= \n" +
                "[Event.Raiders]\n" +
                "Vehicle=\n" +
                "CrateModel=\n" +
                "[Event.Convoy]\n" +
                "CrewModel=\n" +
                "[Event.Helicopter]\n" +
                "Model=\n" +
                "PilotModel=\n"), Silent);

            var raidersDefaults = new RaidersConfig();
            var convoyDefaults = new ConvoyConfig();
            var heliDefaults = new HelicopterConfig();

            Assert.Equal("MESA3", config.Drop.JeepModel);
            Assert.Equal(raidersDefaults.Vehicle, config.Raiders.Vehicle);
            Assert.Equal(raidersDefaults.CrateModel, config.Raiders.CrateModel);
            Assert.Equal(convoyDefaults.CrewModel, config.Convoy.CrewModel);
            Assert.Equal(heliDefaults.Model, config.Helicopter.Model);
            Assert.Equal(heliDefaults.PilotModel, config.Helicopter.PilotModel);
        }

        [Fact]
        public void LoadoutResolvesNamesAndSkipsUnknownEntries()
        {
            var legacy = new[] { WeaponHash.Pistol };

            var guns = EventConfigLoader.ParseLoadout(
                new[] { "WEAPON_CARBINERIFLE", "NotAWeapon", "", null }, legacy, Silent);

            Assert.Equal(new[] { WeaponHash.CarbineRifle }, guns);
        }

        [Fact]
        public void LoadoutFallsBackToLegacyWhenNothingResolves()
        {
            var legacy = new[] { WeaponHash.Pistol };

            Assert.Equal(legacy, EventConfigLoader.ParseLoadout(new[] { "NotAWeapon" }, legacy, Silent));
            Assert.Equal(legacy, EventConfigLoader.ParseLoadout(new string[0], legacy, Silent));
            Assert.Equal(legacy, EventConfigLoader.ParseLoadout(null, legacy, Silent));
        }

        [Fact]
        public void LoadoutAcceptsRawHashes()
        {
            var guns = EventConfigLoader.ParseLoadout(new[] { "32234" }, new WeaponHash[0], Silent);

            Assert.Single(guns);
            Assert.Equal((WeaponHash)32234u, guns[0]);
        }

        [Fact]
        public void AirdropPointsAreParsedAndInvalidEntriesSkipped()
        {
            var config = EventConfigLoader.Load(Ini(
                "[Airdrop.Downtown]\n" +
                "Pos=100,200,30\n" +
                "Heading=45\n" +
                "DropRadius=80\n" +
                "AircraftHeading=90\n" +
                "[Airdrop.CenterOnly]\n" +
                "Center=1,2,3\n" +
                "[Airdrop.Bad]\n" +
                "Pos=oops\n" +
                "[Airdrop.]\n" +
                "Pos=5,5,5\n"), Silent);

            Assert.Equal(2, config.AirdropLocations.Count);

            var downtown = config.AirdropLocations.First(l => l.Name == "Downtown");
            Assert.Equal(100f, downtown.Position.X);
            Assert.Equal(200f, downtown.Position.Y);
            Assert.Equal(30f, downtown.Position.Z);
            Assert.Equal(45f, downtown.Heading);
            Assert.Equal(80f, downtown.DropRadius);
            Assert.Equal(90f, downtown.AircraftHeading);

            // Center is the alias for Pos; missing knobs keep their defaults.
            var centerOnly = config.AirdropLocations.First(l => l.Name == "CenterOnly");
            Assert.Equal(1f, centerOnly.Position.X);
            Assert.Equal(2f, centerOnly.Position.Y);
            Assert.Equal(3f, centerOnly.Position.Z);
            Assert.Equal(0f, centerOnly.Heading);
            Assert.Equal(50f, centerOnly.DropRadius);
            Assert.Equal(0f, centerOnly.AircraftHeading);
        }
    }
}
