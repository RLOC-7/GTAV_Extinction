using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Extinction.World
{
    /// <summary>
    /// Pure data for one garage slot. Stored = vehicle kept in the garage
    /// (no live vehicle in the world); otherwise the slot tracks a live
    /// vehicle whose last position is persisted.
    /// </summary>
    public sealed class GarageSlotData
    {
        public uint ModelHash;
        public string ModelName = string.Empty;
        public float X;
        public float Y;
        public float Z;
        public float Heading;
        public float Engine = 1000f;
        public float Body = 1000f;
        public int PrimaryColor = -1;
        public int SecondaryColor = -1;
        public int Tint = -1;
        public string Plate = string.Empty;
        public bool Stored;
        public GarageVehicleKind Kind = GarageVehicleKind.Land;
        public float Fuel = 100f;
        public string StorageId = string.Empty; // Vincula ao inventário persistente do veículo.

        // Customizações / tuning do veículo.
        public string Mods = string.Empty;   // "kit:2|spoiler:3|engine:4|..." (componente:indice)
        public bool Turbo;
        public bool XenonLights;
        public bool CustomTires;
    }

    /// <summary>Persisted position of the garage meter prop.</summary>
    public sealed class GarageSpotData
    {
        public float X;
        public float Y;
        public float Z;
        public float Heading;
    }

    /// <summary>
    /// Pure persistence for the vehicle garage (slots + garage spot).
    /// All new keys are optional with safe defaults, so legacy v1 files
    /// without them load as active land slots with no garage spot.
    /// No game API; unit-testable.
    /// </summary>
    public static class VehicleGarageSave
    {
        /// <summary>Formats slots plus the optional garage spot.</summary>
        public static string Format(IReadOnlyDictionary<int, GarageSlotData> slots, GarageSpotData spot)
        {
            var sb = new StringBuilder();
            sb.AppendLine("SaveVersion=" + Core.SaveFiles.SaveVersion);
            foreach (var kv in slots)
            {
                var slot = kv.Value;
                if (slot == null) continue;
                sb.AppendLine("[Vehicle." + kv.Key + "]");
                sb.AppendLine("Model=" + slot.ModelHash);
                sb.AppendLine("Name=" + slot.ModelName);
                sb.AppendLine("X=" + slot.X.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("Y=" + slot.Y.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("Z=" + slot.Z.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("Heading=" + slot.Heading.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("Engine=" + slot.Engine.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("Body=" + slot.Body.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("PrimaryColor=" + slot.PrimaryColor.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("SecondaryColor=" + slot.SecondaryColor.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("Tint=" + slot.Tint.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("Plate=" + slot.Plate);
                sb.AppendLine("Stored=" + (slot.Stored ? "true" : "false"));
                sb.AppendLine("Kind=" + slot.Kind);
                sb.AppendLine("Fuel=" + slot.Fuel.ToString(CultureInfo.InvariantCulture));
                if (!string.IsNullOrEmpty(slot.StorageId))
                    sb.AppendLine("StorageId=" + slot.StorageId);
                if (!string.IsNullOrEmpty(slot.Mods))
                    sb.AppendLine("Mods=" + slot.Mods);
                sb.AppendLine("Turbo=" + (slot.Turbo ? "true" : "false"));
                sb.AppendLine("Xenon=" + (slot.XenonLights ? "true" : "false"));
                sb.AppendLine("CustomTires=" + (slot.CustomTires ? "true" : "false"));
            }
            if (spot != null)
            {
                sb.AppendLine("[Garage]");
                sb.AppendLine("X=" + spot.X.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("Y=" + spot.Y.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("Z=" + spot.Z.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("Heading=" + spot.Heading.ToString(CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        /// <summary>
        /// Parses save text into slots plus an optional garage spot.
        /// Returns false when there is no usable vehicle section.
        /// </summary>
        public static bool TryParse(string text, out Dictionary<int, GarageSlotData> slots, out GarageSpotData spot)
        {
            slots = new Dictionary<int, GarageSlotData>();
            spot = null;
            if (string.IsNullOrWhiteSpace(text)) return false;

            var values = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            string section = string.Empty;
            foreach (var rawLine in text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";")) continue;
                if (line.StartsWith("[") && line.EndsWith("]")) { section = line.Substring(1, line.Length - 2).Trim(); continue; }
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                if (!values.TryGetValue(section, out var sec)) { sec = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); values[section] = sec; }
                sec[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
            }

            bool found = false;
            foreach (var kv in values)
            {
                if (!kv.Key.StartsWith("Vehicle.", StringComparison.OrdinalIgnoreCase)) continue;
                if (!int.TryParse(kv.Key.Substring(8), out var index) || index < 0) continue;
                var sec = kv.Value;
                if (!sec.TryGetValue("Model", out var modelRaw) || !uint.TryParse(modelRaw, out var hash) || hash == 0) continue;
                if (!TryFloat(sec, "X", out var x) || !TryFloat(sec, "Y", out var y) || !TryFloat(sec, "Z", out var z)) continue;
                TryFloat(sec, "Heading", out var heading);
                TryFloat(sec, "Engine", out var engine);
                TryFloat(sec, "Body", out var body);
                sec.TryGetValue("Name", out var name);
                sec.TryGetValue("Plate", out var plate);
                int primary = -1, secondary = -1, tint = -1;
                if (sec.TryGetValue("PrimaryColor", out var pcRaw)) int.TryParse(pcRaw, out primary);
                if (sec.TryGetValue("SecondaryColor", out var scRaw)) int.TryParse(scRaw, out secondary);
                if (sec.TryGetValue("Tint", out var tintRaw)) int.TryParse(tintRaw, out tint);
                bool stored = false;
                if (sec.TryGetValue("Stored", out var storedRaw)) stored = ParseBool(storedRaw);
                GarageVehicleKind kind = GarageVehicleKind.Land;
                if (sec.TryGetValue("Kind", out var kindRaw)) GaragePolicy.TryParseKind(kindRaw, out kind);
                float fuel = 100f;
                if (sec.TryGetValue("Fuel", out var fuelRaw))
                    float.TryParse(fuelRaw, NumberStyles.Float, CultureInfo.InvariantCulture, out fuel);
                if (fuel < 0) fuel = 0f;
                string storageId = string.Empty;
                sec.TryGetValue("StorageId", out storageId);
                string mods = string.Empty;
                sec.TryGetValue("Mods", out mods);
                bool turbo = false;
                sec.TryGetValue("Turbo", out var turboRaw);
                if (turboRaw != null) bool.TryParse(turboRaw, out turbo);
                bool xenon = false;
                sec.TryGetValue("Xenon", out var xenonRaw);
                if (xenonRaw != null) bool.TryParse(xenonRaw, out xenon);
                bool customTires = false;
                sec.TryGetValue("CustomTires", out var ctRaw);
                if (ctRaw != null) bool.TryParse(ctRaw, out customTires);
                slots[index] = new GarageSlotData
                {
                    ModelHash = hash,
                    ModelName = string.IsNullOrEmpty(name) ? hash.ToString() : name,
                    X = x, Y = y, Z = z, Heading = heading,
                    Engine = engine <= 0 ? 1000f : engine,
                    Body = body <= 0 ? 1000f : body,
                    PrimaryColor = primary,
                    SecondaryColor = secondary,
                    Tint = tint,
                    Plate = plate ?? string.Empty,
                    Stored = stored,
                    Kind = kind,
                    Fuel = fuel,
                    StorageId = storageId ?? string.Empty,
                    Mods = mods ?? string.Empty,
                    Turbo = turbo,
                    XenonLights = xenon,
                    CustomTires = customTires
                };
                found = true;
            }

            if (values.TryGetValue("Garage", out var garage)
                && TryFloat(garage, "X", out var gx)
                && TryFloat(garage, "Y", out var gy)
                && TryFloat(garage, "Z", out var gz))
            {
                TryFloat(garage, "Heading", out var gheading);
                spot = new GarageSpotData { X = gx, Y = gy, Z = gz, Heading = gheading };
                found = true;
            }

            return found;
        }

        private static bool TryFloat(Dictionary<string, string> sec, string key, out float value)
        {
            value = 0f;
            return sec.TryGetValue(key, out var raw)
                && float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }

        private static bool ParseBool(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return false;
            switch (raw.Trim().ToLowerInvariant())
            {
                case "true": case "1": case "on": case "yes": return true;
                default: return false;
            }
        }
    }
}
