using Extinction.World;
using GTA;
using Xunit;

namespace Extinction.Tests
{
    public class HostileLoadoutPolicyTests
    {
        [Fact]
        public void PickSkinSelectsVariedSkinsFromPools()
        {
            string b0 = HostileLoadoutPolicy.PickSkin(0.0, elite: false);
            string b1 = HostileLoadoutPolicy.PickSkin(0.5, elite: false);
            string b2 = HostileLoadoutPolicy.PickSkin(0.99, elite: false);

            Assert.Contains(b0, HostileLoadoutPolicy.BanditSkins);
            Assert.Contains(b1, HostileLoadoutPolicy.BanditSkins);
            Assert.Contains(b2, HostileLoadoutPolicy.BanditSkins);
            Assert.NotEqual(b0, b2);

            string e0 = HostileLoadoutPolicy.PickSkin(0.0, elite: true);
            string e1 = HostileLoadoutPolicy.PickSkin(0.99, elite: true);
            Assert.Contains(e0, HostileLoadoutPolicy.EliteSkins);
            Assert.Contains(e1, HostileLoadoutPolicy.EliteSkins);
            Assert.NotEqual(e0, e1);
        }

        [Theory]
        [InlineData(WeaponHash.CarbineRifleMk2)]
        [InlineData(WeaponHash.SpecialCarbineMk2)]
        [InlineData(WeaponHash.AssaultrifleMk2)]
        [InlineData(WeaponHash.CombatMGMk2)]
        [InlineData(WeaponHash.PumpShotgunMk2)]
        [InlineData(WeaponHash.MarksmanRifleMk2)]
        public void StrongWeaponsHaveCustomAttachments(WeaponHash hash)
        {
            var attachments = HostileLoadoutPolicy.GetAttachmentsFor(hash);
            Assert.NotNull(attachments);
            Assert.NotEmpty(attachments);
        }

        [Fact]
        public void RollStatsProducesTougherEliteEnemies()
        {
            var bandit = HostileLoadoutPolicy.RollStats(0.5, elite: false);
            var elite = HostileLoadoutPolicy.RollStats(0.5, elite: true);

            Assert.InRange(bandit.Armor, 35, 80);
            Assert.InRange(elite.Armor, 75, 100);
            Assert.True(elite.Armor > bandit.Armor);
            Assert.True(elite.Accuracy > bandit.Accuracy);
            Assert.True(elite.ShootRate > bandit.ShootRate);
            Assert.Equal(2, elite.CombatAbility);
            Assert.InRange(elite.TintIndex, 1, 7);
        }
    }
}
