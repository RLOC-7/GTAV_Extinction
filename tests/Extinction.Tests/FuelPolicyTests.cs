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
            Assert.Equal(0.03 + 30.0 * 0.005, fast, 6);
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
            Assert.Equal(25.0, FuelPolicy.RefuelAmount(10.0, cfg));
            Assert.Equal(5.0, FuelPolicy.RefuelAmount(95.0, cfg));
            Assert.Equal(0.0, FuelPolicy.RefuelAmount(100.0, cfg));
        }

        [Fact]
        public void SiphonTakesAtMostDonorFuel()
        {
            var cfg = Cfg();
            Assert.Equal(10.0, FuelPolicy.SiphonAmount(50.0, cfg));
            Assert.Equal(3.0, FuelPolicy.SiphonAmount(3.0, cfg));
            Assert.Equal(0.0, FuelPolicy.SiphonAmount(0.0, cfg));
        }

        [Fact]
        public void UnlockRollHonorsChance()
        {
            Assert.True(FuelPolicy.UnlockSuccess(0.5, 0.6));
            Assert.False(FuelPolicy.UnlockSuccess(0.7, 0.6));
            Assert.False(FuelPolicy.UnlockSuccess(0.0, 0.0));
            Assert.True(FuelPolicy.UnlockSuccess(0.99, 1.0));
        }
    }
}
