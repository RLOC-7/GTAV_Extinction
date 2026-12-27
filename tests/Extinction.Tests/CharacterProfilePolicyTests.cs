using System;
using System.Collections.Generic;
using Extinction.Core;
using Extinction.Loot;
using Extinction.Progression;
using Xunit;

namespace Extinction.Tests
{
    public class CharacterProfilePolicyTests
    {
        [Theory]
        [InlineData(PlayerPedKind.Michael, "michael")]
        [InlineData(PlayerPedKind.Franklin, "franklin")]
        [InlineData(PlayerPedKind.Trevor, "trevor")]
        [InlineData(PlayerPedKind.Freemode, "freemode")]
        [InlineData(PlayerPedKind.Other, "default")]
        public void KeyForMapsPedKindToStableProfileKey(PlayerPedKind kind, string expected)
        {
            Assert.Equal(expected, CharacterProfilePolicy.KeyFor(kind));
        }

        [Theory]
        [InlineData(@"C:\scripts\config\extinction_save.ini", "michael", @"C:\scripts\config\extinction_save_michael.ini")]
        [InlineData(@"C:\scripts\config\extinction_save.ini", "franklin", @"C:\scripts\config\extinction_save_franklin.ini")]
        [InlineData(@"C:\scripts\config\extinction_save.ini", "trevor", @"C:\scripts\config\extinction_save_trevor.ini")]
        [InlineData(@"C:\scripts\config\extinction_progression.ini", "trevor", @"C:\scripts\config\extinction_progression_trevor.ini")]
        [InlineData(@"C:\scripts\config\extinction_save.ini", "default", @"C:\scripts\config\extinction_save.ini")]
        [InlineData(@"C:\scripts\config\extinction_save.ini", null, @"C:\scripts\config\extinction_save.ini")]
        public void ResolveSavePathSeparatesEachCharacter(string basePath, string key, string expected)
        {
            string actual = CharacterProfilePolicy.ResolveSavePath(basePath, key);
            Assert.Equal(expected.Replace('\\', System.IO.Path.DirectorySeparatorChar), actual);
        }

        [Fact]
        public void LegacyFallbackTriggersOnlyForFirstMigratedCharacter()
        {
            Assert.True(CharacterProfilePolicy.ShouldFallbackToLegacy(
                targetProfileExists: false,
                legacyExists: true,
                anyNamedProfileExists: false));

            // Second protagonist must start fresh once another profile exists.
            Assert.False(CharacterProfilePolicy.ShouldFallbackToLegacy(
                targetProfileExists: false,
                legacyExists: true,
                anyNamedProfileExists: true));

            // Character with existing profile uses its own save, never legacy.
            Assert.False(CharacterProfilePolicy.ShouldFallbackToLegacy(
                targetProfileExists: true,
                legacyExists: true,
                anyNamedProfileExists: false));
        }

        [Fact]
        public void AnyNamedProfileExistsChecksPrimaryAndBackupFiles()
        {
            var baseSave = @"D:\GTA\scripts\config\extinction_save.ini";
            var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                CharacterProfilePolicy.ResolveSavePath(baseSave, "franklin") + ".bak"
            };

            Assert.True(CharacterProfilePolicy.AnyNamedProfileExists(baseSave, p => existing.Contains(p)));
            Assert.False(CharacterProfilePolicy.AnyNamedProfileExists(baseSave, _ => false));
        }

        [Fact]
        public void InventoryClearResetsCountsAndIncrementsVersion()
        {
            var inv = new Inventory();
            inv.Add("Bandage", 3);
            inv.Add("AMMO:9MM", 30);
            int beforeVersion = inv.Version;

            inv.Clear();

            Assert.Empty(inv.Counts);
            Assert.Equal(0, inv.Get("Bandage"));
            Assert.True(inv.Version > beforeVersion);
        }

        [Fact]
        public void ProgressionStateResetClearsXpAndSkills()
        {
            var state = new ProgressionState
            {
                TotalXp = 500,
                Level = 4,
                XpIntoLevel = 25,
                FreePoints = 2,
                Kills = 10,
                Loots = 5,
                Crafts = 3,
                ZonesDiscovered = 2,
                Rescues = 1
            };
            state.Skills["Combat"] = 3;
            state.Achievements["first_blood"] = 12345;
            state.DiscoveredZones.Add("Downtown");

            state.Reset();

            Assert.Equal(0, state.TotalXp);
            Assert.Equal(1, state.Level);
            Assert.Equal(0, state.XpIntoLevel);
            Assert.Equal(0, state.FreePoints);
            Assert.Equal(0, state.Kills);
            Assert.Empty(state.Skills);
            Assert.Empty(state.Achievements);
            Assert.Empty(state.DiscoveredZones);
        }
    }
}
