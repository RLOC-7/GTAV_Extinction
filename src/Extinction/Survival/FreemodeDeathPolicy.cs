using System;

namespace Extinction.Survival
{
    /// <summary>
    /// Regras puras de penalidade de morte do personagem Freemode.
    /// Sem nenhum tipo do GTA: testável isoladamente via xUnit.
    ///
    /// Requisitos cobertos:
    /// - Morte perde inventario/equipamentos (controlado por PreserveInventory).
    /// - Penalidade de experiencia percentual, recalculando o nível para baixo
    ///   quando o XP restante nao sustenta o nivel atual.
    /// - Habilidades (skills) NUNCA sofrem penalidade na morte: esta policy nao
    ///   toca em skills, apenas em XP/nivel.
    /// </summary>
    public sealed class FreemodeDeathOutcome
    {
        public int XpLost { get; set; }
        public int NewTotalXp { get; set; }
        public int NewXpIntoLevel { get; set; }
        public int NewLevel { get; set; }
        public int LevelsLost { get; set; }
        public bool InventoryCleared { get; set; }
    }

    public static class FreemodeDeathPolicy
    {
        /// <summary>Inventario e equipamentos sao limpos quando PreserveInventory estiver desligado.</summary>
        public static bool ShouldClearInventory(bool preserveInventory) => !preserveInventory;

        /// <summary>Quanto de XP e removido, limitado a [0, totalXp].</summary>
        public static int ComputeXpLost(int totalXp, double penaltyPercent)
        {
            if (totalXp <= 0) return 0;
            if (penaltyPercent <= 0.0) return 0;
            if (penaltyPercent >= 100.0) return totalXp;
            double lost = totalXp * (penaltyPercent / 100.0);
            if (lost < 0.0) lost = 0.0;
            if (lost > totalXp) lost = totalXp;
            return (int)Math.Round(lost);
        }

        /// <summary>
        /// Aplica a penalidade de XP e recalcula o nivel a partir do XP restante,
        /// descendo níveis quando necessario. Nao toca em habilidades.
        /// </summary>
        public static FreemodeDeathOutcome ApplyXpPenalty(
            int totalXp,
            int xpIntoLevel,
            int level,
            int xpBase,
            double xpExponent,
            double penaltyPercent)
        {
            var outcome = new FreemodeDeathOutcome
            {
                NewTotalXp = totalXp,
                NewXpIntoLevel = Math.Max(0, xpIntoLevel),
                NewLevel = Math.Max(1, level),
            };

            int lost = ComputeXpLost(totalXp, penaltyPercent);
            outcome.XpLost = lost;
            outcome.InventoryCleared = false; // preenchido pelo chamador
            if (lost <= 0) return outcome;

            int remaining = totalXp - lost;
            if (remaining < 0) remaining = 0;

            int newLevel = 1;
            // Reconstroi o nivel a partir do XP total restante.
            while (true)
            {
                int needed = XpForLevel(newLevel, xpBase, xpExponent);
                if (remaining < needed) break;
                remaining -= needed;
                newLevel++;
                if (newLevel > 1000) break; // seguranca contra loop infinito
            }

            outcome.NewTotalXp = totalXp - lost;
            outcome.NewXpIntoLevel = remaining;
            outcome.NewLevel = Math.Max(1, newLevel);
            outcome.LevelsLost = Math.Max(0, outcome.NewLevel < level ? level - outcome.NewLevel : 0);
            return outcome;
        }

        private static int XpForLevel(int level, int xpBase, double xpExponent)
        {
            if (level < 1) level = 1;
            if (xpBase <= 0) xpBase = 100;
            if (xpExponent <= 0) xpExponent = 1.5;
            return Math.Max(1, (int)Math.Round(xpBase * Math.Pow(level, xpExponent)));
        }
    }
}
