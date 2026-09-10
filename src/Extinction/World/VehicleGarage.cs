using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Extinction.Core;
using GTA;
using GTA.Math;
using GTA.Native;

namespace Extinction.World
{
    public sealed class VehicleGarage : IGameSystem
    {
        public const int MaxSlots = 5;

        private readonly GameContext _context;
        private readonly Dictionary<int, GarageSlot> _slots = new Dictionary<int, GarageSlot>();
        private string _savePath;

        public VehicleGarage(GameContext context) { _context = context; }

        private Logger Logger => _context.Logger;

        public void Initialize()
        {
            var configPath = _context.Configuration.FilePath;
            _savePath = !string.IsNullOrEmpty(configPath) ? System.IO.Path.Combine(System.IO.Path.GetDirectoryName(configPath), "extinction_vehicles.ini") : null;
            LoadAll();
            Logger.Info("Vehicle garage initialized ({0}/5 slots).", _slots.Count);
        }

        public string SlotLabel(int index)
        {
            if (_slots.TryGetValue(index, out var slot)) return slot.ModelName;
            return "Vazio";
        }

        public bool SaveSlot(int index)
        {
            if (index < 0 || index >= MaxSlots) return false;
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists()) return false;
            Vehicle veh = null;
            try
            {
                veh = player.IsInVehicle() ? player.CurrentVehicle : NearestVehicle(player, 5f);
                if (veh == null || !veh.Exists()) return false;
                _slots[index] = new GarageSlot
                {
                    ModelHash = (uint)veh.Model.Hash,
                    ModelName = veh.DisplayName ?? veh.Model.ToString(),
                    X = veh.Position.X,
                    Y = veh.Position.Y,
                    Z = veh.Position.Z,
                    Heading = veh.Heading,
                    Engine = veh.EngineHealth,
                    Body = veh.BodyHealth
                };
                SaveAll();
                return true;
            }
            catch { return false; }
        }

        public bool ClearSlot(int index)
        {
            if (!_slots.Remove(index)) return false;
            SaveAll();
            return true;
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
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists()) return false;
            try
            {
                var model = new Model((int)slot.ModelHash);
                if (!model.IsValid) return false;
                model.Request(2000);
                if (!model.IsLoaded) return false;
                var p = player.Position;
                var pos = Extinction.WorldGeometry.GroundClamp(p.X + 4f, p.Y, p.Z);
                var veh = GTA.World.CreateVehicle(model, new Vector3(pos.X, pos.Y, pos.Z), player.Heading);
                model.MarkAsNoLongerNeeded();
                if (veh == null || !veh.Exists()) return false;
                veh.EngineHealth = slot.Engine;
                veh.BodyHealth = slot.Body;
                Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, veh, true, true);
                Logger.Info("Garage slot {0} spawned near player.", index);
                return true;
            }
            catch (Exception ex) { Logger.Debug("Garage spawn failed: {0}", ex.Message); return false; }
        }

        private void SaveAll()
        {
            if (string.IsNullOrEmpty(_savePath)) return;
            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("SaveVersion=" + Core.SaveFiles.SaveVersion);
                for (int i = 0; i < MaxSlots; i++)
                {
                    if (!_slots.TryGetValue(i, out var slot)) continue;
                    sb.AppendLine("[Vehicle." + i + "]");
                    sb.AppendLine("Model=" + slot.ModelHash);
                    sb.AppendLine("Name=" + slot.ModelName);
                    sb.AppendLine("X=" + slot.X.ToString(CultureInfo.InvariantCulture));
                    sb.AppendLine("Y=" + slot.Y.ToString(CultureInfo.InvariantCulture));
                    sb.AppendLine("Z=" + slot.Z.ToString(CultureInfo.InvariantCulture));
                    sb.AppendLine("Heading=" + slot.Heading.ToString(CultureInfo.InvariantCulture));
                    sb.AppendLine("Engine=" + slot.Engine.ToString(CultureInfo.InvariantCulture));
                    sb.AppendLine("Body=" + slot.Body.ToString(CultureInfo.InvariantCulture));
                }
                Core.SaveFiles.WriteAtomic(_savePath, sb.ToString());
            }
            catch (Exception ex) { Logger.Debug("Garage save failed: {0}", ex.Message); }
        }

        private void LoadAll()
        {
            _slots.Clear();
            if (string.IsNullOrEmpty(_savePath)) return;
            string[] lines;
            try
            {
                if (!System.IO.File.Exists(_savePath)) return;
                lines = System.IO.File.ReadAllLines(_savePath, Encoding.UTF8);
            }
            catch { return; }
            string section = string.Empty;
            var values = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            foreach (var rawLine in lines)
            {
                var line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";")) continue;
                if (line.StartsWith("[") && line.EndsWith("]")) { section = line.Substring(1, line.Length - 2).Trim(); continue; }
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                if (!values.TryGetValue(section, out var sec)) { sec = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); values[section] = sec; }
                sec[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
            }
            for (int i = 0; i < MaxSlots; i++)
            {
                if (!values.TryGetValue("Vehicle." + i, out var sec)) continue;
                if (!sec.TryGetValue("Model", out var modelRaw) || !uint.TryParse(modelRaw, out var hash) || hash == 0) continue;
                if (!TryFloat(sec, "X", out var x) || !TryFloat(sec, "Y", out var y) || !TryFloat(sec, "Z", out var z)) continue;
                TryFloat(sec, "Heading", out var heading);
                TryFloat(sec, "Engine", out var engine);
                TryFloat(sec, "Body", out var body);
                sec.TryGetValue("Name", out var name);
                _slots[i] = new GarageSlot
                {
                    ModelHash = hash,
                    ModelName = string.IsNullOrEmpty(name) ? hash.ToString() : name,
                    X = x, Y = y, Z = z, Heading = heading,
                    Engine = engine <= 0 ? 1000f : engine,
                    Body = body <= 0 ? 1000f : body
                };
            }
            foreach (var kv in _slots)
            {
                Respawn(kv.Key, kv.Value);
            }
        }

        private void Respawn(int index, GarageSlot slot)
        {
            try
            {
                var model = new Model((int)slot.ModelHash);
                if (!model.IsValid) return;
                model.Request(2000);
                if (!model.IsLoaded) return;
                var veh = GTA.World.CreateVehicle(model, new Vector3(slot.X, slot.Y, slot.Z), slot.Heading);
                model.MarkAsNoLongerNeeded();
                if (veh == null || !veh.Exists()) return;
                veh.EngineHealth = slot.Engine;
                veh.BodyHealth = slot.Body;
                Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, veh, true, true);
                Logger.Info("Garage slot {0} respawned ({1}).", index, slot.ModelName);
            }
            catch (Exception ex) { Logger.Debug("Garage respawn failed: {0}", ex.Message); }
        }

        private static bool TryFloat(Dictionary<string, string> sec, string key, out float value)
        {
            value = 0f;
            return sec.TryGetValue(key, out var raw)
                && float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }

        public void Tick() { }

        public void Shutdown() { }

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
        }
    }
}
