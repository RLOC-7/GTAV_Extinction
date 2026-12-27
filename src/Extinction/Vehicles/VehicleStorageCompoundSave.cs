using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Extinction.Core;

namespace Extinction.Vehicles
{
    /// <summary>
    /// Persistencia pura do conjunto de storages de veiculos + mapas de vinculo
    /// (placa|modelo -> StorageId e slot da garagem -> StorageId).
    /// Sem dependencia de GTA; totalmente unit-testable.
    /// </summary>
    public static class VehicleStorageCompoundSave
    {
        public static string Format(
            IEnumerable<KeyValuePair<string, VehicleStorage>> storages,
            IEnumerable<KeyValuePair<string, string>> plateModelMap,
            IEnumerable<KeyValuePair<int, string>> garageSlotMap)
        {
            var sb = new StringBuilder();
            sb.AppendLine("SaveVersion=" + Core.SaveFiles.SaveVersion.ToString(CultureInfo.InvariantCulture));

            if (storages != null)
            {
                foreach (var kv in storages)
                {
                    if (kv.Value == null) continue;
                    sb.AppendLine("[Storage." + kv.Key + "]");
                    sb.AppendLine(VehicleStorageSave.Format(kv.Value));
                }
            }

            sb.AppendLine("[PlateModelMap]");
            if (plateModelMap != null)
                foreach (var kv in plateModelMap)
                    sb.AppendLine(EscapeIniKey(kv.Key) + "=" + EscapeIniValue(kv.Value));

            sb.AppendLine("[GarageSlotMap]");
            if (garageSlotMap != null)
                foreach (var kv in garageSlotMap)
                    sb.AppendLine("Slot" + kv.Key.ToString(CultureInfo.InvariantCulture) + "=" + kv.Value);

            return sb.ToString();
        }

        /// <summary>
        /// Faz parse do arquivo composto. Usa VehicleStorageSave.TryParse para cada
        /// secao [Storage.&lt;id&gt;], garantindo o mesmo formato de Item/Weapon.
        /// </summary>
        public static bool TryParse(
            string text,
            out Dictionary<string, VehicleStorage> storages,
            out Dictionary<string, string> plateModelMap,
            out Dictionary<int, string> garageSlotMap)
        {
            storages = new Dictionary<string, VehicleStorage>(StringComparer.OrdinalIgnoreCase);
            plateModelMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            garageSlotMap = new Dictionary<int, string>();

            if (string.IsNullOrWhiteSpace(text)) return false;
            if (!Core.SaveFiles.IsSupportedVersion(text)) return false;

            // Blocos de nivel superior: [Storage.<id>], [PlateModelMap], [GarageSlotMap].
            // Sub-secoes [Item.N]/[Weapon.N] pertencem ao bloco [Storage.<id>] atual.
            var blocks = new List<KeyValuePair<string, List<string>>>();
            string current = string.Empty;
            List<string> currentLines = null;

            foreach (var rawLine in text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";")) continue;

                if (line.StartsWith("[") && line.EndsWith("]"))
                {
                    var name = line.Substring(1, line.Length - 2).Trim();
                    bool topLevel = name.StartsWith("Storage.", StringComparison.OrdinalIgnoreCase)
                        || name.Equals("PlateModelMap", StringComparison.OrdinalIgnoreCase)
                        || name.Equals("GarageSlotMap", StringComparison.OrdinalIgnoreCase);
                    if (topLevel)
                    {
                        current = name;
                        currentLines = new List<string>();
                        blocks.Add(new KeyValuePair<string, List<string>>(current, currentLines));
                        continue;
                    }
                    // Sub-secao: preserva a linha [Item.N]/[Weapon.N] dentro do bloco atual.
                    if (currentLines != null) currentLines.Add(line);
                    continue;
                }

                if (currentLines != null) currentLines.Add(line);
            }

            int storageBlocks = 0;
            foreach (var block in blocks)
            {
                if (block.Key.StartsWith("Storage.", StringComparison.OrdinalIgnoreCase))
                {
                    storageBlocks++;
                    // Bloco sem metadados nem itens/armas é corrupto (não foi
                    // escrito por Format), mesmo que TryParse aceite StorageId.
                    bool hasData = false;
                    foreach (var line in block.Value)
                    {
                        if (line.StartsWith("ModelHash=", StringComparison.OrdinalIgnoreCase)
                            || line.StartsWith("ModelName=", StringComparison.OrdinalIgnoreCase)
                            || line.StartsWith("Plate=", StringComparison.OrdinalIgnoreCase)
                            || line.StartsWith("[Item.", StringComparison.OrdinalIgnoreCase)
                            || line.StartsWith("[Weapon.", StringComparison.OrdinalIgnoreCase))
                        {
                            hasData = true;
                            break;
                        }
                    }
                    if (!hasData) continue;

                    var storageId = block.Key.Substring(8);
                    // Prepend StorageId para que TryParse preserve o ID do nome da secao.
                    var body = "StorageId=" + storageId + "\n" + string.Join("\n", block.Value);
                    if (VehicleStorageSave.TryParse(body, out var storage) && storage != null)
                        storages[storageId] = storage;
                }
                else if (block.Key.Equals("PlateModelMap", StringComparison.OrdinalIgnoreCase))
                {
                    foreach (var line in block.Value)
                    {
                        int eq = line.IndexOf('=');
                        if (eq <= 0) continue;
                        plateModelMap[UnescapeIniKey(line.Substring(0, eq).Trim())] = line.Substring(eq + 1).Trim();
                    }
                }
                else if (block.Key.Equals("GarageSlotMap", StringComparison.OrdinalIgnoreCase))
                {
                    foreach (var line in block.Value)
                    {
                        int eq = line.IndexOf('=');
                        if (eq <= 0) continue;
                        var key = line.Substring(0, eq).Trim();
                        if (key.StartsWith("Slot", StringComparison.OrdinalIgnoreCase) &&
                            int.TryParse(key.Substring(4), NumberStyles.Integer, CultureInfo.InvariantCulture, out var idx))
                            garageSlotMap[idx] = line.Substring(eq + 1).Trim();
                    }
                }
            }

            // Se havia blocos de storage mas nenhum era legível, o arquivo está
            // corrompido: retorna false para que o chamador use o fallback .bak.
            if (storageBlocks > 0 && storages.Count == 0) return false;
            return true;
        }

        public static string EscapeIniKey(string s)
        {
            return (s ?? string.Empty).Replace("|", "_PIPE_").Replace("=", "_EQ_");
        }

        public static string EscapeIniValue(string s)
        {
            return (s ?? string.Empty).Replace("\n", " ").Replace("\r", " ");
        }

        public static string UnescapeIniKey(string s)
        {
            return (s ?? string.Empty).Replace("_PIPE_", "|").Replace("_EQ_", "=");
        }
    }
}
