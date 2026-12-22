using System;
using System.IO;
using System.Linq;
using Extinction.Core;
using Extinction.Zombies;
using Xunit;

namespace Extinction.Tests
{
    public class ZombieTypeConfigTests
    {
        private static Configuration EmptyConfig()
        {
            return new Configuration();
        }

        [Fact]
        public void DefaultsAreDistinctAcrossTypes()
        {
            var configs = ZombieTypeConfigParser.BuildAll(EmptyConfig());

            Assert.Equal(5, configs.Length);
            Assert.Equal(ZombieType.Walker, configs[(int)ZombieType.Walker].Type);
            Assert.Equal(ZombieType.Runner, configs[(int)ZombieType.Runner].Type);
            Assert.Equal(ZombieType.Brute, configs[(int)ZombieType.Brute].Type);
            Assert.Equal(ZombieType.Screamer, configs[(int)ZombieType.Screamer].Type);

            Assert.Equal(100, configs[(int)ZombieType.Walker].MaxHealth);
            Assert.Equal(60, configs[(int)ZombieType.Runner].MaxHealth);
            Assert.Equal(300, configs[(int)ZombieType.Brute].MaxHealth);
            Assert.Equal(50, configs[(int)ZombieType.Screamer].MaxHealth);

            Assert.True(configs[(int)ZombieType.Screamer].ScreamRadius > 0);
            Assert.True(configs[(int)ZombieType.Screamer].PlayAudio);
            Assert.Equal("GENERIC_FRIGHTENED_HIGH", configs[(int)ZombieType.Screamer].ScreamSpeech);
            Assert.Equal(0, configs[(int)ZombieType.Walker].ScreamRadius);

            foreach (var config in configs)
            {
                Assert.NotEmpty(config.PedModels);
                Assert.True(config.AI.AcquisitionDistance > 0, "acquisition range must be positive");
                Assert.True(config.AI.VisionDistance > config.AI.AcquisitionDistance, "vision range must exceed acquisition range");
            }
        }

        [Fact]
        public void ConfigOverridesTypeDefaults()
        {
            var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".ini");
            File.WriteAllText(path,
                "[Type.Runner]\r\n" +
                "MaxHealth=42\r\n" +
                "AttackDamage=9\r\n" +
                "PedModels=a_m_y_hipster_01, a_m_y_hippy_01\r\n" +
                "ChaseSpeed=4.0\r\n");

