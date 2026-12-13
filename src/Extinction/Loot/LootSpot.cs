using Extinction.Core;

namespace Extinction.Loot
{
    public sealed class LootSpot
    {
        public string Name { get; }

        public WorldPosition Position { get; }

        public float Radius { get; }

        public string Table { get; }

        public long CooldownMs { get; }

        public int BonusRolls { get; }

        public bool OneShot { get; }

        public int BonusWeapons { get; }

        public double ModdedWeaponChance { get; }

        public string AnimAction { get; }

        public LootSpot(string name, WorldPosition position, float radius, string table, long cooldownMs, int bonusRolls = 0, bool oneShot = false, string animAction = null, int bonusWeapons = 0, double moddedChance = 0.0)
        {
            Name = name;
            Position = position;
            Radius = radius;
            Table = table;
            CooldownMs = cooldownMs;
            BonusRolls = bonusRolls < 0 ? 0 : bonusRolls;
            OneShot = oneShot;
            AnimAction = string.IsNullOrEmpty(animAction) ? string.Empty : animAction;
            BonusWeapons = bonusWeapons < 0 ? 0 : bonusWeapons;
            if (moddedChance < 0.0) moddedChance = 0.0;
            if (moddedChance > 1.0) moddedChance = 1.0;
            ModdedWeaponChance = moddedChance;
        }
    }
}
