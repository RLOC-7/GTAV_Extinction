using System;
using System.Collections.Generic;
using Extinction.Core;
using GTA;
using GTA.Native;

namespace Extinction.Survival
{
    /// <summary>
    /// Best-effort one-shot action animations for the player (eat, heal,
    /// loot, repair, build, wave). Dictionaries are requested with a short
    /// timeout and everything is silent on failure, so a wrong dict/clip
    /// name degrades to no animation instead of breaking gameplay.
    /// Spammable actions use upper-body-only clips; committed ones (eat,
    /// heal) play full-body. Gated by <c>[Anims] Enabled</c>.
    /// </summary>
    public static class PlayerAnims
    {
        public struct Clip
        {
            public string Dict;
            public string Name;
            public bool UpperBody;
        }

        public static readonly IReadOnlyDictionary<string, Clip> Catalog =
            new Dictionary<string, Clip>(StringComparer.OrdinalIgnoreCase)
            {
                { "Eat", new Clip { Dict = "mp_player_inteat@burger", Name = "mp_player_int_eat_burger", UpperBody = true } },
                { "Drink", new Clip { Dict = "mp_player_intdrink", Name = "loop_bottle", UpperBody = true } },
                { "Heal", new Clip { Dict = "amb@medic@standing@kneel@base", Name = "base", UpperBody = false } },
                { "LootCorpse", new Clip { Dict = "pickup_object", Name = "pickup_low", UpperBody = false } },
                { "LootCrate", new Clip { Dict = "pickup_object", Name = "pickup_low", UpperBody = false } },
                { "Repair", new Clip { Dict = "mp_intro_seq@", Name = "mp_mech_fix", UpperBody = true } },
                { "Build", new Clip { Dict = "amb@world_human_gardener_plant@male@base", Name = "base", UpperBody = true } },
                { "Wave", new Clip { Dict = "gestures@m@standing@casual", Name = "gesture_hello", UpperBody = false } },
                { "Robbery", new Clip { Dict = "oddjobs@shop_robbery@rob_till", Name = "loop", UpperBody = true } }
            };

        public static bool Enabled(Configuration configuration)
        {
            try { return configuration == null || configuration.GetBool("Anims", "Enabled", true); }
            catch { return true; }
        }

        public static bool TryPlay(Ped ped, Configuration configuration, string action)
        {
            try
            {
                if (!Catalog.TryGetValue(action, out var clip)) return false;
                if (!Enabled(configuration)) return false;
                if (ped == null || !ped.Exists() || ped.IsDead) return false;
                try { if (ped.IsInVehicle()) return false; } catch { }
                Function.Call(Hash.REQUEST_ANIM_DICT, clip.Dict);
                long startMs = Environment.TickCount;
                while (!Function.Call<bool>(Hash.HAS_ANIM_DICT_LOADED, clip.Dict))
                {
                    if (GameClock.ElapsedMs(Environment.TickCount, startMs) > 400) return false;
                    Script.Yield();
                }
                Function.Call(Hash.TASK_PLAY_ANIM, ped, clip.Dict, clip.Name, 8f, 8f, -1, clip.UpperBody ? 16 : 0, 1f, false, false, false);
                Function.Call(Hash.REMOVE_ANIM_DICT, clip.Dict);
                return true;
            }
            catch { return false; }
        }
    }
}
