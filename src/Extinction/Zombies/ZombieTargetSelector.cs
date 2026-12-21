using System;
using Extinction.Core;
using GTA;
using GTA.Math;
using GTA.Native;

namespace Extinction.Zombies
{
    /// <summary>
    /// Owns zombie target acquisition: cached-target validation, throttled
    /// world scans and target release. Game queries (nearby peds, relationship
    /// groups, mission flags) stay here so <see cref="ZombieManager"/> keeps
    /// only orchestration. Membership tests are injected delegates, keeping
    /// the stale-target rule unit-testable.
    /// </summary>
    internal sealed class ZombieTargetSelector
    {
        private readonly Func<int, bool> _isConverted;
        private readonly Func<int, bool> _isSurvivor;
        private readonly Func<float> _sensingRange;
        private readonly Func<long> _scanIntervalMs;
        private readonly Func<bool> _scanAllowed;
        private readonly Logger _logger;

        public ZombieTargetSelector(
            Func<int, bool> isConverted,
            Func<int, bool> isSurvivor,
            Func<float> sensingRange,
            Func<long> scanIntervalMs,
            Func<bool> scanAllowed,
            Logger logger)
        {
            _isConverted = isConverted;
            _isSurvivor = isSurvivor;
            _sensingRange = sensingRange;
            _scanIntervalMs = scanIntervalMs;
            _scanAllowed = scanAllowed;
            _logger = logger;
        }

        /// <summary>
        /// Returns the ped this zombie is currently hunting: the cached target
        /// while valid, otherwise a throttled scan for the nearest hated ped
        /// (civilians, cops or the player). Dead civilians are kept so the
        /// zombie feeds; a dead player is dropped so it wanders instead of
        /// guarding a corpse.
        /// </summary>
        public Ped ResolveTarget(ZombieInstance instance, Ped player, long nowMs)
        {
            var status = instance.Entity.Status;
            var cached = instance.Target;

            if (cached != null)
            {
                try
                {
                    if (cached.Exists() && !IsStaleTarget(cached, player))
                    {
                        var isPlayer = player != null && player.Exists() && cached.Handle == player.Handle;
                        if (!cached.IsDead || !isPlayer)
                        {
                            status.TargetPedHandle = cached.Handle;
                            status.TargetIsPlayer = isPlayer;
                            status.TargetIsDead = cached.IsDead;
                            return cached;
                        }
                    }
                }
                catch (Exception)
                {
                    // Fall through to a fresh scan.
                }

                instance.Target = null;
            }

            if (status.HasTargetScanSchedule
                && Core.GameClock.ElapsedMs(nowMs, status.NextTargetScanMs) < 0)
            {
                status.TargetPedHandle = -1;
                status.TargetIsPlayer = false;
                status.TargetIsDead = false;
                return null;
            }

            status.NextTargetScanMs = nowMs + _scanIntervalMs() + (status.Id % 8) * 125;
            status.HasTargetScanSchedule = true;

            // Orçamento de escaneamento por tick: evita spikes de CPU quando
            // muitos zumbis estão sem alvo ao mesmo tempo.
            if (_scanAllowed != null && !_scanAllowed())
            {
                status.TargetPedHandle = -1;
                status.TargetIsPlayer = false;
                status.TargetIsDead = false;
                return null;
            }

            var found = ScanForTarget(instance, player);
            instance.Target = found;

            if (found != null)
            {
                status.TargetPedHandle = found.Handle;
                status.TargetIsPlayer = player != null && found.Handle == player.Handle;
                status.TargetIsDead = found.IsDead;
            }
            else
            {
                status.TargetPedHandle = -1;
                status.TargetIsPlayer = false;
                status.TargetIsDead = false;
            }

            return found;
        }

        public void ClearTarget(ZombieInstance instance)
        {
            instance.Target = null;
            var status = instance.Entity.Status;
            status.TargetPedHandle = -1;
            status.TargetIsPlayer = false;
            status.TargetIsDead = false;
            status.FeedingSinceMs = 0;
            status.HasFeedingSince = false;
        }

        public bool IsStaleTarget(Ped cached, Ped player)
        {
            try
            {
                if (player != null && cached.Handle == player.Handle) return false;
                if (_isConverted != null && _isConverted(cached.Handle)) return true;
                return _isSurvivor != null && _isSurvivor(cached.Handle);
            }
            catch { return false; }
        }

        private Ped ScanForTarget(ZombieInstance instance, Ped player)
        {
            var status = instance.Entity.Status;
            var sensingRange = _sensingRange();
            var zombieVec = new Vector3(status.Position.X, status.Position.Y, status.Position.Z);

            Ped[] peds;
            try
            {
                peds = GTA.World.GetNearbyPeds(zombieVec, sensingRange);
            }
            catch (Exception ex)
            {
                _logger?.Debug("Failed to scan for targets: {0}", ex.Message);
                return null;
            }

            if (peds == null || peds.Length == 0)
            {
                return null;
            }

            Ped best = null;
            var bestDistSq = sensingRange * sensingRange;
            var screened = 0;

            foreach (var ped in peds)
            {
                try
                {
                    if (ped == null || !ped.Exists() || ped.Handle == instance.Entity.OriginalPedHandle)
                    {
                        continue;
                    }

                    if (_isConverted != null && _isConverted(ped.Handle))
                    {
                        continue;
                    }

                    screened++;

                    var isPlayer = player != null && ped.Handle == player.Handle;
                    var isDead = ped.IsDead;
                    var isMission = false;
                    if (!isPlayer && !isDead)
                    {
                        try
                        {
                            isMission = Function.Call<bool>(Hash.IS_ENTITY_A_MISSION_ENTITY, ped);
                        }
                        catch (Exception)
                        {
                            continue;
                        }
                    }

                    var hate = false;
                    if (!isPlayer && !isDead && !isMission)
                    {
                        try
                        {
                            hate = instance.Entity.Ped.GetRelationshipWithPed(ped) == Relationship.Hate;
                        }
                        catch (Exception)
                        {
                            continue;
                        }
                    }

                    if (!ZombieTargeting.ShouldAcceptTarget(isPlayer, isDead, isMission, hate))
                    {
                        continue;
                    }

                    var distSq = zombieVec.DistanceToSquared(ped.Position);
                    if (distSq < bestDistSq)
                    {
                        best = ped;
                        bestDistSq = distSq;
                    }
                }
                catch (Exception)
                {
                    // One bad ped never breaks the scan.
                }
            }

            if (best == null && screened > 0)
            {
                _logger?.Debug(
                    "Target scan found no prey: screened={0} around zombie {1} (player prey is unconditional; civilians need hate).",
                    screened,
                    status.Id);
            }

            return best;
        }
    }
}