            try
            {
                var config = new Configuration(path);
                config.Load();

                var runner = ZombieTypeConfigParser.Build(config, ZombieType.Runner);
                Assert.Equal(42, runner.MaxHealth);
                Assert.Equal(9, runner.AttackDamage);
                Assert.Equal(2, runner.PedModels.Length);
                Assert.Equal("a_m_y_hipster_01", runner.PedModels[0]);
                Assert.Equal(4.0f, runner.AI.ChaseSpeed);

                var walker = ZombieTypeConfigParser.Build(config, ZombieType.Walker);
                Assert.Equal(100, walker.MaxHealth);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public void TypeSectionInheritsFromZombieBaseline()
        {
            var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".ini");
            File.WriteAllText(path,
                "[Zombie]\r\nAttackDamage=20\r\n" +
                "[Type.Brute]\r\nMaxHealth=999\r\n");

            try
            {
                var config = new Configuration(path);
                config.Load();

                var brute = ZombieTypeConfigParser.Build(config, ZombieType.Brute);
                Assert.Equal(999, brute.MaxHealth);
                Assert.Equal(20, brute.AttackDamage);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public void PedModelListIsTrimmed()
        {
            var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".ini");
            File.WriteAllText(path,
                "[Type.Walker]\r\n" +
                "PedModels=a_m_m_hillbilly_01, a_m_m_trampbe_01 ; a_m_y_skater_01, \r\n");

            try
            {
                var config = new Configuration(path);
                config.Load();

                var walker = ZombieTypeConfigParser.Build(config, ZombieType.Walker);
                Assert.Equal(3, walker.PedModels.Length);
                Assert.Equal("a_m_m_hillbilly_01", walker.PedModels[0]);
                Assert.Equal("a_m_m_trampbe_01", walker.PedModels[1]);
                Assert.Equal("a_m_y_skater_01", walker.PedModels[2]);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public void RunnerCarriesHunterIdentity()
        {
            var configs = ZombieTypeConfigParser.BuildAll(EmptyConfig());

            var runner = configs[(int)ZombieType.Runner];
            Assert.Equal(0.3, runner.JumpAttackChance);
            Assert.True(runner.PlayAudio);

            var walker = configs[(int)ZombieType.Walker];
            Assert.Equal(0.0, walker.JumpAttackChance);
            Assert.False(walker.PlayAudio);
        }

        [Fact]
        public void HunterIdentityIsConfigurable()
        {
            var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".ini");
            File.WriteAllText(path,
                "[Type.Runner]\r\n" +
                "JumpAttackChance=0.0\r\n" +
                "PlayAudio=false\r\n");

            try
            {
                var config = new Configuration(path);
                config.Load();

                var runner = ZombieTypeConfigParser.Build(config, ZombieType.Runner);
                Assert.Equal(0.0, runner.JumpAttackChance);
                Assert.False(runner.PlayAudio);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public void SpeechMuteDefaultsOn()
        {
            var configs = ZombieTypeConfigParser.BuildAll(EmptyConfig());

            foreach (var config in configs)
            {
                Assert.True(config.MuteSpeech);
                Assert.Equal(1500, config.SpeechMuteMs);
            }
        }

        [Fact]
        public void SpeechMuteIsConfigurablePerTypeAndBaseline()
        {
            var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".ini");
            File.WriteAllText(path,
                "[Zombie]\r\n" +
                "SpeechMuteMs=3000\r\n" +
                "[Type.Walker]\r\n" +
                "MuteSpeech=false\r\n");

            try
            {
                var config = new Configuration(path);
                config.Load();

                var walker = ZombieTypeConfigParser.Build(config, ZombieType.Walker);
                Assert.False(walker.MuteSpeech);
                Assert.Equal(3000, walker.SpeechMuteMs);

                var runner = ZombieTypeConfigParser.Build(config, ZombieType.Runner);
                Assert.True(runner.MuteSpeech);
                Assert.Equal(3000, runner.SpeechMuteMs);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public void ScreamerSpeechCanBeOverridden()
        {
            var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".ini");
            File.WriteAllText(path,
                "[Type.Screamer]\r\n" +
                "ScreamSpeech=GENERIC_FRIGHTENED_MED\r\n" +
                "ScreamSpeechParam=SPEECH_PARAMS_FORCE_SHOUTED\r\n");

            try
            {
                var config = new Configuration(path);
                config.Load();

                var screamer = ZombieTypeConfigParser.Build(config, ZombieType.Screamer);
                Assert.Equal("GENERIC_FRIGHTENED_MED", screamer.ScreamSpeech);
                Assert.Equal("SPEECH_PARAMS_FORCE_SHOUTED", screamer.ScreamSpeechParam);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public void PickRespectsChanceWeights()
        {
            var configs = new[]
            {
                new ZombieTypeConfig { Type = ZombieType.Walker, Chance = 1.0 },
                new ZombieTypeConfig { Type = ZombieType.Runner, Chance = 3.0 }
            };

            Assert.Equal(ZombieType.Walker, ZombieTypeConfigParser.Pick(configs, 0.0).Type);
            Assert.Equal(ZombieType.Walker, ZombieTypeConfigParser.Pick(configs, 0.2).Type);
            Assert.Equal(ZombieType.Runner, ZombieTypeConfigParser.Pick(configs, 0.9).Type);

            var allWeighted = configs.Select(c => c.Type).Distinct().Count();
            Assert.Equal(2, allWeighted);
        }

        [Fact]
        public void PickSkipsZeroChanceTypes()
        {
            var configs = new[]
            {
                new ZombieTypeConfig { Type = ZombieType.Brute, Chance = 0.0 },
                new ZombieTypeConfig { Type = ZombieType.Screamer, Chance = 1.0 }
            };

            Assert.Equal(ZombieType.Screamer, ZombieTypeConfigParser.Pick(configs, 0.99).Type);
        }

        [Fact]
        public void PickHandlesEmptyAndNullInputs()
        {
            Assert.Null(ZombieTypeConfigParser.Pick(null, 0.5));
            Assert.Null(ZombieTypeConfigParser.Pick(Array.Empty<ZombieTypeConfig>(), 0.5));
        }

        [Fact]
        public void SoldierDefaultsAreMilitary()
        {
            var soldier = ZombieTypeConfigParser.Build(EmptyConfig(), ZombieType.Soldier);
            Assert.Equal(200, soldier.MaxHealth);
            Assert.Equal(25, soldier.AttackDamage);
            Assert.Equal(0.12, soldier.Chance);
            Assert.Equal("move_m@drunk@verydrunk", soldier.MovementClipSet);
            Assert.Equal(10, soldier.PedModels.Length);
            Assert.Contains("s_m_y_blackops_01", soldier.PedModels);
        }
    }
}