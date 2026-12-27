namespace Extinction.Zombies
{
    /// <summary>
    /// Per-archetype tuning for a <see cref="ZombieType"/>. The spawn table,
    /// stats and AI parameters come from the <c>[Type.*]</c> configuration
    /// sections, falling back to <c>[Zombie]</c> and finally to the type's
    /// built-in defaults. Pure data; consumed by the testable parser and the
    /// game adapter.
    /// </summary>
    public sealed class ZombieTypeConfig
    {
        /// <summary>The archetype this config describes.</summary>
        public ZombieType Type = ZombieType.Walker;

        /// <summary>Maximum (and starting) health.</summary>
        public int MaxHealth = 100;

        /// <summary>Damage applied to the player per successful attack swing.</summary>
        public int AttackDamage = 15;

        /// <summary>Movement clip set; empty disables the wobble.</summary>
        public string MovementClipSet = "move_injured_generic";

        /// <summary>Vanilla ped models used to spawn this type.</summary>
        public string[] PedModels = { };

        /// <summary>Selection weight used by the weighted type picker.</summary>
        public double Chance = 1.0;

        /// <summary>Chance (0..1) that an attack swing becomes a jumping ragdoll tackle.</summary>
        public double JumpAttackChance = 0.0;

        /// <summary>Night multiplier for the tackle chance (20h-4h, floor 1).</summary>
        public double NightTackleMult = 1.0;

        /// <summary>Chance (0..1) that an attack swing becomes a grab (half damage, no sprint, fatigue).</summary>
        public double GrabChance = 0.0;

        /// <summary>Whether this type plays hunt groans and its configured scream voice.</summary>
        public bool PlayAudio = false;

        /// <summary>
        /// Whether ambient dialogue lines are cut on this type (screams,
        /// pain cries and hunt audio are preserved).
        /// </summary>
        public bool MuteSpeech = true;

        /// <summary>Minimum milliseconds between two speech-cut passes.</summary>
        public long SpeechMuteMs = 1500;

        /// <summary>
        /// Radius of the scream this type emits while active. Zero means the
        /// type never screams.
        /// </summary>
        public float ScreamRadius = 0f;

        /// <summary>Minimum milliseconds between two screams.</summary>
        public long ScreamCooldownMs = 4000;

        /// <summary>Vanilla ped speech line used for this type's scream.</summary>
        public string ScreamSpeech;

        /// <summary>Vanilla speech parameters used when playing the scream.</summary>
        public string ScreamSpeechParam = "SPEECH_PARAMS_FORCE_SHOUTED";

        /// <summary>
        /// Chance (0..1) that this zombie emits an idle moan while not
        /// chasing or attacking. Breaks the silence of a horde.
        /// </summary>
        public double IdleMoanChance = 0.02;

        /// <summary>
        /// Minimum milliseconds between two idle moans for this zombie.
        /// </summary>
        public long IdleMoanIntervalMs = 10000;

        /// <summary>
        /// Vanilla sound played when this zombie's attack connects.
        /// Empty disables the impact sound.
        /// </summary>
        public string AttackImpactSound;

        /// <summary>
        /// Vanilla sound played when this zombie dies.
        /// Empty disables the death moan.
        /// </summary>
        public string DeathMoanSound;

        /// <summary>
        /// Pitch variation applied to hunt audio (0 = none, 1 = full random).
        /// Makes each zombie's groan slightly different.
        /// </summary>
        public double HuntAudioPitchVariation = 0.15;

        /// <summary>AI tuning for this type (walk/chase speeds, perception...).</summary>
        public ZombieAIConfig AI = new ZombieAIConfig();

        /// <summary>Combat movement style (0 stationary, 1 defensive, 2 offensive, 3 suicidal).</summary>
        public int CombatMovement = 1;

        /// <summary>Combat range (0 near, 1 medium, 2 far).</summary>
        public int CombatRange;
    }
}