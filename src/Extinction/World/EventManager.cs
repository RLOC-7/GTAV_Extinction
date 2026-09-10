using System;
using System.Collections.Generic;
using Extinction.Core;
using Extinction.Loot;
using Extinction.Noise;
using Extinction.Zombies;
using GTA;
using GTA.Math;
using GTA.Native;
using GTA.UI;

namespace Extinction.World
{
    public sealed class EventManager : IGameSystem, IFrequencyTickable
    {
        private readonly GameContext _context;
        private readonly Random _rng = new Random();
        private readonly Dictionary<WorldEventType, long> _lastMs = new Dictionary<WorldEventType, long>();
        private readonly List<ActiveEvent> _active = new List<ActiveEvent>();

        private ZombieManager _zombieManager;
        private NoiseManager _noiseManager;
        private LootManager _lootManager;
        private Zones.ZoneManager _zoneManager;

        private bool _enabled = true;

        public EventManager(GameContext context) { _context = context; }

        public TickFrequency TickFrequency => TickFrequency.Regular;

        private Logger Logger => _context.Logger;

        public void Initialize()
        {
            Logger.Info("Event system initialized (enabled={0}).", _context.Configuration.GetBool("Events", "Enabled", true));
            _enabled = _context.Configuration.GetBool("Events", "Enabled", true);
        }

        public void Tick()
        {
            Cleanup();
            if (!_enabled) return;
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) return;
            long nowMs = Environment.TickCount;
            var playerPos = ToWorld(player.Position);
            bool safe = IsSafePosition(playerPos);

            TryFire(WorldEventType.SupplyDrop, nowMs, player, playerPos, allowInSafe: true, safe: safe);
            TryFire(WorldEventType.Outbreak, nowMs, player, playerPos, allowInSafe: false, safe: safe);
            TryFire(WorldEventType.Convoy, nowMs, player, playerPos, allowInSafe: false, safe: safe);
            TryFire(WorldEventType.Helicopter, nowMs, player, playerPos, allowInSafe: false, safe: safe);
            TryFire(WorldEventType.Looters, nowMs, player, playerPos, allowInSafe: false, safe: safe);
            TryFire(WorldEventType.Rescue, nowMs, player, playerPos, allowInSafe: false, safe: safe);

            UpdateActives(player, playerPos, nowMs);
        }

        public bool ForceEvent(string name)
        {
            return ForceEvent(name, false);
        }

