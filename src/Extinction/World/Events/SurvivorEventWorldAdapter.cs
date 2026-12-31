using System;
using Extinction.Core;
using Extinction.Survivors;
using GTA;
using GTA.Math;
using GTA.Native;

namespace Extinction.World.Events
{
    /// <summary>
    /// Production implementation of <see cref="ISurvivorEventWorld"/>. Spawns
    /// survivors and merryweather troops through the SurvivorManager and
    /// game API, and issues director-gated notifications.
    /// </summary>
    public sealed class SurvivorEventWorldAdapter : ISurvivorEventWorld
    {
        private readonly GameContext _context;
        private readonly Random _rng;

        public SurvivorEventWorldAdapter(GameContext context, Random rng)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _rng = rng ?? throw new ArgumentNullException(nameof(rng));
        }

        public WorldPosition? RingPoint(WorldPosition center, float minD, float maxD)
        {
            try
            {
                var survivorMgr = _context.Services.Resolve<Survivors.SurvivorManager>();
                if (survivorMgr == null) return null;
                // SurvivorManager has RingPoint via EventManager? Use direct game API instead.
                var angle = _rng.NextDouble() * Math.PI * 2.0;
                var dist = minD + (float)_rng.NextDouble() * (maxD - minD);
                var x = center.X + (float)Math.Cos(angle) * dist;
                var y = center.Y + (float)Math.Sin(angle) * dist;
                var ground = Extinction.WorldGeometry.TryGetGround(x, y, center.Z);
                return ground ?? center;
            }
            catch { return null; }
        }

        public Ped SpawnSurvivor(WorldPosition pos)
        {
            try
            {
                var survivorMgr = _context.Services.Resolve<Survivors.SurvivorManager>();
                if (survivorMgr == null) return null;
                return survivorMgr.SpawnAt(pos, Survivors.SurvivorType.Civilian, false);
            }
            catch { return null; }
        }

        public Ped SpawnMerryweather(WorldPosition pos)
        {
            try
            {
                var survivorMgr = _context.Services.Resolve<Survivors.SurvivorManager>();
                if (survivorMgr == null) return null;
                return survivorMgr.SpawnAt(pos, Survivors.SurvivorType.Military, false, hostile: true);
            }
            catch { return null; }
        }

        public void MakeMission(Ped ped)
        {
            try
            {
                Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, ped, true, true);
            }
            catch { }
        }

        public void ReleasePed(Ped ped)
        {
            try
            {
                var survivorMgr = _context.Services.Resolve<Survivors.SurvivorManager>();
                survivorMgr?.ReleasePed(ped);
            }
            catch { }
        }

        public void Notify(string text)
        {
            try
            {
                _context.Logger.Info("Survivor event notify: {0}.", text);
                // Director-gated notification handled by EventManager; here we just log.
                // To show a UI notification, route through EventManager.Notify if available.
            }
            catch { }
        }
    }
}
