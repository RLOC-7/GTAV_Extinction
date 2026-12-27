using Extinction.World;
using Xunit;

namespace Extinction.Tests
{
    public class FuelPolicyTests
    {
        private static FuelConfig Cfg()
        {
            return new FuelConfig();
        }

        [Fact]
        public void UnfueledNeverDrains()
        {
            Assert.Equal(0.0, FuelPolicy.DrainPerSec(30.0, FuelVehicleClass.Unfueled, Cfg()));
            Assert.False(FuelPolicy.NeedsFuel(FuelVehicleClass.Unfueled));
            Assert.True(FuelPolicy.NeedsFuel(FuelVehicleClass.Car));
        }

        [Fact]
        public void DrainScalesWithSpeedAndClass()
        {
            var cfg = Cfg();
            double idle = FuelPolicy.DrainPerSec(0.0, FuelVehicleClass.Car, cfg);
            double fast = FuelPolicy.DrainPerSec(30.0, FuelVehicleClass.Car, cfg);
            Assert.True(fast > idle);
            Assert.Equal(0.008 + 30.0 * 0.0014, fast, 6);
            double heli = FuelPolicy.DrainPerSec(30.0, FuelVehicleClass.Heli, cfg);
            Assert.Equal(fast * cfg.MultHeli, heli, 6);
            double moto = FuelPolicy.DrainPerSec(30.0, FuelVehicleClass.Moto, cfg);
            Assert.True(moto < fast);
        }

        [Fact]
        public void EmptyAndLowThresholds()
        {
            var cfg = Cfg();
            Assert.True(FuelPolicy.IsEmpty(0.0));
            Assert.True(FuelPolicy.IsEmpty(-1.0));
            Assert.False(FuelPolicy.IsEmpty(0.01));
            Assert.True(FuelPolicy.IsLow(20.0, cfg));
            Assert.True(FuelPolicy.IsLow(1.0, cfg));
            Assert.False(FuelPolicy.IsLow(0.0, cfg));
            Assert.False(FuelPolicy.IsLow(21.0, cfg));
        }

        [Fact]
        public void ClampKeepsTankInRange()
        {
            var cfg = Cfg();
            Assert.Equal(0.0, FuelPolicy.Clamp(-5.0, cfg));
            Assert.Equal(100.0, FuelPolicy.Clamp(140.0, cfg));
            Assert.Equal(42.5, FuelPolicy.Clamp(42.5, cfg));
        }

        [Fact]
        public void InitialRollStaysInBand()
        {
            Assert.Equal(5.0, FuelPolicy.RollInitialFuel(0.0, 5.0, 60.0));
            Assert.Equal(60.0, FuelPolicy.RollInitialFuel(1.0, 5.0, 60.0));
            Assert.Equal(32.5, FuelPolicy.RollInitialFuel(0.5, 5.0, 60.0));
            Assert.Equal(5.0, FuelPolicy.RollInitialFuel(-1.0, 5.0, 60.0));
        }

        [Fact]
        public void RefuelCapsAtTankTop()
        {
            var cfg = Cfg();
            Assert.Equal(35.0, FuelPolicy.RefuelAmount(10.0, cfg));
            Assert.Equal(5.0, FuelPolicy.RefuelAmount(95.0, cfg));
            Assert.Equal(0.0, FuelPolicy.RefuelAmount(100.0, cfg));
        }

        [Fact]
        public void SiphonTakesAtMostDonorFuel()
        {
            var cfg = Cfg();
            Assert.Equal(15.0, FuelPolicy.SiphonAmount(50.0, cfg));
            Assert.Equal(3.0, FuelPolicy.SiphonAmount(3.0, cfg));
            Assert.Equal(0.0, FuelPolicy.SiphonAmount(0.0, cfg));
        }

        [Fact]
        public void PetrolCanTransferConsumesProportionalUnits()
        {
            var cfg = Cfg();
            double addedFullStep = FuelPolicy.PetrolCanTransfer(10.0, FuelPolicy.MaxPetrolCanUnits, cfg, out int consumedFull);
            Assert.Equal(35.0, addedFullStep, 6);
            Assert.Equal(35 * FuelPolicy.PetrolCanUnitsPerLiter, consumedFull);

            double addedSmallRoom = FuelPolicy.PetrolCanTransfer(90.0, 2000, cfg, out int consumedSmall);
            Assert.Equal(10.0, addedSmallRoom, 6);
            Assert.Equal(10 * FuelPolicy.PetrolCanUnitsPerLiter, consumedSmall);

            double addedLowCan = FuelPolicy.PetrolCanTransfer(10.0, 90, cfg, out int consumedLow);
            Assert.Equal(2.0, addedLowCan, 6);
            Assert.Equal(90, consumedLow);
        }

        [Fact]
        public void UnlockRollHonorsChance()
        {
            Assert.True(FuelPolicy.UnlockSuccess(0.5, 0.6));
            Assert.False(FuelPolicy.UnlockSuccess(0.7, 0.6));
            Assert.False(FuelPolicy.UnlockSuccess(0.0, 0.0));
            Assert.True(FuelPolicy.UnlockSuccess(0.99, 1.0));
        }

        [Theory]
        [InlineData(0, false)] // VehicleLockStatus.None
        [InlineData(1, false)] // VehicleLockStatus.Unlocked
        [InlineData(2, true)]  // VehicleLockStatus.CannotEnter
        [InlineData(3, true)]  // VehicleLockStatus.LockedForPlayer
        public void IsVehicleLockedTreatsNoneAndUnlockedAsAccessible(int rawStatus, bool expected)
        {
            Assert.Equal(expected, FuelPolicy.IsVehicleLocked(rawStatus));
        }

        [Fact]
        public void InteractRadiusIsLargerForBigVehicles()
        {
            Assert.True(FuelPolicy.InteractRadiusFor(FuelVehicleClass.Heli) > FuelPolicy.InteractRadiusFor(FuelVehicleClass.Car));
            Assert.True(FuelPolicy.InteractRadiusFor(FuelVehicleClass.Truck) > FuelPolicy.InteractRadiusFor(FuelVehicleClass.Car));
            Assert.True(FuelPolicy.InteractRadiusFor(FuelVehicleClass.Boat) > FuelPolicy.InteractRadiusFor(FuelVehicleClass.Car));
        }
    }
}
