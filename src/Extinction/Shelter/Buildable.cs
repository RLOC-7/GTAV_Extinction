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

        public Buildable(string id, string label, bool isDoor, float placementRadius, params string[] propCandidates)
            : this(id, label, isDoor, false, placementRadius, propCandidates)
        {
        }

        public Buildable(string id, string label, bool isDoor, bool isContainer, float placementRadius, params string[] propCandidates)
        {
            Id = id;
            Label = label;
            IsDoor = isDoor;
            IsContainer = isContainer;
            PlacementRadius = placementRadius;
            PropCandidates = propCandidates ?? new string[0];
        }
    }

    public static class Buildables
    {
        public static readonly Buildable[] All =
        {
            new Buildable("BUILD_WALL", "Parede", false, 30f, "prop_fncsec_04", "prop_fncsec_01", "prop_barrier_work01"),
            new Buildable("BUILD_BARRICADE", "Barricada", false, 30f, "prop_barrier_work01", "prop_barrier_work06", "prop_roadcone02"),
            new Buildable("BUILD_STAIRS", "Escada", false, 30f, "prop_stairs_01", "prop_barrier_work01"),
            new Buildable("BUILD_DOOR", "Porta", true, 30f, "prop_ld_garaged_01", "prop_barrier_work01"),
            new Buildable("BUILD_IRONGATE", "Portao de ferro", true, 30f, "prop_gate_01", "prop_fncsec_01", "prop_barrier_work01"),
            new Buildable("BUILD_FENCE", "Cerca", false, 30f, "prop_fnc_wood_01", "prop_barrier_work01"),
            new Buildable("BUILD_IRONGRILLE", "Grade de ferro", false, 30f, "prop_fncsec_01", "prop_fncsec_04", "prop_barrier_work01"),
            new Buildable("BUILD_WEAPONCRATE", "Caixa de armas", false, true, 30f, "prop_box_wood05a", "prop_crate_01a", "prop_barrier_work01"),
            new Buildable("BUILD_CAMPFIRE", "Fogueira", false, 30f, "prop_beach_fire", "prop_barrier_work01"),
            new Buildable("BUILD_WOODENBARRICADE", "Barricada de madeira", false, 30f, "prop_fncwood_16b", "prop_fncwood_01a", "prop_barrier_work01"),
            new Buildable("BUILD_WOODENDOOR", "Porta de madeira", true, 30f, "prop_ld_garaged_01", "prop_barrier_work01"),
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
    }

    public static class PlacementPolicy
    {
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
