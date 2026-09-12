using System;

namespace Extinction.Zombies
{
    public static class ZombieSpawnBudget
    {
        public static int MaxQueueLength(int maxGlobal)
        {
            return Math.Max(8, maxGlobal * 2);
        }

        public static bool CanEnqueue(int globalCount, int queued, bool pendingBusy, int maxGlobal)
        {
            if (maxGlobal <= 0) return false;
            if (globalCount < 0) globalCount = 0;
            if (queued < 0) queued = 0;
            if (globalCount + queued + (pendingBusy ? 1 : 0) >= maxGlobal) return false;
            return queued < MaxQueueLength(maxGlobal);
        }
    }
}
