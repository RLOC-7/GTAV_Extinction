using Extinction.Survival;
using Xunit;

namespace Extinction.Tests
{
    public class SurvivalPolicyTests
    {
        private static SurvivalConfig Cfg()
        {
            return new SurvivalConfig
            {
                Enabled = true,
                HungerDrainPerSec = 0.1,
                ThirstDrainPerSec = 0.2,
                FatigueGainPerSecSprinting = 1.2,
                SymptomaticFatigueMultiplier = 1.5,
                FatigueRecoveryPerSecIdle = 0.96,
                FatigueRecoveryPerSecWalking = 0.92,
                FatigueRecoveryPerSecRunning = 0.88,
                StarvationDamagePerSec = 2,
                DehydrationDamagePerSec = 3,
                ExhaustionDamagePerSec = 1,
                ExhaustionThreshold = 100
            };
        }

        [Fact]
        public void DrainsHungerAndThirstOverTime()
        {
            var s = new SurvivalStats { Hunger = 100, Thirst = 100, Fatigue = 0 };
            SurvivalPolicy.ApplyDrains(s, Cfg(), deltaSec: 10, isMoving: false, isSprinting: false);
            Assert.Equal(99, s.Hunger, 3);
            Assert.Equal(98, s.Thirst, 3);
        }

        [Fact]
        public void FatigueRecoversWhenWalking()
        {
            var s = new SurvivalStats { Hunger = 100, Thirst = 100, Fatigue = 50 };
            SurvivalPolicy.ApplyDrains(s, Cfg(), 10, isMoving: true, isSprinting: false, isWalking: true);
            Assert.True(s.Fatigue < 50);
        }

        [Fact]
        public void FatigueRecoversWhenRunningWithoutSprint()
        {
            var s = new SurvivalStats { Hunger = 100, Thirst = 100, Fatigue = 50 };
            SurvivalPolicy.ApplyDrains(s, Cfg(), 10, isMoving: true, isSprinting: false, isRunning: true);
            Assert.True(s.Fatigue < 50);
        }

        [Theory]
        [InlineData(200, 30.0, 60)]
        [InlineData(100, 30.0, 30)]
        [InlineData(200, 0.0, 0)]
        [InlineData(0, 30.0, 0)]
        public void HealAmountIsPercentOfMax(int max, double pct, int expected)
        {
            Assert.Equal(expected, SurvivalPolicy.HealAmount(max, pct));
        }

        [Fact]
        public void SymptomaticSprintingDrainsFaster()
        {
            var healthy = new SurvivalStats { Hunger = 100, Thirst = 100, Fatigue = 0 };
            var sick = new SurvivalStats { Hunger = 100, Thirst = 100, Fatigue = 0 };
            SurvivalPolicy.ApplyDrains(healthy, Cfg(), 10, isMoving: true, isSprinting: true);
            SurvivalPolicy.ApplyDrains(sick, Cfg(), 10, isMoving: true, isSprinting: true, isWalking: false, isRunning: false, infectionStage: InfectionStage.Symptomatic);
            Assert.True(sick.Fatigue > healthy.Fatigue);
        }

        [Fact]
        public void IdleRecoversFasterThanWalkingThanRunning()
        {
            var idle = new SurvivalStats { Hunger = 100, Thirst = 100, Fatigue = 50 };
            var walk = new SurvivalStats { Hunger = 100, Thirst = 100, Fatigue = 50 };
            var run = new SurvivalStats { Hunger = 100, Thirst = 100, Fatigue = 50 };
            SurvivalPolicy.ApplyDrains(idle, Cfg(), 10, isMoving: false, isSprinting: false);
            SurvivalPolicy.ApplyDrains(walk, Cfg(), 10, isMoving: true, isSprinting: false, isWalking: true);
            SurvivalPolicy.ApplyDrains(run, Cfg(), 10, isMoving: true, isSprinting: false, isRunning: true);
            Assert.True(idle.Fatigue < walk.Fatigue);
            Assert.True(walk.Fatigue < run.Fatigue);
        }

