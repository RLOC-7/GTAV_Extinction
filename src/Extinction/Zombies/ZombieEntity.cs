using System;
using System.Collections.Generic;
using Extinction.Core;
using GTA;
using GTA.Math;
using GTA.Native;

namespace Extinction.Zombies
{
    /// <summary>
    /// Thin adapter that owns the in-game <see cref="Ped"/> for one zombie and
    /// translates the pure <see cref="ZombieAI"/> state into GTA task calls.
    /// Task emotions use raw natives with stable signatures so the adapter is
    /// resilient across ScriptHookVDotNet versions.
    /// </summary>
    public sealed class ZombieEntity
    {
        private const long IdleWanderReissueMs = 6000;

        private readonly Logger _logger;
        private readonly ZombieAIConfig _aiConfig;
        private readonly Random _random = new Random();
        private ZombieState _appliedTaskState = (ZombieState)(-1);
        private float _lastHealth;
        private long _lastIdleWanderMs;
        private long _lastChaseTaskMs;
        private long _lastAudioMs;
        private long _lastSpeechMuteMs;
        private long _speechResumeUntilMs;
        private bool _hasPlayedHuntAudio;
        private bool _hasMutedSpeech;
        private bool _hasSpeechResumeWindow;
        private string _lastPlayedSoundId;
        private readonly List<string> _recentSoundIds = new List<string>();
        private const int MaxRecentSoundIds = 4;
        private bool _hasLastChaseTask;
        private bool _hasLastNavTask;
        private bool _feeding;
        private WorldPosition _lastChaseOrderTarget;
        private WorldPosition _lastNavTarget;
        private long _lastNavMs;
        private long _lastIdleMoanMs;

        /// <summary>Chance (0..1) per tick of an idle moan while not chasing/attacking.</summary>
        public double IdleMoanChance { get; set; }

        /// <summary>Minimum milliseconds between two idle moans.</summary>
        public long IdleMoanIntervalMs { get; set; } = 10000;

        /// <summary>Vanilla sound played when this zombie's attack connects.</summary>
        public string AttackImpactSound { get; set; }

        /// <summary>Vanilla sound played when this zombie dies.</summary>
        public string DeathMoanSound { get; set; }

        /// <summary>Pitch variation applied to hunt audio (0 = none, 1 = full random).</summary>
        public double HuntAudioPitchVariation { get; set; } = 0.15;

        /// <summary>The wrapped game ped, when valid.</summary>
        public Ped Ped { get; private set; }

        /// <summary>Stable handle of the wrapped ped, captured at wrap time so
        /// caller-side tracking survives the ped being deleted.</summary>
        public int OriginalPedHandle { get; }

        /// <summary>Pure status used by the state machine.</summary>
        public ZombieStatus Status { get; private set; }

        /// <summary>Damage applied to the player per successful attack swing.</summary>
        public int AttackDamage { get; set; }

        /// <summary>Reach (meters) validated before a swing lands; swings beyond it whiff.</summary>
        public float AttackRange { get; set; } = 2.2f;

        /// <summary>Movement clip set applied while alive, so it can be reset on cleanup.</summary>
        public string MovementClipSet { get; set; }

        /// <summary>Anim dict used for the attack swing.</summary>
        public string AttackAnimDict { get; set; } = "melee@unarmed@streamed_core";

        /// <summary>Anim name used for the attack swing.</summary>
        public string AttackAnimName { get; set; } = "heavy_punch_a";

        /// <summary>Anim dict looped while feeding on a dead target.</summary>
        public string FeedAnimDict { get; set; } = "amb@world_human_bum_wash@male@high@idle_a";

        /// <summary>Anim name looped while feeding on a dead target.</summary>
        public string FeedAnimName { get; set; } = "idle_b";

        /// <summary>Chance (0..1) that an attack swing becomes a jumping tackle.</summary>
        public double JumpAttackChance { get; set; }

