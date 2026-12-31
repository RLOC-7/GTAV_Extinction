using Extinction.Zombies.Infection;
using Xunit;

namespace Extinction.Tests
{
    public class InfectionPolicyTests
    {
        private static InfectionConfig Config()
        {
            return new InfectionConfig
            {
                Enabled = true,
                Radius = 60f,
                MaxConvertsPerTick = 3,
                MaxConvertFraction = 0.5f,
                MinSpawnDistance = 12f,
                ChancePerCandidate = 0.35
            };
        }

        [Fact]
        public void BudgetIsZeroWhenInfectionDisabled()
        {
            var config = Config();
            config.Enabled = false;

            Assert.Equal(0, InfectionPolicy.ConversionBudget(config, 10, 0, 40));
        }

        [Fact]
        public void BudgetIsZeroWithoutCandidates()
        {
            Assert.Equal(0, InfectionPolicy.ConversionBudget(Config(), 0, 0, 40));
        }

        [Fact]
        public void BudgetIsZeroAtGlobalCap()
        {
            Assert.Equal(0, InfectionPolicy.ConversionBudget(Config(), 10, 40, 40));
        }

        [Fact]
        public void BudgetRespectsPerTickCap()
        {
            Assert.Equal(3, InfectionPolicy.ConversionBudget(Config(), 100, 0, 40));
        }

        [Fact]
        public void BudgetRespectsConvertFraction()
        {
            var config = Config();
            config.MaxConvertsPerTick = 100;

            Assert.Equal(2, InfectionPolicy.ConversionBudget(config, 5, 0, 40));
        }

        [Fact]
        public void BudgetIsLimitedByGlobalHeadroom()
        {
            Assert.Equal(2, InfectionPolicy.ConversionBudget(Config(), 100, 38, 40));
        }

        [Fact]
        public void IsEligibleRequiresBand()
        {
            var config = Config();

            Assert.False(InfectionPolicy.IsEligible(config, 5f));
            Assert.False(InfectionPolicy.IsEligible(config, 61f));
            Assert.True(InfectionPolicy.IsEligible(config, 12f));
            Assert.True(InfectionPolicy.IsEligible(config, 40f));
        }

        [Fact]
        public void IsEligibleIsFalseWhenDisabled()
        {
            var config = Config();
            config.Enabled = false;

            Assert.False(InfectionPolicy.IsEligible(config, 30f));
        }

        [Fact]
        public void RollSucceedsBelowThreshold()
        {
            Assert.True(InfectionPolicy.RollSucceeds(Config(), 0.0));
            Assert.True(InfectionPolicy.RollSucceeds(Config(), 0.1));
            Assert.False(InfectionPolicy.RollSucceeds(Config(), 0.9));
        }

        [Fact]
        public void RollSucceedsAppliesNightMultiplier()
        {
            var config = Config();
            config.NightConvertMult = 2.0;
            Assert.True(InfectionPolicy.RollSucceeds(config, 0.5, true));
            Assert.False(InfectionPolicy.RollSucceeds(config, 0.5, false));
            Assert.False(InfectionPolicy.RollSucceeds(config, 0.99, true));
            config.NightConvertMult = 0.5;
            Assert.False(InfectionPolicy.RollSucceeds(config, 0.5, true));
        }

        [Fact]
        public void EffectivePedDensityIsZeroUnderTotalInfection()
        {
            var config = Config();
            config.TotalInfection = true;

            Assert.Equal(0f, InfectionPolicy.EffectivePedDensity(config));
        }

        [Fact]
        public void EffectivePedDensityKeepsBoostOtherwise()
        {
            var config = Config();
            config.TotalInfection = false;
            config.PedDensityMultiplier = 1.5f;

            Assert.Equal(1.5f, InfectionPolicy.EffectivePedDensity(config));
        }

        [Fact]
        public void EffectivePedDensityIsNeutralWhenDisabled()
        {
            var config = Config();
            config.Enabled = false;

            Assert.Equal(1f, InfectionPolicy.EffectivePedDensity(config));
            Assert.Equal(1f, InfectionPolicy.EffectivePedDensity(null));
        }

