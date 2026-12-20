using System;
using Extinction.Core;
using GTA;

namespace Extinction.World.Events
{
    /// <summary>
    /// Blips owned by a live supply drop: guard markers, the route marker that
    /// becomes the crate entity blip, its countdown name and the pruning of
    /// dead guard blips. Lives outside <see cref="SupplyDropEvent"/> so the
    /// lifecycle code stays readable; every game call goes through
    /// <see cref="ISupplyDropWorld"/>. Drop state is read through the
    /// encapsulated <see cref="AirdropDropState"/> properties.
    /// </summary>
    internal sealed class AirdropBlips
    {
        private const long RenameEveryMs = 15000;

        private readonly GameContext _context;
        private readonly ISupplyDropWorld _world;

        public AirdropBlips(GameContext context, ISupplyDropWorld world)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        public void AttachGuards(AirdropDropState drop)
        {
            foreach (var ped in drop.Peds)
            {
                try
                {
                    if (!_world.ExistsPed(ped)) continue;
                    var blip = _world.AttachGuardBlip(ped);
                    if (blip != null) drop.AddGuardBlip(blip);
                }
                catch (Exception ex) { _context.Logger.Debug("Drop guard blip failed: {0}", ex.Message); }
            }
        }

        /// <summary>
        /// Swaps the route blip for an entity blip that follows the crate
        /// from release to landing. IsShortRange off so it stays visible
        /// until the event ends or expires. On failure the coord blip is
        /// kept as fallback (never delete before the new one exists).
        /// </summary>
        public void SwapToCrate(AirdropDropState drop)
        {
            try
            {
                if (drop.CrateBlipped) return;
                if (drop.Crate == null || !_world.ExistsProp(drop.Crate)) return;
                Blip blip = _world.AttachCrateBlip(drop.Crate);
                if (blip == null) return;
                drop.AddExtraBlip(blip);
                if (drop.Blip != null)
                {
                    _world.DeleteBlip(drop.Blip);
                    drop.SetBlip(null);
                }
                drop.SetCrateBlipped(true);
                _context.Logger.Info("Event: supply drop crate blipped.");
            }
            catch (Exception ex) { _context.Logger.Debug("Drop blip swap failed: {0}", ex.Message); }
        }

        /// <summary>Keeps the crate blip label counting down the time left.</summary>
        public void RefreshName(AirdropDropState drop, Ped player, long nowMs)
        {
            try
            {
                if (drop.Crate == null || !_world.ExistsProp(drop.Crate) || !_world.IsAlivePed(player)) return;
                if (GameClock.ElapsedMs(nowMs, drop.LastBlipNameMs) > RenameEveryMs)
                {
                    drop.SetLastBlipNameMs(nowMs);
                    string name = "Supply Drop " + SupplyDropPolicy.FormatTimer(drop.ExpireMs - nowMs);
                    foreach (var blip in drop.ExtraBlips)
                    {
                        _world.RenameBlip(blip, name);
                    }
                }
            }
            catch (Exception ex) { _context.Logger.Debug("Drop blip update failed: {0}", ex.Message); }
        }

        /// <summary>Drops blips of guards that no longer exist (index-aligned with Peds).</summary>
        public void PruneGuards(AirdropDropState drop)
        {
            try
            {
                for (int i = drop.GuardBlips.Count - 1; i >= 0; i--)
                {
                    bool alive = i < drop.Peds.Count;
                    try
                    {
                        var ped = alive ? drop.Peds[i] : null;
                        alive = _world.IsAlivePed(ped);
                    }
                    catch { alive = false; }
                    if (alive) continue;
                    try
                    {
                        var blip = drop.GuardBlips[i];
                        if (blip != null) _world.DeleteBlip(blip);
                    }
                    catch { }
                    drop.RemoveGuardBlipAt(i);
                }
            }
            catch { }
        }
    }
}