        /// <summary>Chance (0..1) that an attack swing becomes a grab.</summary>
        public double GrabChance { get; set; }

        /// <summary>True when the last swing grabbed the player (consumed by manager).</summary>
        public bool GrabbedPlayer { get; private set; }

        public bool ConsumeGrabbedPlayer()
        {
            var grabbed = GrabbedPlayer;
            GrabbedPlayer = false;
            return grabbed;
        }

        /// <summary>Whether to play hunt groans and configured scream speech.</summary>
        public bool PlayAudio { get; set; }

        /// <summary>Whether zombie voice audio is enabled by the global audio setting.</summary>
        public bool AudioEnabled { get; set; } = true;

        /// <summary>Vanilla speech line used for the archetype's scream.</summary>
        public string ScreamSpeech { get; set; }

        /// <summary>Vanilla speech parameters used for the archetype's scream.</summary>
        public string ScreamSpeechParam { get; set; } = "SPEECH_PARAMS_FORCE_SHOUTED";

        /// <summary>Whether ambient dialogue lines are cut (screams preserved).</summary>
        public bool MuteSpeech { get; set; } = true;

        /// <summary>Minimum milliseconds between two speech-cut passes.</summary>
        public long SpeechMuteMs { get; set; } = 1500;

        /// <summary>Target of the last performed attack swing, if any.</summary>
        public Ped LastAttackTarget { get; private set; }

        /// <summary>True when an attack swing was performed since the last consume.</summary>
        public bool AttackPerformed { get; private set; }

        /// <summary>Initializes the adapter for the given ped and backing status.</summary>
        public ZombieEntity(Ped ped, ZombieStatus status, ZombieAIConfig aiConfig, Logger logger)
        {
            Ped = ped;
            Status = status;
            _aiConfig = aiConfig;
            _logger = logger;
            _lastHealth = status.Health;
            OriginalPedHandle = ped != null && ped.Exists() ? ped.Handle : -1;
        }

        /// <summary>Current world position of the wrapped ped.</summary>
        public WorldPosition Position
        {
            get
            {
                var p = Ped.Position;
                return new WorldPosition(p.X, p.Y, p.Z);
            }
        }

        /// <summary>Whether the underlying ped still exists.</summary>
        public bool IsValid => Ped != null && Ped.Exists();

        /// <summary>
        /// Copies the current game state (position, health) into the pure
        /// status and detects damage events for despawn grace.
        /// </summary>
        public void SyncFromGame(long nowMs)
        {
            var p = Ped.Position;
            Status.Position = new WorldPosition(p.X, p.Y, p.Z);
            Status.Health = Ped.Health;

            if (Status.Health < _lastHealth)
            {
                Status.LastDamageTimeMs = nowMs;
            }

            _lastHealth = Status.Health;
            Status.LastUpdateMs = nowMs;
        }

    /// <summary>
    /// Applies the current AI state to the ped. Tasks are only re-issued on
    /// state changes, except for chasing (which must track the moving target).
    /// </summary>
    public void ApplyState(ZombieAI ai, Ped target, long nowMs)
    {
        ApplyState(ai, target, nowMs, _random.NextDouble());
    }

