using System.Collections.Generic;
using Extinction.World;
using Xunit;

namespace Extinction.Tests
{
    public class VehicleGarageSaveTests
    {
        [Fact]
        public void RoundTripPreservesSlotsAndGarage()
        {
            var slots = new Dictionary<int, GarageSlotData>
            {
                [0] = new GarageSlotData
                {
                    ModelHash = 123, ModelName = "ASEA", X = 1.5f, Y = 2.5f, Z = 3.5f, Heading = 90f,
                    Engine = 800f, Body = 900f, PrimaryColor = 1, SecondaryColor = 2, Tint = 3,
                    Plate = "ABC123", Stored = false, Kind = GarageVehicleKind.Land, Fuel = 42.5f,
                    StorageId = "sid-abc-123"
                },
                [9] = new GarageSlotData
                {
                    ModelHash = 456, ModelName = "DINGHY", X = 10f, Y = 20f, Z = 0.5f, Heading = 180f,
                    Stored = true, Kind = GarageVehicleKind.Water
                }
            };
            var spot = new GarageSpotData { X = 100f, Y = 200f, Z = 30f, Heading = 45f };

            string text = VehicleGarageSave.Format(slots, spot);

            Assert.True(VehicleGarageSave.TryParse(text, out var parsed, out var parsedSpot));
            Assert.Equal(2, parsed.Count);
            Assert.Equal(123u, parsed[0].ModelHash);
            Assert.Equal("ASEA", parsed[0].ModelName);
            Assert.False(parsed[0].Stored);
            Assert.Equal(GarageVehicleKind.Land, parsed[0].Kind);
            Assert.Equal("ABC123", parsed[0].Plate);
            Assert.Equal(42.5f, parsed[0].Fuel);
            Assert.Equal("sid-abc-123", parsed[0].StorageId);
            Assert.True(parsed[9].Stored);
            Assert.Equal(GarageVehicleKind.Water, parsed[9].Kind);
            Assert.NotNull(parsedSpot);
            Assert.Equal(100f, parsedSpot.X);
        }

        [Fact]
        public void LegacyTextLoadsWithSafeDefaults()
        {
            string text = "SaveVersion=1\r\n[Vehicle.0]\r\nModel=683047626\r\nName=CONTENDER\r\nX=1\r\nY=2\r\nZ=3\r\n";

            Assert.True(VehicleGarageSave.TryParse(text, out var parsed, out var spot));
            Assert.Single(parsed);
            Assert.False(parsed[0].Stored);
            Assert.Equal(GarageVehicleKind.Land, parsed[0].Kind);
            Assert.Equal(100f, parsed[0].Fuel);
            Assert.Null(spot);
        }

        [Fact]
        public void InvalidSectionsAreSkipped()
        {
            string text = "SaveVersion=1\r\n[Vehicle.0]\r\nModel=0\r\nX=1\r\nY=2\r\nZ=3\r\n[Vehicle.1]\r\nName=NOPE\r\n";

            Assert.False(VehicleGarageSave.TryParse(text, out var parsed, out _));
            Assert.Empty(parsed);
        }

        [Fact]
        public void RoundTripPreservesTuningAndToggleMods()
        {
            var slots = new Dictionary<int, GarageSlotData>
            {
                [0] = new GarageSlotData
                {
                    ModelHash = 123, ModelName = "ASEA", X = 1.5f, Y = 2.5f, Z = 3.5f, Heading = 90f,
                    Engine = 800f, Body = 900f, PrimaryColor = 1, SecondaryColor = 2, Tint = 3,
                    Plate = "ABC123", Stored = false, Kind = GarageVehicleKind.Land, Fuel = 42.5f,
                    StorageId = "sid-abc-123",
                    Mods = "kit:2|c0:3|c11:4|c23:5",
                    Turbo = true,
                    XenonLights = true,
                    CustomTires = false
                }
            };

            string text = VehicleGarageSave.Format(slots, null);

            Assert.True(VehicleGarageSave.TryParse(text, out var parsed, out var spot));
            Assert.Single(parsed);
            Assert.Equal("kit:2|c0:3|c11:4|c23:5", parsed[0].Mods);
            Assert.True(parsed[0].Turbo);
            Assert.True(parsed[0].XenonLights);
            Assert.False(parsed[0].CustomTires);
            Assert.Null(spot);
        }
    }
}