        [Theory]
        [InlineData(true, false, true)]
        [InlineData(true, true, false)]
        [InlineData(false, false, false)]
        [InlineData(false, true, false)]
        public void ShouldDeleteOffScreenVehicleRequiresSuccessfulVisibilityCheck(
            bool querySucceeded, bool isOnScreen, bool expected)
        {
            Assert.Equal(expected, InfectionPolicy.ShouldDeleteOffScreenVehicle(querySucceeded, isOnScreen));
        }

        [Fact]
        public void EffectiveVehicleDensityIsZeroUnderTotalInfection()
        {
            var config = Config();
            config.TotalInfection = true;

            Assert.Equal(0f, InfectionPolicy.EffectiveVehicleDensity(config));
        }

        [Fact]
        public void EffectiveVehicleDensityIsNeutralOutsideTotalInfection()
        {
            var config = Config();
            config.TotalInfection = false;

            Assert.Equal(1f, InfectionPolicy.EffectiveVehicleDensity(config));
            Assert.Equal(1f, InfectionPolicy.EffectiveVehicleDensity(null));

            config.Enabled = false;
            config.TotalInfection = true;
            Assert.Equal(1f, InfectionPolicy.EffectiveVehicleDensity(config));
        }

        [Fact]
        public void ShouldDeleteTrafficVehicleForCivilianDriver()
        {
            var config = Config();
            config.TotalInfection = true;
            config.DeleteTrafficVehicles = true;

            Assert.True(InfectionPolicy.ShouldDeleteTrafficVehicle(config, true, false, false));
        }

        [Fact]
        public void ShouldDeleteTrafficVehicleProtectsPlayerMissionAndEmpty()
        {
            var config = Config();
            config.TotalInfection = true;
            config.DeleteTrafficVehicles = true;

            Assert.False(InfectionPolicy.ShouldDeleteTrafficVehicle(config, false, false, false));
            Assert.False(InfectionPolicy.ShouldDeleteTrafficVehicle(config, true, true, false));
            Assert.False(InfectionPolicy.ShouldDeleteTrafficVehicle(config, true, false, true));
        }

        [Fact]
        public void ShouldDeleteTrafficVehicleIsFalseWhenModeOff()
        {
            var config = Config();
            config.TotalInfection = false;

            Assert.False(InfectionPolicy.ShouldDeleteTrafficVehicle(config, true, false, false));

            config.TotalInfection = true;
            config.DeleteTrafficVehicles = false;

            Assert.False(InfectionPolicy.ShouldDeleteTrafficVehicle(config, true, false, false));
        }

        [Fact]
        public void ShouldClearCopsRequiresTotalMode()
        {
            var config = Config();
            config.TotalInfection = true;
            config.ClearCops = true;

            Assert.True(InfectionPolicy.ShouldClearCops(config));

            config.ClearCops = false;

            Assert.False(InfectionPolicy.ShouldClearCops(config));

            config.ClearCops = true;
            config.TotalInfection = false;

            Assert.False(InfectionPolicy.ShouldClearCops(config));
        }

        [Fact]
        public void ShouldBiteTurnRequiresWeakCivilianAndHeadroom()
        {
            var config = Config();
            config.BiteTurnEnabled = true;
            config.BiteTurnThreshold = 0.25f;

            Assert.True(InfectionPolicy.ShouldBiteTurn(config, 0.2f, false, false, false, false, true));
            Assert.True(InfectionPolicy.ShouldBiteTurn(config, 0.25f, false, false, false, false, true));
            Assert.False(InfectionPolicy.ShouldBiteTurn(config, 0.26f, false, false, false, false, true));
        }