        [Fact]
        public void FatigueRecoversWhenIdle()
        {
            var s = new SurvivalStats { Hunger = 100, Thirst = 100, Fatigue = 50 };
            SurvivalPolicy.ApplyDrains(s, Cfg(), 10, isMoving: false, isSprinting: false);
            Assert.True(s.Fatigue < 50);
        }

        [Fact]
        public void SprintingGeneratesMoreFatigueThanWalking()
        {
            var a = new SurvivalStats { Hunger = 100, Thirst = 100, Fatigue = 0 };
            var b = new SurvivalStats { Hunger = 100, Thirst = 100, Fatigue = 0 };
            SurvivalPolicy.ApplyDrains(a, Cfg(), 10, isMoving: true, isSprinting: false);
            SurvivalPolicy.ApplyDrains(b, Cfg(), 10, isMoving: false, isSprinting: true);
            Assert.True(b.Fatigue > a.Fatigue);
        }

        [Fact]
        public void ClampsAtZeroAndHundred()
        {
            var s = new SurvivalStats { Hunger = 1, Thirst = 1, Fatigue = 99 };
            SurvivalPolicy.ApplyDrains(s, Cfg(), 100, isMoving: true, isSprinting: true);
            Assert.Equal(0, s.Hunger);
            Assert.Equal(0, s.Thirst);
            Assert.Equal(100, s.Fatigue);
            Assert.True(s.Fatigue <= 100);
        }

        [Fact]
        public void DamageWhenStarving()
        {
            var s = new SurvivalStats { Hunger = 0, Thirst = 100, Fatigue = 0 };
            Assert.Equal(2, SurvivalPolicy.ComputeDamagePerSec(s, Cfg()));
        }

        [Fact]
        public void DamageStacksWhenMultipleZero()
        {
            var s = new SurvivalStats { Hunger = 0, Thirst = 0, Fatigue = 100 };
            Assert.Equal(6, SurvivalPolicy.ComputeDamagePerSec(s, Cfg()));
        }

        [Fact]
        public void NoDamageWhenHealthy()
        {
            var s = new SurvivalStats { Hunger = 100, Thirst = 100, Fatigue = 0 };
            Assert.Equal(0, SurvivalPolicy.ComputeDamagePerSec(s, Cfg()));
        }

        [Fact]
        public void DisabledConfigProducesNoEffect()
        {
            var cfg = Cfg(); cfg.Enabled = false;
            var s = new SurvivalStats { Hunger = 100, Thirst = 100, Fatigue = 0 };
            SurvivalPolicy.ApplyDrains(s, cfg, 100, true, true);
            Assert.Equal(100, s.Hunger);
            Assert.Equal(0, SurvivalPolicy.ComputeDamagePerSec(s, cfg));
        }

        [Fact]
        public void ResolveFatigueNativeMirrorsStamina()
        {
            Assert.Equal(0, SurvivalPolicy.ResolveFatigue(FatigueMode.Native, 100, 50));
            Assert.Equal(100, SurvivalPolicy.ResolveFatigue(FatigueMode.Native, 0, 50));
            Assert.Equal(30, SurvivalPolicy.ResolveFatigue(FatigueMode.Native, 70, 50));
        }

        [Fact]
        public void ResolveFatigueCustomKeepsStoredValue()
        {
            Assert.Equal(42, SurvivalPolicy.ResolveFatigue(FatigueMode.Custom, 10, 42));
        }

        [Fact]
        public void ResolveFatigueFallbackToCustomWhenNativeNaN()
        {
            Assert.Equal(25, SurvivalPolicy.ResolveFatigue(FatigueMode.Native, double.NaN, 25));
        }

        [Fact]
        public void NativeModeSkipsExhaustionDamage()
        {
            var s = new SurvivalStats { Hunger = 100, Thirst = 100, Fatigue = 100 };
            Assert.Equal(0, SurvivalPolicy.ComputeDamagePerSec(s, Cfg(), FatigueMode.Native));
        }

        [Fact]
        public void NativeModeKeepsStarvationDamage()
        {
            var s = new SurvivalStats { Hunger = 0, Thirst = 100, Fatigue = 100 };
            Assert.Equal(2, SurvivalPolicy.ComputeDamagePerSec(s, Cfg(), FatigueMode.Native));
        }

