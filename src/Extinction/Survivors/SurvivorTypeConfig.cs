namespace Extinction.Survivors
{
    public sealed class SurvivorTypeConfig
    {
        public SurvivorType Type;
        public SurvivorFaction Faction = SurvivorFaction.Neutral;
        public string[] PedModels = new string[0];
        public double Chance = 0.2;
        public string Weapon = string.Empty;
        public int MaxHealth = 100;
    }
}
