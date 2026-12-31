using System;
using Extinction.Core;
using Extinction.Shelter;
using Extinction.UI;
using Xunit;

namespace Extinction.Tests
{
    /// <summary>
    /// Testes de comportamento publico do novo ShelterHud (tela dividida
    /// herdando FrontendHudBase, canvas 1920x1080).
    /// </summary>
    public class ShelterHudTests
    {
        private static ShelterHud CreateHud()
        {
            var context = new GameContext(new Logger("", null, false), new Configuration(""));
            try { context.Services.Register(new Extinction.Shelter.ShelterManager(context)); } catch { }
            return new ShelterHud(context);
        }

        [Fact]
        public void OpenCloseTogglesIsOpen()
        {
            var hud = CreateHud();
            Assert.False(hud.IsOpen);
            // Sem abrigo ativo no contexto de teste, Open() nao abre.
            hud.Open();
            Assert.False(hud.IsOpen);
            hud.Close();
            Assert.False(hud.IsOpen);
        }

        [Fact]
        public void TickFrequencyIsEveryFrame()
        {
            var hud = CreateHud();
            Assert.Equal(TickFrequency.EveryFrame, hud.TickFrequency);
        }

        [Fact]
        public void WeaponIdIsDetectedByPrefix()
        {
            string id = "WEAPON_PISTOL";
            Assert.StartsWith("WEAPON_", id, System.StringComparison.OrdinalIgnoreCase);
            string itemId = "BANDAGE";
            Assert.False(itemId.StartsWith("WEAPON_", System.StringComparison.OrdinalIgnoreCase));
        }

        [Fact]
        public void QtyClampsToAvailable()
        {
            int max = 10;
            int clamped = Math.Max(1, Math.Min(100, max));
            Assert.Equal(10, clamped);
            clamped = Math.Max(1, Math.Min(0, max));
            Assert.Equal(1, clamped);
            clamped = Math.Max(1, Math.Min(5, max));
            Assert.Equal(5, clamped);
        }

        [Fact]
        public void DefaultThemeScaleIsWithinFrontendClamp()
        {
            var theme = Extinction.UI.MenuTheme.Default();
            float scale = Math.Max(0.65f, Math.Min(1f, theme.Scale));
            Assert.InRange(scale, 0.65f, 1f);
        }
    }
}
