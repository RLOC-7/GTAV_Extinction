using System;
using System.Drawing;
using Extinction.Core;
using Extinction.Survival;
using Extinction.UI;
using GTA;
using GTA.Native;
using GTA.UI;
using LemonUI.Elements;
using Font = GTA.UI.Font;

namespace Extinction.Loot
{
    /// <summary>
    /// Motor de desenho frontend compartilhado entre a mochila (InventoryHud)
    /// e o inventario de veiculo (VehicleStorageHud).
    ///
    /// Usa o mesmo canvas virtual 1920x1080 com origem/escala centrais e a
    /// conversao FrontendToSpriteScale (1280/1920) para os icones LemonUI,
    /// garantindo que grades, bordas, textos e icones fiquem identicos.
    /// </summary>
    public abstract class FrontendHudBase
    {
        // Frontend uses a 1920x1080 virtual canvas; CustomSprite.ScaledDraw uses 1280x720.
        protected const float FrontendToSpriteScale = 1280f / 1920f;
        protected const float FrontendWidth = 1240f;
        protected const float FrontendHeight = 790f;
        protected const float FrontendLeftWidth = 860f;
        protected const float FrontendRightWidth = 360f;
        protected const float FrontendGap = 20f;

        protected static readonly Color FrontBackdrop = Color.FromArgb(145, 10, 11, 13);
        protected static readonly Color FrontInner = Color.FromArgb(235, 12, 14, 17);
        protected static readonly Color FrontEmpty = Color.FromArgb(225, 16, 18, 21);
        protected static readonly Color FrontFilled = Color.FromArgb(235, 23, 26, 31);
        protected static readonly Color FrontHover = Color.FromArgb(240, 31, 35, 42);
        protected static readonly Color FrontSelected = Color.FromArgb(245, 32, 36, 43);
        protected static readonly Color FrontBorder = Color.FromArgb(24, 255, 255, 255);
        protected static readonly Color FrontSelectedBorder = Color.FromArgb(235, 212, 218, 226);
        protected static readonly Color FrontHealth = Color.FromArgb(255, 206, 140, 137);
        protected static readonly Color FrontHunger = Color.FromArgb(255, 212, 180, 122);
        protected static readonly Color FrontThirst = Color.FromArgb(255, 143, 174, 196);
        protected static readonly Color FrontStamina = Color.FromArgb(255, 155, 191, 168);

        /// <summary>Background of an enabled action button.</summary>
        protected static readonly Color FrontActionBgEnabled = Color.FromArgb(255, 226, 230, 236);
        /// <summary>Background of an enabled hovered action button.</summary>
        protected static readonly Color FrontActionBgEnabledHover = Color.FromArgb(255, 245, 247, 250);
        /// <summary>Background of a disabled action button.</summary>
        protected static readonly Color FrontActionBgDisabled = Color.FromArgb(140, 24, 27, 31);
        /// <summary>Text of an enabled action button.</summary>
        protected static readonly Color FrontActionTextEnabled = Color.FromArgb(255, 10, 11, 13);
        /// <summary>Text of a disabled action button.</summary>
        protected static readonly Color FrontActionTextDisabled = Color.FromArgb(255, 92, 99, 110);

        /// <summary>Slot border color for weapon / ammo items.</summary>
        protected static readonly Color FrontItemColorWeapon = Color.FromArgb(255, 202, 181, 139);
        /// <summary>Slot border color for equipment items.</summary>
        protected static readonly Color FrontItemColorEquipment = Color.FromArgb(255, 154, 177, 196);
        /// <summary>Slot border color for default / material items.</summary>
        protected static readonly Color FrontItemColorDefault = Color.FromArgb(255, 155, 191, 168);

        /// <summary>Background of progress bar tracks.</summary>
        protected static readonly Color FrontBarBg = Color.FromArgb(40, 255, 255, 255);
        /// <summary>Background of a selected frontend tab.</summary>
        protected static readonly Color FrontTabSelectedBg = Color.FromArgb(255, 34, 38, 45);

        /// <summary>Categorias de filtro compartilhadas entre mochila e veiculo.</summary>
        protected static readonly string[] FrontendCategoryNames =
            { "Todos", "Suprimentos", "Médico", "Armas", "Ferramentas", "Materiais" };

        protected readonly GameContext Context;
        protected MenuTheme _theme = MenuTheme.Default();
        protected readonly ItemIconCache _frontendIcons = new ItemIconCache();
        protected readonly FrontendViewportService _viewport = new FrontendViewportService();

        protected float _frontendWidth = 1920f;
        protected float _frontendHeight = 1080f;
        protected float _frontendScale = 1f;
        protected float _frontendOriginX;
        protected float _frontendOriginY;

