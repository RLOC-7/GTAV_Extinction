using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Extinction.Core;
using Extinction.Vehicles;
using GTA;
using GTA.Math;
using GTA.Native;

namespace Extinction.World
{
    public sealed class VehicleGarage : IGameSystem, IFrequencyTickable
    {
        public const int MaxSlots = 10;
        public const string GaragePropModel = "prop_parknmeter_01";
        private const float GarageInteractRadius = 3.5f;
        private const float TrackMoveThreshold = 3f;
        private const long TrackSaveIntervalMs = 5000;

        private readonly GameContext _context;
        private readonly Dictionary<int, GarageSlot> _slots = new Dictionary<int, GarageSlot>();
        private readonly Dictionary<int, Vehicle> _live = new Dictionary<int, Vehicle>();
        private readonly Dictionary<int, Blip> _blips = new Dictionary<int, Blip>();
        private Prop _garageProp;
        private Blip _garageBlip;
        private GarageSpotData _garageSpot;
        private string _savePath;
        private bool _dirty;
        private long _lastSaveMs;
        private Vehicles.VehicleStorageManager _storageManager;

        public VehicleGarage(GameContext context) { _context = context; }

        private Logger Logger => _context.Logger;

        public TickFrequency TickFrequency => TickFrequency.Regular;

        public void Initialize()
        {
            var configPath = _context.Configuration.FilePath;
            _savePath = !string.IsNullOrEmpty(configPath) ? System.IO.Path.Combine(System.IO.Path.GetDirectoryName(configPath), "extinction_vehicles.ini") : null;
            _storageManager = _context.Services.Resolve<Vehicles.VehicleStorageManager>();
            LoadAll();
            Logger.Info("Vehicle garage initialized ({0}/{1} slots).", _slots.Count, MaxSlots);
        }

        public string SlotLabel(int index)
        {
            if (!_slots.TryGetValue(index, out var slot)) return "Vazio";
            int pct = (int)System.Math.Round(System.Math.Max(0f, System.Math.Min(100f, slot.Fuel)));
            return slot.ModelName + (slot.Stored ? " [guardado]" : " [rua]") + " ⛽" + pct + "%";
        }

        public bool HasSlot(int index)
        {
            return index >= 0 && index < MaxSlots && _slots.ContainsKey(index);
        }

        public bool IsStored(int index)
        {
            return _slots.TryGetValue(index, out var slot) && slot.Stored;
        }

        /// <summary>True when the slot tracks a live, drivable vehicle.</summary>
        public bool IsActiveLive(int index)
        {
            return TryGetLive(index, out _);
        }

        private bool TryGetLive(int index, out Vehicle veh)
        {
            veh = null;
            try
            {
                if (!_slots.TryGetValue(index, out var slot)) return false;
                if (!_live.TryGetValue(index, out var tracked) || tracked == null || !tracked.Exists() || tracked.IsDead) return false;
                uint model = 0;
                try { model = (uint)tracked.Model.Hash; } catch { return false; }
                if (model == 0 || model != slot.ModelHash) return false;
                veh = tracked;
                return true;
            }
            catch { return false; }
        }

        private int FindSlotByHandle(int handle)
        {
            foreach (var kv in _slots)
            {
                try
                {
                    if (TryGetLive(kv.Key, out var veh) && veh.Handle == handle) return kv.Key;
                }
                catch { }
            }
            return -1;
        }

        private int FirstEmptySlot()
        {
            for (int i = 0; i < MaxSlots; i++)
            {
                if (!_slots.ContainsKey(i)) return i;
            }
            return -1;
        }

        public bool SaveSlot(int index)
        {
            if (index < 0 || index >= MaxSlots) return false;
            if (_slots.ContainsKey(index)) return false;
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists()) return false;
            Vehicle veh = null;
            try
            {
                veh = player.IsInVehicle() ? player.CurrentVehicle : NearestVehicle(player, 5f);
                if (veh == null || !veh.Exists()) return false;
                if (FindSlotByHandle(veh.Handle) >= 0) return false;
                // Qualquer veículo próximo pode ser guardado (abandonado, tráfego, evento, reward).
                _slots[index] = new GarageSlot
                {
                    ModelHash = (uint)veh.Model.Hash,
                    ModelName = veh.DisplayName ?? veh.Model.ToString(),
                    X = veh.Position.X,
                    Y = veh.Position.Y,
                    Z = veh.Position.Z,
                    Heading = veh.Heading,
                    Engine = veh.EngineHealth,
                    Body = veh.BodyHealth,
                    Fuel = TryGetFuel(veh),
                    PrimaryColor = TryGetPrimaryColor(veh),
                    SecondaryColor = TryGetSecondaryColor(veh),
                    Tint = TryGetTint(veh),
                    Plate = TryGetPlate(veh),
                    Stored = false,
                    Kind = GaragePolicy.KindFor(SafeVehicleType(veh)),
                    Mods = CaptureMods(veh),
                    Turbo = IsToggleModOn(veh, 18),
                    XenonLights = IsToggleModOn(veh, 22),
                    CustomTires = IsToggleModOn(veh, 23)
                };
                TrackLive(index, veh);
                // Vincula o inventário do veículo ao slot da garagem (persistência de itens).
                if (_storageManager != null)
                {
                    var storage = _storageManager.GetOrCreateForVehicle(veh);
                    if (storage != null)
                    {
                        _storageManager.BindToGarageSlot(index, veh);
                        _slots[index].StorageId = storage.StorageId;
                    }
                }
                SaveAll();
                // A garagem passa a ser a dona do veículo: libera das listas de
                // despawn dos spawners (abandonados, tráfego distante) para que
                // não sejam deletados enquanto o slot estiver ativo.
                try
                {
                    var abandoned = _context.Services.Resolve<AbandonedVehicles>();
                    abandoned?.ReleaseVehicle(veh);
                }
                catch { }
                try
                {
                    var traffic = _context.Services.Resolve<DistantTraffic>();
                    traffic?.ReleaseVehicle(veh);
                }
                catch { }
                return true;
            }
            catch { return false; }
        }

