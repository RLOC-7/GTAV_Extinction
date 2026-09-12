using System;
using System.Collections.Generic;
using Extinction.Core;
using GTA;

namespace Extinction.Zones
{
    public sealed class ZoneManager : IGameSystem, IFrequencyTickable
    {
        private readonly GameContext _context;
        private readonly List<Zone> _zones = new List<Zone>();
        private readonly List<Zone> _blocks = new List<Zone>();
        private Zone _currentZone;
        private string _currentZoneName;

        public ZoneManager(GameContext context) { _context = context; }

        public TickFrequency TickFrequency => TickFrequency.Regular;

        public IReadOnlyList<Zone> Zones => _zones;

        public IReadOnlyList<Zone> SpawnBlocks => _blocks;

        public bool IsSpawnBlocked(WorldPosition pos)
        {
            return ZonePolicy.IsBlockedPosition(pos, _blocks);
        }

        public Zone CurrentZone => _currentZone;

        public string CurrentZoneName => _currentZone != null ? _currentZone.Name : "Wilderness";

        public ZoneThreat CurrentThreat => _currentZone != null ? _currentZone.Threat : ZoneThreat.Low;

        public event Action<string, ZoneThreat> ZoneChanged;

        public double CurrentZombieDensity => _currentZone != null ? _currentZone.ZombieDensity : 1.0;

        private Logger Logger => _context.Logger;

        public void Initialize()
        {
            _zones.Clear();
            foreach (var section in _context.Configuration.GetSectionNames())
            {
                if (!section.StartsWith("Zone.", StringComparison.OrdinalIgnoreCase)) continue;
                var name = section.Substring(5).Trim();
                if (string.IsNullOrEmpty(name)) continue;

                var rawCenter = _context.Configuration.GetString(section, "Center", "0,0,0");
                if (!ZonePolicy.TryParseCenter(rawCenter, out var center))
                {
                    Logger.Warning("Zone {0}: invalid Center '{1}' skipped.", name, rawCenter);
                    continue;
                }

                float radius = (float)_context.Configuration.GetDouble(section, "Radius", 500);
                var threat = _context.Configuration.GetEnum(section, "Threat", ZoneThreat.Medium);
                double zDensity = _context.Configuration.GetDouble(section, "ZombieDensity", 1.0);
                double loot = _context.Configuration.GetDouble(section, "LootMultiplier", 1.0);
                double horde = _context.Configuration.GetDouble(section, "HordeChance", 0.02);
                double surv = _context.Configuration.GetDouble(section, "SurvivorChance", 0.01);

                var zone = new Zone(name, center, radius, threat, zDensity, loot, horde, surv);
                _zones.Add(zone);
            }

            _blocks.Clear();
            foreach (var section in _context.Configuration.GetSectionNames())
            {
                if (!section.StartsWith("NoSpawn.", StringComparison.OrdinalIgnoreCase)) continue;
                var blockName = section.Substring(8).Trim();
                if (string.IsNullOrEmpty(blockName)) continue;
                if (!ZonePolicy.TryParseCenter(_context.Configuration.GetString(section, "Center", "0,0,0"), out var blockCenter))
                {
                    Logger.Warning("NoSpawn {0}: invalid Center skipped.", blockName);
                    continue;
                }
                float blockRadius = Math.Max(50f, (float)_context.Configuration.GetDouble(section, "Radius", 300.0));
                _blocks.Add(new Zone(blockName, blockCenter, blockRadius, ZoneThreat.Safe, 0, 0, 0, 0));
            }

            Logger.Info("Zone system initialized ({0} zones, {1} spawn blocks).", _zones.Count, _blocks.Count);
            foreach (var z in _zones)
                Logger.Debug("Zone {0}: center={1} radius={2:F0} threat={3} density={4:F2}", z.Name, z.Center, z.Radius, z.Threat, z.ZombieDensity);

            UpdateCurrentZone(true);
        }

        public void Tick()
        {
            UpdateCurrentZone(false);
        }

        private void UpdateCurrentZone(bool force)
        {
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists()) return;
            var pos = new WorldPosition(player.Position.X, player.Position.Y, player.Position.Z);
            var resolved = ZonePolicy.ResolveCurrentZone(pos, _zones);
            var name = resolved != null ? resolved.Name : "Wilderness";
            if (force || name != _currentZoneName)
            {
                _currentZone = resolved;
                _currentZoneName = name;
                var threat = resolved != null ? resolved.Threat : ZoneThreat.Low;
                Logger.Info("Entered zone: {0} ({1}) density={2:F2}", name, threat, CurrentZombieDensity);
                try { ZoneChanged?.Invoke(name, threat); } catch (Exception ex) { Logger.Debug("ZoneChanged failed: {0}", ex.Message); }
            }
        }

        public void Shutdown()
        {
            Logger.Debug("Zone system shut down.");
        }
    }
}
