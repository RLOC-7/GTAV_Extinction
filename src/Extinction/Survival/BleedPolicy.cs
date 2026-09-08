using System.Collections.Generic;

namespace Extinction.Survival
{
    public static class BleedPolicy
    {
        public static bool TryGrantBleed(double roll, double rate)
        {
            if (rate <= 0) return false;
            if (rate >= 1) return true;
            return roll < rate;
        }

        public static double DamagePerSec(int stacks, double baseDamagePerSec)
        {
            if (stacks <= 0 || baseDamagePerSec <= 0) return 0;
            return baseDamagePerSec * stacks;
        }

        public static bool AddStack(List<long> expiries, long nowMs, long durationMs, int maxStacks)
        {
            if (expiries == null || maxStacks <= 0 || durationMs <= 0) return false;
            ExpireStacks(expiries, nowMs);
            if (expiries.Count >= maxStacks) return false;
            expiries.Add(nowMs + durationMs);
            return true;
        }

        public static int ExpireStacks(List<long> expiries, long nowMs)
        {
            if (expiries == null) return 0;
            int removed = 0;
            for (int i = expiries.Count - 1; i >= 0; i--)
            {
                if (expiries[i] <= nowMs) { expiries.RemoveAt(i); removed++; }
            }
            return removed;
        }

        public static int RemoveStacks(List<long> expiries, int count)
        {
            if (expiries == null || count <= 0) return 0;
            int removed = 0;
            for (int i = expiries.Count - 1; i >= 0 && removed < count; i--, removed++)
            {
                expiries.RemoveAt(i);
            }
            return removed;
        }
    }
}
