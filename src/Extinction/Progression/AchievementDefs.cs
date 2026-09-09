namespace Extinction.Progression
{
    public sealed class AchievementDef
    {
        public string Id { get; }
        public string Name { get; }
        public string Description { get; }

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
            new AchievementDef("first_blood", "Primeiro sangue", "Elimine seu primeiro zumbi"),
            new AchievementDef("kills_25", "Exterminador iniciante", "Elimine 25 zumbis"),
            new AchievementDef("kills_100", "Exterminador", "Elimine 100 zumbis"),
            new AchievementDef("kills_500", "Lenda do apocalipse", "Elimine 500 zumbis"),
            new AchievementDef("first_loot", "Catador", "Saqueie pela primeira vez"),
            new AchievementDef("first_craft", "Artesao", "Fabrique seu primeiro item"),
            new AchievementDef("extreme_zone", "Zona mortal", "Entre em uma zona Extreme"),
            new AchievementDef("safe_haven", "Porto seguro", "Alcance uma zona Safe"),
            new AchievementDef("first_rescue", "Salvador", "Complete um resgate"),
            new AchievementDef("fortified", "Fortaleza", "Evolua o abrigo ao maximo"),
            new AchievementDef("full_party", "Grupo completo", "Recrute 8 seguidores"),
            new AchievementDef("level_10", "Veterano", "Alcance o nivel 10")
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
