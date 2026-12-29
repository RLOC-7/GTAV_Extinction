using Extinction.World;
using Xunit;

namespace Extinction.Tests
{
    public class HostileMotorizedPolicyTests
    {
        [Fact]
        public void VehicleBlipIsVisibleOnlyWithDriver()
        {
            Assert.Equal(255, HostileMotorizedPolicy.VehicleBlipAlpha(true));
            Assert.Equal(0, HostileMotorizedPolicy.VehicleBlipAlpha(false));
        }

        [Fact]
        public void PedBlipIsHiddenInVehicleOrDead()
        {
            Assert.Equal(255, HostileMotorizedPolicy.PedBlipAlpha(false, false));
            Assert.Equal(0, HostileMotorizedPolicy.PedBlipAlpha(true, false));
            Assert.Equal(0, HostileMotorizedPolicy.PedBlipAlpha(false, true));
            Assert.Equal(0, HostileMotorizedPolicy.PedBlipAlpha(true, true));
        }

        [Fact]
        public void DeleteRangeClampsNonPositiveAndNaN()
        {
            Assert.Equal(0f, HostileMotorizedPolicy.ClampDeleteRangeM(0f));
            Assert.Equal(0f, HostileMotorizedPolicy.ClampDeleteRangeM(-50f));
            Assert.Equal(0f, HostileMotorizedPolicy.ClampDeleteRangeM(float.NaN));
            Assert.Equal(600f, HostileMotorizedPolicy.ClampDeleteRangeM(600f));
        }

        [Fact]
        public void PedGroupMaxClampsToZeroTwelve()
        {
            Assert.Equal(0, HostileMotorizedPolicy.ClampPedGroupMax(0));
            Assert.Equal(0, HostileMotorizedPolicy.ClampPedGroupMax(-3));
            Assert.Equal(6, HostileMotorizedPolicy.ClampPedGroupMax(6));
            Assert.Equal(12, HostileMotorizedPolicy.ClampPedGroupMax(12));
            Assert.Equal(12, HostileMotorizedPolicy.ClampPedGroupMax(99));
        }

        [Fact]
        public void RelationshipGroupFallsBackWhenBlank()
        {
            Assert.Equal("EXT_HOSTILES", HostileMotorizedPolicy.RelationshipGroupName(null));
            Assert.Equal("EXT_HOSTILES", HostileMotorizedPolicy.RelationshipGroupName("   "));
            Assert.Equal("EXT_HOSTILES", HostileMotorizedPolicy.RelationshipGroupName(""));
            Assert.Equal("CUSTOM_GROUP", HostileMotorizedPolicy.RelationshipGroupName("  CUSTOM_GROUP "));
        }

        [Fact]
        public void DeleteByRangeOnlyWhenEnabledAndBeyondRange()
        {
            Assert.False(HostileMotorizedPolicy.ShouldDeleteByRange(1000f, 0f));
            Assert.False(HostileMotorizedPolicy.ShouldDeleteByRange(600f, 600f));
            Assert.False(HostileMotorizedPolicy.ShouldDeleteByRange(599f, 600f));
            Assert.True(HostileMotorizedPolicy.ShouldDeleteByRange(600.1f, 600f));
            Assert.False(HostileMotorizedPolicy.ShouldDeleteByRange(float.NaN, 600f));
        }

        [Fact]
        public void JoinGroupRespectsMaximum()
        {
            Assert.False(HostileMotorizedPolicy.ShouldJoinGroup(1, 0));
            Assert.True(HostileMotorizedPolicy.ShouldJoinGroup(1, 6));
            Assert.True(HostileMotorizedPolicy.ShouldJoinGroup(5, 6));
            Assert.False(HostileMotorizedPolicy.ShouldJoinGroup(6, 6));
            Assert.False(HostileMotorizedPolicy.ShouldJoinGroup(7, 6));
        }

        [Fact]
        public void DriverOnlyDrivesWhenAliveAndOutOfCombat()
        {
            Assert.True(HostileMotorizedPolicy.ShouldDrive(true, false));
            Assert.False(HostileMotorizedPolicy.ShouldDrive(true, true));
            Assert.False(HostileMotorizedPolicy.ShouldDrive(false, false));
            Assert.False(HostileMotorizedPolicy.ShouldDrive(false, true));
        }

        [Fact]
        public void DefaultsMatchDesign()
        {
            Assert.Equal(3, HostileMotorizedPolicy.FullyAlert);
            Assert.Equal(5, HostileMotorizedPolicy.AlwaysFightAttribute);
            Assert.Equal(46, HostileMotorizedPolicy.CanFightArmedAttribute);
            Assert.Equal(600f, HostileMotorizedPolicy.DefaultHuntersDeleteRangeM);
            Assert.Equal(600f, HostileMotorizedPolicy.DefaultRaidersDeleteRangeM);
            Assert.Equal(800f, HostileMotorizedPolicy.DefaultConvoyDeleteRangeM);
            Assert.Equal(6, HostileMotorizedPolicy.DefaultPedGroupMax);
            Assert.Equal(12, HostileMotorizedPolicy.MaxPedGroupMax);
            Assert.Equal("EXT_HOSTILES", HostileMotorizedPolicy.DefaultRelationshipGroup);
        }
    }
}
