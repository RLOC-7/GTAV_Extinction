using Extinction.Core;

namespace Extinction.Zombies
{
    /// <summary>
    /// Pure finite-state machine for zombie behavior. It takes a
    /// <see cref="ZombieStatus"/> and a <see cref="ZombiePerception"/> and only
    /// mutates state data; the game adapter translates the resulting state into
    /// GTA tasks. All timings use an externally supplied game clock so the
    /// machine is deterministic and unit-testable.
    /// </summary>
    public sealed class ZombieAI
    {
        private readonly ZombieAIConfig _config;
        private long _stateEnteredAtMs;
        private long _lastAttackMs;
        private bool _hasCompletedAttack;
        private int _memoryIndex; // index into LastKnownTargetPositions for round-robin investigation

        /// <summary>Initializes the state machine with the given tuning.</summary>
        public ZombieAI(ZombieAIConfig config)
        {
            _config = config;
        }

        /// <summary>
        /// Advances the zombie's state given what it perceived this tick.
        /// </summary>
        public void Update(ZombieStatus zombie, ZombiePerception perception, long nowMs)
        {
            if (zombie == null)
            {
                return;
            }

            if (zombie.State == ZombieState.Dead)
            {
                return;
            }

            zombie.LastUpdateMs = nowMs;

            if (zombie.Health <= 0f)
            {
                Enter(zombie, ZombieState.Dead, nowMs);
                zombie.DeathTimeMs = nowMs;
                zombie.AttackRequested = false;
                return;
            }

            switch (zombie.State)
            {
                case ZombieState.Idle:
                    UpdateIdle(zombie, perception, nowMs);
                    break;

                case ZombieState.Investigating:
                    UpdateInvestigating(zombie, perception, nowMs);
                    break;

                case ZombieState.Chasing:
                    UpdateChasing(zombie, perception, nowMs);
                    break;

                case ZombieState.Attacking:
                    UpdateAttacking(zombie, perception, nowMs);
                    break;

                case ZombieState.Searching:
                    UpdateSearching(zombie, perception, nowMs);
                    break;
            }
        }

        /// <summary>
        /// Acknowledges that the adapter performed the requested attack swing,
        /// starting the cooldown period.
        /// </summary>
        public void CompleteAttack(ZombieStatus zombie, long nowMs)
        {
            zombie.AttackRequested = false;
            _lastAttackMs = nowMs;
            _hasCompletedAttack = true;
        }

        private void UpdateIdle(ZombieStatus zombie, ZombiePerception perception, long nowMs)
        {
            if (perception != null && perception.HasTarget && perception.CanSeeTarget)
            {
                RememberPosition(zombie, perception.TargetPosition);
                zombie.LastKnownTargetPosition = perception.TargetPosition;
                zombie.TargetWasSneaking = perception.TargetSneaking;
                Enter(zombie, ZombieState.Chasing, nowMs);
                return;
            }

            if (perception != null && perception.HeardNoise)
            {
                zombie.LastKnownTargetPosition = perception.NoisePosition;
                RememberPosition(zombie, perception.NoisePosition);
                zombie.TargetWasSneaking = perception.TargetSneaking;
                Enter(zombie, ZombieState.Investigating, nowMs);
                return;
            }
        }

        private void UpdateInvestigating(ZombieStatus zombie, ZombiePerception perception, long nowMs)
        {
            if (perception != null && perception.HasTarget && perception.CanSeeTarget)
            {
                RememberPosition(zombie, perception.TargetPosition);
                zombie.LastKnownTargetPosition = perception.TargetPosition;
                zombie.TargetWasSneaking = perception.TargetSneaking;
                Enter(zombie, ZombieState.Chasing, nowMs);
                return;
            }

            // A new noise while investigating redirects attention to it.
            if (perception != null && perception.HeardNoise)
            {
                RememberPosition(zombie, perception.NoisePosition);
                zombie.LastKnownTargetPosition = perception.NoisePosition;
                zombie.TargetWasSneaking = perception.TargetSneaking;
                _stateEnteredAtMs = nowMs; // reset timeout for the new stimulus
                return;
            }

            // Investigate known positions round-robin, one per tick while no
            // fresh stimulus arrives. This makes the zombie check several
            // places instead of walking straight to one spot.
            if (zombie.LastKnownTargetPositions.Count > 0)
            {
                var next = zombie.LastKnownTargetPositions[_memoryIndex % zombie.LastKnownTargetPositions.Count];
                _memoryIndex++;
                zombie.LastKnownTargetPosition = next;
            }

            if (GameClock.ElapsedMs(nowMs, _stateEnteredAtMs) >= _config.InvestigateTimeoutMs * _config.HearingMultiplier)
            {
                Enter(zombie, ZombieState.Idle, nowMs);
                _memoryIndex = 0;
            }
        }

