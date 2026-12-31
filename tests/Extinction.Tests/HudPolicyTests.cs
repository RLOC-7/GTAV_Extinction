using System.Drawing;
using Extinction.Survival;
using Xunit;

namespace Extinction.Tests
{
    public class HudPolicyTests
    {
        [Theory]
        [InlineData(0.6, 78, 163, 119)]
        [InlineData(0.3, 229, 169, 59)]
        [InlineData(0.1, 220, 88, 83)]
        public void BarColorThresholds(double frac, int er, int eg, int eb)
        {
            var c = HudPolicy.BarColor(frac);
            Assert.Equal(er, c.R);
            Assert.Equal(eg, c.G);
            Assert.Equal(eb, c.B);
        }

        [Fact]
        public void FatigueBarColorInverse()
        {
            Assert.Equal(Color.FromArgb(255, 78, 163, 119), HudPolicy.FatigueBarColor(0.2));
            Assert.Equal(Color.FromArgb(255, 220, 88, 83), HudPolicy.FatigueBarColor(0.9));
        }

        [Theory]
        [InlineData(0, 1.0, false)]
        [InlineData(50, 0.5, false)]
        [InlineData(75, 0.25, true)]
        [InlineData(80, 0.2, true)]
        [InlineData(100, 0.0, true)]
        public void StaminaFractionDecreasesAsFatigueRises(double fatigue, double expectedFraction, bool expectedCritical)
        {
            Assert.Equal(expectedFraction, HudPolicy.StaminaFraction(fatigue), 3);
            Assert.Equal(expectedCritical, HudPolicy.IsStaminaCritical(fatigue));
        }

        [Fact]
        public void FillWidthClamped()
        {
            Assert.Equal(50f, HudPolicy.FillWidth(100f, 0.5));
            Assert.Equal(0f, HudPolicy.FillWidth(100f, -0.5));
            Assert.Equal(100f, HudPolicy.FillWidth(100f, 2.0));
        }

        [Fact]
        public void FillHeightClamped()
        {
            Assert.Equal(50f, HudPolicy.FillHeight(100f, 0.5));
            Assert.Equal(0f, HudPolicy.FillHeight(100f, -0.5));
            Assert.Equal(100f, HudPolicy.FillHeight(100f, 2.0));
        }

        [Fact]
        public void IconTintThresholds()
        {
            Assert.Equal(Color.FromArgb(255, 78, 163, 119), HudPolicy.IconTint(0.8));
            Assert.Equal(Color.FromArgb(255, 229, 169, 59), HudPolicy.IconTint(0.5));
            Assert.Equal(Color.FromArgb(255, 220, 88, 83), HudPolicy.IconTint(0.2));
        }

        [Fact]
        public void ShouldBlinkToggles()
        {
            Assert.True(HudPolicy.ShouldBlink(0));
            Assert.True(HudPolicy.ShouldBlink(400));
            Assert.False(HudPolicy.ShouldBlink(600));
            Assert.True(HudPolicy.ShouldBlink(1000));
        }

        [Fact]
        public void BarLabelBlinksWhenCritical()
        {
            Assert.Equal("STARVING", HudPolicy.BarLabel("FOOD", 0, true, true, "STARVING", 0));
            Assert.Equal(string.Empty, HudPolicy.BarLabel("FOOD", 0, true, true, "STARVING", 600));
        }

        [Fact]
        public void BarLabelShowsValueWhenNotCritical()
        {
            Assert.Equal("FOOD 80", HudPolicy.BarLabel("FOOD", 80, true, false, "STARVING", 0));
            Assert.Equal("FOOD", HudPolicy.BarLabel("FOOD", 80, false, false, "STARVING", 0));
        }

        [Theory]
        [InlineData(false, true, "Percent", true)]
        [InlineData(true, false, "Percent", true)]
        [InlineData(true, true, "None", true)]
        [InlineData(true, true, "none", true)]
        [InlineData(true, true, "Percent", false)]
        public void IconOnlyTextFallbackDependsOnIconAvailabilityAndMode(
            bool iconsEnabled, bool iconsLoaded, string iconMode, bool expected)
        {
            Assert.Equal(expected, HudPolicy.ShouldUseIconOnlyTextFallback(iconsEnabled, iconsLoaded, iconMode));
        }

