namespace Extinction.Progression
{
    public sealed class AchievementDef
    {
        public string Id { get; }
        public string Name { get; }
        public string Description { get; }

        /// <summary>HUD icon file in assets/hud/items (null = text fallback).</summary>
        public string Icon { get; set; }

        public AchievementDef(string id, string name, string description)
        {
            Id = id;
            Name = name;
            Description = description;
        }
    }

    public static class AchievementDefs
    {
        public static readonly AchievementDef[] All =
        {
            new AchievementDef("first_blood", "Primeiro sangue", "Elimine seu primeiro zumbi") { Icon = "ach_first_blood.png" },
            new AchievementDef("kills_25", "Exterminador iniciante", "Elimine 25 zumbis") { Icon = "ach_kills_25.png" },
            new AchievementDef("kills_100", "Exterminador", "Elimine 100 zumbis") { Icon = "ach_kills_100.png" },
            new AchievementDef("kills_500", "Lenda do apocalipse", "Elimine 500 zumbis") { Icon = "ach_kills_500.png" },
            new AchievementDef("first_loot", "Catador", "Saqueie pela primeira vez") { Icon = "ach_first_loot.png" },
            new AchievementDef("first_craft", "Artesao", "Fabrique seu primeiro item") { Icon = "ach_first_craft.png" },
            new AchievementDef("extreme_zone", "Zona mortal", "Entre em uma zona Extreme") { Icon = "ach_extreme_zone.png" },
            new AchievementDef("safe_haven", "Porto seguro", "Alcance uma zona Safe") { Icon = "ach_safe_haven.png" },
            new AchievementDef("first_rescue", "Salvador", "Complete um resgate") { Icon = "ach_first_rescue.png" },
            new AchievementDef("fortified", "Fortaleza", "Evolua o abrigo ao maximo") { Icon = "ach_fortified.png" },
            new AchievementDef("full_party", "Grupo completo", "Recrute 8 seguidores") { Icon = "ach_full_party.png" },
            new AchievementDef("level_10", "Veterano", "Alcance o nivel 10") { Icon = "ach_level_10.png" }
        };

        public static AchievementDef ById(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var def in All)
            {
                if (def.Id.Equals(id, System.StringComparison.OrdinalIgnoreCase)) return def;
            }
            return null;
        }
    }
}
