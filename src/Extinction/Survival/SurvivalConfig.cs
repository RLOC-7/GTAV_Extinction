namespace Extinction.Survival
{
    public enum FatigueMode
    {
        Native = 0,
        Custom = 1
    }

    public sealed class SurvivalConfig
    {
        public bool Enabled = true;

        // Drenos balanceados (config/extinction.ini): fome ~100 min, sede ~50 min do cheio a zero.
        // O INI sobrescreve esses valores; estes defaults aplicam-se quando o INI não carrega.
        public double HungerDrainPerSec = 0.0166667;
        public double ThirstDrainPerSec = 0.0333333;
        public double FatigueGainPerSecSprinting = 1.38;
        public double SymptomaticFatigueMultiplier = 1.5;
        public double FatigueRecoveryPerSecIdle = 0.96;
        public double FatigueRecoveryPerSecWalking = 0.92;
        public double FatigueRecoveryPerSecRunning = 0.88;

        public double StarvationDamagePerSec = 2.0;
        public double DehydrationDamagePerSec = 3.0;
        public double ExhaustionDamagePerSec = 1.0;

        public double ExhaustionThreshold = 100.0;

        public double BleedChance = 0.35;
        public double BleedDamagePerSec = 1.5;
        public long BleedDurationMs = 30000;
        public int BleedMaxStacks = 5;
        public double LowBloodHealthThreshold = 20.0;
        public double LowBloodDamagePerSec = 2.0;
        public double LowBloodSprintThreshold = 50.0;
        public double IronTickPercent = 10.0;
        public long IronTickMs = 10000;
        public long IronDurationMs = 60000;

        public double InfectionChance = 0.25;
        public double ImmunityChance = 0.05;
        public long ExposedMs = 30000;
        public long IncubatingMs = 60000;
        public long SymptomaticMs = 90000;
        public double SymptomaticDamagePerSec = 1.0;
        public double CriticalDamagePerSec = 4.0;
        public bool CriticalBlocksSprint = true;

        public int InitialBandages = 1;
        public int InitialAntibiotics = 0;
        public bool RespawnRandom = true;
        public double MorphineHealPercent = 30.0;

        // Tempo (ms) que o mod aguarda apos detectar IsDead antes de reviver
        // e teleportar o player, evitando interferir na tela de carregamento
        // nativa do hospital (prevenindo carregamento infinito apos a morte).
        public long DeathRespawnCooldownMs = 3000;

        public FatigueMode FatigueMode = FatigueMode.Custom;
        public double StaminaRegenBoost = 8.0;
        public bool SprintLockedWhenExhausted = true;

        // Visual do colete
        public bool VestVisualEnabled = true;
        public int VestVisualComponent = -1;
        public int VestVisualDrawable = -1;
        public int VestVisualTexture = 0;
        public bool VestVisualAutoDetect = true;
    }
}