        [Fact]
        public void ShouldBiteTurnProtectsPlayerConvertedMissionVehicleAndCap()
        {
            var config = Config();
            config.BiteTurnEnabled = true;
            config.BiteTurnThreshold = 0.25f;

            Assert.False(InfectionPolicy.ShouldBiteTurn(config, 0.1f, true, false, false, false, true));
            Assert.False(InfectionPolicy.ShouldBiteTurn(config, 0.1f, false, true, false, false, true));
            Assert.False(InfectionPolicy.ShouldBiteTurn(config, 0.1f, false, false, true, false, true));
            Assert.False(InfectionPolicy.ShouldBiteTurn(config, 0.1f, false, false, false, true, true));
            Assert.False(InfectionPolicy.ShouldBiteTurn(config, 0.1f, false, false, false, false, false));
        }

        [Fact]
        public void ShouldBiteTurnIsFalseWhenDisabled()
        {
            var config = Config();
            config.BiteTurnEnabled = false;

            Assert.False(InfectionPolicy.ShouldBiteTurn(config, 0.0f, false, false, false, false, true));

            config.Enabled = false;
            config.BiteTurnEnabled = true;

            Assert.False(InfectionPolicy.ShouldBiteTurn(config, 0.0f, false, false, false, false, true));
        }

        [Fact]
        public void ShouldDeleteSurvivorRemovesOnlyLeftoversUnderTotal()
        {
            var config = Config();
            config.TotalInfection = true;

            Assert.True(InfectionPolicy.ShouldDeleteSurvivor(config, true, false));
            Assert.False(InfectionPolicy.ShouldDeleteSurvivor(config, true, true));
            Assert.False(InfectionPolicy.ShouldDeleteSurvivor(config, false, false));

            config.TotalInfection = false;

            Assert.False(InfectionPolicy.ShouldDeleteSurvivor(config, true, false));
        }

        [Fact]
        public void ShouldClearAircraftKeepsMissionPlayerAndEmpty()
        {
            Assert.True(InfectionPolicy.ShouldClearAircraft(true, false, false, false));
            Assert.False(InfectionPolicy.ShouldClearAircraft(false, false, false, false));
            Assert.False(InfectionPolicy.ShouldClearAircraft(true, true, false, false));
            Assert.False(InfectionPolicy.ShouldClearAircraft(true, false, true, false));
            Assert.False(InfectionPolicy.ShouldClearAircraft(true, false, false, true));
            Assert.False(InfectionPolicy.ShouldClearAircraft(true, false, false, false, true));
        }

        [Fact]
        public void ShouldDeleteLoosePedKeepsWorldCast()
        {
            Assert.True(InfectionPolicy.ShouldDeleteLoosePed(false, false, false, false, false, false, false));
            Assert.False(InfectionPolicy.ShouldDeleteLoosePed(true, false, false, false, false, false, false));
            Assert.False(InfectionPolicy.ShouldDeleteLoosePed(false, true, false, false, false, false, false));
            Assert.False(InfectionPolicy.ShouldDeleteLoosePed(false, false, true, false, false, false, false));
            Assert.False(InfectionPolicy.ShouldDeleteLoosePed(false, false, false, true, false, false, false));
            Assert.False(InfectionPolicy.ShouldDeleteLoosePed(false, false, false, false, true, false, false));
            Assert.False(InfectionPolicy.ShouldDeleteLoosePed(false, false, false, false, false, true, false));
            Assert.False(InfectionPolicy.ShouldDeleteLoosePed(false, false, false, false, false, false, true));
        }

        [Fact]
        public void ShouldDeleteTrafficVehicleKeepsPlayerRide()
        {
            Assert.True(InfectionPolicy.ShouldDeleteTrafficVehicle(true, true, true, true, false, false, false));
            Assert.False(InfectionPolicy.ShouldDeleteTrafficVehicle(true, true, true, true, false, false, true));
            Assert.False(InfectionPolicy.ShouldDeleteTrafficVehicle(true, true, true, false, false, false, false));
        }

        [Fact]
        public void ShouldDeleteTrafficVehicleKeepsMissionVehicle()
        {
            Assert.False(InfectionPolicy.ShouldDeleteTrafficVehicle(true, true, true, true, false, false, false, true));
            Assert.True(InfectionPolicy.ShouldDeleteTrafficVehicle(true, true, true, true, false, false, false, false));
            var config = Config();
            config.TotalInfection = true;
            config.DeleteTrafficVehicles = true;
            Assert.False(InfectionPolicy.ShouldDeleteTrafficVehicle(config, true, false, false, true));
            Assert.True(InfectionPolicy.ShouldDeleteTrafficVehicle(config, true, false, false, false));
        }

