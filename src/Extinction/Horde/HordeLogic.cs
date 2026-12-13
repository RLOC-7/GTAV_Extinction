using System;
using Extinction.Core;

namespace Extinction.Horde
{
    /// <summary>
    /// Pure finite-state machine driving a <see cref="Horde"/>. It only reads
    /// <see cref="HordeInputs"/> and mutates the horde's own data; the game
    /// adapter applies the resulting center movements and member pulls. Rolling
    /// happens on externally injected rolls so the machine is deterministic.
    /// </summary>
    public static class HordeLogic
    {
        /// <summary>Chance (per roll) that a roaming horde starts migrating.</summary>
        public const double MigrationDecisionThreshold = 0.05;

        /// <summary>
        /// Advances the horde's state machine for one tick.
        /// </summary>
        /// <returns>
        /// <see cref="HordeAction.Dissolve"/> when the horde should release its
        /// members and be removed (below the minimum member count, or when it
        /// reached the end of a migration).
        /// </returns>
        public static HordeAction Update(Horde horde, HordeConfig config, ref HordeInputs inputs)
        {
            if (horde == null || config == null)
            {
                return HordeAction.None;
            }

            if (horde.State != HordeState.Dormant &&
                inputs.AliveMemberCount < config.MinMembers &&
                (inputs.NowMs - horde.CreatedMs) >= config.DispersalGraceMs)
            {
                return HordeAction.Dissolve;
            }

            switch (horde.State)
            {
                case HordeState.Dormant:
                    return HordeAction.None;

                case HordeState.Roaming:
                    return UpdateRoaming(horde, config, ref inputs);

                case HordeState.Investigating:
                    return UpdateInvestigating(horde, config, ref inputs);

                case HordeState.Migrating:
                    return UpdateMigrating(horde, config, ref inputs);

                case HordeState.Attacking:
                    return UpdateAttacking(horde, config, ref inputs);

                case HordeState.Dispersing:
                    return HordeAction.Dissolve;

                default:
                    return HordeAction.None;
            }
        }

        private static HordeAction UpdateRoaming(Horde horde, HordeConfig config, ref HordeInputs inputs)
        {
            if (inputs.AnyMemberEngaged)
            {
                Enter(horde, HordeState.Attacking, inputs.NowMs);
                return HordeAction.None;
            }

            if (inputs.HeardNoise != null)
            {
                horde.Destination = inputs.HeardNoise.Value.Position;
                Enter(horde, HordeState.Investigating, inputs.NowMs);
                return MoveTowards(horde, config, inputs.NowMs);
            }

            if (horde.Destination == null || Reached(horde, config))
            {
                if (inputs.MigrateRoll < MigrationDecisionThreshold)
                {
                    horde.Destination = NextDestination(horde.Center, config.MigrationRange * 1.5f, inputs.MigrateRoll);
                    Enter(horde, HordeState.Migrating, inputs.NowMs);
                    return HordeAction.None;
                }

                // Default behavior: close in on the player so the horde
                // actually arrives and fights instead of drifting through its
                // own ring forever.
                horde.Destination = DestinationNearPlayer(inputs.PlayerPosition, inputs.WanderRoll);
                horde.LastMoveMs = inputs.NowMs;
            }

            return MoveTowards(horde, config, inputs.NowMs);
        }

        private static HordeAction UpdateInvestigating(Horde horde, HordeConfig config, ref HordeInputs inputs)
        {
            if (inputs.AnyMemberEngaged)
            {
                Enter(horde, HordeState.Attacking, inputs.NowMs);
                return HordeAction.None;
            }

            if (Reached(horde, config))
            {
                horde.Destination = null;
                Enter(horde, HordeState.Roaming, inputs.NowMs);
                return HordeAction.None;
            }

            return MoveTowards(horde, config, inputs.NowMs);
        }

        private static HordeAction UpdateMigrating(Horde horde, HordeConfig config, ref HordeInputs inputs)
        {
            if (inputs.AnyMemberEngaged)
            {
                Enter(horde, HordeState.Attacking, inputs.NowMs);
                return HordeAction.None;
            }

            if (Reached(horde, config))
            {
                Enter(horde, HordeState.Dispersing, inputs.NowMs);
                return HordeAction.Dissolve;
            }

            return MoveTowards(horde, config, inputs.NowMs);
        }

        private static HordeAction UpdateAttacking(Horde horde, HordeConfig config, ref HordeInputs inputs)
        {
            if (!inputs.AnyMemberEngaged)
            {
                horde.Destination = null;
                Enter(horde, HordeState.Roaming, inputs.NowMs);
            }

            return HordeAction.None;
        }

        private static HordeAction MoveTowards(Horde horde, HordeConfig config, long nowMs)
        {
            if (horde.Destination == null)
            {
                return HordeAction.None;
            }

            if (horde.LastMoveMs == 0)
            {
                horde.LastMoveMs = nowMs;
                return HordeAction.None;
            }

            var stepSeconds = GameClock.ElapsedMs(nowMs, horde.LastMoveMs) / 1000.0;
            if (stepSeconds <= 0)
            {
                return HordeAction.None;
            }

            var step = Math.Min(config.MigrationSpeed * (float)stepSeconds, horde.Center.DistanceTo(horde.Destination.Value));
            var destination = horde.Destination.Value;
            var dx = destination.X - horde.Center.X;
            var dy = destination.Y - horde.Center.Y;
            var dz = destination.Z - horde.Center.Z;
            var length = (float)Math.Sqrt((dx * dx) + (dy * dy) + (dz * dz));

            if (length <= 0)
            {
                return HordeAction.None;
            }

            if (step <= 0)
            {
                return HordeAction.None;
            }

            var ratio = step / length;
            horde.Center = new WorldPosition(
                horde.Center.X + dx * ratio,
                horde.Center.Y + dy * ratio,
                horde.Center.Z + dz * ratio);
            horde.LastMoveMs = nowMs;

            return HordeAction.None;
        }

        private static bool Reached(Horde horde, HordeConfig config)
        {
            return horde.Destination != null && horde.Center.DistanceTo(horde.Destination.Value) <= config.DispersalProximity;
        }

        private static WorldPosition NextDestination(WorldPosition center, float range, double roll)
        {
            var normalized = roll < 0 ? 0 : roll >= 1 ? 0.999999 : roll;
            var angle = normalized * Math.PI * 2.0;
            var fraction = normalized * 7.13 % 1.0;
            var distance = range * (0.6f + 0.4f * (float)fraction);

            return new WorldPosition(
                center.X + (float)Math.Cos(angle) * distance,
                center.Y + (float)Math.Sin(angle) * distance,
                center.Z);
        }

        /// <summary>
        /// Picks a destination a short distance from the player so roaming
        /// hordes steadily close in and end up fighting.
        /// </summary>
        private static WorldPosition DestinationNearPlayer(WorldPosition player, double roll)
        {
            var normalized = roll < 0 ? 0 : roll >= 1 ? 0.999999 : roll;
            var angle = normalized * Math.PI * 2.0;
            var fraction = normalized * 7.31 % 1.0;
            var distance = 10f + 20f * (float)fraction;

            return new WorldPosition(
                player.X + (float)Math.Cos(angle) * distance,
                player.Y + (float)Math.Sin(angle) * distance,
                player.Z);
        }

        private static void Enter(Horde horde, HordeState state, long nowMs)
        {
            if (horde.State == state)
            {
                return;
            }

            horde.State = state;
            horde.StateEnteredMs = nowMs;
        }
    }
}