    /// <summary>
    /// Applies the current AI state to the ped. <paramref name="roll"/> in
    /// [0, 1) decides whether an attack swing becomes a jumping tackle when
    /// the type allows it.
    /// </summary>
    public void ApplyState(ZombieAI ai, Ped target, long nowMs, double roll)
    {
        if (Status.State == ZombieState.Dead)
        {
            ApplyDeath();
            return;
        }

        MaybeMuteSpeech(nowMs);

        if (Status.State == ZombieState.Attacking)
        {
            if (target != null && target.Exists() && target.IsDead)
            {
                PlayFeedAnim(nowMs);
                return;
            }

            _feeding = false;

            if (Status.AttackRequested)
            {
                PerformAttack(ai, target, nowMs, roll);
                return;
            }
        }

        if (_appliedTaskState == Status.State)
        {
            if (Status.State == ZombieState.Chasing)
            {
                if (Status.IsOrbiting)
                {
                    OrbitTick(target, nowMs);
                }
                else
                {
                    UpdateStuckTracking(nowMs);
                    if (Status.IsOrbiting)
                    {
                        OrbitTick(target, nowMs);
                    }
                    else
                    {
                        RetaskChase(target, nowMs);
                    }
                }
            }
            else if (Status.State == ZombieState.Idle)
            {
                if (Core.GameClock.ElapsedMs(nowMs, _lastIdleWanderMs) >= IdleWanderReissueMs)
                {
                    _lastIdleWanderMs = nowMs;
                    Wander();
                }
            }
            else if (Status.State == ZombieState.Investigating || Status.State == ZombieState.Searching)
            {
                // Destination moves (noise updates, horde pulls): reissue on
                // the same drift/interval rule as chasing, not fire-once.
                var dest = Status.LastKnownTargetPosition;
                float moved = dest.DistanceTo(_lastNavTarget);
                if (ChaseRetaskPolicy.ShouldRetask(
                    nowMs, _lastNavMs, _hasLastNavTask, moved,
                    _aiConfig.ChaseRetaskDistance, _aiConfig.ChaseRetaskIntervalMs))
                {
                    _lastNavMs = nowMs;
                    _hasLastNavTask = true;
                    _lastNavTarget = dest;
                    FollowPosition(dest, _aiConfig.WalkSpeed);
                }
            }

            return;
        }

            _appliedTaskState = Status.State;
            _lastIdleWanderMs = Status.State == ZombieState.Idle ? nowMs : 0;
            if (Status.State != ZombieState.Chasing)
            {
                Status.IsOrbiting = false;
                Status.HeightStuckSinceMs = 0;
                Status.HasHeightStuckTimer = false;
            }
            ClearTasks();

            switch (Status.State)
            {
                case ZombieState.Idle:
                    Wander();
                    break;

                case ZombieState.Investigating:
                case ZombieState.Searching:
                    _lastNavMs = nowMs;
                    _hasLastNavTask = true;
                    _lastNavTarget = Status.LastKnownTargetPosition;
                    FollowPosition(Status.LastKnownTargetPosition, _aiConfig.WalkSpeed);
                    break;

                case ZombieState.Chasing:
                    {
                        var chasePos = target != null && target.Exists()
                            ? ToWorld(target.Position)
                            : Status.LastKnownTargetPosition;
                        _lastChaseTaskMs = nowMs;
                        _hasLastChaseTask = true;
                        _lastChaseOrderTarget = chasePos;
                        Status.LastProgressPosition = Status.Position;
                        Status.LastProgressMs = nowMs;
                        Status.IsOrbiting = false;
                        Status.HeightStuckSinceMs = 0;
                        FollowTarget(target, _aiConfig.ChaseSpeed);
                        break;
                    }

                case ZombieState.Attacking:
                    FocusCombat(target);
                    break;
            }
        }

        private void ApplyDeath()
        {
            if (_appliedTaskState == ZombieState.Dead)
            {
                return;
            }

            _appliedTaskState = ZombieState.Dead;

            try
            {
                ClearTasks();
                // Ragdoll de longa duração para o zumbi ficar no chão como um
                // ped morto natural, até ser despawnado pelo sistema. 4000 ms
                // era insuficiente e deixava o cadáver "em pé" ou estranho.
                Ped.Ragdoll(600000, RagdollType.Relax);
                TryPlayDeathMoan();
            }
            catch (Exception ex)
            {
                _logger.Debug("Ragdoll failed for zombie {0}: {1}", Status.Id, ex.Message);
            }
        }

