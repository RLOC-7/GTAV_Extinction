using System;
using System.Collections.Generic;
using Extinction.Core;

namespace Extinction.Zombies
{
    /// <summary>
    /// Builds per-archetype <see cref="ZombieTypeConfig"/> values from the
    /// configuration file and provides the weighted random picker used by the
    /// spawner. All logic is pure and testable.
    /// </summary>
    public static class ZombieTypeConfigParser
    {
        /// <summary>
        /// Parses the <c>[Type.&lt;Name&gt;]</c> section for every archetype,
        /// falling back to <c>[Zombie]</c> and built-in defaults.
        /// </summary>
        public static ZombieTypeConfig[] BuildAll(Configuration config)
        {
            var types = (ZombieType[])Enum.GetValues(typeof(ZombieType));
            var result = new ZombieTypeConfig[types.Length];

            for (var i = 0; i < types.Length; i++)
            {
                result[i] = Build(config, types[i]);
            }

            return result;
        }

        /// <summary>Parses a single archetype configuration.</summary>
        public static ZombieTypeConfig Build(Configuration config, ZombieType type)
        {
            var result = TypeDefaults(type);
            var section = "Type." + type;

            if (config != null)
            {
                result.MaxHealth = config.GetInt(section, "MaxHealth", config.GetInt("Zombie", "MaxHealth", result.MaxHealth));
                result.AttackDamage = config.GetInt(section, "AttackDamage", config.GetInt("Zombie", "AttackDamage", result.AttackDamage));
                result.MovementClipSet = config.GetString(section, "MovementClipSet", config.GetString("Zombie", "MovementClipSet", result.MovementClipSet));
                result.Chance = config.GetDouble(section, "Chance", result.Chance);
                result.JumpAttackChance = config.GetDouble(section, "JumpAttackChance", result.JumpAttackChance);
                result.NightTackleMult = Math.Max(1.0, config.GetDouble(section, "NightTackleMult", result.NightTackleMult));
                result.GrabChance = config.GetDouble(section, "GrabChance", config.GetDouble("Zombie", "GrabChance", result.GrabChance));
                result.PlayAudio = config.GetBool(section, "PlayAudio", result.PlayAudio);
                result.MuteSpeech = config.GetBool(section, "MuteSpeech", config.GetBool("Zombie", "MuteSpeech", result.MuteSpeech));
                result.SpeechMuteMs = config.GetInt(section, "SpeechMuteMs", config.GetInt("Zombie", "SpeechMuteMs", (int)result.SpeechMuteMs));
                result.CombatMovement = CombatTuningPolicy.ParseMovement(
                    config.GetString(section, "CombatMovement", config.GetString("Zombie", "CombatMovement", null)),
                    result.CombatMovement);
                result.CombatRange = CombatTuningPolicy.ParseRange(
                    config.GetString(section, "CombatRange", config.GetString("Zombie", "CombatRange", null)),
                    result.CombatRange);
                result.ScreamRadius = ReadFloat(config, section, "ScreamRadius", result.ScreamRadius);
                result.ScreamCooldownMs = config.GetInt(section, "ScreamCooldownMs", (int)result.ScreamCooldownMs);
                result.ScreamSpeech = config.GetString(section, "ScreamSpeech", result.ScreamSpeech);
                result.ScreamSpeechParam = config.GetString(section, "ScreamSpeechParam", result.ScreamSpeechParam);

                var modelList = config.GetString(section, "PedModels", null);
                if (!string.IsNullOrWhiteSpace(modelList))
                {
                    result.PedModels = SplitModels(modelList);
                }

                result.AI = ApplyAITuning(result.AI, config, "Zombie");
                result.AI = ApplyAITuning(result.AI, config, section);
            }

            return result;
        }

        /// <summary>
        /// Picks an archetype by weighted chance. <paramref name="roll"/> is in
        /// [0, 1) and is compared against the normalized <see cref="ZombieTypeConfig.Chance"/>.
        /// </summary>
        public static ZombieTypeConfig PickForThreat(IReadOnlyList<ZombieTypeConfig> configs, double roll, Zones.ZoneThreat threat)
        {
            return PickForThreat(configs, roll, threat, null);
        }

