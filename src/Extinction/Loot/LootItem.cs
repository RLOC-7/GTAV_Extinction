namespace Extinction.Loot
{
    public enum LootKind
    {
        Item = 0,
        Weapon = 1,
        Ammo = 2
    }

    public sealed class LootItem
    {
        public string Id { get; }

        public LootKind Kind { get; }

        public double Weight { get; }

        public LootItem(string id, LootKind kind, double weight)
        {
            Id = id;
            Kind = kind;
            Weight = weight;
        }

        public static LootKind Classify(string id)
        {
            if (id.StartsWith("WEAPON_", System.StringComparison.OrdinalIgnoreCase)) return LootKind.Weapon;
            if (id.StartsWith("AMMO:", System.StringComparison.OrdinalIgnoreCase)) return LootKind.Ammo;
            return LootKind.Item;
        }

        public static string AmmoWeaponName(string ammoId)
        {
            return ammoId.StartsWith("AMMO:", System.StringComparison.OrdinalIgnoreCase)
                ? ammoId.Substring(5).Trim()
                : ammoId;
        }
    }
}
