using Extinction.World;
using GTA;
using Xunit;

namespace Extinction.Tests
{
    public class GaragePolicyTests
    {
        [Theory]
        [InlineData(VehicleType.Automobile, GarageVehicleKind.Land)]
        [InlineData(VehicleType.Motorcycle, GarageVehicleKind.Land)]
        [InlineData(VehicleType.QuadBike, GarageVehicleKind.Land)]
        [InlineData(VehicleType.Trailer, GarageVehicleKind.Land)]
        [InlineData(VehicleType.Train, GarageVehicleKind.Land)]
        [InlineData(VehicleType.Plane, GarageVehicleKind.Air)]
        [InlineData(VehicleType.Helicopter, GarageVehicleKind.Air)]
        [InlineData(VehicleType.Blimp, GarageVehicleKind.Air)]
        [InlineData(VehicleType.Autogyro, GarageVehicleKind.Air)]
        [InlineData(VehicleType.Boat, GarageVehicleKind.Water)]
        [InlineData(VehicleType.Submarine, GarageVehicleKind.Water)]
        public void KindForMapsTypeToBucket(VehicleType type, GarageVehicleKind expected)
        {
            Assert.Equal(expected, GaragePolicy.KindFor(type));
        }

        [Theory]
        [InlineData(VehicleType.Automobile, BlipSprite.PersonalVehicleCar)]
        [InlineData(VehicleType.Motorcycle, BlipSprite.PersonalVehicleBike)]
        [InlineData(VehicleType.Bicycle, BlipSprite.PersonalVehicleBike)]
        [InlineData(VehicleType.Plane, BlipSprite.Plane)]
        [InlineData(VehicleType.Helicopter, BlipSprite.Helicopter)]
        [InlineData(VehicleType.Boat, BlipSprite.Boat)]
        [InlineData(VehicleType.Train, BlipSprite.PersonalVehicleCar)]
        public void IconForMapsTypeToSprite(VehicleType type, BlipSprite expected)
        {
            Assert.Equal(expected, GaragePolicy.IconFor(type));
        }

        [Theory]
        [InlineData("Land", true, GarageVehicleKind.Land)]
        [InlineData("air", true, GarageVehicleKind.Air)]
        [InlineData("WATER", true, GarageVehicleKind.Water)]
        [InlineData("", false, GarageVehicleKind.Land)]
        [InlineData("bogus", false, GarageVehicleKind.Land)]
        public void TryParseKindFallsBackToLand(string raw, bool expectedOk, GarageVehicleKind expected)
        {
            Assert.Equal(expectedOk, GaragePolicy.TryParseKind(raw, out var kind));
            Assert.Equal(expected, kind);
        }

        private static GaragePolicy.GarageWorldVehicle Car(int handle, uint model, string plate, float x, bool mission = true, bool dead = false)
        {
            return new GaragePolicy.GarageWorldVehicle
            {
                Handle = handle, ModelHash = model, Plate = plate, X = x, Y = 0, Z = 0,
                IsMission = mission, IsDead = dead
            };
        }

        [Fact]
        public void ChooseReattachPrefersNearestMissionModelMatch()
        {
            var pool = new System.Collections.Generic.List<GaragePolicy.GarageWorldVehicle>
            {
                Car(1, 100u, "AAA", 50f),
                Car(2, 100u, "AAA", 5f),
                Car(3, 999u, "AAA", 1f)
            };

            Assert.Equal(2, GaragePolicy.ChooseReattach(pool, 100u, "AAA", 0, 0, 0));
        }

        [Fact]
        public void ChooseReattachRejectsNonMissionEvenIfNearer()
        {
            var pool = new System.Collections.Generic.List<GaragePolicy.GarageWorldVehicle>
            {
                Car(1, 100u, "AAA", 1f, mission: false),
                Car(2, 100u, "AAA", 50f, mission: true)
            };

            Assert.Equal(2, GaragePolicy.ChooseReattach(pool, 100u, "AAA", 0, 0, 0));
        }

