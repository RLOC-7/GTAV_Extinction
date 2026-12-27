using System.IO;
using Extinction.Core;
using Xunit;

namespace Extinction.Tests
{
    public class ConfigSchemaTests
    {
        private static Configuration LoadIni(string body)
        {
            var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".ini");
            File.WriteAllText(path, body);
            try
            {
                var config = new Configuration(path);
                config.Load();
                return config;
            }
            finally
            {
                File.Delete(path);
            }
        }

        private static string RepoIniPath()
        {
            var dir = new DirectoryInfo(System.AppContext.BaseDirectory);
            for (var i = 0; i < 10 && dir != null; i++, dir = dir.Parent)
            {
                var candidate = Path.Combine(dir.FullName, "config", "extinction.ini");
                if (File.Exists(candidate)) return candidate;
            }
            return null;
        }

        [Fact]
        public void ShippedIniAuditsClean()
        {
            var path = RepoIniPath();
            Assert.False(string.IsNullOrEmpty(path), "config/extinction.ini not found from test directory.");
            var config = new Configuration(path);
            config.Load();
            Assert.True(config.FileExists);

            var issues = ConfigSchema.Audit(config);
            Assert.True(issues.Count == 0,
                "Shipped ini must audit clean, got: " + string.Join("; ", issues.ConvertAll(x => x.ToString())));
        }

        [Fact]
        public void TypoKeyIsFlagged()
        {
            var config = LoadIni("[Zombie]\nChaaseSpeed=5\n");
            var issues = ConfigSchema.Audit(config);
            Assert.Single(issues);
            Assert.Equal(ConfigIssueKind.UnknownKey, issues[0].Kind);
            Assert.Equal("Zombie", issues[0].Section);
            Assert.Equal("ChaaseSpeed", issues[0].Key);
        }

        [Fact]
        public void ZombieVoiceSettingsAreDeclaredForBaselineAndTypes()
        {
            var config = LoadIni(
                "[Zombie]\nMuteSpeech=true\nSpeechMuteMs=1500\nAudioGlobalCooldownMs=1000\n" +
                "[Type.Walker]\nMuteSpeech=false\nSpeechMuteMs=2500\n" +
                "[Type.Screamer]\nScreamSpeech=GENERIC_FRIGHTENED_HIGH\nScreamSpeechParam=SPEECH_PARAMS_FORCE_SHOUTED\n");

            Assert.Empty(ConfigSchema.Audit(config));
        }

        [Fact]
        public void OutOfRangeIsFlagged()
        {
            var config = LoadIni("[Population]\nMaxGlobal=-5\n[Noise]\nGunshotCooldownMs=abc\n[Survival]\nBleedChance=1.5\n");
            var issues = ConfigSchema.Audit(config);
            Assert.Equal(3, issues.Count);
            Assert.Contains(issues, x => x.Kind == ConfigIssueKind.OutOfRange && x.Key == "MaxGlobal");
            Assert.Contains(issues, x => x.Kind == ConfigIssueKind.Unparseable && x.Key == "GunshotCooldownMs");
            Assert.Contains(issues, x => x.Kind == ConfigIssueKind.OutOfRange && x.Key == "BleedChance");
        }

        [Fact]
        public void BadBoolIsFlagged()
        {
            var config = LoadIni("[General]\nDebug=maybe\n");
            var issues = ConfigSchema.Audit(config);
            Assert.Single(issues);
            Assert.Equal(ConfigIssueKind.Unparseable, issues[0].Kind);
        }

        [Fact]
        public void UnknownSectionIsFlagged()
        {
            var config = LoadIni("[Survial]\nEnabled=true\n");
            var issues = ConfigSchema.Audit(config);
            Assert.Single(issues);
            Assert.Equal(ConfigIssueKind.UnknownSection, issues[0].Kind);
        }

        [Fact]
        public void DynamicSectionsAreExempt()
        {
            var config = LoadIni(
                "[Zone.Custom]\nCenter=0,0,0\nRadius=100\nThreat=High\nZombieDensity=1\nLootMultiplier=1\nHordeChance=0.1\nSurvivorChance=0.1\n" +
                "[Recipe.Custom]\nResult=Bandage\nCount=1\nCloth=2\n" +
                "[Loot.Custom]\nBandage=10\n" +
                "[Trader]\nBandage=4\n" +
                "[Type.Ghost]\nChance=0.1\nPedModels=a_m_m_hillbilly_01\n");
            var issues = ConfigSchema.Audit(config);
            Assert.True(issues.Count == 0,
                "Dynamic sections must audit clean, got: " + string.Join("; ", issues.ConvertAll(x => x.ToString())));
        }

        [Fact]
        public void DynamicTypoIsFlagged()
        {
            var config = LoadIni("[Zone.Custom]\nCentre=0,0,0\n");
            var issues = ConfigSchema.Audit(config);
            Assert.Single(issues);
            Assert.Equal(ConfigIssueKind.UnknownKey, issues[0].Kind);
        }

        [Fact]
        public void AllowedValuesAreChecked()
        {
            var config = LoadIni("[General]\nLogLevel=Verbose\n[Hud]\nLayout=Bogus\n[Survival]\nFatigueMode=Weird\n");
            var issues = ConfigSchema.Audit(config);
            Assert.Equal(3, issues.Count);
            Assert.True(issues.TrueForAll(x => x.Kind == ConfigIssueKind.Unparseable));
        }

        [Fact]
        public void RangeEdgesAreInclusive()
        {
            var config = LoadIni("[Survival]\nBleedChance=1.0\n[Noise]\nGunshotCooldownMs=0\n[Director]\nSunriseHour=23\n");
            var issues = ConfigSchema.Audit(config);
            Assert.True(issues.Count == 0,
                "Range edges must pass, got: " + string.Join("; ", issues.ConvertAll(x => x.ToString())));
        }

        [Fact]
        public void AuditDoesNotMarkKeysAsRead()
        {
            var config = LoadIni("[Zombie]\nChaaseSpeed=5\n[General]\nDebug=true\n");
            ConfigSchema.Audit(config);
            var unread = new System.Collections.Generic.List<string>(config.UnreadKeys());
            Assert.Contains("Zombie/ChaaseSpeed", unread);
            Assert.Contains("General/Debug", unread);
        }

        [Fact]
        public void NullConfigAuditsEmpty()
        {
            Assert.Empty(ConfigSchema.Audit(null));
        }
    }
}
