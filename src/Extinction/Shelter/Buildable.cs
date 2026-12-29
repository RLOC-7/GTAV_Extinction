using System;
using System.Collections.Generic;
using Extinction.Core;

namespace Extinction.Shelter
{
    public sealed class Buildable
    {
        public string Id { get; }

        public string Label { get; }

        public string[] PropCandidates { get; }

        public bool IsDoor { get; }

        public bool IsContainer { get; }

        public float PlacementRadius { get; }

        /// <summary>
        /// Sliding gate driven by the game's door system (airport-style).
        /// 0 = static, collision-only door. Pure data; unit-tested.
        /// </summary>
        public float SlideMeters { get; }

        public float ZOffset { get; }

        public Buildable(string id, string label, bool isDoor, float placementRadius, params string[] propCandidates)
            : this(id, label, isDoor, false, placementRadius, 0f, 0f, propCandidates)
        {
        }

        public Buildable(string id, string label, bool isDoor, float placementRadius, float slideMeters, params string[] propCandidates)
            : this(id, label, isDoor, false, placementRadius, slideMeters, 0f, propCandidates)
        {
        }

        public Buildable(string id, string label, bool isDoor, bool isContainer, float placementRadius, params string[] propCandidates)
            : this(id, label, isDoor, isContainer, placementRadius, 0f, 0f, propCandidates)
        {
        }

        public Buildable(string id, string label, bool isDoor, bool isContainer, float placementRadius, float slideMeters, params string[] propCandidates)
            : this(id, label, isDoor, isContainer, placementRadius, slideMeters, 0f, propCandidates)
        {
        }

        public Buildable(string id, string label, bool isDoor, bool isContainer, float placementRadius, float slideMeters, float zOffset, params string[] propCandidates)
        {
            Id = id;
            Label = label;
            IsDoor = isDoor;
            IsContainer = isContainer;
            PlacementRadius = placementRadius;
            SlideMeters = slideMeters;
            ZOffset = zOffset;
            PropCandidates = propCandidates ?? new string[0];
        }
    }

    public static class Buildables
    {
        public static readonly Buildable[] All =
        {
            new Buildable("BUILD_WALL", "Parede", false, 30f, "cs4_02_sydoor004", "prop_fncsec_01", "prop_barrier_work01"),
            new Buildable("BUILD_BARRICADE", "Barricada", false, 30f, "prop_barier_conc_05b", "prop_barrier_work06b", "prop_roadcone02"),
            new Buildable("BUILD_STAIRS", "Escada", false, 30f, "cs6_01_247_market_railing", "prop_barrier_work01"),
            new Buildable("BUILD_DOOR", "Portão", true, 30f, "prop_ld_garaged_01", "prop_barrier_work01"),
            new Buildable("BUILD_IRONGATE", "Portão de ferro", true, 30f, 4f, "prop_gate_prison_01", "prop_fncsec_01", "prop_barrier_work01"),
            new Buildable("BUILD_FENCEGATE", "Portão de grade", true, 30f, "prop_fnclink_09gate1", "prop_barrier_work01"),
            new Buildable("BUILD_WIREFENCE", "Cerca de arame", false, 30f, "prop_fnclink_02gate5", "prop_fncsec_01", "prop_barrier_work01"),
            new Buildable("BUILD_WOODENBRIDGE", "Ponte de pallet", false, 30f, "bkr_prop_coke_pallet_01a", "cs1_11b_bridge_sml", "prop_barrier_work01"),
            new Buildable("BUILD_SANDYFENCE", "Cerca", true, 30f, "prop_fnclink_03c", "prop_fncwood_01a", "prop_barrier_work01"),
            new Buildable("BUILD_FENCE", "Cerca de madeira", false, 30f, "prop_fncwood_01a", "prop_barrier_work01"),
            new Buildable("BUILD_IRONGRILLE", "Grade de ferro", false, 30f, "cs6_04_temp_fence_01", "cs6_04_temp_fence_01", "cs6_04_temp_fence_01"),
            new Buildable("BUILD_WEAPONCRATE", "Caixa de armas", false, true, 30f, "prop_box_wood05a", "prop_crate_01a", "prop_barrier_work01"),
            new Buildable("BUILD_CAMPFIRE", "Fogueira", false, 30f, "prop_beach_fire", "prop_barrier_work01"),
            new Buildable("BUILD_WOODENBARRICADE", "Barricada de madeira", false, 30f, "prop_fncwood_16b", "prop_fncwood_01a", "prop_barrier_work01"),
            new Buildable("BUILD_WOODENDOOR", "Porta de madeira", true, 30f, "apa_p_mp_door_apart_door_black", "prop_barrier_work01"),
            new Buildable("BUILD_SANDBLOCK_1", "Bloco de areia 1", false, 30f, "prop_mb_sandblock_01", "prop_barrier_work01"),
            new Buildable("BUILD_SANDBLOCK_2", "Bloco de areia 2", false, 30f, "prop_mb_sandblock_02", "prop_barrier_work01"),
            new Buildable("BUILD_SANDBLOCK_3", "Bloco de areia 3", false, 30f, "prop_mb_sandblock_03", "prop_barrier_work01"),
            new Buildable("BUILD_SANDBLOCK_4", "Bloco de areia 4", false, 30f, "prop_mb_sandblock_04", "prop_barrier_work01"),
            new Buildable("BUILD_SANDBLOCK_5", "Bloco de areia 5", false, 30f, "prop_mb_sandblock_05", "prop_barrier_work01")
        };

