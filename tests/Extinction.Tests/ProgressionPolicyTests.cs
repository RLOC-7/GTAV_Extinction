using Extinction.Progression;
using Xunit;

namespace Extinction.Tests
{
    public class ProgressionPolicyTests
    {
        private static ProgressionConfig Cfg()
        {
            return new ProgressionConfig();
        }

        [Theory]
        [InlineData(1, 100)]
        [InlineData(2, 283)]
        [InlineData(3, 520)]
        public void CurveGrows(int level, int expected)
        {
            Assert.Equal(expected, ProgressionPolicy.XpForLevel(level, 100, 1.5));
        }

        [Fact]
        public void LevelProgressFraction()
        {
            var state = new ProgressionState { Level = 1, XpIntoLevel = 50 };
            var p = ProgressionPolicy.GetLevelProgress(state, Cfg());
            Assert.Equal(1, p.Level);
            Assert.Equal(50, p.Into);
            Assert.Equal(100, p.Needed);
            Assert.Equal(0.5, p.Fraction, 5);
        }

        [Fact]
        public void LevelProgressClamps()
        {
            var over = new ProgressionState { Level = 2, XpIntoLevel = 9999 };
            Assert.Equal(1.0, ProgressionPolicy.GetLevelProgress(over, Cfg()).Fraction, 5);
            var empty = ProgressionPolicy.GetLevelProgress(null, null);
            Assert.Equal(1, empty.Level);
            Assert.Equal(0, empty.Into);
            Assert.Equal(100, empty.Needed);
            Assert.Equal(0.0, empty.Fraction, 5);
        }

        [Fact]
        public void LevelUpGrantsPoint()
        {
            var state = new ProgressionState();
            int gained = ProgressionPolicy.AddXp(state, Cfg(), 100);
            Assert.Equal(1, gained);
            Assert.Equal(2, state.Level);
            Assert.Equal(1, state.FreePoints);
            Assert.Equal(0, state.XpIntoLevel);
        }

        [Fact]
        public void AddXpSaturatesInsteadOfWrapping()
        {
            var state = new ProgressionState { TotalXp = int.MaxValue - 10, XpIntoLevel = 0 };
            ProgressionPolicy.AddXp(state, Cfg(), 100);
            Assert.Equal(int.MaxValue, state.TotalXp);
            Assert.True(state.TotalXp >= 0);
        }

        [Fact]
        public void SpendPointRespectsMax()
        {
            var cfg = Cfg();
            var state = new ProgressionState { FreePoints = 99 };
            for (int i = 0; i < 10; i++) Assert.True(ProgressionPolicy.SpendPoint(state, cfg, SkillId.Combat));
            Assert.False(ProgressionPolicy.SpendPoint(state, cfg, SkillId.Combat));
            Assert.Equal(0.5, ProgressionPolicy.SkillBonus(state, cfg, SkillId.Combat), 5);
            Assert.Equal(0, ProgressionPolicy.SkillBonus(state, cfg, SkillId.Stealth));
        }

        [Theory]
        [InlineData(0.0, 0.0)]
        [InlineData(0.05, 0.1)]
        [InlineData(0.25, 0.5)]
        [InlineData(0.5, 1.0)]
        [InlineData(1.0, 1.0)]
        public void ScavengingBonusProgressesAsAnExtraRollChance(double bonus, double expectedChance)
        {
            Assert.Equal(expectedChance, ProgressionPolicy.ScavengingBonusRollChance(bonus), 6);
        }

        [Theory]
        [InlineData(1, 1.0)]
        [InlineData(3, 1.1)]
        [InlineData(11, 1.5)]
        [InlineData(100, 1.5)]
        public void DifficultyCaps(int level, double expected)
        {
            Assert.Equal(expected, ProgressionPolicy.DifficultyMultiplier(level, 0.05, 0.5), 5);
        }

        [Theory]
        [InlineData("Walker", 10)]
        [InlineData("Runner", 15)]
        [InlineData("Brute", 25)]
        [InlineData("Soldier", 20)]
        [InlineData("Screamer", 12)]
        [InlineData("Nope", 0)]
        public void KillXpByType(string type, int expected)
        {
            Assert.Equal(expected, ProgressionPolicy.XpForKill(Cfg(), type));
        }

        [Fact]
        public void DebugSpawnsGrantNothing()
        {
            Assert.False(ProgressionPolicy.ShouldGrantKillXp(true, true));
            Assert.False(ProgressionPolicy.ShouldGrantKillXp(false, false));
            Assert.True(ProgressionPolicy.ShouldGrantKillXp(false, true));
        }

        [Fact]
        public void AchievementsResolve()
        {
            Assert.Equal(12, AchievementDefs.All.Length);
            Assert.Equal("Veterano", AchievementDefs.ById("level_10").Name);
            Assert.Null(AchievementDefs.ById("nope"));
        }

        [Theory]
        [InlineData("kills_25", 17, 25, 17)]
        [InlineData("kills_100", 120, 100, 100)]
        [InlineData("first_loot", 0, 1, 0)]
        [InlineData("first_craft", 1, 1, 1)]
        public void AchievementProgressTracksExistingProgressionCounters(string id, int value, int target, int expected)
        {
            var state = new ProgressionState { Kills = value, Loots = value, Crafts = value };

            var progress = AchievementProgressPolicy.Get(id, state, 0, 1);

            Assert.Equal(target, progress.Target);
            Assert.Equal(expected, progress.Current);
            Assert.Equal((double)expected / target, progress.Fraction, 5);
        }

        [Fact]
        public void AchievementProgressUsesExistingWorldStateAndClampsInputs()
        {
            var state = new ProgressionState { Level = 12 };

            var level = AchievementProgressPolicy.Get("level_10", state, 0, 1);
            var party = AchievementProgressPolicy.Get("full_party", state, 6, 1);
            var shelter = AchievementProgressPolicy.Get("fortified", state, 0, 6);

            Assert.Equal(10, level.Current);
            Assert.Equal(6, party.Current);
            Assert.Equal(4, shelter.Current);
        }

        [Fact]
        public void EventAchievementProgressUsesPersistedUnlockMarker()
        {
            var state = new ProgressionState();
            Assert.Equal(0, AchievementProgressPolicy.Get("safe_haven", state, 0, 1).Current);

            state.Achievements["safe_haven"] = 1;
            Assert.Equal(1, AchievementProgressPolicy.Get("safe_haven", state, 0, 1).Current);
        }
    }
}
