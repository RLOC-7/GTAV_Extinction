using System;
using Extinction.Core;
using Extinction.Loot;
using GTA;

namespace Extinction.World
{
    internal sealed class ActiveEventCleanup
    {
        private readonly GameContext _context;
        private readonly Action<ActiveEvent> _stopDropSmoke;
        private readonly Func<LootManager> _lootProvider;

        public ActiveEventCleanup(
            GameContext context,
            Action<ActiveEvent> stopDropSmoke,
            Func<LootManager> lootProvider)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _stopDropSmoke = stopDropSmoke ?? throw new ArgumentNullException(nameof(stopDropSmoke));
            _lootProvider = lootProvider ?? throw new ArgumentNullException(nameof(lootProvider));
        }

            public void Cleanup(ActiveEvent active)
            {
                try
                {
                    StopDropSmoke(active);
                    if (active.Blip != null)
                    {
                        try { active.Blip.Delete(); } catch { }
                        active.Blip = null;
                    }
                    foreach (var blip in active.ExtraBlips)
                    {
                        try { if (blip != null) blip.Delete(); } catch { }
                    }
                    active.ExtraBlips.Clear();
                    foreach (var blip in active.GuardBlips)
                    {
                        try { if (blip != null) blip.Delete(); } catch { }
                    }
                    active.GuardBlips.Clear();
                    if (active.Crate != null)
                    {
                        try { if (active.Crate.Exists()) active.Crate.Delete(); } catch { }
                        active.Crate = null;
                    }
                    if (active.Chute != null)
                    {
                        try { if (active.Chute.Exists()) active.Chute.Delete(); } catch { }
                        active.Chute = null;
                    }
                    if (active.FlareProp != null)
                    {
                        try { if (active.FlareProp.Exists()) active.FlareProp.Delete(); } catch { }
                        active.FlareProp = null;
                    }
                    if (!string.IsNullOrEmpty(active.SpotName))
                    {
                        try { Loot()?.RemoveSpot(active.SpotName); } catch { }
                    }
                    Survivors.SurvivorManager survivors = null;
                    try { survivors = _context.Services.Resolve<Survivors.SurvivorManager>(); } catch { }
                    foreach (var ped in active.Peds)
                    {
                        try
                        {
                            if (ped == null) continue;
                            int handle = ped.Handle;
                            if (ped.Exists()) ped.Delete();
                            survivors?.UnregisterPed(handle);
                        }
                        catch { }
                    }
                    if (active.Pilot != null)
                    {
                        try { if (active.Pilot.Exists()) active.Pilot.Delete(); } catch { }
                        active.Pilot = null;
                    }
                    foreach (var veh in active.Vehicles)
                    {
                        try { if (veh != null && veh.Exists()) veh.Delete(); } catch { }
                    }
                }
                catch { }
            }
    
    }
}