        public bool ForceEvent(string name, bool bypassSafe)
        {
            if (!Enum.TryParse<WorldEventType>(name, true, out var type)) return false;
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) return false;
            var playerPos = ToWorld(player.Position);
            if (!bypassSafe && type != WorldEventType.SupplyDrop && IsSafePosition(playerPos)) return false;
            long nowMs = Environment.TickCount;
            if (!Fire(type, player, playerPos, nowMs)) return false;
            _lastMs[type] = nowMs;
            return true;
        }

        public List<EventStatus> GetStatus()
        {
            var list = new List<EventStatus>();
            long nowMs = Environment.TickCount;
            var cfg = _context.Configuration;
            foreach (WorldEventType type in Enum.GetValues(typeof(WorldEventType)))
            {
                string prefix = type.ToString();
                int active = 0;
                foreach (var a in _active)
                {
                    if (a.Type == type) active++;
                }
                _lastMs.TryGetValue(type, out var last);
                long cooldown = cfg.GetInt("Events", prefix + "CooldownMs", 1200000);
                long left = last > 0 ? Math.Max(0, last + cooldown - nowMs) : 0;
                list.Add(new EventStatus
                {
                    Type = type,
                    Enabled = cfg.GetBool("Events", prefix + "Enabled", true),
                    ActiveCount = active,
                    CooldownLeftMs = left
                });
            }
            return list;
        }

        private void TryFire(WorldEventType type, long nowMs, Ped player, WorldPosition playerPos, bool allowInSafe, bool safe)
        {
            if (!allowInSafe && safe) return;
            var cfg = _context.Configuration;
            string prefix = type.ToString();
            if (!cfg.GetBool("Events", prefix + "Enabled", true)) return;
            double chance = cfg.GetDouble("Events", prefix + "Chance", 0.004);
            long cooldown = cfg.GetInt("Events", prefix + "CooldownMs", 1200000);
            _lastMs.TryGetValue(type, out var last);
            if (!EventPolicy.ShouldTrigger(nowMs, last, cooldown, _rng.NextDouble(), chance)) return;
            if (Fire(type, player, playerPos, nowMs)) _lastMs[type] = nowMs;
        }

        private bool Fire(WorldEventType type, Ped player, WorldPosition playerPos, long nowMs)
        {
            try
            {
                switch (type)
                {
                    case WorldEventType.SupplyDrop: return FireSupplyDrop(playerPos, nowMs);
                    case WorldEventType.Outbreak: FireOutbreak(playerPos, nowMs); break;
                    case WorldEventType.Convoy: FireConvoy(player, playerPos, nowMs); break;
                    case WorldEventType.Helicopter: FireHelicopter(player, playerPos, nowMs); break;
                    case WorldEventType.Looters: FireLooters(player, playerPos, nowMs); break;
                    case WorldEventType.Rescue: FireRescue(playerPos, nowMs); break;
                }
                return true;
            }
            catch (Exception ex) { Logger.Debug("Event {0} failed: {1}", type, ex.Message); return false; }
        }

        private bool FireSupplyDrop(WorldPosition playerPos, long nowMs)
        {
            var loot = Loot();
            if (loot == null) return false;
            var pos = RingPoint(playerPos, 80f, 150f);
            if (pos == null)
            {
                Notification.Show("Drop falhou: sem local!");
                return false;
            }
            string tierTable = RollSupplyTier();
            string tierLabel = tierTable == "AirdropMedical" ? "medicos" : tierTable == "AirdropBase" ? "de base" : "militares";
            var tierColor = tierTable == "AirdropMedical" ? BlipColor.White : tierTable == "AirdropBase" ? BlipColor.Blue : BlipColor.Green;
            string name = "SupplyDrop-" + (nowMs % 100000);
            var skyPos = new WorldPosition(pos.Value.X, pos.Value.Y, pos.Value.Z + 60f);
            Prop crate = SpawnCrate(skyPos);
            if (crate == null)
            {
                Notification.Show("Drop falhou: sem caixa!");
                return false;
            }
            Prop chute = SpawnChute(new WorldPosition(pos.Value.X, pos.Value.Y, pos.Value.Z + 63f));
            Blip blip = null;
            try
            {
                blip = Function.Call<Blip>(Hash.ADD_BLIP_FOR_COORD, pos.Value.X, pos.Value.Y, pos.Value.Z);
                blip.Sprite = BlipSprite.Standard;
                blip.Color = tierColor;
                blip.ShowRoute = true;
                try { blip.IsFlashing = true; } catch { }
                blip.Name = "Supply Drop";
            }
            catch (Exception ex) { Logger.Debug("Supply blip failed: {0}", ex.Message); }
            long life = _context.Configuration.GetInt("Events", "SupplyDropSpotMs", 600000);
            loot.AddDynamicSpot(name, pos.Value, 4f, tierTable, 600000);
            _active.Add(new ActiveEvent
            {
                Type = WorldEventType.SupplyDrop,
                ExpireMs = nowMs + life,
                Blip = blip,
                SpotName = name,
                Crate = crate,
                Chute = chute,
                FlareHandle = -1,
                FlareHandle2 = -1,
                Target = pos.Value,
                Phase = 0,
                FallStartMs = nowMs,
                LandAtMs = nowMs + 8000,
                TierTable = tierTable
            });
            Noise()?.Emit(NoiseType.Vehicle, pos.Value, 200f);
            Logger.Info("Event: supply drop ({0}) inbound at {1}.", tierTable, pos.Value);
            Notification.Show($"Aeronave se aproximando! Suprimentos {tierLabel} a caminho!");
            return true;
        }

        private string RollSupplyTier()
        {
            return RollSupplyTier(_rng.NextDouble());
        }

        public static string RollSupplyTier(double roll)
        {
            if (roll < 0.15) return "AirdropMedical";
            if (roll < 0.40) return "AirdropBase";
            return "Military";
        }

        private void SpawnDropGuards(ActiveEvent active)
        {
            Survivors.SurvivorManager survivors = null;
            try { survivors = _context.Services.Resolve<Survivors.SurvivorManager>(); } catch { }
            if (survivors == null) return;
            for (int i = 0; i < 6; i++)
            {
                try
                {
                    var p = RingPoint(active.Target, 3f, 10f) ?? active.Target;
                    var ped = survivors.SpawnAt(p, Survivors.SurvivorType.Military, true);
                    if (ped != null) active.Peds.Add(ped);
                }
                catch (Exception ex) { Logger.Debug("Drop guard failed: {0}", ex.Message); }
            }
            Logger.Info("Event: 6 military guards at drop.");
        }

        private void MaybeSpawnDropHostiles(ActiveEvent active, Ped player, long nowMs)
        {
            double chance = _context.Configuration.GetDouble("Events", "DropHostilesChance", 0.35);
            if (_rng.NextDouble() >= chance) return;
            Survivors.SurvivorManager survivors = null;
            try { survivors = _context.Services.Resolve<Survivors.SurvivorManager>(); } catch { }
            if (survivors == null) return;
            int count = 2 + _rng.Next(2);
            for (int i = 0; i < count; i++)
            {
                try
                {
                    var p = RingPoint(active.Target, 30f, 60f) ?? active.Target;
                    var ped = survivors.SpawnAt(p, Survivors.SurvivorType.Bandit, false);
                    if (ped != null) active.Peds.Add(ped);
                }
                catch (Exception ex) { Logger.Debug("Drop hostile failed: {0}", ex.Message); }
            }
            Logger.Info("Event: {0} hostiles converging on drop.", count);
            Notification.Show("Hostis vindo roubar o drop!");
        }

        private void ThrowFlare(Ped player, WorldPosition pos)
        {
            if (player == null || !player.Exists()) return;
            try
            {
                uint flareHash = (uint)WeaponHash.Flare;
                Function.Call(Hash.SHOOT_SINGLE_BULLET_BETWEEN_COORDS,
                    pos.X, pos.Y, pos.Z + 0.5f, pos.X, pos.Y, pos.Z + 3f,
                    0, true, flareHash, player, false, false, 10f);
            }
            catch (Exception ex) { Logger.Debug("Supply flare throw failed: {0}", ex.Message); }
        }

        private void UpdateSupplyDrop(ActiveEvent active, Ped player, long nowMs)
        {
            var loot = Loot();
            if (active.Phase == 0)
            {
                if (active.Crate != null && active.Crate.Exists())
                {
                    float progress = Math.Min(1f, Math.Max(0f, (nowMs - active.FallStartMs) / 8000f));
                    float z = active.Target.Z + 60f * (1f - progress);
                    try { active.Crate.Position = new Vector3(active.Target.X, active.Target.Y, z); } catch { }
                    if (active.Chute != null && active.Chute.Exists())
                    {
                        try { active.Chute.Position = new Vector3(active.Target.X, active.Target.Y, z + 3f); } catch { }
                    }
                }
                if (nowMs >= active.LandAtMs)
                {
                    active.Phase = 1;
                    if (active.Crate != null && active.Crate.Exists())
                    {
                        try { active.Crate.Position = new Vector3(active.Target.X, active.Target.Y, active.Target.Z); } catch { }
                    }
                    if (active.Chute != null)
                    {
                        try { if (active.Chute.Exists()) active.Chute.Delete(); } catch { }
                        active.Chute = null;
                    }
                    ThrowFlare(player, active.Target);
                    active.LastFlareMs = nowMs;
                    SpawnDropGuards(active);
                    MaybeSpawnDropHostiles(active, player, nowMs);
                    Noise()?.Emit(NoiseType.Gunshot, active.Target, 150f);
                    try { Function.Call(Hash.SHAKE_GAMEPLAY_CAM, "SMALL_EXPLOSION_SHAKE", 0.3f); } catch { }
                    Logger.Info("Event: supply drop ({0}) landed.", active.TierTable);
                    Notification.Show("Caixa no solo! Corra!");
                }
                return;
            }
            if (nowMs - active.LastFlareMs > 25000)
            {
                ThrowFlare(player, active.Target);
                active.LastFlareMs = nowMs;
            }
            if (!active.Warned60 && nowMs > active.ExpireMs - 60000)
            {
                active.Warned60 = true;
                Notification.Show("Sinal do drop se apagando!");
            }
            if (loot != null && !string.IsNullOrEmpty(active.SpotName)
                && !loot.IsSpotAvailable(active.SpotName, nowMs))
            {
                CleanupActive(active);
                for (int i = _active.Count - 1; i >= 0; i--)
                {
                    if (ReferenceEquals(_active[i], active)) { _active.RemoveAt(i); break; }
                }
            }
        }

        private void FireOutbreak(WorldPosition playerPos, long nowMs)
        {
            var zombies = Zombies();
            if (zombies == null) return;
            var pos = RingPoint(playerPos, 60f, 120f);
            if (pos == null) return;
            try
            {
                var shelter = _context.Services.Resolve<Shelter.ShelterManager>();
                if (shelter != null && shelter.IsProtected(pos.Value)) return;
            }
            catch { }
            int headroom = zombies.MaxGlobal - zombies.ZombieCount - zombies.QueuedSpawnCount;
            if (headroom <= 0) return;
            int count = Math.Min(6 + _rng.Next(5), headroom);
            for (int i = 0; i < count; i++)
            {
                var p = RingPoint(pos.Value, 0f, 12f) ?? pos.Value;
                zombies.QueueSpawn(zombies.PickThreatType(), p, isHordeMember: false);
            }
            Noise()?.Emit(NoiseType.Scream, pos.Value, 80f);
            Logger.Info("Event: outbreak ({0} zombies) at {1}.", count, pos.Value);
            Notification.Show("Surto proximo! Corra!");
        }

        private void FireConvoy(Ped player, WorldPosition playerPos, long nowMs)
        {
            var pos = RingPoint(playerPos, 50f, 100f);
            if (pos == null) return;
            var active = new ActiveEvent { Type = WorldEventType.Convoy, ExpireMs = nowMs + 360000 };
            string[] models = { "CRUSADER", "BARRACKS" };
            var dest = RingPoint(playerPos, 300f, 400f) ?? playerPos;
            foreach (var modelName in models)
            {
                var veh = SpawnVehicle(modelName, pos.Value, _rng.Next(360));
                if (veh == null) continue;
                active.Vehicles.Add(veh);
                var driver = SpawnPed("S_M_M_MARINE_01", pos.Value, 0f);
                if (driver == null) continue;
                try { Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, driver, true, true); } catch { }
                active.Peds.Add(driver);
                try
                {
                    Function.Call(Hash.GIVE_WEAPON_TO_PED, driver, (uint)WeaponHash.CarbineRifle, 120, false, true);
                    driver.SetIntoVehicle(veh, VehicleSeat.Driver);
                    driver.Task.DriveTo(veh, new Vector3(dest.X, dest.Y, dest.Z), 15f, 5f, DrivingStyle.Normal);
                }
                catch (Exception ex) { Logger.Debug("Convoy drive failed: {0}", ex.Message); }
            }
            if (active.Vehicles.Count == 0 && active.Peds.Count == 0) return;
            _active.Add(active);
            Logger.Info("Event: military convoy near {0}.", pos.Value);
            Notification.Show("Comboio militar avistado!");
        }

        private void FireHelicopter(Ped player, WorldPosition playerPos, long nowMs)
        {
            var pos = RingPoint(playerPos, 200f, 300f);
            if (pos == null) return;
            var heli = SpawnVehicle("BUZZARD", new WorldPosition(pos.Value.X, pos.Value.Y, playerPos.Z + 120f), 0f);
            if (heli == null) return;
            var pilot = SpawnPed("S_M_M_PILOT_01", new WorldPosition(pos.Value.X, pos.Value.Y, playerPos.Z + 120f), 0f);
            if (pilot == null) { try { heli.Delete(); } catch { } return; }
            try { pilot.SetIntoVehicle(heli, VehicleSeat.Driver); } catch { }
            var dir = new Vector3(playerPos.X - pos.Value.X, playerPos.Y - pos.Value.Y, 0f);
            float len = dir.Length();
            if (len > 0.01f) dir /= len;
            try { heli.Velocity = dir * 25f; } catch { }
            _active.Add(new ActiveEvent
            {
                Type = WorldEventType.Helicopter,
                ExpireMs = nowMs + 90000,
                Vehicles = new List<Vehicle> { heli },
                Peds = new List<Ped> { pilot },
                Target = playerPos,
                LastNoiseMs = 0
            });
            Logger.Info("Event: recon helicopter overhead.");
            Notification.Show("Helicoptero de reconhecimento!");
        }

        private void FireLooters(Ped player, WorldPosition playerPos, long nowMs)
        {
            var loot = Loot();
            WorldPosition anchor = playerPos;
            var spot = loot?.NearestSpotPosition(playerPos);
            if (spot != null) anchor = spot.Value;
            string[] models = { "A_M_M_HILLBILLY_01", "A_M_Y_HIPSTER_01", "A_M_M_TRAMP_01" };
            var active = new ActiveEvent { Type = WorldEventType.Looters, ExpireMs = nowMs + 300000, Target = anchor };
            foreach (var modelName in models)
            {
                var p = RingPoint(anchor, 5f, 15f) ?? anchor;
                var ped = SpawnPed(modelName, p, 0f);
                if (ped == null) continue;
                try { Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, ped, true, true); } catch { }
                active.Peds.Add(ped);
            }
            if (active.Peds.Count == 0) return;
            _active.Add(active);
            Logger.Info("Event: looters near {0}.", anchor);
            Notification.Show("Saqueadores na area!");
        }

        private void FireRescue(WorldPosition playerPos, long nowMs)
        {
            Survivors.SurvivorManager survivors = null;
            try { survivors = _context.Services.Resolve<Survivors.SurvivorManager>(); } catch { }
            var zombies = Zombies();
            if (survivors == null || zombies == null) return;
            var pos = RingPoint(playerPos, 50f, 100f);
            if (pos == null) return;
            var target = survivors.SpawnRescueTarget(pos.Value, nowMs);
            if (target == null) return;
            int attackers = 0;
            for (int i = 0; i < 4; i++)
            {
                var p = RingPoint(pos.Value, 5f, 15f) ?? pos.Value;
                zombies.QueueSpawn(zombies.PickThreatType(), p, isHordeMember: false);
                attackers++;
            }
            Noise()?.Emit(NoiseType.Scream, pos.Value, 80f);
            _active.Add(new ActiveEvent
            {
                Type = WorldEventType.Rescue,
                ExpireMs = nowMs + 180000,
                TargetPed = target,
                Target = pos.Value,
                Phase = attackers
            });
            Logger.Info("Event: survivor rescue at {0}.", pos.Value);
            Notification.Show("Sobrevivente pedindo ajuda!");
        }

        private void UpdateRescue(ActiveEvent active, long nowMs)
        {
            var target = active.TargetPed;
            if (target == null || !target.Exists() || target.IsDead)
            {
                Notification.Show("Nao resistiu...");
                Logger.Info("Event: rescue target lost.");
                active.ExpireMs = nowMs;
                return;
            }
            var zombies = Zombies();
            bool threatNear = false;
            if (zombies != null)
            {
                try
                {
                    foreach (var ped in GTA.World.GetNearbyPeds(target.Position, 30f))
                    {
                        try
                        {
                            if (ped != null && ped.Exists() && !ped.IsDead && zombies.IsPedConverted(ped))
                            {
                                threatNear = true;
                                break;
                            }
                        }
                        catch { }
                    }
                }
                catch { }
            }
            if (!threatNear)
            {
                try
                {
                    var survival = _context.Services.Resolve<Survival.SurvivalManager>();
                    survival?.Inventory.Add("Gold", 5);
                    survival?.Inventory.Add("Bandage", 1);
                }
                catch { }
                Notification.Show("Resgatado! +5 ouro");
                Logger.Info("Event: rescue completed (+5 gold, +1 bandage).");
                try
                {
                    var progression = _context.Services.Resolve<Progression.ProgressionManager>();
                    progression?.AddRescueXp();
                }
                catch { }
                active.ExpireMs = nowMs;
            }
        }

        private void UpdateActives(Ped player, WorldPosition playerPos, long nowMs)
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var active = _active[i];
                if (EventPolicy.IsExpired(nowMs, active.ExpireMs))
                {
                    CleanupActive(active);
                    _active.RemoveAt(i);
                    continue;
                }
                try
                {
                    if (active.Type == WorldEventType.Helicopter)
                    {
                        if (nowMs - active.LastNoiseMs > 5000)
                        {
                            active.LastNoiseMs = nowMs;
                            var hp = active.Vehicles.Count > 0 && active.Vehicles[0].Exists()
                                ? ToWorld(active.Vehicles[0].Position) : playerPos;
                            Noise()?.Emit(NoiseType.Vehicle, hp, 120f);
                        }
                        if (active.Vehicles.Count > 0 && active.Vehicles[0].Exists()
                            && active.Vehicles[0].Position.DistanceTo(player.Position) > 2000f)
                        {
                            CleanupActive(active);
                            _active.RemoveAt(i);
                        }
                    }
                    else if (active.Type == WorldEventType.Looters)
                    {
                        UpdateLooters(active, player, nowMs);
                    }
                    else if (active.Type == WorldEventType.Rescue)
                    {
                        UpdateRescue(active, nowMs);
                    }
                    else if (active.Type == WorldEventType.SupplyDrop)
                    {
                        UpdateSupplyDrop(active, player, nowMs);
                        if (!_active.Contains(active)) continue;
                    }
                }
                catch (Exception ex) { Logger.Debug("Event update failed: {0}", ex.Message); }
            }
        }

        private void UpdateLooters(ActiveEvent active, Ped player, long nowMs)
        {
            var loot = Loot();
            foreach (var ped in active.Peds)
            {
                if (ped == null || !ped.Exists() || ped.IsDead) continue;
                float distPlayer = ped.Position.DistanceTo(player.Position);
                if (distPlayer < 25f)
                {
                    try { Function.Call(Hash.TASK_COMBAT_PED, ped, player, 0, 16); } catch { }
                    continue;
                }
                if (active.Phase == 0)
                {
                    try { Function.Call(Hash.TASK_GO_STRAIGHT_TO_COORD, ped, active.Target.X, active.Target.Y, active.Target.Z, 1.5f, 10000, 0f, 0.5f); } catch { }
                    if (ped.Position.DistanceTo(new Vector3(active.Target.X, active.Target.Y, active.Target.Z)) < 4f)
                    {
                        active.Phase = 1;
                        if (loot != null && loot.ForceCooldownNearest(active.Target, nowMs))
                        {
                            Notification.Show("Saqueadores levaram tudo!");
                            Logger.Info("Event: looters stripped a loot spot.");
                        }
                        try { ped.Task.WanderAround(); } catch { }
                    }
                }
            }
        }

        private Prop SpawnCrate(WorldPosition pos)
        {
            string[] candidates = { "ex_prop_crate_closed_bc", "prop_box_wood05a", "prop_crate_01a" };
            foreach (var name in candidates)
            {
                try
                {
                    var model = new Model(name);
                    if (!model.IsValid) continue;
                    model.Request(2000);
                    if (!model.IsLoaded) continue;
                    var prop = GTA.World.CreateProp(model, new Vector3(pos.X, pos.Y, pos.Z), false, false);
                    model.MarkAsNoLongerNeeded();
                    if (prop == null || !prop.Exists()) continue;
                    Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, prop, true, true);
                    Logger.Info("Supply crate model: {0}.", name);
                    return prop;
                }
                catch (Exception ex) { Logger.Debug("Supply crate candidate {0} failed: {1}", name, ex.Message); }
            }
            Logger.Warning("Supply drop aborted: no crate model available.");
            return null;
        }

        private Prop SpawnChute(WorldPosition pos)
        {
            string[] candidates = { "p_parachute_s", "prop_parachute" };
            foreach (var name in candidates)
            {
                try
                {
                    var model = new Model(name);
                    if (!model.IsValid) continue;
                    model.Request(2000);
                    if (!model.IsLoaded) continue;
                    var prop = GTA.World.CreateProp(model, new Vector3(pos.X, pos.Y, pos.Z), false, false);
                    model.MarkAsNoLongerNeeded();
                    if (prop == null || !prop.Exists()) continue;
                    Logger.Info("Supply chute model: {0}.", name);
                    return prop;
                }
                catch { }
            }
            return null;
        }

        private int StartFlare(WorldPosition pos)
        {
            try
            {
                return Function.Call<int>(Hash.START_SCRIPT_FIRE, pos.X, pos.Y, pos.Z, 25, false);
            }
            catch (Exception ex) { Logger.Debug("Supply flare failed: {0}", ex.Message); return -1; }
        }

        private void CleanupActive(ActiveEvent active)
        {
            try
            {
                if (active.Blip != null)
                {
                    try { active.Blip.Delete(); } catch { }
                    active.Blip = null;
                }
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
                if (active.FlareHandle >= 0)
                {
                    try { Function.Call(Hash.REMOVE_SCRIPT_FIRE, active.FlareHandle); } catch { }
                    active.FlareHandle = -1;
                }
                if (active.FlareHandle2 >= 0)
                {
                    try { Function.Call(Hash.REMOVE_SCRIPT_FIRE, active.FlareHandle2); } catch { }
                    active.FlareHandle2 = -1;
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
                foreach (var veh in active.Vehicles)
                {
                    try { if (veh != null && veh.Exists()) veh.Delete(); } catch { }
                }
            }
            catch { }
        }

        private void Cleanup()
        {
            long nowMs = Environment.TickCount;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                if (EventPolicy.IsExpired(nowMs, _active[i].ExpireMs))
                {
                    CleanupActive(_active[i]);
                    _active.RemoveAt(i);
                }
            }
        }

        private WorldPosition? RingPoint(WorldPosition center, float minD, float maxD)
        {
            for (int i = 0; i < 8; i++)
            {
                double angle = _rng.NextDouble() * Math.PI * 2.0;
                float dist = minD + (float)_rng.NextDouble() * Math.Max(1f, maxD - minD);
                float x = center.X + (float)Math.Cos(angle) * dist;
                float y = center.Y + (float)Math.Sin(angle) * dist;
                var ground = Extinction.WorldGeometry.TryGetGround(x, y, center.Z);
                if (ground != null) return ground;
            }
            return null;
        }

        private Ped SpawnPed(string modelName, WorldPosition pos, float heading)
        {
            try
            {
                var model = new Model(modelName);
                if (!model.IsValid) return null;
                model.Request(2000);
                if (!model.IsLoaded) return null;
                var ped = GTA.World.CreatePed(model, new Vector3(pos.X, pos.Y, pos.Z), heading);
                model.MarkAsNoLongerNeeded();
                return ped;
            }
            catch (Exception ex) { Logger.Debug("SpawnPed failed: {0}", ex.Message); return null; }
        }

        private Vehicle SpawnVehicle(string modelName, WorldPosition pos, float heading)
        {
            try
            {
                var model = new Model(modelName);
                if (!model.IsValid) return null;
                model.Request(2000);
                if (!model.IsLoaded) return null;
                var veh = GTA.World.CreateVehicle(model, new Vector3(pos.X, pos.Y, pos.Z), heading);
                model.MarkAsNoLongerNeeded();
                return veh;
            }
            catch (Exception ex) { Logger.Debug("SpawnVehicle failed: {0}", ex.Message); return null; }
        }

        private bool IsSafePosition(WorldPosition pos)
        {
            try
            {
                if (_zoneManager == null) _zoneManager = _context.Services.Resolve<Zones.ZoneManager>();
                if (_zoneManager != null && Zones.ZonePolicy.IsSafePosition(pos, _zoneManager.Zones)) return true;
                var shelter = _context.Services.Resolve<Shelter.ShelterManager>();
                return shelter != null && shelter.IsInTentSafezone(pos);
            }
            catch { return false; }
        }

        private ZombieManager Zombies()
        {
            try
            {
                if (_zombieManager == null) _zombieManager = _context.Services.Resolve<ZombieManager>();
                return _zombieManager;
            }
            catch { return null; }
        }

        private NoiseManager Noise()
        {
            try
            {
                if (_noiseManager == null) _noiseManager = _context.Services.Resolve<NoiseManager>();
                return _noiseManager;
            }
            catch { return null; }
        }

        private LootManager Loot()
        {
            try
            {
                if (_lootManager == null) _lootManager = _context.Services.Resolve<LootManager>();
                return _lootManager;
            }
            catch { return null; }
        }

        private static WorldPosition ToWorld(Vector3 v)
        {
            return new WorldPosition(v.X, v.Y, v.Z);
        }

        private sealed class ActiveEvent
        {
            public WorldEventType Type;
            public long ExpireMs;
            public Ped TargetPed;
            public Prop Crate;
            public Prop Chute;
            public int FlareHandle = -1;
            public int FlareHandle2 = -1;
            public long FallStartMs;
            public long LandAtMs;
            public long LastFlareMs;
            public string TierTable;
            public bool Warned60;
            public List<Ped> Peds = new List<Ped>();
            public List<Vehicle> Vehicles = new List<Vehicle>();
            public Blip Blip;
            public string SpotName;
            public WorldPosition Target;
            public int Phase;
            public long LastNoiseMs;
        }

        public void Shutdown()
        {
            for (int i = _active.Count - 1; i >= 0; i--) CleanupActive(_active[i]);
            _active.Clear();
            Logger.Debug("Event system shut down.");
        }
    }
}