        [Fact]
        public void SafeZoneInsetsScaleWithViewportAndClampNativeValue()
        {
            var insets = HudPolicy.SafeZoneInsets(1720f, 720f, 0.9f);
            Assert.Equal(86f, insets.X, 3);
            Assert.Equal(36f, insets.Y, 3);

            var clamped = HudPolicy.SafeZoneInsets(1720f, 720f, 1.2f);
            Assert.Equal(0f, clamped.X, 3);
            Assert.Equal(0f, clamped.Y, 3);
        }

        [Fact]
        public void HudLayoutHorizontalCenterIsCenteredOn1280x720()
        {
            var g0 = HudPolicy.HudLayout(0, 1f, 0, 0, "HorizontalCenter");
            var g3 = HudPolicy.HudLayout(3, 1f, 0, 0, "HorizontalCenter");
            float totalW = HudPolicy.IconCount * 120f + (HudPolicy.IconCount - 1) * 8f;
            float startX = (1280f - totalW) / 2f;
            Assert.Equal(startX, g0.X, 3);
            Assert.Equal(startX + 3 * (120f + 8f), g3.X, 3);
            Assert.True(g0.Y > 600 && g0.Y < 700);
            Assert.True(g3.X + g3.Width <= 1280f);
        }

        [Fact]
        public void HudLayoutIconOnlyRightRespectsViewportAndSafeZone()
        {
            var g = HudPolicy.HudLayout(5, 1f, 0f, 0f, "IconOnlyRight", 1720f, 720f, 86f, 36f);
            Assert.Equal(1614f, g.X + g.Width, 3);
            Assert.Equal(636f, g.Y, 3);
        }

        [Fact]
        public void HudLayoutHorizontalCenterUsesResponsiveViewportWidth()
        {
            var g = HudPolicy.HudLayout(0, 1f, 0f, 0f, "HorizontalCenter", 1720f, 720f);
            float totalWidth = HudPolicy.IconCount * 120f + (HudPolicy.IconCount - 1) * 8f;
            Assert.Equal((1720f - totalWidth) / 2f, g.X, 3);
        }

        [Fact]
        public void HudLayoutHorizontalCenterScaleAndOffsetsShift()
        {
            var base_ = HudPolicy.HudLayout(1, 1f, 0, 0, "HorizontalCenter");
            var scaled = HudPolicy.HudLayout(1, 2f, 0, 0, "HorizontalCenter");
            Assert.Equal(base_.Width * 2f, scaled.Width, 3);
            var offset = HudPolicy.HudLayout(1, 1f, 10f, -5f, "HorizontalCenter");
            Assert.Equal(base_.X + 10f, offset.X, 3);
            Assert.Equal(base_.Y - 5f, offset.Y, 3);
        }

        [Fact]
        public void HudLayoutVerticalLeftStacksLeft()
        {
            var g0 = HudPolicy.HudLayout(0, 1f, 0, 0, "VerticalLeft");
            var g3 = HudPolicy.HudLayout(3, 1f, 0, 0, "VerticalLeft");
            // Vertical: g0 at top, g3 below
            Assert.True(g0.Y > g3.Y);
            Assert.True(g0.X > 0 && g0.X < 100); // left side
        }

        [Fact]
        public void HudLayoutVerticalLeftScaleAndOffsetsShift()
        {
            var base_ = HudPolicy.HudLayout(1, 1f, 0, 0, "VerticalLeft");
            var scaled = HudPolicy.HudLayout(1, 2f, 0, 0, "VerticalLeft");
            Assert.Equal(base_.Height * 2f, scaled.Height, 3);
            var offset = HudPolicy.HudLayout(1, 1f, 10f, -5f, "VerticalLeft");
            Assert.Equal(base_.X + 10f, offset.X, 3);
            Assert.Equal(base_.Y - 5f, offset.Y, 3);
        }

[Fact]
        public void HudLayoutIconOnlyRightStacksRight()
        {
            var g0 = HudPolicy.HudLayout(0, 1f, 0, 0, "IconOnlyRight");
            var g3 = HudPolicy.HudLayout(3, 1f, 0, 0, "IconOnlyRight");
            // IconOnlyRight: g0 leftmost, g3 rightmost
            Assert.True(g3.X > g0.X);
            Assert.True(g0.Y > 600 && g0.Y < 720); // bottom area
            // Icons are 32px with 6px gap, difference is 3 * (iconSize + gap)
            float expected = 3 * (32f + 6f);
            float actual = g3.X - g0.X;
            Assert.Equal(expected, actual, 1); // Use 1 decimal precision for float comparison
        }