        [Fact]
        public void ChooseReattachRejectsPlateMismatchAndSkipsDead()
        {
            var pool = new System.Collections.Generic.List<GaragePolicy.GarageWorldVehicle>
            {
                Car(1, 100u, "ZZZ", 1f),
                Car(2, 100u, "AAA", 2f, dead: true),
                Car(3, 100u, "AAA", 10f)
            };

            Assert.Equal(3, GaragePolicy.ChooseReattach(pool, 100u, "AAA", 0, 0, 0));
        }

        [Fact]
        public void ChooseReattachAcceptsEmptyPlateAndReturnsMinusOneWhenEmpty()
        {
            var pool = new System.Collections.Generic.List<GaragePolicy.GarageWorldVehicle>
            {
                Car(1, 100u, "ANY", 7f)
            };

            Assert.Equal(1, GaragePolicy.ChooseReattach(pool, 100u, "", 0, 0, 0));
            Assert.Equal(-1, GaragePolicy.ChooseReattach(
                new System.Collections.Generic.List<GaragePolicy.GarageWorldVehicle>(), 100u, "AAA", 0, 0, 0));
            Assert.Equal(-1, GaragePolicy.ChooseReattach(null, 100u, "AAA", 0, 0, 0));
        }

        [Fact]
        public void UnflaggedCandidatesNeverMatch()
        {
            // Contract for SnapshotWorldVehicles: every DTO it produces must
            // carry IsMission = true, otherwise the chooser rejects the whole
            // pool and every load respawns (reload dupe). A default-built DTO
            // must never match.
            var pool = new System.Collections.Generic.List<GaragePolicy.GarageWorldVehicle>
            {
                new GaragePolicy.GarageWorldVehicle { Handle = 1, ModelHash = 100u, Plate = "AAA", X = 1f }
            };

            Assert.Equal(-1, GaragePolicy.ChooseReattach(pool, 100u, "AAA", 0, 0, 0));
        }

        [Fact]
        public void ChooseParkedFallbackReattachesNonMissionHeliAtSavedSpot()
        {
            var pool = new System.Collections.Generic.List<GaragePolicy.GarageWorldVehicle>
            {
                Car(7, 500u, "RANDOM1", 2.0f, mission: false, dead: false),
                Car(8, 500u, "OTHER", 40.0f, mission: false, dead: false)
            };

            Assert.Equal(7, GaragePolicy.ChooseParkedFallback(pool, 500u, "SAVED", GarageVehicleKind.Air, 0, 0, 0));
        }

        [Fact]
        public void ChooseParkedFallbackIgnoresFarVehiclesAndLandPlateMismatch()
        {
            var pool = new System.Collections.Generic.List<GaragePolicy.GarageWorldVehicle>
            {
                Car(1, 500u, "WRONG", 1.0f, mission: false, dead: false),
                Car(2, 500u, "SAVED", 20.0f, mission: false, dead: false)
            };

            Assert.Equal(-1, GaragePolicy.ChooseParkedFallback(pool, 500u, "SAVED", GarageVehicleKind.Land, 0, 0, 0));
            Assert.Equal(-1, GaragePolicy.ChooseParkedFallback(
                new System.Collections.Generic.List<GaragePolicy.GarageWorldVehicle>
                {
                    Car(2, 500u, "SAVED", 20.0f, mission: false, dead: false)
                },
                500u, "SAVED", GarageVehicleKind.Air, 0, 0, 0));
        }

        [Fact]
        public void ChooseReattachTrimsPlatesBeforeMatching()
        {
            var pool = new System.Collections.Generic.List<GaragePolicy.GarageWorldVehicle>
            {
                Car(5, 100u, "ABC123  ", 3f, mission: true, dead: false)
            };

            Assert.Equal(5, GaragePolicy.ChooseReattach(pool, 100u, "ABC123", 0, 0, 0));
        }
    }
}
