using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Extinction.Core;

namespace Extinction.Vehicles
{
    /// <summary>
    /// Persistencia pura de um VehicleStorage para texto INI versionado.
    /// Todas as chaves sao opcionais com defaults seguros, permitindo carregar
    /// arquivos de versoes anteriores sem quebrar. Sem dependencia de GTA;
    /// unit-testable.
    /// </summary>
    public static class VehicleStorageSave
    {
        public const int SaveVersion = Core.SaveFiles.SaveVersion;

        /// <summary>Formata um storage completo para texto.</summary>
        public static string Format(VehicleStorage storage)
        {
            if (storage == null) return string.Empty;
            var sb = new StringBuilder();
            sb.AppendLine("SaveVersion=" + SaveVersion.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("StorageId=" + storage.StorageId);
            sb.AppendLine("ModelHash=" + storage.ModelHash.ToString(CultureInfo.InvariantCulture));
            if (!string.IsNullOrEmpty(storage.ModelName))
                sb.AppendLine("ModelName=" + storage.ModelName);
            if (!string.IsNullOrEmpty(storage.Plate))
                sb.AppendLine("Plate=" + storage.Plate);

            // Itens (pilhas)
            int itemIndex = 0;
            foreach (var stack in storage.Items)
            {
                if (stack == null || stack.Count <= 0) continue;
                sb.AppendLine("[Item." + itemIndex + "]");
                sb.AppendLine("Id=" + stack.ItemId);
                sb.AppendLine("Count=" + stack.Count.ToString(CultureInfo.InvariantCulture));
                itemIndex++;
            }

            // Armas (instancias unicas)
            int weaponIndex = 0;
            foreach (var wp in storage.Weapons)
            {
                if (wp == null) continue;
                sb.AppendLine("[Weapon." + weaponIndex + "]");
                sb.AppendLine("Data=" + wp.Serialize());
                weaponIndex++;
            }

            return sb.ToString();
        }

        /// <summary>
        /// Faz parse do texto INI num VehicleStorage. Retorna false quando
        /// nao ha dados utilizaveis.
        /// </summary>
        public static bool TryParse(string text, out VehicleStorage storage)
        {
            storage = null;
            if (string.IsNullOrWhiteSpace(text)) return false;

            var values = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            string section = string.Empty;
            foreach (var rawLine in text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";")) continue;
                if (line.StartsWith("[") && line.EndsWith("]"))
                {
                    section = line.Substring(1, line.Length - 2).Trim();
                    continue;
                }
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                if (!values.TryGetValue(section, out var sec))
                {
                    sec = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    values[section] = sec;
                }
                sec[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
            }

            if (!values.TryGetValue(string.Empty, out var root)) root = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string storageId = null;
            if (root.TryGetValue("StorageId", out var sid)) storageId = sid;
            uint modelHash = 0;
            if (root.TryGetValue("ModelHash", out var mhRaw)) uint.TryParse(mhRaw, NumberStyles.Integer, CultureInfo.InvariantCulture, out modelHash);
            string modelName = null;
            if (root.TryGetValue("ModelName", out var mn)) modelName = mn;
            string plate = null;
            if (root.TryGetValue("Plate", out var pl)) plate = pl;

            storage = new VehicleStorage(storageId)
            {
                ModelHash = modelHash,
                ModelName = modelName ?? string.Empty,
                Plate = plate ?? string.Empty
            };

            bool found = false;

            foreach (var kv in values)
            {
                if (!kv.Key.StartsWith("Item.", StringComparison.OrdinalIgnoreCase) &&
                    !kv.Key.StartsWith("Weapon.", StringComparison.OrdinalIgnoreCase)) continue;

                var sec = kv.Value;
                if (kv.Key.StartsWith("Item.", StringComparison.OrdinalIgnoreCase))
                {
                    if (!sec.TryGetValue("Id", out var itemId) || string.IsNullOrEmpty(itemId)) continue;
                    if (!sec.TryGetValue("Count", out var countRaw) ||
                        !int.TryParse(countRaw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var count) ||
                        count <= 0) continue;
                    storage.TryAddItem(itemId, count, out _);
                    found = true;
                }
                else if (kv.Key.StartsWith("Weapon.", StringComparison.OrdinalIgnoreCase))
                {
                    if (!sec.TryGetValue("Data", out var dataRaw) || string.IsNullOrEmpty(dataRaw)) continue;
                    if (WeaponSnapshot.TryDeserialize(dataRaw, out var wp))
                    {
                        storage.TryAddWeapon(wp, out _);
                        found = true;
                    }
                }
            }

            return found || storageId != null;
        }
    }
}