        /// <summary>
        /// Takes the last attack victim so the manager can react (bite-to-turn)
        /// exactly once per swing. Returns null when no swing landed.
        /// </summary>
        public Ped ConsumeAttackTarget()
        {
            var victim = AttackPerformed ? LastAttackTarget : null;
            AttackPerformed = false;
            LastAttackTarget = null;
            return victim;
        }

        private void PerformAttack(ZombieAI ai, Ped target, long nowMs, double roll)
        {
            try
            {
                ClearTasks();

                if (!IsInReach(target))
                {
                    _logger.Debug("Attack whiffed for zombie {0}.", Status.Id);
                    ai.CompleteAttack(Status, nowMs);
                    return;
                }

                if (TryJumpAttack(target, roll, nowMs))
                {
                    ai.CompleteAttack(Status, nowMs);
                    return;
                }

                PlayAttackAnimation(nowMs);

                if (target != null && target.Exists())
                {
                    bool grab = GrabChance > 0 && roll < GrabChance;
                    float vehicleScale = TargetInVehicle(target) ? VehicleDamageScale : 1f;
                    int damage = Math.Max(1, (int)Math.Round(AttackDamage * (grab ? 0.5 : 1.0) * Status.DamageDealtScale * vehicleScale));
                    Function.Call(Hash.APPLY_DAMAGE_TO_PED, target, damage, true, true);
                    LastAttackTarget = target;
                    AttackPerformed = true;
                    TryPlayAttackImpact();
                    try
                    {
                        var player = GamePlayer.TryGetPed();
                        GrabbedPlayer = grab && player != null && target.Handle == player.Handle;
                    }
                    catch { GrabbedPlayer = false; }
                }

                // Never attack again until the FSM allows it. The combat task
                // stays applied (no state reset): re-issuing it every swing
                // cuts the animation and thrashes the task queue.
                ai.CompleteAttack(Status, nowMs);
            }
            catch (Exception ex)
            {
                _logger.Warning("Attack failed for zombie {0}: {1}", Status.Id, ex.Message);
                ai.CompleteAttack(Status, nowMs);
            }
        }

        private void TryPlayAttackImpact()
        {
            if (string.IsNullOrWhiteSpace(AttackImpactSound)) return;
            if (ZombieAudioPolicy.IsRecentSound(AttackImpactSound, _recentSoundIds, MaxRecentSoundIds)) return;
            try
            {
                Function.Call(
                    Hash.PLAY_SOUND_FROM_ENTITY,
                    -1,
                    AttackImpactSound,
                    Ped,
                    0,
                    0,
                    0);
                RegisterPlayedSound(AttackImpactSound);
            }
            catch (Exception ex)
            {
                _logger.Debug("Attack impact sound failed for zombie {0}: {1}", Status.Id, ex.Message);
            }
        }

        private void TryPlayDeathMoan()
        {
            if (string.IsNullOrWhiteSpace(DeathMoanSound)) return;
            if (ZombieAudioPolicy.IsRecentSound(DeathMoanSound, _recentSoundIds, MaxRecentSoundIds)) return;
            try
            {
                Function.Call(
                    Hash.PLAY_SOUND_FROM_ENTITY,
                    -1,
                    DeathMoanSound,
                    Ped,
                    0,
                    0,
                    0);
                RegisterPlayedSound(DeathMoanSound);
            }
            catch (Exception ex)
            {
                _logger.Debug("Death moan sound failed for zombie {0}: {1}", Status.Id, ex.Message);
            }
        }

