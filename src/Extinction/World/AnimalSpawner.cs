using System;
using System.Collections.Generic;
using Extinction.Core;
using GTA;
using GTA.Math;
using GTA.Native;

namespace Extinction.World
{
    public sealed class AnimalSpawner : IGameSystem, IFrequencyTickable
    {
        private sealed class Spot
        {
            public string Name;
            public WorldPosition Center;
            public float Radius;
            public List<string> Models = new List<string>();
            public int Count;
            public Blip Blip;
        }

        private readonly GameContext _context;
        private readonly List<Spot> _spots = new List<Spot>();
        private readonly List<Ped> _animals = new List<Ped>();
        private readonly Random _rng = new Random();

        private bool _enabled = true;
        private float _despawnDistance = 200f;
        private long _respawnMs = 60000;
        private long _lastSpawnMs;

        public AnimalSpawner(GameContext context) { _context = context; }

        public TickFrequency TickFrequency => TickFrequency.Regular;

        public int ActiveCount => _animals.Count;

        private Logger Logger => _context.Logger;

        public void Initialize()
        {
            var cfg = _context.Configuration;
            _enabled = cfg.GetBool("Hunt", "Enabled", true);

            // Dead world takes precedence: no animal spawning while the world
            // is being emptied.
            try
            {
                var deadWorld = _context.Services.Resolve<World.ApocalypseProfile>();
                if (deadWorld != null && deadWorld.IsDeadWorldActive)
                {
                    _enabled = false;
                    Logger.Info("Animal spawner disabled: dead world is active.");
                }
            }
            catch { }
            _despawnDistance = Math.Max(50f, (float)cfg.GetDouble("Hunt", "DespawnDistance", 200.0));
            _respawnMs = Math.Max(10000, cfg.GetInt("Hunt", "RespawnMs", 60000));

            ClearSpots();
            foreach (var section in cfg.GetSectionNames())
            {
                if (!section.StartsWith("HuntSpot.", StringComparison.OrdinalIgnoreCase)) continue;
                var name = section.Substring(9).Trim();
                if (string.IsNullOrEmpty(name)) continue;
                if (!Zones.ZonePolicy.TryParseCenter(cfg.GetString(section, "Pos", "0,0,0"), out var center)) continue;
                var spot = new Spot
                {
                    Name = name,
                    Center = center,
                    Radius = Math.Max(10f, (float)cfg.GetDouble(section, "Radius", 60.0)),
                    Count = Math.Max(0, Math.Min(10, cfg.GetInt(section, "Count", 4)))
                };
                var models = cfg.GetString(section, "Models", "a_c_deer,a_c_boar,a_c_coyote");
                foreach (var part in (models ?? string.Empty).Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    var model = part.Trim();
                    if (!string.IsNullOrEmpty(model) && HuntPolicy.IsAnimalModel(model)) spot.Models.Add(model);
                }
                if (spot.Models.Count == 0 || spot.Count == 0) continue;
                try
                {
                    spot.Blip = Function.Call<Blip>(Hash.ADD_BLIP_FOR_COORD, center.X, center.Y, center.Z);
                    spot.Blip.Sprite = BlipSprite.Hunting;
                    spot.Blip.Name = "Caca: " + name;
                }
                catch (Exception ex) { Logger.Debug("Hunt blip failed: {0}", ex.Message); }
                _spots.Add(spot);
            }
            Logger.Info("Hunt initialized (enabled={0}, spots={1}).", _enabled, _spots.Count);
        }

        public void Tick()
        {
            if (!_enabled) return;
            var player = GamePlayer.TryGetPed(_context.Logger);
            if (player == null || !player.Exists()) return;
            long nowMs = Environment.TickCount;
            var playerPos = ToWorld(player.Position);

            for (int i = _animals.Count - 1; i >= 0; i--)
            {
                try
                {
                    var animal = _animals[i];
                    if (animal == null || !animal.Exists())
                    {
                        _animals.RemoveAt(i);
                        continue;
                    }
                    if (!animal.IsDead && playerPos.DistanceTo(ToWorld(animal.Position)) > _despawnDistance)
                    {
                        try { animal.Delete(); } catch { }
                        _animals.RemoveAt(i);
                    }
                }
                catch { }
            }

            if (Core.GameClock.ElapsedMs(nowMs, _lastSpawnMs) < _respawnMs) return;
            _lastSpawnMs = nowMs;
            foreach (var spot in _spots)
            {
                try
                {
                    if (playerPos.DistanceTo(spot.Center) > _despawnDistance) continue;
                    int alive = 0;
                    foreach (var animal in _animals)
                    {
                        try
                        {
                            if (animal != null && animal.Exists() && !animal.IsDead
                                && spot.Center.DistanceTo(ToWorld(animal.Position)) <= spot.Radius + 20f) alive++;
                        }
                        catch { }
                    }
                    for (int n = alive; n < spot.Count; n++) SpawnOne(spot);
                }
                catch { }
            }
        }

        private void SpawnOne(Spot spot)
        {
            string modelName = spot.Models[_rng.Next(spot.Models.Count)];
            WorldPosition? pos = null;
            for (int i = 0; i < 8; i++)
            {
                double angle = _rng.NextDouble() * Math.PI * 2.0;
                float dist = 10f + (float)_rng.NextDouble() * Math.Max(1f, spot.Radius - 10f);
                float x = spot.Center.X + (float)Math.Cos(angle) * dist;
                float y = spot.Center.Y + (float)Math.Sin(angle) * dist;
                var ground = Extinction.WorldGeometry.TryGetGround(x, y, spot.Center.Z);
                if (ground != null) { pos = ground; break; }
            }
            if (pos == null) return;
            try
            {
                var model = new Model(modelName);
                if (!model.IsValid) return;
                model.Request(2000);
                if (!model.IsLoaded) return;
                var animal = GTA.World.CreatePed(model, new Vector3(pos.Value.X, pos.Value.Y, pos.Value.Z), _rng.Next(360));
                model.MarkAsNoLongerNeeded();
                if (animal == null || !animal.Exists()) return;
                Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, animal, true, true);
                try { animal.Task.WanderAround(); } catch { }
                _animals.Add(animal);
                Logger.Debug("Hunt spawned {0} at {1}.", modelName, spot.Name);
            }
            catch (Exception ex) { Logger.Debug("Hunt spawn failed: {0}", ex.Message); }
        }

        private void ClearSpots()
        {
            foreach (var spot in _spots)
            {
                try { if (spot.Blip != null) spot.Blip.Delete(); } catch { }
            }
            _spots.Clear();
        }

        private static WorldPosition ToWorld(Vector3 v)
        {
            return new WorldPosition(v.X, v.Y, v.Z);
        }

        public void Shutdown()
        {
            foreach (var animal in _animals)
            {
                try { if (animal != null && animal.Exists()) animal.Delete(); } catch { }
            }
            _animals.Clear();
            ClearSpots();
            Logger.Debug("Hunt shut down.");
        }
    }
}
