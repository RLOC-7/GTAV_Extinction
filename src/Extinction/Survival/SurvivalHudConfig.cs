namespace Extinction.Survival
{
    public sealed class SurvivalHudConfig
    {
        public bool Enabled = true;
        public float Scale = 1.0f;
        public int Opacity = 220;
        public bool ShowValues = true;
        public float OffsetX = 0f;
        public float OffsetY = 0f;
        public bool Icons = true;
        public float IconScale = 1.0f;
        public string Layout = "IconOnlyRight"; // IconOnlyRight | HorizontalCenter | VerticalLeft
        public string IconMode = "Percent";     // Percent | DayZ | None
        public bool HideVanillaBars = true;
        public bool FuelBar = true;
    }
}
