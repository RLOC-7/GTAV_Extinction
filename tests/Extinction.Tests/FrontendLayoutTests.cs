using System.Drawing;
using Extinction.Core;
using Extinction.Loot;
using Extinction.UI;
using Xunit;

namespace Extinction.Tests
{
    /// <summary>
    /// Testes de layout do frontend 1920x1080 (mo­chila e porta-malas).
    /// Valida conversao de canvas, escala, clamp e seguranca de escopo
    /// do painel direito (FrontendRightWidth = 360).
    /// </summary>
    public class FrontendLayoutTests : FrontendHudBase
    {
        public FrontendLayoutTests() : base(new GameContext(new Logger("", null, false), new Configuration(""))) { }

        protected override InventoryManager InventoryManager() => null;

        [Fact]
        public void FrontendToSpriteScaleIs1280Over1920()
        {
            Assert.Equal(1280f / 1920f, FrontendToSpriteScale, 6);
        }

        [Fact]
        public void Clamp01KeepsWithinBounds()
        {
            Assert.Equal(0f, Clamp01(-1f));
            Assert.Equal(0.5f, Clamp01(0.5f));
            Assert.Equal(1f, Clamp01(2f));
        }

        [Fact]
        public void FrontendRectMapsCanvasToScreen()
        {
            // Define origem e escala manualmente (UpdateFrontendLayoutCore depende de GTA.UI.Screen).
            _frontendScale = 1f;
            _frontendOriginX = (1920f - FrontendWidth * _frontendScale) * 0.5f; // 340
            _frontendOriginY = (1080f - FrontendHeight * _frontendScale) * 0.5f; // 145

            var rect = FrontendRect(100f, 50f, 200f, 100f);
            Assert.Equal(440f, rect.X, 3);   // 340 + 100
            Assert.Equal(195f, rect.Y, 3);   // 145 + 50
            Assert.Equal(200f, rect.Width, 3);
            Assert.Equal(100f, rect.Height, 3);
        }

        [Fact]
        public void FrontendPointMapsCanvasToScreen()
        {
            _frontendScale = 1f;
            _frontendOriginX = (1920f - FrontendWidth * _frontendScale) * 0.5f; // 340
            _frontendOriginY = (1080f - FrontendHeight * _frontendScale) * 0.5f; // 145

            var pt = FrontendPoint(10f, 20f);
            Assert.Equal(350f, pt.X, 3);  // 340 + 10
            Assert.Equal(165f, pt.Y, 3);  // 145 + 20
        }

        [Fact]
        public void FrontendRectScalesWithThemeScale()
        {
            _frontendScale = 0.5f;
            _frontendOriginX = (1920f - FrontendWidth * _frontendScale) * 0.5f; // 650
            _frontendOriginY = (1080f - FrontendHeight * _frontendScale) * 0.5f; // 342.5

            var rect = FrontendRect(100f, 50f, 200f, 100f);
            Assert.Equal(200f * 0.5f, rect.Width, 3);   // 100
            Assert.Equal(100f * 0.5f, rect.Height, 3);  // 50
            Assert.Equal(650f + 100f * 0.5f, rect.X, 3); // 700
            Assert.Equal(342.5f + 50f * 0.5f, rect.Y, 3); // 367.5
        }

        [Fact]
        public void RightPanelDoesNotExceedFrontendRightWidth()
        {
            // Painel direito começa em FrontendLeftWidth + FrontendGap = 880
            // e tem largura FrontendRightWidth = 360. Limite absoluto = 1240.
            float panelStart = FrontendLeftWidth + FrontendGap;
            float panelEnd = panelStart + FrontendRightWidth;
            Assert.Equal(1240f, panelEnd, 3);
        }

        [Fact]
        public void EquipmentSlotsFitInsideRightPanel()
        {
            // equipmentWidth = (FrontendRightWidth - 40) * 0.5 = 160
            // Dois slots lado a lado com gap 8: 160 + 8 + 160 = 328 <= 360
            float equipmentWidth = (FrontendRightWidth - 40f) * 0.5f;
            float equipmentGap = 8f;
            float totalTwoCols = equipmentWidth * 2f + equipmentGap;
            Assert.True(totalTwoCols <= FrontendRightWidth, "Dois colunas de equipamento excedem o painel direito");
        }

        [Fact]
        public void SkillCardFitsInsideLeftPanel()
        {
            // cardWidth = 402, dois colunas com gap 16: 402 + 16 + 402 = 820 <= 860
            const float cardWidth = 402f;
            const float gap = 16f;
            float totalTwoCols = cardWidth * 2f + gap;
            Assert.True(totalTwoCols <= FrontendLeftWidth, "Cards de skill excedem o painel esquerdo");
        }
    }
}