        public static ZombieTypeConfig PickForThreat(IReadOnlyList<ZombieTypeConfig> configs, double roll, Zones.ZoneThreat threat, System.Func<ZombieType, double> weightMultiplier)
        {
            if (configs == null || configs.Count == 0)
            {
                return null;
            }

            double total = 0;
            for (var i = 0; i < configs.Count; i++)
            {
                total += WeightOf(configs[i], threat, weightMultiplier);
            }

            if (total <= 0)
            {
                return configs[0];
            }

            var target = (roll < 0 ? 0 : roll >= 1 ? 0.999999 : roll) * total;
            double cumulative = 0;
            for (var i = 0; i < configs.Count; i++)
            {
                cumulative += WeightOf(configs[i], threat, weightMultiplier);
                if (target < cumulative)
                {
                    return configs[i];
                }
            }

            return configs[configs.Count - 1];
        }

        private static double WeightOf(ZombieTypeConfig config, Zones.ZoneThreat threat, System.Func<ZombieType, double> weightMultiplier)
        {
            double weight = Math.Max(0, config.Chance * Zones.DensityPolicy.ThreatTypeMultiplier(threat, config.Type.ToString()));
            if (weightMultiplier != null) weight *= Math.Max(0, weightMultiplier(config.Type));
            return weight;
        }

        public static ZombieTypeConfig Pick(IReadOnlyList<ZombieTypeConfig> configs, double roll)
        {
            if (configs == null || configs.Count == 0)
            {
                return null;
            }

            double total = 0;
            for (var i = 0; i < configs.Count; i++)
            {
                total += Math.Max(0, configs[i].Chance);
            }

            if (total <= 0)
            {
                return configs[0];
            }

            var target = (roll < 0 ? 0 : roll >= 1 ? 0.999999 : roll) * total;
            double cumulative = 0;
            for (var i = 0; i < configs.Count; i++)
            {
                cumulative += Math.Max(0, configs[i].Chance);
                if (target < cumulative)
                {
                    return configs[i];
                }
            }

            return configs[configs.Count - 1];
        }

        private static ZombieAIConfig ApplyAITuning(ZombieAIConfig ai, Configuration config, string section)
        {
            ai.VisionDistance = ReadFloat(config, section, "VisionDistance", ai.VisionDistance);
            ai.AcquisitionDistance = ReadFloat(config, section, "AcquisitionDistance", ai.AcquisitionDistance);
            ai.AttackRange = ReadFloat(config, section, "AttackRange", ai.AttackRange);
            ai.LoseTargetDistance = ReadFloat(config, section, "LoseTargetDistance", ai.LoseTargetDistance);
            ai.LoseSightMs = config.GetInt(section, "LoseSightMs", (int)ai.LoseSightMs);
            ai.FeedTimeoutMs = config.GetInt(section, "FeedTimeoutMs", (int)ai.FeedTimeoutMs);
            ai.InvestigateTimeoutMs = config.GetInt(section, "InvestigateTimeoutMs", (int)ai.InvestigateTimeoutMs);
            ai.SearchTimeoutMs = config.GetInt(section, "SearchTimeoutMs", (int)ai.SearchTimeoutMs);
            ai.AttackCooldownMs = config.GetInt(section, "AttackCooldownMs", (int)ai.AttackCooldownMs);
            ai.WalkSpeed = ReadFloat(config, section, "WalkSpeed", ai.WalkSpeed);
            ai.ChaseSpeed = ReadFloat(config, section, "ChaseSpeed", ai.ChaseSpeed);
            ai.ChaseRetaskDistance = ReadFloat(config, section, "ChaseRetaskDistance", ai.ChaseRetaskDistance);
            ai.ChaseRetaskIntervalMs = config.GetInt(section, "ChaseRetaskIntervalMs", (int)ai.ChaseRetaskIntervalMs);
            if (section.Equals("Zombie", System.StringComparison.OrdinalIgnoreCase))
            {
                ai.StuckDistance = ReadFloat(config, section, "StuckDistance", ai.StuckDistance);
                ai.StuckTimeMs = config.GetInt(section, "StuckTimeMs", (int)ai.StuckTimeMs);
                ai.OrbitRadius = ReadFloat(config, section, "OrbitRadius", ai.OrbitRadius);
                ai.OrbitSwitchMs = config.GetInt(section, "OrbitSwitchMs", (int)ai.OrbitSwitchMs);
                ai.OrbitTimeoutMs = config.GetInt(section, "OrbitTimeoutMs", (int)ai.OrbitTimeoutMs);
                ai.HeightGiveUpZ = ReadFloat(config, section, "HeightGiveUpZ", ai.HeightGiveUpZ);
                ai.HeightGiveUpMs = config.GetInt(section, "HeightGiveUpMs", (int)ai.HeightGiveUpMs);
            }
            ai.SensingRange = ReadFloat(config, section, "SensingRange", ai.SensingRange);
            ai.SneakArcDeg = ReadFloat(config, section, "SneakArcDeg", ai.SneakArcDeg);
            ai.SneakRevealDistance = ReadFloat(config, section, "SneakRevealDistance", ai.SneakRevealDistance);
            ai.TargetScanIntervalMs = config.GetInt(section, "TargetScanIntervalMs", (int)ai.TargetScanIntervalMs);
            return ai;
        }