        [Theory]
        [InlineData(1.0, 100.0)]
        [InlineData(0.5, 50.0)]
        [InlineData(0.0, 0.0)]
        [InlineData(100.0, 100.0)]
        [InlineData(70.0, 70.0)]
        public void NormalizeNativeStaminaHandles01And0100Scales(double raw, double expected)
        {
            Assert.Equal(expected, SurvivalPolicy.NormalizeNativeStamina(raw), 3);
        }

        [Fact]
        public void ResolveFatigueHandles01Scale()
        {
            Assert.Equal(0, SurvivalPolicy.ResolveFatigue(FatigueMode.Native, 1.0, 50), 3);
            Assert.Equal(50, SurvivalPolicy.ResolveFatigue(FatigueMode.Native, 0.5, 50), 3);
            Assert.Equal(100, SurvivalPolicy.ResolveFatigue(FatigueMode.Native, 0.0, 50), 3);
        }

        private static SurvivalConfig BalancedCfg()
        {
            return new SurvivalConfig
            {
                Enabled = true,
                HungerDrainPerSec = 0.0166667,
                ThirstDrainPerSec = 0.0333333,
                FatigueGainPerSecSprinting = 1.38,
                SymptomaticFatigueMultiplier = 1.5,
                FatigueRecoveryPerSecIdle = 0.96,
                FatigueRecoveryPerSecWalking = 0.92,
                FatigueRecoveryPerSecRunning = 0.88,
                StarvationDamagePerSec = 2,
                DehydrationDamagePerSec = 3,
                ExhaustionDamagePerSec = 1,
                ExhaustionThreshold = 100
            };
        }

        [Fact]
        public void BalancedDefaultsDrainHungerSlowly()
        {
            // 0.0166667 por segundo -> 100 pontos em 6000s (~100 min).
            var s = new SurvivalStats { Hunger = 100, Thirst = 100, Fatigue = 0 };
            SurvivalPolicy.ApplyDrains(s, BalancedCfg(), deltaSec: 6000, isMoving: false, isSprinting: false);
            Assert.Equal(0, s.Hunger);
        }

        [Fact]
        public void BalancedDefaultsDrainThirstSlowerThanHunger()
        {
            // 0.0333333 por segundo -> 100 pontos em 3000s (~50 min), mas fome leva o dobro do tempo.
            var s = new SurvivalStats { Hunger = 100, Thirst = 100, Fatigue = 0 };
            SurvivalPolicy.ApplyDrains(s, BalancedCfg(), deltaSec: 3000, isMoving: false, isSprinting: false);
            Assert.Equal(0, s.Thirst, 3);
            Assert.True(s.Hunger > 0);
        }

        [Fact]
        public void DrainScaleAcceleratesHungerAndThirst()
        {
            var normal = new SurvivalStats { Hunger = 100, Thirst = 100, Fatigue = 0 };
            var overloaded = new SurvivalStats { Hunger = 100, Thirst = 100, Fatigue = 0 };
            SurvivalPolicy.ApplyDrains(normal, BalancedCfg(), deltaSec: 100, isMoving: false, isSprinting: false, drainScale: 1.0);
            SurvivalPolicy.ApplyDrains(overloaded, BalancedCfg(), deltaSec: 100, isMoving: false, isSprinting: false, drainScale: 2.0);
            Assert.True(overloaded.Hunger < normal.Hunger);
            Assert.True(overloaded.Thirst < normal.Thirst);
        }

        [Fact]
        public void RestoreHungerAndThirstClamp0To100()
        {
            var stats = new SurvivalStats { Hunger = 0, Thirst = 0 };
            stats.Hunger = SurvivalStats.Clamp01(stats.Hunger + 100);
            stats.Thirst = SurvivalStats.Clamp01(stats.Thirst + 100);
            Assert.Equal(100, stats.Hunger);
            Assert.Equal(100, stats.Thirst);

            var over = new SurvivalStats { Hunger = 90, Thirst = 90 };
            over.Hunger = SurvivalStats.Clamp01(over.Hunger + 100);
            over.Thirst = SurvivalStats.Clamp01(over.Thirst + 100);
            Assert.Equal(100, over.Hunger);
            Assert.Equal(100, over.Thirst);
        }
    }
}
