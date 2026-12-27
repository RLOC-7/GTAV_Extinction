using System;

namespace Extinction.World
{
    /// <summary>
    /// Fase B1: tunable knobs for the looters event ([Event.Looters]).
    /// Defaults reproduce the legacy hardcoded behavior.
    /// </summary>
    public sealed class LootersConfig
    {
        public string[] Models = new[] { "A_M_M_HILLBILLY_01", "A_M_Y_HIPSTER_01", "A_M_M_TRAMP_01" };
        public int Count = 3;
        public float SpotSearchRadius = 80f;
        public float RingMin = 60f;
        public float RingMax = 200f;
        public float AggroM = 25f;
        public float ArriveM = 4f;
        public float StripRadiusM = 20f;
        public long LifeMs = 300000;
        public float WalkSpeed = 1.5f;
        // Fase C sensorial.
        public string NotifyAlert = "Saqueadores na area!";
        public string NotifyStrip = "Saqueadores levaram tudo!";
    }

    /// <summary>
    /// Pure rules for the looters event: aggro gating, arrival check and
    /// model cycling. No game API; unit-testable.
    /// </summary>
    public static class LootersPolicy
    {
        /// <summary>Whether a looter drops the loot run and attacks the player.</summary>
        public static bool ShouldAttack(float distToPlayer, float aggroM)
        {
            if (aggroM <= 0) return false;
            return distToPlayer < aggroM;
        }

        /// <summary>Whether a looter reached the loot anchor (3D distance).</summary>
        public static bool HasArrived(float dx, float dy, float dz, float radiusM)
        {
            if (radiusM <= 0) return false;
            return dx * dx + dy * dy + dz * dz <= radiusM * radiusM;
        }

        /// <summary>Model for a spawn slot, cycling through the list.</summary>
        public static string ModelForSlot(string[] models, int index, string fallback)
        {
            if (models == null || models.Length == 0) return fallback;
            int i = index % models.Length;
            if (i < 0) i += models.Length;
            string model = models[i];
            return string.IsNullOrWhiteSpace(model) ? fallback : model.Trim();
        }

        /// <summary>Parses a comma/semicolon model list, falling back to defaults when empty.</summary>
        public static string[] ParseModels(string raw, string[] defaults)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return defaults ?? new string[0];
            var list = new System.Collections.Generic.List<string>();
            foreach (var part in raw.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string model = part.Trim();
                if (!string.IsNullOrEmpty(model)) list.Add(model);
            }
            if (list.Count == 0)
                return defaults ?? new string[0];
            return list.ToArray();
        }
    }
}