        /// <summary>
        /// Plays an occasional idle moan when the zombie is not chasing or
        /// attacking. Helps break the silence of a horde.
        /// </summary>
        public bool TryPlayIdleMoan(long nowMs)
        {
            if (IdleMoanChance <= 0) return false;
            if (Status.State == ZombieState.Chasing || Status.State == ZombieState.Attacking) return false;
            if (Status.State == ZombieState.Dead) return false;
            if (Core.GameClock.ElapsedMs(nowMs, _lastIdleMoanMs) < IdleMoanIntervalMs) return false;
            if (_random.NextDouble() > IdleMoanChance) return false;

            var sound = !string.IsNullOrWhiteSpace(ScreamSpeech) ? ScreamSpeech : "PAIN_LOW";
            if (ZombieAudioPolicy.IsRecentSound(sound, _recentSoundIds, MaxRecentSoundIds)) return false;

            _lastIdleMoanMs = nowMs;
            try
            {
                Function.Call(
                    Hash.PLAY_PED_AMBIENT_SPEECH_NATIVE,
                    Ped,
                    sound,
                    "SPEECH_PARAMS_FORCE_NORMAL",
                    0);
                RegisterPlayedSound(sound);
                return true;
            }
            catch (Exception ex)
            {
                _logger.Debug("Idle moan failed for zombie {0}: {1}", Status.Id, ex.Message);
                return false;
            }
        }

        /// <summary>Deals quarter damage through closed car doors.</summary>
        private const float VehicleDamageScale = 0.25f;

        private static bool TargetInVehicle(Ped target)
        {
            try { return target != null && target.Exists() && target.IsInVehicle(); }
            catch { return false; }
        }

        private bool IsInReach(Ped target)
        {
            try
            {
                if (target == null || !target.Exists() || Ped == null || !Ped.Exists()) return false;
                if (Ped.Position.DistanceTo(target.Position) > AttackRange) return false;
                return ZombieLos.HasClearSight(Ped, target);
            }
            catch { return false; }
        }

        private bool TryJumpAttack(Ped target, double roll, long nowMs)
        {
            if (JumpAttackChance <= 0 || roll >= JumpAttackChance || Status.Tackled)
            {
                return false;
            }

            if (target == null || !target.Exists() || target.IsDead)
            {
                return false;
            }

            try
            {
                PlayAttackAnimation(nowMs);
                Ped.Task.Jump();
                target.Ragdoll(2000, RagdollType.Relax);
                float jumpVehicleScale = TargetInVehicle(target) ? VehicleDamageScale : 1f;
                int damage = Math.Max(1, (int)Math.Round(AttackDamage * 0.25 * Status.DamageDealtScale * jumpVehicleScale));
                Function.Call(Hash.APPLY_DAMAGE_TO_PED, target, damage, true, true);
                LastAttackTarget = target;
                AttackPerformed = true;
                Status.Tackled = true;
                return true;
            }
            catch (Exception ex)
            {
                _logger.Debug("Jump attack failed for zombie {0}: {1}", Status.Id, ex.Message);
                return false;
            }
        }

        private void PlayFeedAnim(long nowMs)
        {
            if (_feeding)
            {
                return;
            }

            _feeding = true;

            try
            {
                ClearTasks();

                if (!ZombieAnimationDictionaryCache.EnsureLoaded(FeedAnimDict, nowMs))
                {
                    _feeding = false;
                    return;
                }

                Function.Call(
                    Hash.TASK_PLAY_ANIM,
                    Ped,
                    FeedAnimDict,
                    FeedAnimName,
                    2.0f,
                    -2.0f,
                    -1,
                    1,
                    0f,
                    false,
                    false,
                    false);
            }
            catch (Exception ex)
            {
                _logger.Debug("Feed anim failed for zombie {0}: {1}", Status.Id, ex.Message);
                _feeding = false;
            }
        }

