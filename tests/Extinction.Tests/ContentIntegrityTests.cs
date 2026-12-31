using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Extinction.Core;
using Extinction.Loot;
using Xunit;

namespace Extinction.Tests
{
    public class ContentIntegrityTests
    {
        private static Configuration LoadRepoIni()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            for (var i = 0; i < 10 && dir != null; i++, dir = dir.Parent)
            {
                var candidate = Path.Combine(dir.FullName, "config", "extinction.ini");
                if (File.Exists(candidate))
                {
                    var config = new Configuration(candidate);
                    config.Load();
                    return config;
                }
            }
            throw new InvalidOperationException("config/extinction.ini not found from test directory.");
        }

        private static bool IsKnownItem(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            if (id.StartsWith("WEAPON_", StringComparison.OrdinalIgnoreCase)) return true;
            if (id.StartsWith("AMMO:", StringComparison.OrdinalIgnoreCase)) return true;
            if (id.StartsWith("BUILD_", StringComparison.OrdinalIgnoreCase)) return true;
            // Tem label de exibição diferente do id, ou peso específico (não o default).
            if (!string.Equals(InventoryLabels.DisplayName(id), id, StringComparison.Ordinal)) return true;
            if (InventoryWeight.UnitKg(id) != InventoryWeight.DefaultUnitKg) return true;
            return false;
        }

        private static IEnumerable<string> SectionKeys(Configuration config, string section)
        {
            return config.GetKeys(section)
                .Where(k => !k.Equals("Result", StringComparison.OrdinalIgnoreCase)
                    && !k.Equals("Count", StringComparison.OrdinalIgnoreCase)
                    && !k.Equals("Basic", StringComparison.OrdinalIgnoreCase)
                    && !k.Equals("Station", StringComparison.OrdinalIgnoreCase));
        }

        [Fact]
        public void ShippedIniRecipesReferOnlyKnownItems()
        {
            var config = LoadRepoIni();
            var issues = new List<string>();
            var recipeNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var section in config.GetSectionNames())
            {
                if (!section.StartsWith("Recipe.", StringComparison.OrdinalIgnoreCase)) continue;
                var name = section.Substring(7).Trim();
                if (!recipeNames.Add(name))
                    issues.Add($"Receita duplicada: {name}");

                var result = config.GetString(section, "Result", null);
                if (string.IsNullOrEmpty(result))
                    issues.Add($"{section}: sem Result.");
                else if (!IsKnownItem(result))
                    issues.Add($"{section}: Result desconhecido '{result}'.");

                var station = config.GetString(section, "Station", string.Empty) ?? string.Empty;
                if (!string.IsNullOrEmpty(station) && !station.Equals("Campfire", StringComparison.OrdinalIgnoreCase))
                    issues.Add($"{section}: Station inesperado '{station}'.");

                foreach (var key in SectionKeys(config, section))
                {
                    int qty = config.GetInt(section, key, 0);
                    if (qty <= 0) continue;
                    if (!IsKnownItem(key))
                        issues.Add($"{section}: ingrediente desconhecido '{key}' (qty={qty}).");
                }
            }

            Assert.True(issues.Count == 0, "Problemas de integridade nas receitas: " + string.Join("; ", issues));
        }

        // Chaves de [Trader] e [Trader.Sell] que são config de economia, não itens de jogo.
        private static readonly HashSet<string> TraderConfigKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "SellRate", "SellMaxPerItem"
        };

        [Fact]
        public void ShippedIniLootAndTraderReferOnlyKnownItems()
        {
            var config = LoadRepoIni();
            var issues = new List<string>();

            foreach (var section in config.GetSectionNames())
            {
                if (section.StartsWith("Loot.", StringComparison.OrdinalIgnoreCase)
                    || section.Equals("Trader", StringComparison.OrdinalIgnoreCase)
                    || section.Equals("Trader.Sell", StringComparison.OrdinalIgnoreCase))
                {
                    foreach (var key in SectionKeys(config, section))
                    {
                        // Pula chaves de config de economia que não são itens de jogo.
                        if (TraderConfigKeys.Contains(key)) continue;

                        int qty = config.GetInt(section, key, 0);
                        if (qty <= 0) continue;
                        bool validAmmoEntry = section.Equals("Loot.Ammo", StringComparison.OrdinalIgnoreCase)
                            && AmmoCaliberPolicy.IsCanonicalCaliber("AMMO:" + key);
                        if (!validAmmoEntry && !IsKnownItem(key))
                            issues.Add($"{section}: item desconhecido '{key}' (qty={qty}).");
                    }
                }
            }

            Assert.True(issues.Count == 0, "Problemas de integridade em loot/trader/shop: " + string.Join("; ", issues));
        }

        [Fact]
        public void SuppressorRecipeIsNotMisspelled()
        {
            var config = LoadRepoIni();
            var sections = config.GetSectionNames();
            Assert.DoesNotContain("Recipe.Suppresssor", sections, StringComparer.OrdinalIgnoreCase);
            Assert.Contains("Recipe.Suppressor", sections, StringComparer.OrdinalIgnoreCase);
        }

        [Fact]
        public void NewAmmoAndNailsRecipesExist()
        {
            var config = LoadRepoIni();
            var sections = config.GetSectionNames();
            Assert.Contains("Recipe.Nails", sections, StringComparer.OrdinalIgnoreCase);
            Assert.Contains("Recipe.Ammo9mm", sections, StringComparer.OrdinalIgnoreCase);
            Assert.Contains("Recipe.Ammo556", sections, StringComparer.OrdinalIgnoreCase);
            Assert.Contains("Recipe.Ammo762", sections, StringComparer.OrdinalIgnoreCase);
            Assert.Contains("Recipe.Ammo12g", sections, StringComparer.OrdinalIgnoreCase);
        }

        [Fact]
        public void CraftingPolicyCanFitRespectsAmmoMaxPerItem()
        {
            var inv = new Inventory { MaxPerItem = 50 };
            var recipe = new Recipe("Ammo", "AMMO:WEAPON_PISTOL", 30) { Basic = true };
            // Sem munição: 0 + 30 <= 50 → cabe.
            Assert.True(CraftingPolicy.CanFitResult(inv, recipe));
            inv.Add("AMMO:WEAPON_PISTOL", 30);
            // Com 30 já no inventário: 30 + 30 = 60 > 50 → não cabe.
            Assert.False(CraftingPolicy.CanFitResult(inv, recipe));
        }

        [Fact]
        public void CraftingPolicyCanFitAcceptsWeapon()
        {
            var inv = new Inventory { MaxPerItem = 1 };
            var recipe = new Recipe("Knife", "WEAPON_KNIFE", 1) { Basic = true };
            Assert.True(CraftingPolicy.CanFitResult(inv, recipe));
        }
    }
}
