using System;
using Extinction.Core;
using GTA;
using GTA.Math;
using GTA.Native;

namespace Extinction.Survivors
{
    public sealed class SurvivorEntity
    {
        private readonly Logger _logger;
        private readonly SurvivorAIConfig _aiConfig;
        private SurvivorState _appliedTaskState = (SurvivorState)(-1);
        private long _lastFollowTaskMs;
        private WorldPosition _lastFollowTarget;

        public Ped Ped { get; private set; }

        public SurvivorStatus Status { get; private set; }

        public int OriginalPedHandle { get; }

        public SurvivorEntity(Ped ped, SurvivorStatus status, SurvivorAIConfig aiConfig, Logger logger)
        {
            Ped = ped;
            Status = status;
            _aiConfig = aiConfig;
            _logger = logger;
            try { OriginalPedHandle = ped != null && ped.Exists() ? ped.Handle : -1; }
            catch { OriginalPedHandle = -1; }
        }

        public bool IsValid => Ped != null && Ped.Exists();

        public WorldPosition Position
        {
            get
            {
                var p = Ped.Position;
                return new WorldPosition(p.X, p.Y, p.Z);
            }
        }

        public void SyncFromGame(long nowMs)
        {
            var p = Ped.Position;
            Status.Position = new WorldPosition(p.X, p.Y, p.Z);
            try
            {
                int hp = Ped.Health;
                int maxHp = Math.Max(1, (int)Status.MaxHealth);
                Status.MaxHealth = maxHp;
                Status.Health = Math.Max(0, Math.Min(hp, maxHp));
            }
            catch { Status.Health = Ped.Health; }
            Status.LastUpdateMs = nowMs;
        }

        public void ApplyState(SurvivorAI ai, Ped leader, Ped threat, long nowMs)
        {
            if (Status.State == SurvivorState.Dead)
            {
                return;
            }

            if (Status.State == SurvivorState.Combat)
            {
                if (Status.AttackRequested)
                {
                    ai.CompleteAttack(Status, nowMs);
                }
            }

            if (_appliedTaskState == Status.State)
            {
                if (Status.State == SurvivorState.Follow)
                {
                    RetaskFollow(leader, nowMs);
                }

                return;
            }

            _appliedTaskState = Status.State;
            ClearTasks();

            switch (Status.State)
            {
                case SurvivorState.Idle:
                    Wander();
                    break;

                case SurvivorState.Follow:
                    _lastFollowTaskMs = nowMs;
                    _lastFollowTarget = leader != null && leader.Exists() ? ToWorld(leader.Position) : Status.Position;
                    FollowLeader(leader);
                    break;

                case SurvivorState.Guard:
                    GoToGuardPoint();
                    break;

                case SurvivorState.Patrol:
                    GoToWaypoint();
                    break;

                case SurvivorState.Hold:
                    StandStill();
                    break;

                case SurvivorState.Combat:
                    FocusCombat(threat);
                    break;

                case SurvivorState.Flee:
                    FleeFrom(threat);
                    break;
            }
        }

        private void RetaskFollow(Ped leader, long nowMs)
        {
            if (leader == null || !leader.Exists()) return;
            var targetPos = ToWorld(leader.Position);
            float moved = targetPos.DistanceTo(_lastFollowTarget);
            if (Core.GameClock.ElapsedMs(nowMs, _lastFollowTaskMs) < 1500 && moved < 3f) return;
            _lastFollowTaskMs = nowMs;
            _lastFollowTarget = targetPos;
            FollowLeader(leader);
        }

        private void FollowLeader(Ped leader)
        {
            if (leader == null || !leader.Exists())
            {
                StandStill();
                return;
            }

            var p = leader.Position;
            try
            {
                Function.Call(
                    Hash.TASK_FOLLOW_NAV_MESH_TO_COORD,
                    Ped,
                    p.X,
                    p.Y,
                    p.Z,
                    _aiConfig.RunSpeed,
                    -1,
                    _aiConfig.FollowRange,
                    false,
                    0.5f);
            }
            catch (Exception ex) { _logger.Debug("Follow task failed for survivor {0}: {1}", Status.Id, ex.Message); }
        }