        /// <summary>
        /// Cuts ambient dialogue lines (greetings/comments) so zombies only
        /// scream, roar or groan. Short cries slip through between passes;
        /// pain audio, hunt cries and third-party walker sounds are kept.
        /// </summary>
        private void MaybeMuteSpeech(long nowMs)
        {
            // Be conservative with STOP_PED_SPEAKING so third-party audio
            // mods (e.g. WalkersSounds) are not silenced inadvertently. Only
            // mute when audio is explicitly disabled for this zombie or the
            // global audio flag is off.
            bool shouldMute = !AudioEnabled || MuteSpeech;
            if (!shouldMute) return;
            if (_hasSpeechResumeWindow)
            {
                if (Core.GameClock.ElapsedMs(nowMs, _speechResumeUntilMs) < 0) return;
                _hasSpeechResumeWindow = false;
                _hasMutedSpeech = false;
            }
            long muteIntervalMs = SpeechMuteMs > 0 ? SpeechMuteMs : 1500;
            if (_hasMutedSpeech && Core.GameClock.ElapsedMs(nowMs, _lastSpeechMuteMs) < muteIntervalMs) return;
            _lastSpeechMuteMs = nowMs;
            _hasMutedSpeech = true;
            try
            {
                var ped = Ped;
                if (ped == null || !ped.Exists() || ped.IsDead) return;
                Function.Call(Hash.STOP_PED_SPEAKING, ped, true);
            }
            catch (Exception ex)
            {
                _logger.Debug("Speech mute failed for zombie {0}: {1}", Status.Id, ex.Message);
            }
        }

        public bool CanPlayHuntAudio(long nowMs)
        {
            return AudioEnabled
                && PlayAudio
                && Status.State == ZombieState.Chasing
                && IsValid
                && ZombieAudioPolicy.CanPlay(nowMs, _lastAudioMs, _hasPlayedHuntAudio, 5000);
        }

        public bool TryPlayHuntAudio(long nowMs)
        {
            if (!CanPlayHuntAudio(nowMs)) return false;

            // Hunt audio uses PAIN; avoid repeating the same sound back-to-back.
            const string huntSoundId = "PAIN";
            if (ZombieAudioPolicy.IsRecentSound(huntSoundId, _recentSoundIds, MaxRecentSoundIds)) return false;

            try
            {
                Function.Call(Hash.PLAY_PAIN, Ped, 8, 0, 0);
                Function.Call(Hash.PLAY_FACIAL_ANIM, Ped, "burning_1", "facials@gen_male@base");
                _lastAudioMs = nowMs;
                _hasPlayedHuntAudio = true;
                RegisterPlayedSound(huntSoundId);
                return true;
            }
            catch (Exception ex)
            {
                _logger.Debug("Hunt audio failed for zombie {0}: {1}", Status.Id, ex.Message);
                return false;
            }
        }

        /// <summary>
        /// Records a played sound ID so the same sound is not repeated
        /// back-to-back. Keeps a small ring buffer; oldest entries drop off
        /// when <see cref="MaxRecentSoundIds"/> is exceeded.
        /// </summary>
        private void RegisterPlayedSound(string soundId)
        {
            if (string.IsNullOrEmpty(soundId)) return;
            if (_lastPlayedSoundId == soundId) return;
            _recentSoundIds.Add(soundId);
            while (_recentSoundIds.Count > MaxRecentSoundIds)
                _recentSoundIds.RemoveAt(0);
            _lastPlayedSoundId = soundId;
        }

        public bool TryPlayScreamAudio(long nowMs)
        {
            if (!AudioEnabled || !PlayAudio || !IsValid || Ped.IsDead
                || string.IsNullOrWhiteSpace(ScreamSpeech))
            {
                return false;
            }

            // Avoid repeating the same scream ID back-to-back.
            if (ZombieAudioPolicy.IsRecentSound(ScreamSpeech, _recentSoundIds, MaxRecentSoundIds)) return false;

            try
            {
                if (MuteSpeech)
                {
                    Function.Call(Hash.STOP_PED_SPEAKING, Ped, false);
                    _speechResumeUntilMs = nowMs + 2000;
                    _hasSpeechResumeWindow = true;
                }

                Function.Call(
                    Hash.PLAY_PED_AMBIENT_SPEECH_NATIVE,
                    Ped,
                    ScreamSpeech,
                    string.IsNullOrWhiteSpace(ScreamSpeechParam)
                        ? "SPEECH_PARAMS_FORCE_SHOUTED"
                        : ScreamSpeechParam,
                    0);
                Function.Call(Hash.PLAY_FACIAL_ANIM, Ped, "burning_1", "facials@gen_male@base");
                RegisterPlayedSound(ScreamSpeech);
                return true;
            }
            catch (Exception ex)
            {
                _logger.Debug("Scream audio failed for zombie {0}: {1}", Status.Id, ex.Message);
                return false;
            }
        }

