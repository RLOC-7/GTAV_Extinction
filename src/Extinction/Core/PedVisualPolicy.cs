namespace Extinction.Core
{
    public enum PlayerPedKind
    {
        Other = 0,
        Freemode = 1,
        Michael = 2,
        Franklin = 3,
        Trevor = 4
    }

    public struct PedComponentSelection
    {
        public readonly int Component;
        public readonly int Drawable;
        public readonly int Texture;

        public bool IsValid => Component >= 0 && Drawable >= 0;

        public PedComponentSelection(int component, int drawable, int texture)
        {
            Component = component;
            Drawable = drawable;
            Texture = texture < 0 ? 0 : texture;
        }

        public static readonly PedComponentSelection None = new PedComponentSelection(-1, -1, 0);
    }

    /// <summary>
    /// Pure resolution of ped clothing component/drawable slots for equipped
    /// Backpack and Vest visuals. Avoids applying Freemode-only component
    /// indices blindly to Story Mode protagonists (where component 9 drawable 1
    /// is a bag instead of armor). No GTA calls; fully unit-testable.
    /// </summary>
    public static class PedVisualPolicy
    {
        public const int BagComponentFreemode = 5;
        public const int BagComponentStory = 9;
        public const int VestComponentFreemode = 9;

        public static PedComponentSelection ResolveBackpack(
            PlayerPedKind kind,
            int configuredComponent,
            int configuredDrawable,
            int configuredTexture)
        {
            int tex = configuredTexture < 0 ? 0 : configuredTexture;
            if (configuredDrawable >= 0)
            {
                int comp = configuredComponent >= 0
                    ? configuredComponent
                    : (kind == PlayerPedKind.Freemode ? BagComponentFreemode : BagComponentStory);
                return new PedComponentSelection(comp, configuredDrawable, tex);
            }

            if (kind == PlayerPedKind.Freemode)
                return new PedComponentSelection(BagComponentFreemode, 1, tex);

            // On Story Mode protagonists (Michael/Franklin/Trevor), component 9
            // drawable 1 renders the bag/pouch mesh confirmed in-game.
            return new PedComponentSelection(BagComponentStory, 1, tex);
        }

        public static PedComponentSelection ResolveVest(
            PlayerPedKind kind,
            int configuredComponent,
            int configuredDrawable,
            int configuredTexture)
        {
            int tex = configuredTexture < 0 ? 0 : configuredTexture;
            if (configuredDrawable >= 0)
            {
                int comp = configuredComponent >= 0 ? configuredComponent : VestComponentFreemode;
                return new PedComponentSelection(comp, configuredDrawable, tex);
            }

            // Only apply automatic component-9 tactical vest on Freemode models;
            // Story Mode protagonists use component 9 for bags/task pouches.
            if (kind == PlayerPedKind.Freemode)
                return new PedComponentSelection(VestComponentFreemode, 1, tex);

            return PedComponentSelection.None;
        }
    }
}