        protected float _lastAspect = -1f;
        protected float _lastThemeScale = -1f;
        protected float _lastSafeInsetX = -1f;
        protected float _lastSafeInsetY = -1f;

        protected FrontendHudBase(GameContext context)
        {
            Context = context;
        }

        protected abstract InventoryManager InventoryManager();

        /// <summary>
        /// Calcula canvas, escala e origem centrais. subclasses calculam
        /// seus retangulos especificos apos chamar este metodo.
        ///
        /// A origem e deslocada pelos insets de safe area para que nenhum
        /// elemento fique cortado nas bordas em 16:9, 16:10 ou ultrawide.
        /// </summary>
        protected void UpdateFrontendLayoutCore(long nowMs)
        {
            bool viewportChanged = _viewport.Refresh(nowMs);
            float aspect = _viewport.AspectRatio;
            if (aspect <= 0.1f) aspect = 16f / 9f;
            float themeScale = _theme.Scale;

            // Dirty flag: recalcula canvas/escala/origem apenas quando
            // aspect ratio, escala do tema ou safe insets mudam.
            if (!viewportChanged
                && _lastAspect == aspect
                && _lastThemeScale == themeScale)
                return;

            _lastAspect = aspect;
            _lastThemeScale = themeScale;
            _lastSafeInsetX = _viewport.SafeInsetX;
            _lastSafeInsetY = _viewport.SafeInsetY;

            _frontendHeight = 1080f;
            _frontendWidth = _frontendHeight * aspect;
            _frontendScale = Math.Max(0.65f, Math.Min(1f, themeScale));

            // Origem central mais os insets de safe area.
            float scaledW = FrontendWidth * _frontendScale;
            float scaledH = FrontendHeight * _frontendScale;
            _frontendOriginX = (_frontendWidth - scaledW) * 0.5f + _viewport.SafeInsetX;
            _frontendOriginY = (_frontendHeight - scaledH) * 0.5f + _viewport.SafeInsetY;
        }

        protected RectangleF FrontendRect(float x, float y, float width, float height)
        {
            return new RectangleF(
                _frontendOriginX + x * _frontendScale,
                _frontendOriginY + y * _frontendScale,
                width * _frontendScale,
                height * _frontendScale);
        }

        protected PointF FrontendPoint(float x, float y)
        {
            return new PointF(
                _frontendOriginX + x * _frontendScale,
                _frontendOriginY + y * _frontendScale);
        }