        private void UpdateStuckTracking(long nowMs)
        {
            if (StuckOrbitPolicy.ShouldMarkStuck(
                    Status.LastProgressPosition,
                    Status.Position,
                    Status.LastProgressMs,
                    nowMs,
                    _aiConfig.StuckDistance,
                    _aiConfig.StuckTimeMs))
            {
                StartOrbit(nowMs);
                return;
            }

            if (Status.LastProgressPosition.DistanceTo(Status.Position) >= _aiConfig.StuckDistance)
            {
                Status.LastProgressPosition = Status.Position;
                Status.LastProgressMs = nowMs;
            }
        }

        private void StartOrbit(long nowMs)
        {
            Status.IsOrbiting = true;
            Status.OrbitAnchor = Status.Position;
            Status.OrbitStartedMs = nowMs;
            Status.OrbitDirection = Status.Id % 2 == 0 ? 1 : -1;
            Status.OrbitNextSwitchMs = nowMs;
            Status.LastProgressPosition = Status.Position;
            Status.LastProgressMs = nowMs;
            try { ClearTasks(); } catch { }
        }

        private void OrbitTick(Ped target, long nowMs)
        {
            // Exit when actually displaced from the stuck anchor (not per-tick
            // jitter: progress resets every tick, so it can never accumulate).
            if (Status.OrbitAnchor.DistanceTo(Status.Position) >= _aiConfig.StuckDistance * 4f)
            {
                Status.IsOrbiting = false;
                Status.LastProgressPosition = Status.Position;
                Status.LastProgressMs = nowMs;
                _hasLastChaseTask = false;
                RetaskChase(target, nowMs);
                return;
            }

            Status.LastProgressPosition = Status.Position;
            Status.LastProgressMs = nowMs;

            if (Core.GameClock.ElapsedMs(nowMs, Status.OrbitNextSwitchMs) >= 0)
            {
                Status.OrbitDirection = -Status.OrbitDirection;
                Status.OrbitNextSwitchMs = nowMs + _aiConfig.OrbitSwitchMs;
                OrbitMove(target);
            }
        }

        private void OrbitMove(Ped target)
        {
            var targetPos = target != null && target.Exists()
                ? ToWorld(target.Position)
                : Status.LastKnownTargetPosition;
            var point = StuckOrbitPolicy.OrbitPoint(Status.OrbitAnchor, targetPos, Status.OrbitDirection, _aiConfig.OrbitRadius);
            try
            {
                Function.Call(
                    Hash.TASK_GO_STRAIGHT_TO_COORD,
                    Ped,
                    point.X,
                    point.Y,
                    point.Z,
                    _aiConfig.WalkSpeed,
                    _aiConfig.OrbitSwitchMs,
                    0f,
                    0.5f);
            }
            catch (Exception ex)
            {
                _logger.Debug("Orbit move failed for zombie {0}: {1}", Status.Id, ex.Message);
            }
        }