        private void UpdateChasing(ZombieStatus zombie, ZombiePerception perception, long nowMs)
        {
            if (perception == null || !perception.HasTarget || perception.TargetDistance > _config.LoseTargetDistance)
            {
                ClearOrbit(zombie);
                Enter(zombie, ZombieState.Searching, nowMs);
                return;
            }

            if (!perception.CanSeeTarget && GameClock.ElapsedMs(nowMs, zombie.LastSeenTargetMs) >= _config.LoseSightMs)
            {
                ClearOrbit(zombie);
                Enter(zombie, ZombieState.Searching, nowMs);
                return;
            }

            if (perception.TargetDistance <= _config.AttackRange)
            {
                ClearOrbit(zombie);
                Enter(zombie, ZombieState.Attacking, nowMs);
                return;
            }

            float dz = perception.TargetPosition.Z - zombie.Position.Z;
            if (System.Math.Abs(dz) >= _config.HeightGiveUpZ)
            {
                if (!zombie.HasHeightStuckTimer)
                {
                    zombie.HeightStuckSinceMs = nowMs;
                    zombie.HasHeightStuckTimer = true;
                }
                else if (StuckOrbitPolicy.ShouldGiveUpHeight(
                    dz, zombie.HeightStuckSinceMs, nowMs, _config.HeightGiveUpZ, _config.HeightGiveUpMs, true))
                {
                    ClearOrbit(zombie);
                    Enter(zombie, ZombieState.Searching, nowMs);
                    return;
                }
            }
            else
            {
                zombie.HeightStuckSinceMs = 0;
                zombie.HasHeightStuckTimer = false;
            }

            if (zombie.IsOrbiting && GameClock.ElapsedMs(nowMs, zombie.OrbitStartedMs) >= _config.OrbitTimeoutMs)
            {
                ClearOrbit(zombie);
                Enter(zombie, ZombieState.Searching, nowMs);
                return;
            }

            RememberPosition(zombie, perception.TargetPosition);
            zombie.LastKnownTargetPosition = perception.TargetPosition;
        }

        private static void ClearOrbit(ZombieStatus zombie)
        {
            zombie.IsOrbiting = false;
            zombie.HeightStuckSinceMs = 0;
            zombie.HasHeightStuckTimer = false;
        }

        private void UpdateAttacking(ZombieStatus zombie, ZombiePerception perception, long nowMs)
        {
            if (perception == null || !perception.HasTarget || perception.TargetDistance > _config.LoseTargetDistance)
            {
                Enter(zombie, ZombieState.Searching, nowMs);
                return;
            }

            if (!perception.CanSeeTarget && GameClock.ElapsedMs(nowMs, zombie.LastSeenTargetMs) >= _config.LoseSightMs)
            {
                Enter(zombie, ZombieState.Searching, nowMs);
                return;
            }

            if (perception.TargetDistance > _config.AttackRange)
            {
                Enter(zombie, ZombieState.Chasing, nowMs);
                return;
            }

            // Same roof/bridge give-up as chasing: no flapping at the
            // boundary when the target is vertically unreachable.
            float dz = perception.TargetPosition.Z - zombie.Position.Z;
            if (System.Math.Abs(dz) >= _config.HeightGiveUpZ)
            {
                if (!zombie.HasHeightStuckTimer)
                {
                    zombie.HeightStuckSinceMs = nowMs;
                    zombie.HasHeightStuckTimer = true;
                }
                else if (StuckOrbitPolicy.ShouldGiveUpHeight(
                    dz, zombie.HeightStuckSinceMs, nowMs, _config.HeightGiveUpZ, _config.HeightGiveUpMs, true))
                {
                    ClearOrbit(zombie);
                    Enter(zombie, ZombieState.Searching, nowMs);
                    return;
                }
            }
            else
            {
                zombie.HeightStuckSinceMs = 0;
                zombie.HasHeightStuckTimer = false;
            }

            if (!_hasCompletedAttack || GameClock.ElapsedMs(nowMs, _lastAttackMs) >= _config.AttackCooldownMs)
            {
                zombie.AttackRequested = true;
            }
        }

        private void UpdateSearching(ZombieStatus zombie, ZombiePerception perception, long nowMs)
        {
            if (perception != null && perception.HasTarget && perception.CanSeeTarget)
            {
                RememberPosition(zombie, perception.TargetPosition);
                zombie.LastKnownTargetPosition = perception.TargetPosition;
                zombie.TargetWasSneaking = perception.TargetSneaking;
                Enter(zombie, ZombieState.Chasing, nowMs);
                return;
            }

            // While searching, keep visiting remembered positions round-robin
            // so the zombie doesn't just stand at one spot.
            if (zombie.LastKnownTargetPositions.Count > 0)
            {
                var next = zombie.LastKnownTargetPositions[_memoryIndex % zombie.LastKnownTargetPositions.Count];
                _memoryIndex++;
                zombie.LastKnownTargetPosition = next;
            }

            if (GameClock.ElapsedMs(nowMs, _stateEnteredAtMs) >= _config.SearchTimeoutMs * _config.HearingMultiplier)
            {
                Enter(zombie, ZombieState.Idle, nowMs);
                _memoryIndex = 0;
            }
        }

        private void RememberPosition(ZombieStatus zombie, WorldPosition position)
        {
            // Avoid duplicate consecutive positions.
            if (zombie.LastKnownTargetPositions.Count > 0 && zombie.LastKnownTargetPositions[0].Equals(position)) return;
            zombie.LastKnownTargetPositions.Insert(0, position);
            while (zombie.LastKnownTargetPositions.Count > _config.MemorySize)
                zombie.LastKnownTargetPositions.RemoveAt(zombie.LastKnownTargetPositions.Count - 1);
        }

        private void Enter(ZombieStatus zombie, ZombieState state, long nowMs)
        {
            if (zombie.State == state)
            {
                return;
            }

            zombie.State = state;
            zombie.AttackRequested = false;

            if (state == ZombieState.Dead)
            {
                return;
            }

            _stateEnteredAtMs = nowMs;
        }
    }
}
