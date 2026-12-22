namespace Extinction.Progression
{
    /// <summary>
    /// Display names and effect lines for skills. Effects mirror the real
    /// usages of SkillBonus across the mod (damage taken, drains, loot,
    /// healing, shelter crafting, noise). Pure data; no game API.
    /// </summary>
    public static class SkillLabels
    {
        public static string DisplayName(SkillId skill)
        {
            switch (skill)
            {
                case SkillId.Combat: return "Combate";
                case SkillId.Survival: return "Sobrevivencia";
                case SkillId.Scavenging: return "Coleta";
                case SkillId.Medical: return "Medicina";
                case SkillId.Engineering: return "Engenharia";
                case SkillId.Stealth: return "Furtividade";
                default: return skill.ToString();
            }
        }

        public static string Effect(SkillId skill)
        {
            switch (skill)
            {
                case SkillId.Combat: return "Menos dano recebido de zumbis";
                case SkillId.Survival: return "Fome e sede drenam mais devagar";
                case SkillId.Scavenging: return "Chance de uma rolagem extra ao saquear";
                case SkillId.Medical: return "Cura maior com itens medicos";
                case SkillId.Engineering: return "Desconto de materiais no craft";
                case SkillId.Stealth: return "Menos ruido ao se mover";
                default: return string.Empty;
            }
        }

        public static string IconFile(SkillId skill)
        {
            switch (skill)
            {
                case SkillId.Combat: return "skill_combat.png";
                case SkillId.Survival: return "skill_survival.png";
                case SkillId.Scavenging: return "skill_scavenging.png";
                case SkillId.Medical: return "skill_medical.png";
                case SkillId.Engineering: return "skill_engineering.png";
                case SkillId.Stealth: return "skill_stealth.png";
                default: return null;
            }
        }
    }
}