        private static VehicleType SafeVehicleType(Vehicle veh)
        {
            try { return veh.Type; } catch { return VehicleType.Automobile; }
        }

        public bool ClearSlot(int index)
        {
            if (index < 0 || index >= MaxSlots || !_slots.ContainsKey(index)) return false;
            if (_storageManager != null)
                _storageManager.UnbindGarageSlot(index);
            DeleteLive(index);
            _slots.Remove(index);
            DeleteSlotBlip(index);
            SaveAll();
            return true;
        }

        private void TrackLive(int index, Vehicle veh)
        {
            try
            {
                if (!_slots.TryGetValue(index, out var slot) || slot.Stored) return;
                if (veh == null || !veh.Exists()) return;
                _live[index] = veh;
                try { Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, veh, true, true); } catch { }
                RefreshSlotBlip(index, veh, slot);
            }
            catch (Exception ex) { Logger.Debug("Garage track failed: {0}", ex.Message); }
        }

        private bool DeleteLive(int index)
        {
            try
            {
                if (!_live.TryGetValue(index, out var veh) || veh == null) return true;
                _live.Remove(index);
                try
                {
                    if (!veh.Exists() || veh.IsDead) return true;
                    // Never delete the car the player is driving.
                    try
                    {
                        var player = GamePlayer.TryGetPed();
                        if (player != null && player.Exists() && player.IsInVehicle()
                            && player.CurrentVehicle != null && player.CurrentVehicle.Handle == veh.Handle)
                            return false;
                    }
                    catch { }
                    if (_slots.TryGetValue(index, out var slot) && slot != null)
                    {
                        uint model = 0;
                        try { model = (uint)veh.Model.Hash; } catch { return false; }
                        if (model == 0 || model != slot.ModelHash) return false;
                        veh.Delete();
                    }
                }
                catch { return false; }
                try { return !veh.Exists(); } catch { return true; }
            }
            catch { return false; }
        }

        private void RefreshSlotBlip(int index, Vehicle veh, GarageSlot slot)
        {
            try
            {
                DeleteSlotBlip(index);
                if (veh == null || !veh.Exists() || slot == null || slot.Stored) return;
                try
                {
                    var attached = veh.AttachedBlips;
                    if (attached != null)
                    {
                        foreach (var b in attached) { try { b?.Delete(); } catch { } }
                    }
                }
                catch { }
                Blip blip = null;
                try { blip = veh.AddBlip(); } catch { return; }
                if (blip == null) return;
                try
                {
                    blip.Sprite = GaragePolicy.IconFor(SafeVehicleType(veh));
                    blip.Color = BlipColor.Green;
                    blip.Name = slot.ModelName;
                    blip.IsShortRange = false;
                }
                catch { try { blip.Delete(); } catch { } return; }
                _blips[index] = blip;
            }
            catch { }
        }

        private void DeleteSlotBlip(int index)
        {
            try
            {
                if (_blips.TryGetValue(index, out var blip))
                {
                    _blips.Remove(index);
                    try { blip?.Delete(); } catch { }
                }
            }
            catch { }
        }

        private static int TryGetPrimaryColor(Vehicle veh)
        {
            try { return (int)veh.Mods.PrimaryColor; } catch { return -1; }
        }

        private static int TryGetSecondaryColor(Vehicle veh)
        {
            try { return (int)veh.Mods.SecondaryColor; } catch { return -1; }
        }

        private static int TryGetTint(Vehicle veh)
        {
            try { return (int)veh.Mods.WindowTint; } catch { return -1; }
        }

        private static string TryGetPlate(Vehicle veh)
        {
            try { return (Function.Call<string>(Hash.GET_VEHICLE_NUMBER_PLATE_TEXT, veh) ?? string.Empty).Trim(); } catch { return string.Empty; }
        }

        private static float TryGetFuel(Vehicle veh)
        {
            try { return Math.Max(0f, Math.Min(100f, veh.FuelLevel)); } catch { return 100f; }
        }

        private static void TryApplyFuel(Vehicle veh, float fuel)
        {
            try { veh.FuelLevel = Math.Max(0f, Math.Min(100f, fuel)); } catch { }
        }

        /// <summary>Captura as customizações/tuning do veículo em uma string compacta.</summary>
        private static string CaptureMods(Vehicle veh)
        {
            try
            {
                var parts = new List<string>();
                parts.Add("kit:" + GetVehicleMod(veh, -1)); // mod kit
                foreach (var comp in new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 23 })
                {
                    parts.Add("c" + comp + ":" + GetVehicleMod(veh, comp));
                }
                parts.Add("turbo:" + (IsToggleModOn(veh, 18) ? 1 : 0));
                parts.Add("xenon:" + (IsToggleModOn(veh, 22) ? 1 : 0));
                parts.Add("customtires:" + (IsToggleModOn(veh, 23) ? 1 : 0));
                parts.Add("wheeltype:" + (int)GetWheelType(veh));
                return string.Join("|", parts);
            }
            catch { return string.Empty; }
        }

        /// <summary>Aplica customizações/tuning salvos a um veículo recriado.</summary>
        private static void ApplyMods(Vehicle veh, string mods, bool turbo, bool xenon, bool customTires)
        {
            try
            {
                if (!string.IsNullOrEmpty(mods))
                {
                    foreach (var part in mods.Split('|'))
                    {
                        if (string.IsNullOrEmpty(part)) continue;
                        var kv = part.Split(':');
                        if (kv.Length != 2) continue;
                        var name = kv[0];
                        if (!int.TryParse(kv[1], out var index)) continue;
                        try
                        {
                            if (name == "kit")
                            {
                                SetVehicleModKit(veh, index);
                                continue;
                            }
                            if (name.StartsWith("c") && name.Length > 1)
                            {
                                if (int.TryParse(name.Substring(1), out var comp))
                                    SetVehicleMod(veh, comp, index);
                                continue;
                            }
                            switch (name)
                            {
                                case "wheeltype": SetWheelType(veh, (VehicleWheelType)index); break;
                            }
                        }
                        catch { }
                    }
                }
                SetToggleMod(veh, 18, turbo);
                SetToggleMod(veh, 22, xenon);
                SetToggleMod(veh, 23, customTires);
            }
            catch { }
        }

        private static int GetVehicleMod(Vehicle veh, int componentIndex)
        {
            try { return Function.Call<int>(Hash.GET_VEHICLE_MOD, veh, componentIndex); }
            catch { return -1; }
        }

        private static void SetVehicleMod(Vehicle veh, int componentIndex, int modIndex)
        {
            try { Function.Call(Hash.SET_VEHICLE_MOD, veh, componentIndex, modIndex, false); }
            catch { }
        }

        private static void SetVehicleModKit(Vehicle veh, int kitIndex)
        {
            try { Function.Call(Hash.SET_VEHICLE_MOD_KIT, veh, kitIndex); }
            catch { }
        }

        private static bool IsToggleModOn(Vehicle veh, int modIndex)
        {
            try { return Function.Call<bool>(Hash.IS_TOGGLE_MOD_ON, veh, modIndex); }
            catch { return false; }
        }

        private static void SetToggleMod(Vehicle veh, int modIndex, bool on)
        {
            try { Function.Call(Hash.TOGGLE_VEHICLE_MOD, veh, modIndex, on); }
            catch { }
        }

        private static VehicleWheelType GetWheelType(Vehicle veh)
        {
            try { return Function.Call<VehicleWheelType>(Hash.GET_VEHICLE_WHEEL_TYPE, veh); }
            catch { return VehicleWheelType.Sport; }
        }

        private static void SetWheelType(Vehicle veh, VehicleWheelType type)
        {
            try { Function.Call(Hash.SET_VEHICLE_WHEEL_TYPE, veh, (int)type); }
            catch { }
        }

        private void ApplyLooks(Vehicle veh, GarageSlot slot)
        {
            try
            {
                if (slot.PrimaryColor >= 0) veh.Mods.PrimaryColor = (VehicleColor)slot.PrimaryColor;
                if (slot.SecondaryColor >= 0) veh.Mods.SecondaryColor = (VehicleColor)slot.SecondaryColor;
                if (slot.Tint >= 0) veh.Mods.WindowTint = (VehicleWindowTint)slot.Tint;
                if (!string.IsNullOrEmpty(slot.Plate)) Function.Call(Hash.SET_VEHICLE_NUMBER_PLATE_TEXT, veh, slot.Plate);
            }
            catch (Exception ex) { Logger.Debug("Garage looks failed: {0}", ex.Message); }
        }

        private static Vehicle NearestVehicle(Ped player, float radius)
        {
            try
            {
                Vehicle best = null;
                float bestDist = radius;
                foreach (var veh in GTA.World.GetNearbyVehicles(player.Position, radius))
                {
                    try
                    {
                        if (veh == null || !veh.Exists()) continue;
                        float d = player.Position.DistanceTo(veh.Position);
                        if (d < bestDist) { bestDist = d; best = veh; }
                    }
                    catch { }
                }
                return best;
            }
            catch { return null; }
        }

        public bool SpawnSlot(int index)
        {
            if (!_slots.TryGetValue(index, out var slot)) return false;
            if (TryGetLive(index, out _)) return false;
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists()) return false;
            try
            {
                var model = new Model((int)slot.ModelHash);
                if (!model.IsValid) return false;
                model.Request(2000);
                if (!model.IsLoaded) return false;
                Vector3 spawn;
                float heading = player.Heading;
                if (slot.Kind == GarageVehicleKind.Water)
                {
                    spawn = new Vector3(slot.X, slot.Y, slot.Z);
                    heading = slot.Heading;
                }
                else
                {
                    var p = player.Position;
                    var pos = Extinction.WorldGeometry.GroundClamp(p.X + 4f, p.Y, p.Z);
                    spawn = new Vector3(pos.X, pos.Y, pos.Z);
                }
                var veh = GTA.World.CreateVehicle(model, spawn, heading);
                model.MarkAsNoLongerNeeded();
                if (veh == null || !veh.Exists()) return false;
                veh.EngineHealth = slot.Engine;
                veh.BodyHealth = slot.Body;
                TryApplyFuel(veh, slot.Fuel);
                ApplyLooks(veh, slot);
                ApplyMods(veh, slot.Mods, slot.Turbo, slot.XenonLights, slot.CustomTires);
                slot.Stored = false;
                slot.X = veh.Position.X;
                slot.Y = veh.Position.Y;
                slot.Z = veh.Position.Z;
                slot.Heading = veh.Heading;
                TrackLive(index, veh);
                if (_storageManager != null)
                    _storageManager.RestoreFromGarageSlot(index, veh, slot.StorageId);
                MarkDirty();
                Logger.Info("Garage slot {0} spawned near player.", index);
                return true;
            }
            catch (Exception ex) { Logger.Debug("Garage spawn failed: {0}", ex.Message); return false; }
        }

        /// <summary>Stores the live vehicle of an active slot in the garage (despawns it).</summary>
        public bool StoreSlot(int index)
        {
            try
            {
                if (!_slots.TryGetValue(index, out var slot) || slot.Stored) return false;
                if (!TryGetLive(index, out var veh)) return false;
                try
                {
                    slot.X = veh.Position.X;
                    slot.Y = veh.Position.Y;
                    slot.Z = veh.Position.Z;
                    slot.Heading = veh.Heading;
                    try { slot.Engine = veh.EngineHealth; } catch { }
                    try { slot.Body = veh.BodyHealth; } catch { }
                    slot.Fuel = TryGetFuel(veh);
                    slot.Mods = CaptureMods(veh);
                    slot.Turbo = IsToggleModOn(veh, 18);
                    slot.XenonLights = IsToggleModOn(veh, 22);
                    slot.CustomTires = IsToggleModOn(veh, 23);
                }
                catch { }
                // Only mark stored when the live car is actually gone;
                // otherwise the world keeps a twin of the stored slot.
                if (!DeleteLive(index)) return false;
                DeleteSlotBlip(index);
                slot.Stored = true;
                SaveAll();
                Logger.Info("Garage slot {0} stored.", index);
                return true;
            }
            catch (Exception ex) { Logger.Debug("Garage store failed: {0}", ex.Message); return false; }
        }

        /// <summary>Teleports an on-foot player next to the slot's live vehicle.</summary>
        public bool GoToSlotVehicle(int index)
        {
            try
            {
                if (!TryGetLive(index, out var veh)) return false;
                var player = GamePlayer.TryGetPed();
                if (player == null || !player.Exists() || player.IsDead) return false;
                try { if (player.IsInVehicle()) return false; } catch { return false; }
                var p = veh.Position;
                player.Position = new Vector3(p.X + 3f, p.Y, p.Z);
                return true;
            }
            catch (Exception ex) { Logger.Debug("Garage goto failed: {0}", ex.Message); return false; }
        }

        private void SaveAll()
        {
            if (string.IsNullOrEmpty(_savePath)) return;
            try
            {
                var data = new Dictionary<int, GarageSlotData>();
                foreach (var kv in _slots)
                {
                    var s = kv.Value;
                    if (s == null) continue;
                    data[kv.Key] = new GarageSlotData
                    {
                        ModelHash = s.ModelHash,
                        ModelName = s.ModelName,
                        X = s.X, Y = s.Y, Z = s.Z, Heading = s.Heading,
                        Engine = s.Engine, Body = s.Body,
                        Fuel = s.Fuel,
                        PrimaryColor = s.PrimaryColor,
                        SecondaryColor = s.SecondaryColor,
                        Tint = s.Tint,
                        Plate = s.Plate,
                        Stored = s.Stored,
                        Kind = s.Kind,
                        StorageId = s.StorageId ?? string.Empty
                    };
                }
                GarageSpotData spot = null;
                if (_garageSpot != null) spot = new GarageSpotData { X = _garageSpot.X, Y = _garageSpot.Y, Z = _garageSpot.Z, Heading = _garageSpot.Heading };
                Core.SaveFiles.WriteAtomic(_savePath, VehicleGarageSave.Format(data, spot));
                _dirty = false;
                _lastSaveMs = Environment.TickCount;
            }
            catch (Exception ex) { Logger.Debug("Garage save failed: {0}", ex.Message); }
        }

        private void MarkDirty()
        {
            _dirty = true;
        }

        private void LoadAll()
        {
            _slots.Clear();
            _live.Clear();
            _blips.Clear();
            _garageSpot = null;
            if (string.IsNullOrEmpty(_savePath)) return;
            string text = null;
            if (Core.SaveFiles.TryReadText(_savePath, out var main)
                && Core.SaveFiles.IsSupportedVersion(main)) text = main;
            else if (Core.SaveFiles.TryReadBackupText(_savePath, out var backup)
                && Core.SaveFiles.IsSupportedVersion(backup)) text = backup;
            if (text == null) return;
            text = Core.SaveMigration.Migrate(text);
            if (!VehicleGarageSave.TryParse(text, out var data, out var spot)) return;
            foreach (var kv in data)
            {
                if (kv.Key < 0 || kv.Key >= MaxSlots) continue;
                var d = kv.Value;
                if (d == null) continue;
                _slots[kv.Key] = new GarageSlot
                {
                    ModelHash = d.ModelHash,
                    ModelName = string.IsNullOrEmpty(d.ModelName) ? d.ModelHash.ToString() : d.ModelName,
                    X = d.X, Y = d.Y, Z = d.Z, Heading = d.Heading,
                    Engine = d.Engine <= 0 ? 1000f : d.Engine,
                    Body = d.Body <= 0 ? 1000f : d.Body,
                    Fuel = d.Fuel,
                    PrimaryColor = d.PrimaryColor,
                    SecondaryColor = d.SecondaryColor,
                    Tint = d.Tint,
                    Plate = d.Plate ?? string.Empty,
                    Stored = d.Stored,
                    Kind = d.Kind,
                    StorageId = d.StorageId ?? string.Empty
                };
            }
            _garageSpot = spot;
            SpawnGarageProp();
            var world = SnapshotWorldVehicles();
            int missionCount = 0;
            foreach (var c in world) if (c != null && c.IsMission) missionCount++;
            Logger.Info("Garage load: {0} live vehicle(s) ({1} mission) in world snapshot.", world.Count, missionCount);
            if (world.Count == 0 && _slots.Count > 0)
            {
                Logger.Info("Garage load: empty snapshot with saved slots (fresh session or streaming); respawning.");
            }
            foreach (var kv in _slots)
            {
                if (kv.Value == null || kv.Value.Stored) continue;
                int handle = GaragePolicy.ChooseReattach(world, kv.Value.ModelHash, kv.Value.Plate, kv.Value.X, kv.Value.Y, kv.Value.Z);
                if (handle >= 0)
                {
                    world.RemoveAll(c => c != null && c.Handle == handle);
                    if (Reattach(kv.Key, kv.Value, handle)) continue;
                }
                int fallbackHandle = GaragePolicy.ChooseParkedFallback(
                    world, kv.Value.ModelHash, kv.Value.Plate, kv.Value.Kind,
                    kv.Value.X, kv.Value.Y, kv.Value.Z);
                if (fallbackHandle >= 0)
                {
                    world.RemoveAll(c => c != null && c.Handle == fallbackHandle);
                    Logger.Info("Garage slot {0} matched parked non-mission vehicle ({1}); re-attaching instead of duplicating.",
                        kv.Key, kv.Value.ModelName);
                    if (Reattach(kv.Key, kv.Value, fallbackHandle)) continue;
                }
                Respawn(kv.Key, kv.Value);
            }
            if (_dirty) SaveAll();
        }

        /// <summary>
        /// Snapshots live world vehicles once per load so every active slot
        /// can re-attach to its real car (mission-flagged first, with a tight
        /// parked-position fallback for trainer-spawned vehicles) instead of
        /// spawning a dupe on top of the old one.
        /// </summary>
        private List<GaragePolicy.GarageWorldVehicle> SnapshotWorldVehicles()
        {
            var list = new List<GaragePolicy.GarageWorldVehicle>();
            try
            {
                Vehicle[] all = null;
                try { all = GTA.World.GetAllVehicles(); } catch { return list; }
                if (all == null) return list;
                foreach (var v in all)
                {
                    try
                    {
                        if (v == null || !v.Exists() || v.IsDead) continue;
                        bool mission = false;
                        try { mission = Function.Call<bool>(Hash.IS_ENTITY_A_MISSION_ENTITY, v); } catch { }
                        uint model = 0;
                        try { model = (uint)v.Model.Hash; } catch { continue; }
                        if (model == 0) continue;
                        string plate = TryGetPlate(v);
                        var p = v.Position;
                        list.Add(new GaragePolicy.GarageWorldVehicle
                        {
                            Handle = v.Handle,
                            ModelHash = model,
                            Plate = plate,
                            X = p.X, Y = p.Y, Z = p.Z,
                            IsMission = mission,
                            IsDead = false
                        });
                    }
                    catch { }
                }
            }
            catch (Exception ex) { Logger.Debug("Garage world snapshot failed: {0}", ex.Message); }
            return list;
        }

        /// <summary>
        /// Re-attaches a slot to its live world vehicle (no spawn, no move,
        /// safe with the player inside): snaps the slot to the real car.
        /// </summary>
        private bool Reattach(int index, GarageSlot slot, int handle)
        {
            try
            {
                var veh = Entity.FromHandle(handle) as Vehicle;
                if (veh == null || !veh.Exists() || veh.IsDead) return false;
                try
                {
                    var p = veh.Position;
                    slot.X = p.X;
                    slot.Y = p.Y;
                    slot.Z = p.Z;
                    try { slot.Heading = veh.Heading; } catch { }
                    try { slot.Engine = veh.EngineHealth; } catch { }
                    try { slot.Body = veh.BodyHealth; } catch { }
                    slot.Fuel = TryGetFuel(veh);
                    slot.Mods = CaptureMods(veh);
                    slot.Turbo = IsToggleModOn(veh, 18);
                    slot.XenonLights = IsToggleModOn(veh, 22);
                    slot.CustomTires = IsToggleModOn(veh, 23);
                }
                catch { }
                // Sempre aplique as customizações salvas ao reanexar, para garantir
                // que tuning esteja correto mesmo quando o veículo já existe no mundo.
                ApplyMods(veh, slot.Mods, slot.Turbo, slot.XenonLights, slot.CustomTires);
                TrackLive(index, veh);
                // Restaura o inventário do veículo vinculado a este slot.
                if (_storageManager != null)
                {
                    _storageManager.RestoreFromGarageSlot(index, veh, slot.StorageId);
                    if (string.IsNullOrEmpty(slot.StorageId) && _storageManager.TryGetForVehicle(veh, out var restored) && restored != null)
                        slot.StorageId = restored.StorageId;
                }
                MarkDirty();
                Logger.Info("Garage slot {0} re-attached to live vehicle ({1}).", index, slot.ModelName);
                return true;
            }
            catch (Exception ex) { Logger.Debug("Garage re-attach failed: {0}", ex.Message); return false; }
        }

        private void Respawn(int index, GarageSlot slot)
        {
            try
            {
                // Safety guard: never spawn a duplicate right on top of an identical
                // live vehicle parked at the saved coordinates (e.g. trainer heli).
                float guardRadius = slot.Kind == GarageVehicleKind.Land ? 5f : 10f;
                try
                {
                    var savedPos = new Vector3(slot.X, slot.Y, slot.Z);
                    foreach (var existing in GTA.World.GetNearbyVehicles(savedPos, guardRadius))
                    {
                        if (existing == null || !existing.Exists() || existing.IsDead) continue;
                        if ((uint)existing.Model.Hash != slot.ModelHash) continue;
                        if (slot.Kind == GarageVehicleKind.Land
                            && !string.IsNullOrWhiteSpace(slot.Plate)
                            && !string.Equals(TryGetPlate(existing), slot.Plate.Trim(), StringComparison.OrdinalIgnoreCase))
                            continue;
                        if (Reattach(index, slot, existing.Handle)) return;
                    }
                }
                catch { }

                var model = new Model((int)slot.ModelHash);
                if (!model.IsValid) return;
                model.Request(2000);
                if (!model.IsLoaded) return;
                Vector3 spawn;
                if (slot.Kind == GarageVehicleKind.Water)
                {
                    spawn = new Vector3(slot.X, slot.Y, slot.Z);
                }
                else
                {
                    var pos = Extinction.WorldGeometry.GroundClamp(slot.X, slot.Y, slot.Z);
                    spawn = new Vector3(pos.X, pos.Y, pos.Z);
                }
                var veh = GTA.World.CreateVehicle(model, spawn, slot.Heading);
                model.MarkAsNoLongerNeeded();
                if (veh == null || !veh.Exists()) return;
                veh.EngineHealth = slot.Engine;
                veh.BodyHealth = slot.Body;
                TryApplyFuel(veh, slot.Fuel);
                ApplyLooks(veh, slot);
                ApplyMods(veh, slot.Mods, slot.Turbo, slot.XenonLights, slot.CustomTires);
                TrackLive(index, veh);
                // Restaura o inventário do veículo vinculado a este slot.
                if (_storageManager != null)
                {
                    _storageManager.RestoreFromGarageSlot(index, veh, slot.StorageId);
                    if (string.IsNullOrEmpty(slot.StorageId) && _storageManager.TryGetForVehicle(veh, out var restored) && restored != null)
                        slot.StorageId = restored.StorageId;
                }
                Logger.Info("Garage slot {0} respawned ({1}).", index, slot.ModelName);
            }
            catch (Exception ex) { Logger.Debug("Garage respawn failed: {0}", ex.Message); }
        }

        public void Tick()
        {
            try
            {
                TickDestroyed();
                TickPositions();
                TickGarageProp();
            }
            catch (Exception ex) { Logger.Debug("Garage tick failed: {0}", ex.Message); }
        }

        private void TickDestroyed()
        {
            List<int> dead = null;
            foreach (var kv in _slots)
            {
                try
                {
                    if (kv.Value == null || kv.Value.Stored) continue;
                    if (!_live.TryGetValue(kv.Key, out var veh) || veh == null) continue;
                    bool gone = false;
                    bool mismatch = false;
                    try
                    {
                        if (!veh.Exists() || veh.IsDead) gone = true;
                        else
                        {
                            uint model = 0;
                            try { model = (uint)veh.Model.Hash; } catch { }
                            if (model == 0 || model != kv.Value.ModelHash) mismatch = true;
                        }
                    }
                    catch { gone = true; }
                    if (mismatch)
                    {
                        _live.Remove(kv.Key);
                        DeleteSlotBlip(kv.Key);
                        Logger.Info("Garage slot {0} untracked stale handle ({1}).", kv.Key, kv.Value.ModelName);
                        continue;
                    }
                    if (gone)
                    {
                        if (dead == null) dead = new List<int>();
                        dead.Add(kv.Key);
                    }
                }
                catch { }
            }
            if (dead == null) return;
            foreach (var index in dead)
            {
                try
                {
                    string name = _slots.TryGetValue(index, out var s) ? s.ModelName : "?";
                    // Wreck goes back to storage instead of wiping the slot:
                    // the player keeps the investment and respawns it damaged.
                    if (_slots.TryGetValue(index, out var slot) && slot != null)
                    {
                        slot.Stored = true;
                        _live.Remove(index);
                        DeleteSlotBlip(index);
                        Logger.Info("Garage slot {0} wrecked, kept as stored ({1}).", index, name);
                        GTA.UI.Notification.Show("Veiculo destruido - na garagem!");
                    }
                }
                catch { }
            }
            if (dead.Count > 0) SaveAll();
        }

        private void TickPositions()
        {
            bool moved = false;
            foreach (var kv in _slots)
            {
                try
                {
                    if (kv.Value == null || kv.Value.Stored) continue;
                    if (!TryGetLive(kv.Key, out var veh)) continue;
                    var p = veh.Position;
                    float dx = p.X - kv.Value.X;
                    float dy = p.Y - kv.Value.Y;
                    float dz = p.Z - kv.Value.Z;
                    if (dx * dx + dy * dy + dz * dz < TrackMoveThreshold * TrackMoveThreshold) continue;
                    kv.Value.X = p.X;
                    kv.Value.Y = p.Y;
                    kv.Value.Z = p.Z;
                    try { kv.Value.Heading = veh.Heading; } catch { }
                    try { kv.Value.Engine = veh.EngineHealth; } catch { }
                    try { kv.Value.Body = veh.BodyHealth; } catch { }
                    try { kv.Value.Fuel = TryGetFuel(veh); } catch { }
                    moved = true;
                }
                catch { }
            }
            if (moved) MarkDirty();
            if (_dirty && Core.GameClock.ElapsedMs(Environment.TickCount, _lastSaveMs) >= TrackSaveIntervalMs)
            {
                SaveAll();
            }
        }

        public void Shutdown()
        {
            try
            {
                foreach (var kv in _blips)
                {
                    try { kv.Value?.Delete(); } catch { }
                }
                _blips.Clear();
                try { _garageBlip?.Delete(); } catch { }
                _garageBlip = null;
                try { if (_garageProp != null && _garageProp.Exists()) _garageProp.Delete(); } catch { }
                _garageProp = null;
                if (_dirty) SaveAll();
            }
            catch { }
        }

        public bool HasGarage => _garageSpot != null;

        /// <summary>Places (or moves) the garage meter at the player's position.</summary>
        public bool PlaceGarage()
        {
            try
            {
                var player = GamePlayer.TryGetPed();
                if (player == null || !player.Exists() || player.IsDead) return false;
                var p = player.Position;
                var pos = Extinction.WorldGeometry.GroundClamp(p.X, p.Y, p.Z);
                _garageSpot = new GarageSpotData { X = pos.X, Y = pos.Y, Z = pos.Z, Heading = player.Heading };
                SpawnGarageProp();
                SaveAll();
                Logger.Info("Garage placed at {0}.", _garageSpot);
                return true;
            }
            catch (Exception ex) { Logger.Debug("Garage place failed: {0}", ex.Message); return false; }
        }

        private void SpawnGarageProp()
        {
            try { _garageBlip?.Delete(); } catch { }
            _garageBlip = null;
            try
            {
                if (_garageProp != null && _garageProp.Exists()) _garageProp.Delete();
            }
            catch { }
            _garageProp = null;
            if (_garageSpot == null) return;
            try
            {
                var model = new Model(GaragePropModel);
                if (!model.IsValid) return;
                model.Request(2000);
                if (!model.IsLoaded) return;
                var prop = GTA.World.CreateProp(model, new Vector3(_garageSpot.X, _garageSpot.Y, _garageSpot.Z), false, false);
                model.MarkAsNoLongerNeeded();
                if (prop == null || !prop.Exists()) return;
                try
                {
                    prop.Heading = _garageSpot.Heading;
                    Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, prop, true, true);
                    Function.Call(Hash.FREEZE_ENTITY_POSITION, prop, true);
                }
                catch { }
                _garageProp = prop;
                try
                {
                    Blip blip = null;
                    try { blip = prop.AddBlip(); } catch { return; }
                    if (blip == null) return;
                    blip.Sprite = BlipSprite.Garage;
                    blip.Color = BlipColor.Yellow;
                    blip.Name = "Garagem";
                    blip.IsShortRange = false;
                    _garageBlip = blip;
                }
                catch { }
            }
            catch (Exception ex) { Logger.Debug("Garage prop failed: {0}", ex.Message); }
        }

        private void TickGarageProp()
        {
            try
            {
                if (_garageSpot == null) return;
                bool ok = false;
                try { ok = _garageProp != null && _garageProp.Exists(); } catch { }
                if (!ok) SpawnGarageProp();
            }
            catch { }
        }

        /// <summary>
        /// E interaction at the garage meter: with a vehicle stores it,
        /// on foot returns false so the caller can open the F10 menu.
        /// Returns true when the key press was consumed.
        /// </summary>
        public bool TryGarageInteract()
        {
            try
            {
                var player = GamePlayer.TryGetPed();
                if (player == null || !player.Exists() || player.IsDead) return false;
                if (_garageSpot == null || _garageProp == null || !_garageProp.Exists()) return false;
                var gp = new Vector3(_garageSpot.X, _garageSpot.Y, _garageSpot.Z);
                if (player.Position.DistanceTo(gp) > GarageInteractRadius) return false;
                Vehicle veh = null;
                try { veh = player.IsInVehicle() ? player.CurrentVehicle : NearestVehicle(player, 5f); } catch { }
                if (veh == null || !veh.Exists())
                {
                    try
                    {
                        var menu = _context.Services.Resolve<Debug.SystemMenuHud>();
                        if (menu == null) return false;
                        menu.Toggle();
                        return true;
                    }
                    catch { return false; }
                }
                int index = FindSlotByHandle(veh.Handle);
                if (index < 0) index = FirstEmptySlot();
                if (index < 0)
                {
                    GTA.UI.Notification.Show("Garagem cheia (10/10)!");
                    return true;
                }
                if (!_slots.ContainsKey(index))
                {
                    if (!SaveSlot(index)) return false;
                }
                if (StoreSlot(index))
                {
                    GTA.UI.Notification.Show($"Veiculo guardado [{index}]!");
                    return true;
                }
                return false;
            }
            catch (Exception ex) { Logger.Debug("Garage interact failed: {0}", ex.Message); return false; }
        }

        private sealed class GarageSlot
        {
            public uint ModelHash;
            public string ModelName;
            public float X;
            public float Y;
            public float Z;
            public float Heading;
            public float Engine;
            public float Body;
            public float Fuel = 100f;
            public int PrimaryColor = -1;
            public int SecondaryColor = -1;
            public int Tint = -1;
            public string Plate = string.Empty;
            public bool Stored;
            public GarageVehicleKind Kind = GarageVehicleKind.Land;
            public string StorageId = string.Empty; // Vincula ao inventário persistente do veículo.

            // Customizações / tuning do veículo.
            public string Mods = string.Empty;   // "kit:2|spoiler:3|engine:4|..." (componente:indice)
            public bool Turbo;
            public bool XenonLights;
            public bool CustomTires;
        }
    }
}
