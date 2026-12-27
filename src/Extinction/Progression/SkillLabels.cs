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
                case SkillId.Combat: return "Forca / Combate";
                case SkillId.Survival: return "Vigor / Sobrev.";
                case SkillId.Scavenging: return "Olfato / Coleta";
                case SkillId.Medical: return "Tolerancia / Med.";
                case SkillId.Engineering: return "Engenharia";
                case SkillId.Stealth: return "Furtividade";
                case SkillId.Shooting: return "Tiro";
                case SkillId.Driving: return "Direcao";
                case SkillId.Flying: return "Pilotagem";
                case SkillId.LungCapacity: return "Pulmao";
                case SkillId.Senses: return "Sentido Agucado";
                default: return skill.ToString();
            }
        }

        public static string Effect(SkillId skill)
        {
            switch (skill)
            {
                case SkillId.Combat: return "Forca GTA + menos dano + carga ate 150kg";
                case SkillId.Survival: return "Vigor GTA + fome/sede mais lentas";
                case SkillId.Scavenging: return "Destaca loot perto + rolagem extra";
                case SkillId.Medical: return "Cura maior + menos infeccao/sangram.";
                case SkillId.Engineering: return "Desconto de materiais no craft";
                case SkillId.Stealth: return "Furtividade GTA + menos ruido";
                case SkillId.Shooting: return "Sobe habilidade de Tiro vanilla";
                case SkillId.Driving: return "Sobe habilidade de Direcao vanilla";
                case SkillId.Flying: return "Sobe habilidade de Pilotagem vanilla";
                case SkillId.LungCapacity: return "Sobe Capacidade Pulmonar vanilla";
                case SkillId.Senses: return "Revela zumbis proximos no radar";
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
                case SkillId.Shooting: return "skill_shooting.png";
                case SkillId.Driving: return "skill_driving.png";
                case SkillId.Flying: return "skill_flying.png";
                case SkillId.LungCapacity: return "skill_lung.png";
                case SkillId.Senses: return "skill_senses.png";
                default: return null;
            }
        }
    }
}
