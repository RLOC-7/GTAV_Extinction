using System;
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
        private const string AttackAnimDict = "melee@unarmed@streamed_core";
        private const string AttackAnimName = "heavy_punch_a";

        private readonly Logger _logger;
        private readonly ZombieAIConfig _aiConfig;
        private ZombieState _appliedTaskState = (ZombieState)(-1);
        private float _lastHealth;

        /// <summary>The wrapped game ped, when valid.</summary>
        public Ped Ped { get; private set; }

        /// <summary>Pure status used by the state machine.</summary>
        public ZombieStatus Status { get; private set; }

        /// <summary>Damage applied to the player per successful attack swing.</summary>
        public int AttackDamage { get; set; }

        /// <summary>Movement clip set applied while alive, so it can be reset on cleanup.</summary>
        public string MovementClipSet { get; set; }

        /// <summary>Initializes the adapter for the given ped and backing status.</summary>
        public ZombieEntity(Ped ped, ZombieStatus status, ZombieAIConfig aiConfig, Logger logger)
        {
            Ped = ped;
            Status = status;
            _aiConfig = aiConfig;
            _logger = logger;
            _lastHealth = status.Health;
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
            if (Status.State == ZombieState.Dead)
            {
                ApplyDeath();
                return;
            }

            if (Status.State == ZombieState.Attacking && Status.AttackRequested)
            {
                PerformAttack(ai, target, nowMs);
                return;
            }

            if (_appliedTaskState == Status.State)
            {
                if (Status.State == ZombieState.Chasing)
                {
                    FollowTarget(target, _aiConfig.ChaseSpeed);
                }

                return;
            }

            _appliedTaskState = Status.State;
            ClearTasks();

            switch (Status.State)
            {
                case ZombieState.Idle:
                    StandStill();
                    break;

                case ZombieState.Investigating:
                case ZombieState.Searching:
                    FollowPosition(Status.LastKnownTargetPosition, _aiConfig.WalkSpeed);
                    break;

                case ZombieState.Chasing:
                    FollowTarget(target, _aiConfig.ChaseSpeed);
                    break;

                case ZombieState.Attacking:
                    StandStill();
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
                Ped.Ragdoll(4000, RagdollType.Relax);
            }
            catch (Exception ex)
            {
                _logger.Debug("Ragdoll failed for zombie {0}: {1}", Status.Id, ex.Message);
            }
        }

        private void PerformAttack(ZombieAI ai, Ped target, long nowMs)
        {
            try
            {
                ClearTasks();

                PlayAttackAnimation();

                if (target != null && target.Exists())
                {
                    Function.Call(Hash.APPLY_DAMAGE_TO_PED, target, AttackDamage, true, true);
                }

                // Never attack again until the FSM allows it.
                ai.CompleteAttack(Status, nowMs);

                // Force the next tick to re-apply the standing task.
                _appliedTaskState = (ZombieState)(-1);
            }
            catch (Exception ex)
            {
                _logger.Warning("Attack failed for zombie {0}: {1}", Status.Id, ex.Message);
                ai.CompleteAttack(Status, nowMs);
            }
        }

        private void PlayAttackAnimation()
        {
            Function.Call(Hash.REQUEST_ANIM_DICT, AttackAnimDict);
            if (!Function.Call<bool>(Hash.HAS_ANIM_DICT_LOADED, AttackAnimDict))
            {
                return;
            }

            Function.Call(
                Hash.TASK_PLAY_ANIM,
                Ped,
                AttackAnimDict,
                AttackAnimName,
                2.0f,
                -2.0f,
                -1,
                0,
                0f,
                false,
                false,
                false);
        }

        private void StandStill()
        {
            Function.Call(Hash.TASK_STAND_STILL, Ped, -1);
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

            var p = target.Position;
            Function.Call(
                Hash.TASK_FOLLOW_NAV_MESH_TO_COORD,
                Ped,
                p.X,
                p.Y,
                p.Z,
                speed,
                -1,
                0.8f,
                false,
                0.5f);
        }

        private void ClearTasks()
        {
            Function.Call(Hash.CLEAR_PED_TASKS_IMMEDIATELY, Ped);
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