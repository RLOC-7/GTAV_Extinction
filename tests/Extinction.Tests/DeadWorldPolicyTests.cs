using Extinction.World;
using Xunit;

namespace Extinction.Tests
{
    public class DeadWorldPolicyTests
    {
        [Fact]
        public void PedIsKeptWhenPlayer()
        {
            Assert.False(DeadWorldPolicy.ShouldDeletePed(false, true, false, false, false, false, false));
        }

        [Fact]
        public void PedIsKeptWhenMissionEntity()
        {
            Assert.False(DeadWorldPolicy.ShouldDeletePed(false, false, true, false, false, false, false));
        }

        [Fact]
        public void PedIsKeptWhenZombie()
        {
            Assert.False(DeadWorldPolicy.ShouldDeletePed(false, false, false, false, true, false, false));
        }

        [Fact]
        public void PedIsKeptWhenSurvivor()
        {
            Assert.False(DeadWorldPolicy.ShouldDeletePed(false, false, false, false, false, true, false));
        }

        [Fact]
        public void PedIsKeptWhenAnimal()
        {
            Assert.False(DeadWorldPolicy.ShouldDeletePed(false, false, false, true, false, false, false));
        }

        [Fact]
        public void PedIsKeptWhenDead()
        {
            Assert.False(DeadWorldPolicy.ShouldDeletePed(true, false, false, false, false, false, false));
        }

        [Fact]
        public void PedIsKeptWhenInPlayerVehicle()
        {
            Assert.False(DeadWorldPolicy.ShouldDeletePed(false, false, false, false, false, false, true));
        }

        [Fact]
        public void LooseCivilianIsDeleted()
        {
            Assert.True(DeadWorldPolicy.ShouldDeletePed(false, false, false, false, false, false, false));
        }

        [Fact]
        public void VehicleIsKeptWhenPlayerDriven()
        {
            Assert.False(DeadWorldPolicy.ShouldDeleteVehicle(true, true, false, false, true));
        }

        [Fact]
        public void VehicleIsKeptWhenMissionEntity()
        {
            Assert.False(DeadWorldPolicy.ShouldDeleteVehicle(true, false, false, true, false));
        }

        [Fact]
        public void VehicleIsKeptWhenParked()
        {
            Assert.False(DeadWorldPolicy.ShouldDeleteVehicle(false, false, false, false, false));
        }

        [Fact]
        public void NpcDrivenTrafficVehicleIsDeleted()
        {
            Assert.True(DeadWorldPolicy.ShouldDeleteVehicle(true, false, false, false, false));
        }

        [Fact]
        public void AircraftIsKeptWhenPlayerRiding()
        {
            Assert.False(DeadWorldPolicy.ShouldDeleteAircraft(true, true, false, false, true));
        }

        [Fact]
        public void AircraftIsKeptWhenMission()
        {
            Assert.False(DeadWorldPolicy.ShouldDeleteAircraft(true, false, false, true, false));
        }

        [Fact]
        public void NpcPilotedAircraftIsDeleted()
        {
            Assert.True(DeadWorldPolicy.ShouldDeleteAircraft(true, false, false, false, false));
        }

        [Fact]
        public void CopsClearedOnlyWhenActiveAndClearCops()
        {
            Assert.True(DeadWorldPolicy.ShouldClearCops(true, true));
            Assert.False(DeadWorldPolicy.ShouldClearCops(false, true));
            Assert.False(DeadWorldPolicy.ShouldClearCops(true, false));
            Assert.False(DeadWorldPolicy.ShouldClearCops(false, false));
        }

        [Fact]
        public void GlobalRadiusClamps()
        {
            Assert.Equal(0f, DeadWorldPolicy.ClampGlobalRadius(0f));
            Assert.Equal(0f, DeadWorldPolicy.ClampGlobalRadius(-100f));
            Assert.Equal(0f, DeadWorldPolicy.ClampGlobalRadius(float.NaN));
            Assert.Equal(5000f, DeadWorldPolicy.ClampGlobalRadius(5000f));
        }
    }
}
