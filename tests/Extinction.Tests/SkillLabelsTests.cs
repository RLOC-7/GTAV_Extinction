using System;
using System.Collections.Generic;
using Extinction.Progression;
using Xunit;

namespace Extinction.Tests
{
    public class SkillLabelsTests
    {
        [Fact]
        public void AllSkillsHaveNameAndEffect()
        {
            foreach (SkillId skill in Enum.GetValues(typeof(SkillId)))
            {
                Assert.False(string.IsNullOrWhiteSpace(SkillLabels.DisplayName(skill)));
                Assert.False(string.IsNullOrWhiteSpace(SkillLabels.Effect(skill)));
            }
        }

        [Fact]
        public void AllSkillsHaveDistinctIcons()
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (SkillId skill in Enum.GetValues(typeof(SkillId)))
            {
                var icon = SkillLabels.IconFile(skill);
                Assert.False(string.IsNullOrWhiteSpace(icon));
                Assert.EndsWith(".png", icon, StringComparison.OrdinalIgnoreCase);
                Assert.True(seen.Add(icon));
            }
        }

        [Fact]
        public void AchievementDefsAreUniqueAndResolvable()
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Assert.NotEmpty(AchievementDefs.All);
            foreach (var def in AchievementDefs.All)
            {
                Assert.False(string.IsNullOrWhiteSpace(def.Id));
                Assert.False(string.IsNullOrWhiteSpace(def.Name));
                Assert.False(string.IsNullOrWhiteSpace(def.Description));
                Assert.True(seen.Add(def.Id));
                Assert.Same(def, AchievementDefs.ById(def.Id));
            }
        }

        [Fact]
        public void AllAchievementsHaveDistinctIcons()
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Assert.NotEmpty(AchievementDefs.All);
            foreach (var def in AchievementDefs.All)
            {
                Assert.False(string.IsNullOrWhiteSpace(def.Icon));
                Assert.EndsWith(".png", def.Icon, StringComparison.OrdinalIgnoreCase);
                Assert.True(seen.Add(def.Icon));
            }
        }
    }
}
