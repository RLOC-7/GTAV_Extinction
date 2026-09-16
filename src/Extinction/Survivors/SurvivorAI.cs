namespace Extinction.Survivors
{
    public sealed class SurvivorAI
    {
        private readonly SurvivorAIConfig _config;
        private long _stateEnteredAtMs;
        private long _attackCooldownUntilMs;

        public SurvivorAI(SurvivorAIConfig config)
        {
            _config = config;
        }

        public void Update(SurvivorStatus survivor, SurvivorPerception perception, long nowMs)
        {
            if (survivor == null)
            {
                return;
            }

            if (survivor.State == SurvivorState.Dead)
            {
                return;
            }

            survivor.LastUpdateMs = nowMs;

            if (survivor.Health <= 0f)
            {
                Enter(survivor, SurvivorState.Dead, nowMs);
                survivor.DeathTimeMs = nowMs;
                survivor.AttackRequested = false;
                return;
            }

            switch (survivor.State)
            {
                case SurvivorState.Idle:
                    UpdateIdle(survivor, perception, nowMs);
                    break;

                case SurvivorState.Follow:
                    UpdateFollow(survivor, perception, nowMs);
                    break;

                case SurvivorState.Guard:
                    UpdateGuard(survivor, perception, nowMs);
                    break;

                case SurvivorState.Patrol:
                    UpdatePatrol(survivor, perception, nowMs);
                    break;

                case SurvivorState.Hold:
                    UpdateHold(survivor, perception, nowMs);
                    break;

                case SurvivorState.Combat:
                    UpdateCombat(survivor, perception, nowMs);
                    break;

                case SurvivorState.Flee:
                    UpdateFlee(survivor, perception, nowMs);
                    break;
            }
        }

        public void CompleteAttack(SurvivorStatus survivor, long nowMs)
        {
            survivor.AttackRequested = false;
            _attackCooldownUntilMs = nowMs + _config.AttackCooldownMs;
        }

        private void UpdateIdle(SurvivorStatus survivor, SurvivorPerception perception, long nowMs)
        {
            if (ShouldFlee(survivor, perception))
            {
                Enter(survivor, SurvivorState.Flee, nowMs);
                return;
            }

            if (perception != null && perception.HasThreat && perception.CanSeeThreat)
            {
                if (survivor.Faction == SurvivorFaction.Hostile)
                {
                    survivor.LastKnownThreat = perception.ThreatPosition;
                    Enter(survivor, SurvivorState.Combat, nowMs);
                    return;
                }

                if (perception.ThreatDistance <= _config.AttackRange * 3f)
                {
                    Enter(survivor, SurvivorState.Flee, nowMs);
                    return;
                }
            }

            if (survivor.IsFollower && perception != null && perception.HasLeader)
            {
                Enter(survivor, SurvivorState.Follow, nowMs);
            }
        }

        private void UpdateFollow(SurvivorStatus survivor, SurvivorPerception perception, long nowMs)
        {
            if (!survivor.IsFollower || perception == null || !perception.HasLeader)
            {
                Enter(survivor, SurvivorState.Idle, nowMs);
                return;
            }

            if (ShouldFlee(survivor, perception))
            {
                Enter(survivor, SurvivorState.Flee, nowMs);
                return;
            }

            if (perception.HasThreat && perception.CanSeeThreat && perception.ThreatDistance <= _config.LoseThreatDistance)
            {
                survivor.LastKnownThreat = perception.ThreatPosition;
                Enter(survivor, SurvivorState.Combat, nowMs);
            }
        }

        private void UpdateGuard(SurvivorStatus survivor, SurvivorPerception perception, long nowMs)
        {
            if (ShouldFlee(survivor, perception))
            {
                Enter(survivor, SurvivorState.Flee, nowMs);
                return;
            }

            if (perception != null && perception.HasThreat && perception.CanSeeThreat
                && perception.ThreatDistance <= _config.LoseThreatDistance)
            {
                if (survivor.Faction == SurvivorFaction.Hostile)
                {
                    survivor.LastKnownThreat = perception.ThreatPosition;
                    Enter(survivor, SurvivorState.Combat, nowMs);
                    return;
                }

                if (perception.ThreatDistance <= _config.AttackRange * 3f)
                {
                    Enter(survivor, SurvivorState.Flee, nowMs);
                    return;
                }
            }

            if (survivor.IsFollower && !survivor.HoldPosition && perception != null && perception.HasLeader)
            {
                Enter(survivor, SurvivorState.Follow, nowMs);
            }
        }

        private void UpdatePatrol(SurvivorStatus survivor, SurvivorPerception perception, long nowMs)
        {
            if (ShouldFlee(survivor, perception))
            {
                Enter(survivor, SurvivorState.Flee, nowMs);
                return;
            }

            if (perception != null && perception.HasThreat && perception.CanSeeThreat
                && perception.ThreatDistance <= _config.LoseThreatDistance)
            {
                if (survivor.Faction == SurvivorFaction.Hostile)
                {
                    survivor.LastKnownThreat = perception.ThreatPosition;
                    Enter(survivor, SurvivorState.Combat, nowMs);
                    return;
                }

                if (perception.ThreatDistance <= _config.AttackRange * 3f)
                {
                    Enter(survivor, SurvivorState.Flee, nowMs);
                    return;
                }
            }

            if (survivor.IsFollower && !survivor.HoldPosition && perception != null && perception.HasLeader)
            {
                Enter(survivor, SurvivorState.Follow, nowMs);
            }
        }

        private void UpdateHold(SurvivorStatus survivor, SurvivorPerception perception, long nowMs)
        {
            if (ShouldFlee(survivor, perception))
            {
                Enter(survivor, SurvivorState.Flee, nowMs);
                return;
            }

            if (perception != null && perception.HasThreat && perception.CanSeeThreat
                && perception.ThreatDistance <= _config.AttackRange * 3f)
            {
                Enter(survivor, SurvivorState.Flee, nowMs);
            }
        }

        private void UpdateCombat(SurvivorStatus survivor, SurvivorPerception perception, long nowMs)
        {
            if (ShouldFlee(survivor, perception))
            {
                Enter(survivor, SurvivorState.Flee, nowMs);
                return;
            }

            // Leashed event guards break off and walk back to their post
            // instead of chasing the player across the map.
            if (survivor.LeashRadius > 0f
                && survivor.Position.DistanceTo(survivor.GuardPoint) > survivor.LeashRadius)
            {
                Enter(survivor, SurvivorState.Guard, nowMs);
                return;
            }

            if (perception == null || !perception.HasThreat || perception.ThreatDistance > _config.LoseThreatDistance)
            {
                Enter(survivor, survivor.IsFollower ? SurvivorState.Follow : survivor.IsPatroller ? SurvivorState.Patrol : SurvivorState.Guard, nowMs);
                return;
            }

            survivor.LastKnownThreat = perception.ThreatPosition;

            if (perception.ThreatDistance <= _config.AttackRange && nowMs >= _attackCooldownUntilMs)
            {
                survivor.AttackRequested = true;
            }
        }

        private void UpdateFlee(SurvivorStatus survivor, SurvivorPerception perception, long nowMs)
        {
            if (perception == null || !perception.HasThreat || perception.ThreatDistance > _config.LoseThreatDistance)
            {
                Enter(survivor, survivor.HoldPosition ? SurvivorState.Hold
                    : survivor.IsFollower ? SurvivorState.Follow
                    : survivor.IsPatroller ? SurvivorState.Patrol : SurvivorState.Idle, nowMs);
            }
        }

        private bool ShouldFlee(SurvivorStatus survivor, SurvivorPerception perception)
        {
            if (survivor.MaxHealth <= 0) return false;
            if (survivor.Health / survivor.MaxHealth > _config.FleeHealthFraction) return false;
            return perception != null && perception.HasThreat;
        }

        private void Enter(SurvivorStatus survivor, SurvivorState state, long nowMs)
        {
            if (survivor.State == state)
            {
                return;
            }

            survivor.State = state;
            survivor.AttackRequested = false;

            if (state == SurvivorState.Dead)
            {
                return;
            }

            _stateEnteredAtMs = nowMs;
        }
    }
}
