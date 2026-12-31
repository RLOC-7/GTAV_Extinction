using System;
using System.Collections.Generic;
using GTA;

namespace Extinction.World
{
    public struct HostileCombatStats
    {
        public int Armor;
        public int Accuracy;
        public int ShootRate;
        public int CombatAbility; // 0 = Poor, 1 = Average, 2 = Professional
        public int TintIndex;
    }

    /// <summary>
    /// Pure hostile NPC skin pools, customized weapon attachments, and
    /// tougher combat stats for bandits, raiders, convoy troops, and guards.
    /// No GTA runtime calls; fully unit-testable.
    /// </summary>
    public static class HostileLoadoutPolicy
    {
        public static readonly string[] BanditSkins =
        {
            "g_m_y_lost_01",
            "g_m_y_lost_02",
            "g_m_y_lost_03",
            "g_m_y_mexgoon_01",
            "g_m_y_mexgoon_02",
            "g_m_y_salvagoon_01",
            "g_m_y_armgoon_02",
            "g_m_y_korlieut_01",
            "g_m_m_chemwork_01",
            "s_m_y_blackops_01",
            "s_m_y_blackops_02",
            "s_m_m_security_01",
            "a_m_m_hillbilly_01",
            "a_m_y_stbla_01"
        };

        public static readonly string[] EliteSkins =
        {
            "s_m_y_blackops_01",
            "s_m_y_blackops_02",
            "s_m_y_blackops_03",
            "s_m_m_armoured_01",
            "s_m_m_armoured_02",
            "s_m_y_swat_01",
            "s_m_m_chemsec_01",
            "s_m_m_marine_01",
            "s_m_y_marine_01",
            "s_m_y_marine_03",
            "u_m_m_doa_01"
        };

        public static readonly string[] StrongWeapons =
        {
            "WEAPON_CARBINERIFLE_MK2",
            "WEAPON_SPECIALCARBINE_MK2",
            "WEAPON_ASSAULTRIFLE_MK2",
            "WEAPON_COMBATMG_MK2",
            "WEAPON_SMG_MK2",
            "WEAPON_PUMPSHOTGUN_MK2",
            "WEAPON_ASSAULTSHOTGUN",
            "WEAPON_HEAVYPISTOL",
            "WEAPON_MARKSMANRIFLE_MK2"
        };

        private static readonly Dictionary<WeaponHash, uint[]> WeaponAttachmentPresets =
            new Dictionary<WeaponHash, uint[]>
            {
                // Carbine Rifle / Mk2
                { WeaponHash.CarbineRifle, new uint[] { 0x91109691, 0xA0D89C42, 0x837445AA, 0xC164F53 } },
                { WeaponHash.CarbineRifleMk2, new uint[] { 0x5DD5DBD5, 0x420FD713, 0x837445AA, 0x9D65907A } },
                // Special Carbine / Mk2
                { WeaponHash.SpecialCarbine, new uint[] { 0x7C8BD10E, 0xA0D89C42, 0xA73D4664, 0xC164F53 } },
                { WeaponHash.SpecialCarbineMk2, new uint[] { 0xDE1FA12C, 0x420FD713, 0xA73D4664, 0x9D65907A } },
                // Assault Rifle / Mk2
                { WeaponHash.AssaultRifle, new uint[] { 0xB1214F9B, 0x9D2FBF29, 0xA73D4664, 0xC164F53 } },
                { WeaponHash.AssaultrifleMk2, new uint[] { 0x8610343F, 0x420FD713, 0xA73D4664, 0x9D65907A } },
                // Combat MG / Mk2
                { WeaponHash.CombatMG, new uint[] { 0xD6C59CD6, 0xA0D89C42, 0xC164F53 } },
                { WeaponHash.CombatMGMk2, new uint[] { 0x17DF42E9, 0x420FD713, 0x9D65907A } },
                // SMG / Mk2
                { WeaponHash.SMG, new uint[] { 0x350966FB, 0x3CC6BA57, 0xC304849A } },
                { WeaponHash.SMGMk2, new uint[] { 0xB9835B2E, 0x9FDB5652, 0xC304849A } },
                // Shotguns
                { WeaponHash.PumpShotgun, new uint[] { 0xE608B35E, 0x7BC4CDDC } },
                { WeaponHash.PumpShotgunMk2, new uint[] { 0x5F7DCE4D, 0x3F3C8181, 0xAC42DF71 } },
                { WeaponHash.AssaultShotgun, new uint[] { 0x86BD7F72, 0x837445AA, 0xC164F53 } },
                // Pistols
                { WeaponHash.Pistol, new uint[] { 0xED265A1C, 0x65EA7EBB } },
                { WeaponHash.CombatPistol, new uint[] { 0xD67B4F2D, 0xC304849A } },
                { WeaponHash.HeavyPistol, new uint[] { 0x64F9C62B, 0xC304849A } },
                // Snipers
                { WeaponHash.SniperRifle, new uint[] { 0xA73D4664, 0xD2443DDC } },
                { WeaponHash.MarksmanRifleMk2, new uint[] { 0xE6CFD1AA, 0x837445AA, 0x9D65907A } },
            };

        public static string PickSkin(double roll, bool elite)
        {
            var pool = elite ? EliteSkins : BanditSkins;
            int idx = (int)Math.Floor(Math.Max(0.0, Math.Min(0.999999, roll)) * pool.Length);
            return pool[idx];
        }

        public static uint[] GetAttachmentsFor(WeaponHash hash)
        {
            return WeaponAttachmentPresets.TryGetValue(hash, out var list)
                ? list
                : Array.Empty<uint>();
        }

        public static HostileCombatStats RollStats(double roll, bool elite)
        {
            double r = Math.Max(0.0, Math.Min(1.0, roll));
            int armor = elite
                ? 75 + (int)Math.Round(r * 25.0)   // 75..100
                : 35 + (int)Math.Round(r * 45.0);  // 35..80
            int accuracy = elite
                ? 65 + (int)Math.Round(r * 20.0)   // 65..85
                : 45 + (int)Math.Round(r * 25.0);  // 45..70
            int shootRate = elite
                ? 100 + (int)Math.Round(r * 30.0)  // 100..130
                : 85 + (int)Math.Round(r * 25.0);  // 85..110
            int tint = 1 + (int)Math.Floor(r * 6.99); // 1..7 tactical finishes
            return new HostileCombatStats
            {
                Armor = armor,
                Accuracy = accuracy,
                ShootRate = shootRate,
                CombatAbility = elite ? 2 : 1,
                TintIndex = tint
            };
        }
    }
}