        private void GoToGuardPoint()
        {
            var g = Status.GuardPoint;
            if (Status.Position.DistanceTo(g) < _aiConfig.GuardRange)
            {
                StandStill();
                return;
            }

            try
            {
                Function.Call(
                    Hash.TASK_FOLLOW_NAV_MESH_TO_COORD,
                    Ped,
                    g.X,
                    g.Y,
                    g.Z,
                    _aiConfig.WalkSpeed,
                    -1,
                    0.5f,
                    false,
                    0.5f);
            }
            catch (Exception ex) { _logger.Debug("Guard task failed for survivor {0}: {1}", Status.Id, ex.Message); }
        }

        /// <summary>Re-issues the walk task to the current patrol waypoint.</summary>
        public void RetaskPatrol()
        {
            GoToWaypoint();
        }

        private void GoToWaypoint()
        {
            var w = Status.PatrolWaypoint;
            if (Status.Position.DistanceTo(w) < _aiConfig.PatrolArriveRadius)
            {
                StandStill();
                return;
            }

            try
            {
                Function.Call(
                    Hash.TASK_FOLLOW_NAV_MESH_TO_COORD,
                    Ped,
                    w.X,
                    w.Y,
                    w.Z,
                    _aiConfig.WalkSpeed,
                    -1,
                    0.5f,
                    false,
                    0.5f);
            }
            catch (Exception ex) { _logger.Debug("Patrol task failed for survivor {0}: {1}", Status.Id, ex.Message); }
        }

        private void FocusCombat(Ped threat)
        {
            if (threat == null || !threat.Exists())
            {
                StandStill();
                return;
            }

            try
            {
                ClearTasks();
                EquipWeapon();
                Function.Call(Hash.TASK_COMBAT_PED, Ped, threat, 0, 16);
            }
            catch (Exception ex)
            {
                _logger.Debug("Combat task failed for survivor {0}: {1}", Status.Id, ex.Message);
                StandStill();
            }
        }

        private void EquipWeapon()
        {
            try
            {
                var name = Status.WeaponName;
                if (string.IsNullOrEmpty(name)) return;
                if (!System.Enum.TryParse<WeaponHash>(name, true, out var hash))
                {
                    if (!uint.TryParse(name, out var raw)) return;
                    hash = (WeaponHash)raw;
                }
                Function.Call(Hash.SET_CURRENT_PED_WEAPON, Ped, (uint)hash, true);
            }
            catch (Exception ex) { _logger.Debug("Equip failed for survivor {0}: {1}", Status.Id, ex.Message); }
        }

        private void FleeFrom(Ped threat)
        {
            if (threat == null || !threat.Exists())
            {
                Wander();
                return;
            }

            try
            {
                ClearTasks();
                Function.Call(Hash.TASK_SMART_FLEE_PED, Ped, threat, 40f, 10000, false, false);
            }
            catch (Exception ex)
            {
                _logger.Debug("Flee task failed for survivor {0}: {1}", Status.Id, ex.Message);
                Wander();
            }
        }

        private void Wander()
        {
            try { Ped.Task.WanderAround(); } catch { }
        }

        private void StandStill()
        {
            try { Function.Call(Hash.TASK_STAND_STILL, Ped, -1); } catch { }
        }

        private void ClearTasks()
        {
            try { Function.Call(Hash.CLEAR_PED_TASKS_IMMEDIATELY, Ped); } catch { }
        }

        private static WorldPosition ToWorld(Vector3 v)
        {
            return new WorldPosition(v.X, v.Y, v.Z);
        }

        public void Delete()
        {
            if (Ped == null || !Ped.Exists())
            {
                return;
            }

            try { Ped.Delete(); }
            catch (Exception ex) { _logger.Warning("Failed to delete survivor {0}: {1}", Status.Id, ex.Message); }
            finally { Ped = null; }
        }
    }
}