        [Theory]
        [InlineData(10, 5, 3)]
        [InlineData(2, 5, 2)]
        [InlineData(10, 0, 0)]
        [InlineData(0, 5, 0)]
        [InlineData(-1, 5, 0)]
        public void ClampBudgetRespectsCapAndHeadroom(int budget, int headroom, int expected)
        {
            var config = Config();
            config.MaxConvertsPerTick = 3;
            Assert.Equal(expected, InfectionPolicy.ClampBudget(config, budget, headroom));
        }

        [Fact]
        public void ShouldRemoveLingeringCivilianDefaultsToFourSweeps()
        {
            var config = Config(); // MaxVisibleSweeps = 4 por padrão

            Assert.False(InfectionPolicy.ShouldRemoveLingeringCivilian(config, 0));
            Assert.False(InfectionPolicy.ShouldRemoveLingeringCivilian(config, 1));
            Assert.False(InfectionPolicy.ShouldRemoveLingeringCivilian(config, 3));
            Assert.True(InfectionPolicy.ShouldRemoveLingeringCivilian(config, 4));
            Assert.True(InfectionPolicy.ShouldRemoveLingeringCivilian(config, 10));
        }

        [Fact]
        public void ShouldRemoveLingeringCivilianRespectsConfiguredSweeps()
        {
            var config = Config();
            config.MaxVisibleSweeps = 1;

            Assert.False(InfectionPolicy.ShouldRemoveLingeringCivilian(config, 0));
            Assert.True(InfectionPolicy.ShouldRemoveLingeringCivilian(config, 1));

            config.MaxVisibleSweeps = 10;
            Assert.False(InfectionPolicy.ShouldRemoveLingeringCivilian(config, 9));
            Assert.True(InfectionPolicy.ShouldRemoveLingeringCivilian(config, 10));
        }

        [Fact]
        public void ShouldRemoveLingeringCivilianIsFalseWhenDisabled()
        {
            var config = Config();
            config.Enabled = false;

            Assert.False(InfectionPolicy.ShouldRemoveLingeringCivilian(config, 100));
        }

        [Fact]
        public void ShouldRemoveLingeringCivilianIsFalseWhenConfigNull()
        {
            Assert.False(InfectionPolicy.ShouldRemoveLingeringCivilian(null, 100));
        }

        [Fact]
        public void EffectiveScanRadiusReturnsBaseRadiusWhenDisabled()
        {
            var config = Config();
            config.Enabled = false;

            Assert.Equal(60f, InfectionPolicy.EffectiveScanRadius(config, 60f, 20f));
        }

        [Fact]
        public void EffectiveScanRadiusStaysBaseBelowThreshold()
        {
            var config = Config();
            config.SpeedThresholdMps = 5f;
            config.MaxSpeedRadiusBonus = 40f;

            Assert.Equal(60f, InfectionPolicy.EffectiveScanRadius(config, 60f, 5f));
            Assert.Equal(60f, InfectionPolicy.EffectiveScanRadius(config, 60f, 0f));
        }

        [Fact]
        public void EffectiveScanRadiusAddsBonusAboveThreshold()
        {
            var config = Config();
            config.SpeedThresholdMps = 5f;
            config.MaxSpeedRadiusBonus = 40f;

            Assert.Equal(100f, InfectionPolicy.EffectiveScanRadius(config, 60f, 5.1f));
            Assert.Equal(100f, InfectionPolicy.EffectiveScanRadius(config, 60f, 20f));
        }

        [Fact]
        public void EffectiveScanRadiusIsBaseWhenConfigNull()
        {
            Assert.Equal(60f, InfectionPolicy.EffectiveScanRadius(null, 60f, 20f));
        }
    }
}