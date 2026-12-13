using System;
using Extinction.Core;

namespace Extinction.World
{
    public enum SupplyDropTier
    {
        Medical = 0,
        Base = 1,
        Military = 2
    }

    public static class SupplyDropPolicy
    {
        public static SupplyDropTier TierForRoll(double roll, double medicalWeight, double baseWeight)
        {
            if (roll < medicalWeight) return SupplyDropTier.Medical;
            if (roll < medicalWeight + baseWeight) return SupplyDropTier.Base;
            return SupplyDropTier.Military;
        }

        public static string TierTable(SupplyDropTier tier)
        {
            switch (tier)
            {
                case SupplyDropTier.Medical: return "AirdropMedical";
                case SupplyDropTier.Base: return "AirdropBase";
                default: return "Military";
            }
        }

        public static string[] CrateModels(SupplyDropTier tier)
        {
            // Every tier resolves at least one preferred model so the
            // release-time spawn and the announce-time pre-warm always have
            // something to request (empty lists used to skip both).
            if (tier == SupplyDropTier.Military) return new[] { "prop_mil_crate_01" };
            if (tier == SupplyDropTier.Base) return new[] { "ch_prop_ch_crate_01a" };
            return new[] { "ex_prop_crate_closed_bc" };
        }

        public static SupplyDropTier TierForTable(string table)
        {
            if (string.Equals(table, "AirdropMedical", StringComparison.OrdinalIgnoreCase)) return SupplyDropTier.Medical;
            if (string.Equals(table, "AirdropBase", StringComparison.OrdinalIgnoreCase)) return SupplyDropTier.Base;
            return SupplyDropTier.Military;
        }

        public static string TierLabel(SupplyDropTier tier)
        {
            switch (tier)
            {
                case SupplyDropTier.Medical: return "medicos";
                case SupplyDropTier.Base: return "de base";
                default: return "militares";
            }
        }

        public static float FallProgress(long nowMs, long fallStartMs, long fallMs)
        {
            if (fallMs <= 0) return 1f;
            float p = GameClock.ElapsedMs(nowMs, fallStartMs) / (float)fallMs;
            if (p < 0f) return 0f;
            if (p > 1f) return 1f;
            return p;
        }

        public static float FallZ(float targetZ, float skyHeight, float progress)
        {
            return targetZ + skyHeight * (1f - progress);
        }

        public static bool IsLanded(long nowMs, long landAtMs)
        {
            return nowMs >= landAtMs;
        }

        public static bool FlareDue(long nowMs, long lastFlareMs, long intervalMs)
        {
            return GameClock.ElapsedMs(nowMs, lastFlareMs) > intervalMs;
        }

        public static bool WarnDue(long nowMs, long expireMs, long warnBeforeMs, bool alreadyWarned)
        {
            return !alreadyWarned && nowMs > expireMs - warnBeforeMs;
        }

        public static bool ShouldRelease(float planeDist2D, float releaseRadius)
        {
            return releaseRadius > 0 && planeDist2D <= releaseRadius;
        }

        /// <summary>
        /// Damps the release velocity so the crate lands near the marked
        /// target instead of inheriting the Titan's full speed (up to ~450m
        /// of drift). Factor is clamped to 0..1; vertical speed preserved.
        /// </summary>
        public static GTA.Math.Vector3 DampReleaseVelocity(GTA.Math.Vector3 velocity, double factor)
        {
            if (factor < 0) factor = 0;
            if (factor > 1) factor = 1;
            float f = (float)factor;
            return new GTA.Math.Vector3(velocity.X * f, velocity.Y * f, velocity.Z);
        }

        public static string FormatTimer(long leftMs)
        {
            if (leftMs < 0) leftMs = 0;
            long totalSec = leftMs / 1000;
            return (totalSec / 60) + ":" + (totalSec % 60).ToString("D2");
        }

        public static bool FlybyTimedOut(long nowMs, long flyStartMs, long timeoutMs)
        {
            return timeoutMs > 0 && GameClock.ElapsedMs(nowMs, flyStartMs) >= timeoutMs;
        }

        public static void FallStep(
            ref GTA.Math.Vector3 pos,
            ref GTA.Math.Vector3 vel,
            float dt,
            long elapsedMs,
            float gravity,
            float terminalVelocity,
            long chuteDelayMs,
            float windX,
            float windY,
            float groundZ,
            out bool landed)
        {
            if (dt < 0.01f) dt = 0.01f;
            if (dt > 2f) dt = 2f;
            vel.Z -= gravity * dt;
            if (elapsedMs >= chuteDelayMs && vel.Z < -terminalVelocity) vel.Z = -terminalVelocity;
            pos.X += (vel.X + windX) * dt;
            pos.Y += (vel.Y + windY) * dt;
            pos.Z += vel.Z * dt;
            if (pos.Z <= groundZ)
            {
                pos.Z = groundZ;
                landed = true;
                return;
            }
            landed = false;
        }

        public static int RollHostiles(double roll, int min, int max)
        {
            if (max < min) max = min;
            int count = min + (int)(roll * (max - min + 1));
            return Math.Max(min, Math.Min(max, count));
        }

        /// <summary>
        /// Swept ground for one physics step: the highest validated probe
        /// between step start and end, so terrain rising between probes
        /// still triggers landing instead of tunneling.
        /// </summary>
        public static float SweptGroundZ(float startGroundZ, float endGroundZ)
        {
            return Math.Max(startGroundZ, endGroundZ);
        }

        /// <summary>
        /// Near-ground substep: caps dt so the crate moves at most maxStepM
        /// vertically per step when close to the ground. Far above ground
        /// (or slow) the step passes through unchanged.
        /// </summary>
        public static float ClampFallDt(float dt, float fallSpeed, float distToGround, float maxStepM)
        {
            const float NearGroundM = 30f;
            if (fallSpeed <= 0f || distToGround <= 0f || distToGround >= NearGroundM) return dt;
            if (maxStepM <= 0f) return dt;
            float maxDt = maxStepM / fallSpeed;
            if (maxDt < dt) return Math.Max(0.05f, maxDt);
            return dt;
        }
    }
}