        protected PointF FrontendCursor()
        {
            float x = Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, (int)GTA.Control.CursorX);
            float y = Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, (int)GTA.Control.CursorY);
            return new PointF(x * _frontendWidth, y * _frontendHeight);
        }

        protected static void FrontendRectDraw(RectangleF rect, Color color)
        {
            new ScaledRectangle(new PointF(rect.X, rect.Y), new SizeF(rect.Width, rect.Height)) { Color = color }.Draw();
        }

        protected void FrontendText(string text, float x, float y, float scale, Color color, Font font, Alignment alignment)
        {
            new ScaledText(new PointF(x, y), text, scale * _frontendScale, font) { Color = color, Alignment = alignment }.Draw();
        }

        protected void FrontendPanel(float x, float y, float width, float height)
        {
            var rect = FrontendRect(x, y, width, height);
            FrontendRectDraw(rect, Color.FromArgb(238, 18, 20, 23));
            FrontendBorder(rect, FrontBorder, 1f);
        }

        protected void FrontendBorder(RectangleF rect, Color color, float thickness)
        {
            float t = thickness * _frontendScale;
            FrontendRectDraw(new RectangleF(rect.X, rect.Y, rect.Width, t), color);
            FrontendRectDraw(new RectangleF(rect.X, rect.Bottom - t, rect.Width, t), color);
            FrontendRectDraw(new RectangleF(rect.X, rect.Y, t, rect.Height), color);
            FrontendRectDraw(new RectangleF(rect.Right - t, rect.Y, t, rect.Height), color);
        }

        protected void FrontendVital(string label, float value, float x, float y, float width, Color color)
        {
            float clamped = Clamp01(value / 100f);
            float px = _frontendOriginX + x * _frontendScale;
            float py = _frontendOriginY + y * _frontendScale;
            float pw = width * _frontendScale;
            FrontendText(label, px, py, 0.23f, clamped <= 0.2f ? FrontHealth : _theme.Muted, Font.ChaletLondon, Alignment.Left);
            FrontendText($"{clamped * 100f:0}%", px + pw, py, 0.23f, _theme.Text, Font.ChaletLondon, Alignment.Right);
            FrontendRectDraw(new RectangleF(px, py + 20f * _frontendScale, pw, 6f * _frontendScale), Color.FromArgb(35, 255, 255, 255));
            FrontendRectDraw(new RectangleF(px, py + 20f * _frontendScale, pw * clamped, 6f * _frontendScale), clamped <= 0.2f ? FrontHealth : color);
        }

        protected void FrontendAction(RectangleF rect, string label, bool enabled, bool hovered)
        {
            FrontendRectDraw(rect, enabled ? hovered ? FrontActionBgEnabledHover : FrontActionBgEnabled : FrontActionBgDisabled);
            FrontendBorder(rect, enabled ? FrontSelectedBorder : FrontBorder, 1f);
            FrontendText(label, rect.X + rect.Width / 2f, rect.Y + 8f * _frontendScale, 0.27f,
                enabled ? FrontActionTextEnabled : FrontActionTextDisabled, Font.ChaletLondon, Alignment.Center);
        }

        protected void FrontendLevelBar(RectangleF card, int level, int max)
        {
            int segments = Math.Max(1, Math.Min(10, max));
            float gap = 6f * _frontendScale;
            float width = (card.Width - 36f * _frontendScale - gap * (segments - 1)) / segments;
            for (int i = 0; i < segments; i++)
            {
                var rect = new RectangleF(card.X + 18f * _frontendScale + i * (width + gap), card.Bottom - 36f * _frontendScale,
                    width, 6f * _frontendScale);
                FrontendRectDraw(rect, i < level ? _theme.Accent : Color.FromArgb(30, 255, 255, 255));
            }
        }

        protected void DrawFrontendSlot(RectangleF rect, string itemId, int count, string label, bool selected, bool hovered, bool compact)
        {
            bool filled = !string.IsNullOrEmpty(itemId) && count > 0;
            Color background = selected ? FrontSelected : hovered ? FrontHover : filled ? FrontFilled : FrontEmpty;
            FrontendRectDraw(rect, background);
            FrontendBorder(rect, selected ? FrontSelectedBorder : hovered ? Color.FromArgb(62, 255, 255, 255) : FrontBorder, selected ? 1.5f : 1f);
            FrontendText(label, rect.X + 8f * _frontendScale, rect.Y + 6f * _frontendScale, 0.20f, _theme.Muted, Font.ChaletLondon, Alignment.Left);
            if (!filled)
            {
                if (compact) FrontendText("VAZIO", rect.X + rect.Width / 2f, rect.Y + rect.Height / 2f - 6f * _frontendScale, 0.20f, _theme.Muted, Font.ChaletLondon, Alignment.Center);
                return;
            }

            var manager = InventoryManager();
            Color category = FrontColorForItem(itemId, manager);
            FrontendRectDraw(new RectangleF(rect.X + 2f * _frontendScale, rect.Y + 2f * _frontendScale, rect.Width - 4f * _frontendScale, 2.5f * _frontendScale), category);
            bool shortSlot = compact && rect.Height < 70f * _frontendScale;
            float iconFrameSize = compact ? (shortSlot ? 30f : 44f) : 52f;
            float iconY = compact ? (shortSlot ? 8f : 12f) : 10f;
            float nameY = compact ? (shortSlot ? 42f : 62f) : 64f;
            var iconFrame = new RectangleF(
                rect.X + (rect.Width - iconFrameSize * _frontendScale) / 2f,
                rect.Y + iconY * _frontendScale,
                iconFrameSize * _frontendScale,
                iconFrameSize * _frontendScale);
            DrawFrontendIcon(itemId, iconFrame);
            string name = InventoryLabels.Short(InventoryLabels.DisplayName(itemId), compact ? 11 : 17);
            FrontendText(name, rect.X + rect.Width / 2f, rect.Y + nameY * _frontendScale, compact ? 0.22f : 0.27f,
                _theme.Text, Font.ChaletLondon, Alignment.Center);
            if (count > 1)
                FrontendText("×" + count, rect.Right - 8f * _frontendScale, rect.Y + 6f * _frontendScale, 0.22f, _theme.Text, Font.ChaletLondon, Alignment.Right);
            if (!compact)
                FrontendText($"{InventoryWeight.UnitKg(itemId):0.00} kg/un", rect.X + 8f * _frontendScale, rect.Bottom - 16f * _frontendScale,
                    0.17f, _theme.Muted, Font.ChaletLondon, Alignment.Left);
        }

        protected void DrawFrontendIcon(string itemId, RectangleF frame)
        {
            FrontendRectDraw(frame, Color.FromArgb(22, 255, 255, 255));
            string icon = ItemIcons.Resolve(itemId);
            if (string.IsNullOrEmpty(icon)) return;

            float padding = 5f * _frontendScale;
            float size = Math.Max(0f, Math.Min(frame.Width, frame.Height) - 2f * padding);
            _frontendIcons.DrawScaled(icon,
                (frame.X + (frame.Width - size) / 2f) * FrontendToSpriteScale,
                (frame.Y + (frame.Height - size) / 2f) * FrontendToSpriteScale,
                size * FrontendToSpriteScale,
                Color.White);
        }

        protected void DrawFrontendCard(RectangleF rect, bool selected, bool hovered)
        {
            FrontendRectDraw(rect, selected ? FrontSelected : hovered ? FrontHover : FrontFilled);
            FrontendBorder(rect, selected ? FrontSelectedBorder : hovered ? Color.FromArgb(62, 255, 255, 255) : FrontBorder, selected ? 1.5f : 1f);
        }

        protected void FrontendCard(RectangleF rect, bool selected, bool hovered) => DrawFrontendCard(rect, selected, hovered);

        protected static float Clamp01(float value)
        {
            return Math.Max(0f, Math.Min(1f, value));
        }

        protected static Color FrontColorForItem(string itemId, InventoryManager manager)
        {
            if (itemId.StartsWith("WEAPON_", StringComparison.OrdinalIgnoreCase) || itemId.StartsWith("AMMO:", StringComparison.OrdinalIgnoreCase))
                return FrontItemColorWeapon;
            if (itemId.IndexOf("BANDAGE", StringComparison.OrdinalIgnoreCase) >= 0
                || itemId.IndexOf("MED", StringComparison.OrdinalIgnoreCase) >= 0
                || itemId.IndexOf("SALINE", StringComparison.OrdinalIgnoreCase) >= 0)
                return FrontHealth;
            if (manager != null && manager.TryGetItem(itemId, out var item) && item.Type == InventoryItemType.Equipment)
                return FrontItemColorEquipment;
            return FrontItemColorDefault;
        }

        protected static int FrontendCategory(InventoryItem item)
        {
            if (item == null) return 4;
            if (item.IsWeapon || item.IsAmmo) return 2;
            string id = item.Id;
            if (id.IndexOf("BANDAGE", StringComparison.OrdinalIgnoreCase) >= 0
                || id.IndexOf("MED", StringComparison.OrdinalIgnoreCase) >= 0
                || id.IndexOf("ANTIBIOTIC", StringComparison.OrdinalIgnoreCase) >= 0
                || id.IndexOf("SALINE", StringComparison.OrdinalIgnoreCase) >= 0
                || id.IndexOf("MORPHINE", StringComparison.OrdinalIgnoreCase) >= 0
                || id.IndexOf("IRON", StringComparison.OrdinalIgnoreCase) >= 0
                || id.IndexOf("MULTIVITAMIN", StringComparison.OrdinalIgnoreCase) >= 0
                || id.StartsWith("IV", StringComparison.OrdinalIgnoreCase))
                return 1;
            if (item.Type == InventoryItemType.Equipment || id.StartsWith("BUILD_", StringComparison.OrdinalIgnoreCase)
                || id.Equals("TENT", StringComparison.OrdinalIgnoreCase) || id.Equals("WORKBENCH", StringComparison.OrdinalIgnoreCase))
                return 3;
            if (id.Equals("REPAIRKIT", StringComparison.OrdinalIgnoreCase)
                || id.Equals("MAP", StringComparison.OrdinalIgnoreCase)
                || id.Equals("GPS", StringComparison.OrdinalIgnoreCase)
                || id.Equals("LOCKPICK", StringComparison.OrdinalIgnoreCase))
                return 3;
            if (item.Type == InventoryItemType.Consumable) return 0;
            return 4;
        }

        /// <summary>Verifica se um item pertence ao filtro de categoria (-1 = Todos).</summary>
        protected static bool MatchesCategory(string itemId, int filter, InventoryManager manager)
        {
            if (filter < 0) return true;
            InventoryItem item = null;
            if (manager != null) manager.TryGetItem(itemId, out item);
            return FrontendCategory(item) == filter;
        }

        protected string ResolveItemsDir()
        {
            try
            {
                var cfgPath = Context?.Configuration?.FilePath;
                if (!string.IsNullOrEmpty(cfgPath))
                {
                    var scriptsDir = System.IO.Path.GetDirectoryName(System.IO.Path.GetDirectoryName(cfgPath));
                    if (!string.IsNullOrEmpty(scriptsDir))
                    {
                        var deployed = System.IO.Path.Combine(scriptsDir, "assets", "hud", "items");
                        if (System.IO.Directory.Exists(deployed)) return deployed;
                    }
                }
                var local = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "hud", "items");
                if (System.IO.Directory.Exists(local)) return local;
            }
            catch { }
            return null;
        }
    }
}