        private static ZombieTypeConfig TypeDefaults(ZombieType type)
        {
            switch (type)
            {
                case ZombieType.Runner:
                     var runner = NewConfig(
                        type,
                        maxHealth: 60,
                        attackDamage: 12,
                        clipSet: "move_m@drunk@verydrunk",
                        models: "a_m_y_hipster_01, a_m_y_hippy_01, a_m_y_roadcyc_01, a_m_y_stbla_01, a_m_y_skater_01, a_m_y_juggalo_01, a_m_y_runner_01, a_m_y_runner_02, a_m_y_musclbeac_01, a_m_y_beach_01",
                        ai: new ZombieAIConfig { WalkSpeed = 1.5f, ChaseSpeed = 5.0f, AttackCooldownMs = 800 });
                    runner.JumpAttackChance = 0.3;
                    runner.PlayAudio = true;
                    runner.CombatMovement = 2;
                    runner.IdleMoanChance = 0.03;
                    runner.AttackImpactSound = "MELEE_PUNCH";
                    runner.DeathMoanSound = "PAIN_HIGH";
                    runner.HuntAudioPitchVariation = 0.2;
                    return runner;

                case ZombieType.Brute:
                    var brute = NewConfig(
                        type,
                        maxHealth: 300,
                        attackDamage: 40,
                        clipSet: "move_m@drunk@verydrunk",
                        models: "a_m_m_fatlatin_01, a_m_m_hillbilly_01, a_m_m_hasjew_01, a_m_y_fatdress_01, a_m_y_juggalo_01, a_m_m_fatwhite_01",
                        ai: new ZombieAIConfig { WalkSpeed = 0.5f, ChaseSpeed = 1.3f, AttackCooldownMs = 2000 });
                    brute.GrabChance = 0.3;
                    brute.CombatMovement = 3;
                    brute.IdleMoanChance = 0.02;
                    brute.AttackImpactSound = "MELEE_PUNCH_HEAVY";
                    brute.DeathMoanSound = "PAIN_LOW_HEAVY";
                    brute.HuntAudioPitchVariation = 0.05;
                    return brute;

                case ZombieType.Screamer:
                    var screamer = NewConfig(
                        type,
                        maxHealth: 50,
                        attackDamage: 8,
                        clipSet: "move_m@drunk@verydrunk",
                        models: "a_f_m_beach_01, a_f_y_beach_01, a_f_m_skid_01, a_m_m_trampbe_01, a_f_m_business_02, a_f_y_hipster_01, a_f_y_tourist_01, a_f_y_yoga_01",
                        ai: new ZombieAIConfig { WalkSpeed = 0.8f, ChaseSpeed = 1.7f },
                        screamRadius: 60f,
                        screamCooldownMs: 4000);
                    screamer.PlayAudio = true;
                    screamer.ScreamSpeech = "GENERIC_FRIGHTENED_HIGH";
                    screamer.IdleMoanChance = 0.05;
                    screamer.AttackImpactSound = "MELEE_PUNCH";
                    screamer.DeathMoanSound = "SCREAM";
                    screamer.HuntAudioPitchVariation = 0.25;
                    return screamer;

                case ZombieType.Soldier:
                    var soldier = NewConfig(
                        type,
                        maxHealth: 200,
                        attackDamage: 25,
                        clipSet: "move_m@drunk@verydrunk",
                        models: "s_m_m_marine_01, s_m_y_marine_01, s_m_y_marine_02, s_m_y_marine_03, s_m_y_blackops_01, s_m_y_blackops_02, s_m_m_armoured_01, s_m_m_armoured_02, s_m_y_swat_01, s_m_y_uscg_01",
                        ai: new ZombieAIConfig { WalkSpeed = 1.0f, ChaseSpeed = 2.6f, AttackCooldownMs = 1400 });
                    soldier.Chance = 0.12;
                    soldier.CombatMovement = 2;
                    soldier.CombatRange = 1;
                    soldier.IdleMoanChance = 0.01;
                    soldier.AttackImpactSound = "MELEE_PUNCH_HEAVY";
                    soldier.DeathMoanSound = "PAIN_LOW";
                    soldier.HuntAudioPitchVariation = 0.1;
                    return soldier;

                default:
                    var walker = NewConfig(
                        type,
                        maxHealth: 100,
                        attackDamage: 15,
                        clipSet: "move_m@drunk@verydrunk",
                        models: "a_m_m_hillbilly_01, a_m_m_trampbe_01, a_m_m_trampez_01, a_m_m_migrant_01, a_m_y_stwhi_01, a_m_y_skater_01, a_m_y_beach_01, a_m_y_beach_02, a_m_m_business_01, a_m_y_business_01, a_m_y_tourist_01, a_m_y_runner_01, a_m_y_hipster_01, a_m_m_tourist_01, a_m_y_skater_02, a_m_y_stbla_02, a_m_y_mexthug_01, a_m_y_dhill_01",
                        ai: new ZombieAIConfig { WalkSpeed = 0.9f, ChaseSpeed = 1.8f });
                    walker.IdleMoanChance = 0.01;
                    walker.AttackImpactSound = "MELEE_PUNCH";
                    walker.DeathMoanSound = "PAIN_LOW";
                    walker.HuntAudioPitchVariation = 0.15;
                    return walker;
            }
        }

        private static ZombieTypeConfig NewConfig(
            ZombieType type,
            int maxHealth,
            int attackDamage,
            string clipSet,
            string models,
            ZombieAIConfig ai,
            float screamRadius = 0f,
            long screamCooldownMs = 4000)
        {
            return new ZombieTypeConfig
            {
                Type = type,
                MaxHealth = maxHealth,
                AttackDamage = attackDamage,
                MovementClipSet = clipSet,
                PedModels = SplitModels(models),
                AI = ai,
                ScreamRadius = screamRadius,
                ScreamCooldownMs = screamCooldownMs
            };
        }

        private static string[] SplitModels(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return new string[0];
            }

            // Ini lists are written "a, b, c": without trimming, every entry
            // after the first keeps a leading space, hashes to an invalid
            // model and silently collapses all spawns onto models[0].
            var parts = raw.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
            var result = new List<string>(parts.Length);
            foreach (var part in parts)
            {
                var trimmed = part.Trim();
                if (trimmed.Length > 0)
                {
                    result.Add(trimmed);
                }
            }

            return result.ToArray();
        }

        private static float ReadFloat(Configuration config, string section, string key, float fallback)
        {
            return (float)config.GetDouble(section, key, fallback);
        }
    }
}