        private void RetaskChase(Ped target, long nowMs)
        {
            var targetPos = target != null && target.Exists()
                ? ToWorld(target.Position)
                : Status.LastKnownTargetPosition;

            var moved = targetPos.DistanceTo(_lastChaseOrderTarget);
            if (ChaseRetaskPolicy.ShouldRetask(
                    nowMs,
                    _lastChaseTaskMs,
                    _hasLastChaseTask,
                    moved,
                    _aiConfig.ChaseRetaskDistance,
                    _aiConfig.ChaseRetaskIntervalMs))
            {
                _lastChaseTaskMs = nowMs;
                _hasLastChaseTask = true;
                _lastChaseOrderTarget = targetPos;
                FollowTarget(target, _aiConfig.ChaseSpeed);
            }
        }

        private void FocusCombat(Ped target)
        {
            if (target == null || !target.Exists())
            {
                StandStill();
                return;
            }

            try
            {
                ClearTasks();
                Function.Call(Hash.TASK_COMBAT_PED, Ped, target, 0, 16);
            }
            catch (Exception ex)
            {
                _logger.Debug("Combat task failed for zombie {0}: {1}", Status.Id, ex.Message);
                StandStill();
            }
        }

        private void PlayAttackAnimation(long nowMs)
        {
            var dict = string.IsNullOrWhiteSpace(AttackAnimDict) ? "melee@unarmed@streamed_core" : AttackAnimDict;
            var anim = string.IsNullOrWhiteSpace(AttackAnimName) ? "heavy_punch_a" : AttackAnimName;

            if (TryPlayAnim(dict, anim, nowMs)) return;
            TryPlayAnim("melee@unarmed@streamed_core", "heavy_punch_a", nowMs);
        }

        private bool TryPlayAnim(string dict, string anim, long nowMs)
        {
            try
            {
                if (!ZombieAnimationDictionaryCache.EnsureLoaded(dict, nowMs))
                {
                    return false;
                }

                Function.Call(
                    Hash.TASK_PLAY_ANIM,
                    Ped,
                    dict,
                    anim,
                    8.0f,
                    -8.0f,
                    1000,
                    16,
                    0f,
                    false,
                    false,
                    false);
                return true;
            }
            catch { return false; }
        }

        private void StandStill()
        {
            Function.Call(Hash.TASK_STAND_STILL, Ped, -1);
        }

        private void Wander()
        {
            Ped.Task.WanderAround();
        }

        private void FollowPosition(WorldPosition to, float speed)
        {
            Function.Call(
                Hash.TASK_FOLLOW_NAV_MESH_TO_COORD,
                Ped,
                to.X,
                to.Y,
                to.Z,
                speed,
                -1,
                0.5f,
                false,
                0.5f);
        }

        private void FollowTarget(Ped target, float speed)
        {
            if (target == null || !target.Exists())
            {
                return;
            }

            // Corpses are shambled to, never sprinted at.
            float useSpeed = speed;
            try { if (target.IsDead) useSpeed = _aiConfig.WalkSpeed; } catch { }
            var p = target.Position;
            Function.Call(
                Hash.TASK_FOLLOW_NAV_MESH_TO_COORD,
                Ped,
                p.X,
                p.Y,
                p.Z,
                useSpeed,
                -1,
                0.8f,
                false,
                0.5f);
        }

        private void ClearTasks()
        {
            Function.Call(Hash.CLEAR_PED_TASKS_IMMEDIATELY, Ped);
        }

        private static WorldPosition ToWorld(Vector3 v)
        {
            return new WorldPosition(v.X, v.Y, v.Z);
        }

        /// <summary>Removes the ped from the world and resets its clip set.</summary>
        public void Delete()
        {
            if (Ped == null || !Ped.Exists())
            {
                return;
            }

            try
            {
                if (!string.IsNullOrEmpty(MovementClipSet))
                {
                    Function.Call(Hash.RESET_PED_MOVEMENT_CLIPSET, Ped, 0f);
                }

                Ped.Delete();
            }
            catch (Exception ex)
            {
                _logger.Warning("Failed to delete zombie {0}: {1}", Status.Id, ex.Message);
            }
            finally
            {
                Ped = null;
            }
        }
    }
}