        public static Buildable ById(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var b in All)
            {
                if (b.Id.Equals(id, StringComparison.OrdinalIgnoreCase)) return b;
            }
            return null;
        }
    }

    public sealed class PlacedPiece
    {
        public string BuildId;
        public GTA.Prop Prop;
        public WorldPosition Pos;
        public float Heading;
        public bool Locked;
        public WorldPosition OrigPos;
        public float OrigRot;
        public float SlideT;
        public int SlideDir;
        public long LastSlideMs;
    }

    public static class SlideAnim
    {
        public const float DurationMs = 1500f;
        public static float Ease(float t)
        {
            if (t <= 0f) return 0f;
            if (t >= 1f) return 1f;
            return t * t * (3f - 2f * t);
        }
        public static WorldPosition LateralOffset(float headingDeg, float meters, float eased)
        {
            double rad = headingDeg * System.Math.PI / 180.0;
            float dx = (float)(-System.Math.Cos(rad) * meters * eased);
            float dy = (float)(System.Math.Sin(rad) * meters * eased);
            return new WorldPosition(dx, dy, 0f);
        }
    }

    public static class PlacementPolicy
    {
        /// <summary>Step sizes: normal press vs Shift-held micro step.</summary>
        public static void NudgeSteps(bool fine, out float move, out float rot, out float height)
        {
            move = fine ? 0.02f : 0.5f;
            rot = fine ? 1f : 15f;
            height = fine ? 0.02f : 0.5f;
        }
        public static bool IsValidSpot(WorldPosition pos, WorldPosition shelterPos, float maxDistFromShelter, int pieceCount, int maxPieces)
        {
            if (pieceCount >= maxPieces) return false;
            if (pos.DistanceTo(shelterPos) > maxDistFromShelter) return false;
            return true;
        }

        public static WorldPosition Nudge(WorldPosition pos, float dx, float dy)
        {
            return new WorldPosition(pos.X + dx, pos.Y + dy, pos.Z);
        }

        /// <summary>
        /// Nudges in the piece frame: dx runs along local right, dy along
        /// local forward for the given heading (degrees, clockwise from
        /// north). Pure; unit-tested.
        /// </summary>
        public static WorldPosition NudgeHeading(WorldPosition pos, float headingDeg, float dx, float dy)
        {
            double rad = headingDeg * System.Math.PI / 180.0;
            float fx = (float)System.Math.Sin(rad);
            float fy = (float)System.Math.Cos(rad);
            float rx = (float)System.Math.Cos(rad);
            float ry = (float)-System.Math.Sin(rad);
            return new WorldPosition(pos.X + rx * dx + fx * dy, pos.Y + ry * dx + fy * dy, pos.Z);
        }

        /// <summary>Ghost readout line for the placement HUD. Pure.</summary>
        public static string GhostStatus(double x, double y, double z, float heading, bool pieceFrame)
        {
            var c = System.Globalization.CultureInfo.InvariantCulture;
            return string.Format(c, "({0:F2}, {1:F2}, {2:F2}) H{3:F0}° {4} | Shift=fino",
                x, y, z, heading, pieceFrame ? "peça" : "mundo");
        }

        public static float Rotate(float heading, float delta)
        {
            float next = (heading + delta) % 360f;
            if (next < 0) next += 360f;
            return next;
        }

        public static float ClampGhostZ(float groundZ, float z, float maxAbove = 10f)
        {
            if (z < groundZ) return groundZ;
            float top = groundZ + maxAbove;
            return z > top ? top : z;
        }

        public static Dictionary<string, int> PickupRefund(Dictionary<string, int> cost)
        {
            var refund = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            bool any = false;
            string first = null;
            foreach (var kv in cost)
            {
                if (first == null) first = kv.Key;
                int half = kv.Value / 2;
                if (half > 0) { refund[kv.Key] = half; any = true; }
            }
            if (!any && first != null) refund[first] = 1;
            return refund;
        }
    }
}
