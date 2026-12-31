using Extinction.Loot;
using Xunit;

namespace Extinction.Tests
{
    public class WeaponLootPolicyTests
    {
        [Fact]
        public void NewFirearmIsStoredWithItsAmmo()
        {
            Assert.True(WeaponLootPolicy.TryCreatePlan(
                false, false, 0, 0, 20, 99, 0, 30, out var plan));

            Assert.True(plan.AddWeapon);
            Assert.False(plan.Duplicate);
            Assert.Equal(20, plan.AmmoToStore);
        }

        [Fact]
        public void DuplicateFirearmConvertsToAmmoWithoutDuplicatingTheWeapon()
        {
            Assert.True(WeaponLootPolicy.TryCreatePlan(
                true, false, 0, 0, 20, 99, 3, 30, out var plan));

            Assert.False(plan.AddWeapon);
            Assert.True(plan.Duplicate);
            Assert.Equal(20, plan.AmmoToStore);
        }

        [Fact]
        public void DuplicateMeleeWeaponDoesNotCreateAnUnusableAmmoItem()
        {
            Assert.True(WeaponLootPolicy.TryCreatePlan(
                true, true, 0, 0, 20, 99, 3, 30, out var plan));

            Assert.False(plan.AddWeapon);
            Assert.Equal(0, plan.AmmoToStore);
        }

        [Theory]
        [InlineData(0, 90, 99, 0, 30)]
        [InlineData(0, 0, 99, 29, 30)]
        public void RejectsLootWhenInventoryLimitsWouldBeExceeded(
            int weaponCount, int ammoCount, int maxPerItem, double weight, double capacity)
        {
            Assert.False(WeaponLootPolicy.TryCreatePlan(
                false, false, weaponCount, ammoCount, 20, maxPerItem, weight, capacity, out _));
        }
    }
}