        [Fact]
        public void BadgeLayoutStacksAboveHpColumn()
        {
            var b0 = HudPolicy.BadgeLayout(0, 1f, 0, 0, "IconOnlyRight");
            var b1 = HudPolicy.BadgeLayout(1, 1f, 0, 0, "IconOnlyRight");
            var hp = HudPolicy.HudLayout(0, 1f, 0, 0, "IconOnlyRight");
            Assert.Equal(20f, b0.Width, 3);
            Assert.Equal(hp.X, b0.X, 3);
            Assert.Equal(b0.X, b1.X, 3);
            Assert.True(b1.Y + b1.Height <= b0.Y);
            Assert.True(b0.Y + b0.Height <= hp.Y);
        }

        [Fact]
        public void HudLayoutIconOnlyRightScaleAndOffsetsShift()
        {
            var base_ = HudPolicy.HudLayout(1, 1f, 0, 0, "IconOnlyRight");
            var scaled = HudPolicy.HudLayout(1, 2f, 0, 0, "IconOnlyRight");
            Assert.Equal(base_.Width * 2f, scaled.Width, 3);
            var offset = HudPolicy.HudLayout(1, 1f, 10f, -5f, "IconOnlyRight");
            Assert.Equal(base_.X + 10f, offset.X, 3);
            Assert.Equal(base_.Y - 5f, offset.Y, 3);
        }

        [Fact]
        public void IconRowHoldsSixIcons()
        {
            Assert.Equal(6, HudPolicy.IconCount);
            var g0 = HudPolicy.HudLayout(0, 1f, 0, 0, "IconOnlyRight");
            var g5 = HudPolicy.HudLayout(5, 1f, 0, 0, "IconOnlyRight");
            float expected = 5 * (32f + 6f);
            Assert.Equal(expected, g5.X - g0.X, 1);
            Assert.True(g5.X + g5.Width <= 1280f);
        }

        [Fact]
        public void FuelBarSitsUnderGps()
        {
            var bar = HudPolicy.FuelBarLayout(1f, 0f, 0f, "IconOnlyRight");
            Assert.Equal(20f, bar.X, 3);
            Assert.Equal(HudPolicy.MinimapWidth, bar.Width, 3);
            Assert.Equal(6f, bar.Height, 3);
            // GPS bottom at 496 + 22 = 518, plus tight 2px gap -> 520.
            Assert.Equal(520f, bar.Y, 3);
            Assert.Equal(bar.X + bar.Width / 2f, bar.LabelX, 3);
            Assert.True(bar.Y + bar.Height <= 720f);
        }

        [Fact]
        public void FuelBarRespectsSafeZoneInsets()
        {
            var bar = HudPolicy.FuelBarLayout(1f, 0f, 0f, "IconOnlyRight", 720f, 86f, 36f);
            Assert.Equal(106f, bar.X, 3);
            // 496 + 22 + 2 + 36 = 556
            Assert.Equal(556f, bar.Y, 3);
        }

        [Fact]
        public void FuelBarEmptyForOtherLayouts()
        {
            var bar = HudPolicy.FuelBarLayout(1f, 0f, 0f, "HorizontalCenter");
            Assert.Equal(0f, bar.Width);
            var vertical = HudPolicy.FuelBarLayout(1f, 0f, 0f, "VerticalLeft");
            Assert.Equal(0f, vertical.Width);
        }

        [Fact]
        public void FuelBarFollowsScaleAndOffsets()
        {
            var base_ = HudPolicy.FuelBarLayout(1f, 0f, 0f, "IconOnlyRight");
            var scaled = HudPolicy.FuelBarLayout(2f, 0f, 0f, "IconOnlyRight");
            Assert.Equal(base_.Width * 2f, scaled.Width, 3);
            var offset = HudPolicy.FuelBarLayout(1f, 10f, -5f, "IconOnlyRight");
            Assert.Equal(base_.X + 10f, offset.X, 3);
            Assert.Equal(base_.Y - 5f, offset.Y, 3);
        }
    }
}