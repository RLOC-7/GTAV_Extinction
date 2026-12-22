using System;
using System.Collections.Generic;
using System.Drawing;
using Extinction.Core;
using Extinction.UI;
using GTA;
using GTA.UI;

namespace Extinction.Survival
{
    public sealed class SurvivalHud : IGameSystem, IFrequencyTickable
    {
        private readonly GameContext _context;
        private SurvivalHudConfig _config = new SurvivalHudConfig();
        private MenuTheme _theme = MenuTheme.Default();
        private SurvivalManager _survivalManager;
        private World.VehicleFuelManager _fuelManager;

        private string _hpIconPath;
        private string _foodIconPath;
        private string _waterIconPath;
        private string _fatigueIconPath;
        private string _bleedIconPath;
        private string _infectionIconPath;
        private string _bloodIconPath;
        private string _vestIconPath;
        private bool _iconsLoaded;
        private bool _bleedIconLoaded;
        private bool _infectionIconLoaded;
        private bool _bloodIconLoaded;
        private bool _vestIconLoaded;

        public SurvivalHud(GameContext context) { _context = context; }

        public TickFrequency TickFrequency => TickFrequency.EveryFrame;

        private Logger Logger => _context.Logger;

        private int _minimapHandle = -1;
        private long _lastHideMs;
        private float _hudViewportWidth = 1280f;
        private float _hudViewportHeight = 720f;
        private float _hudSafeInsetX;
        private float _hudSafeInsetY;
        private long _lastViewportRefreshMs;
        private bool _viewportReady;
        private bool _viewportWarningLogged;

        private bool IsIconOnlyTextFallback =>
            _config.Layout == "IconOnlyRight"
            && HudPolicy.ShouldUseIconOnlyTextFallback(_config.Icons, _iconsLoaded, _config.IconMode);

        private void HideVanillaBars()
        {
            if (!_config.HideVanillaBars) return;
            long nowMs = System.Environment.TickCount;
            if (Core.GameClock.ElapsedMs(nowMs, _lastHideMs) < 500) return;
            _lastHideMs = nowMs;
            try
            {
                if (_minimapHandle < 0)
                {
                    _minimapHandle = GTA.Native.Function.Call<int>(GTA.Native.Hash.REQUEST_SCALEFORM_MOVIE, "minimap");
                }
                if (!GTA.Native.Function.Call<bool>(GTA.Native.Hash.HAS_SCALEFORM_MOVIE_LOADED, _minimapHandle))
                {
                    _minimapHandle = -1;
                    return;
                }
                GTA.Native.Function.Call(GTA.Native.Hash.BEGIN_SCALEFORM_MOVIE_METHOD, _minimapHandle, "SETUP_HEALTH_ARMOUR");
                GTA.Native.Function.Call(GTA.Native.Hash.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, 3);
                GTA.Native.Function.Call(GTA.Native.Hash.END_SCALEFORM_MOVIE_METHOD);
            }
            catch { }
        }

        public void Initialize()
        {
            var cfg = _context.Configuration;
            _theme = MenuTheme.FromConfig(cfg);
            _config = new SurvivalHudConfig
            {
                Enabled = cfg.GetBool("Hud", "Enabled", true),
                Scale = (float)cfg.GetDouble("Hud", "Scale", 1.0),
                Opacity = cfg.GetInt("Hud", "Opacity", 220),
                ShowValues = cfg.GetBool("Hud", "ShowValues", true),
                OffsetX = (float)cfg.GetDouble("Hud", "OffsetX", 0.0),
                OffsetY = (float)cfg.GetDouble("Hud", "OffsetY", 0.0),
                Icons = cfg.GetBool("Hud", "Icons", true),
                IconScale = (float)cfg.GetDouble("Hud", "IconScale", 1.0),
                Layout = cfg.GetString("Hud", "Layout", "IconOnlyRight"),
                IconMode = cfg.GetString("Hud", "IconMode", "Percent"),
                HideVanillaBars = cfg.GetBool("Hud", "HideVanillaBars", true),
                FuelBar = cfg.GetBool("Hud", "FuelBar", true)
            };
            _config.Scale = Math.Max(0.5f, Math.Min(2f, _config.Scale));
            _config.Opacity = Math.Max(0, Math.Min(255, _config.Opacity));
            _config.IconScale = Math.Max(0.2f, Math.Min(3f, _config.IconScale));

            _survivalManager = _context.Services.Resolve<SurvivalManager>();

            if (_config.Icons)
            {
                LoadIcons();
            }

            Logger.Info("HUD initialized (enabled={0}, scale={1:F2}, opacity={2}, values={3}, icons={4}, iconScale={5:F2}, layout={6}, iconMode={7}).",
                _config.Enabled, _config.Scale, _config.Opacity, _config.ShowValues, _config.Icons, _config.IconScale, _config.Layout, _config.IconMode);
        }

        private void LoadIcons()
        {
            try
            {
                var basePath = GetAssetsPath();
                if (string.IsNullOrEmpty(basePath))
                {
                    Logger.Warning("HUD icons disabled: assets folder not found.");
                    _config.Icons = false;
                    return;
                }

                _hpIconPath = System.IO.Path.Combine(basePath, "hp.png");
                _foodIconPath = System.IO.Path.Combine(basePath, "food.png");
                _waterIconPath = System.IO.Path.Combine(basePath, "water.png");
                _fatigueIconPath = System.IO.Path.Combine(basePath, "fatigue.png");
                _bleedIconPath = System.IO.Path.Combine(basePath, "bleed.png");
                _infectionIconPath = System.IO.Path.Combine(basePath, "infection.png");
                _bloodIconPath = System.IO.Path.Combine(basePath, "blood.png");
                _vestIconPath = System.IO.Path.Combine(basePath, "vest.png");

                if (!System.IO.File.Exists(_hpIconPath) || !System.IO.File.Exists(_foodIconPath) ||
                    !System.IO.File.Exists(_waterIconPath) || !System.IO.File.Exists(_fatigueIconPath))
                {
                    Logger.Warning("HUD icons disabled: one or more PNG files missing in {0}.", basePath);
                    _config.Icons = false;
                    return;
                }

                _bleedIconLoaded = System.IO.File.Exists(_bleedIconPath);
                _infectionIconLoaded = System.IO.File.Exists(_infectionIconPath);
                _bloodIconLoaded = System.IO.File.Exists(_bloodIconPath);
                _vestIconLoaded = System.IO.File.Exists(_vestIconPath);
                if (!_bleedIconLoaded || !_infectionIconLoaded || !_bloodIconLoaded)
                {
                    Logger.Info("HUD status icons missing (bleed/infection/blood): using text badges until PNGs are added to {0}.", basePath);
                }
                if (!_vestIconLoaded)
                {
                    Logger.Info("HUD vest icon missing: showing VEST percentage until vest.png is added to {0}.", basePath);
                }

                _iconsLoaded = true;
                Logger.Info("HUD icons loaded from {0}.", basePath);
            }
            catch (Exception ex)
            {
                Logger.Warning("Failed to load HUD icons: {0}. Falling back to text-only.", ex.Message);
                _config.Icons = false;
            }
        }

        private string GetAssetsPath()
        {
            var candidates = new List<string>();

            // 1) Deployed scripts\assets\hud
            var cfgPath = _context.Configuration?.FilePath;
            if (!string.IsNullOrEmpty(cfgPath))
            {
                var scriptsDir = System.IO.Path.GetDirectoryName(System.IO.Path.GetDirectoryName(cfgPath));
                if (!string.IsNullOrEmpty(scriptsDir))
                {
                    candidates.Add(System.IO.Path.Combine(scriptsDir, "assets", "hud"));
                }
            }

            // 2) Build output assets\hud
            var baseDir = AppDomain.CurrentDomain.BaseDirectory;
            candidates.Add(System.IO.Path.Combine(baseDir, "assets", "hud"));

            // 3) Current working directory
            candidates.Add(System.IO.Path.Combine(Environment.CurrentDirectory, "assets", "hud"));

            foreach (var c in candidates)
            {
                if (System.IO.Directory.Exists(c))
                {
                    return c;
                }
            }

            return null;
        }

        public void Tick()
        {
            if (!_config.Enabled) return;
            HideVanillaBars();

            if (_survivalManager == null)
            {
                _survivalManager = _context.Services.Resolve<SurvivalManager>();
            }
            if (_fuelManager == null)
            {
                try { _fuelManager = _context.Services.Resolve<World.VehicleFuelManager>(); } catch { }
            }

            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists()) return;

            var stats = _survivalManager?.Stats;
            double hunger = stats != null ? stats.Hunger : 100.0;
            double thirst = stats != null ? stats.Thirst : 100.0;
            double fatigue = stats != null ? stats.Fatigue : 0.0;
            double blood = stats != null ? stats.Blood : 100.0;
            int bleedStacks = stats != null ? stats.BleedStacks : 0;
            InfectionStage infectionStage = stats != null ? stats.InfectionStage : InfectionStage.None;
            long infectionUntilMs = stats != null ? stats.InfectionStageUntilMs : 0;

            long nowMs = Environment.TickCount;
            RefreshViewport(nowMs);
            string layout = IsIconOnlyTextFallback ? "HorizontalCenter" : _config.Layout;
            for (int i = 0; i < HudPolicy.IconCount; i++)
            {
                var g = HudPolicy.HudLayout(
                    i, _config.Scale, _config.OffsetX, _config.OffsetY, layout,
                    _hudViewportWidth, _hudViewportHeight, _hudSafeInsetX, _hudSafeInsetY);
                switch (i)
                {
                    case 0:
                        DrawBar("HP", player.Health / (double)Math.Max(1, player.MaxHealth),
                            player.Health, g, nowMs,
                            player.Health <= player.MaxHealth * 0.25, "WOUNDED", HudPolicy.BarColor(player.Health / (double)Math.Max(1, player.MaxHealth)));
                        break;
                    case 1:
                        DrawBar("FOOD", hunger / 100.0, hunger, g, nowMs,
                            hunger <= 0, "STARVING", HudPolicy.BarColor(hunger / 100.0));
                        break;
                    case 2:
                        DrawBar("WATER", thirst / 100.0, thirst, g, nowMs,
                            thirst <= 0, "DEHYDRATED", HudPolicy.BarColor(thirst / 100.0));
                        break;
                    case 3:
                        DrawBar("BLOOD", blood / 100.0, blood, g, nowMs,
                            bleedStacks > 0, "BLEEDING", HudPolicy.BarColor(blood / 100.0));
                        break;
                    case 4:
                        DrawBar("FATIGUE", HudPolicy.StaminaFraction(fatigue), 100 - fatigue, g, nowMs,
                            HudPolicy.IsStaminaCritical(fatigue), "EXHAUSTED", HudPolicy.BarColor(HudPolicy.StaminaFraction(fatigue)));
                        break;
                    case 5:
                        DrawVest(player, g, nowMs);
                        break;
                }
            }

            DrawFuelBar(nowMs);

            if (bleedStacks > 0)
            {
                var gb = BadgeSlot(0);
                DrawStatusBadge(_bleedIconPath, _bleedIconLoaded, 0.1, bleedStacks + "x", gb, nowMs,
                    bleedStacks >= 3, _theme.Danger);
            }
            if (infectionStage != InfectionStage.None)
            {
                double stageFraction = PlayerInfectionPolicy.StageFraction(infectionStage);
                var gi = BadgeSlot(1);
                string badge = infectionStage.ToString().ToUpperInvariant();
                if (infectionStage != InfectionStage.Critical && infectionUntilMs > 0)
                {
                    long leftMs = Math.Max(0L, -Core.GameClock.ElapsedMs(nowMs, infectionUntilMs));
                    if (leftMs > 0) badge += " " + World.SupplyDropPolicy.FormatTimer(leftMs);
                }
                DrawStatusBadge(_infectionIconPath, _infectionIconLoaded, stageFraction,
                    badge, gi, nowMs,
                    infectionStage == InfectionStage.Critical, Color.FromArgb(255, HudPolicy.IconTint(stageFraction)));
            }
        }

        private HudPolicy.BarGeometry BadgeSlot(int slot)
        {
            if (_config.Layout == "IconOnlyRight")
            {
                return HudPolicy.BadgeLayout(
                    slot, _config.Scale, _config.OffsetX, _config.OffsetY, _config.Layout,
                    _hudViewportWidth, _hudViewportHeight, _hudSafeInsetX, _hudSafeInsetY);
            }
            var hp = HudPolicy.HudLayout(
                0, _config.Scale, _config.OffsetX, _config.OffsetY, _config.Layout,
                _hudViewportWidth, _hudViewportHeight, _hudSafeInsetX, _hudSafeInsetY);
            float dy = (slot + 1) * 22f * _config.Scale;
            return new HudPolicy.BarGeometry
            {
                X = hp.X,
                Y = hp.Y - dy,
                Width = hp.Width,
                Height = 16f * _config.Scale,
                LabelX = hp.LabelX,
                LabelY = hp.LabelY - dy,
                IconX = hp.IconX,
                IconY = hp.IconY - dy
            };
        }

        private void DrawVest(Ped player, HudPolicy.BarGeometry g, long nowMs)
        {
            double armor = 0.0;
            try { armor = Math.Max(0, player.Armor); } catch { }
            double fraction = HudPolicy.Clamp01(armor / 100.0);
            DrawBar("VEST", fraction, armor, g, nowMs,
                false, string.Empty, HudPolicy.BarColor(fraction));
        }

        /// <summary>Live HUD position (for the F10 HUD menu).</summary>
        public float HudOffsetX => _config.OffsetX;

        /// <summary>Live HUD position (for the F10 HUD menu).</summary>
        public float HudOffsetY => _config.OffsetY;

        /// <summary>Live HUD scale (for the F10 HUD menu).</summary>
        public float HudScale => _config.Scale;

        public float HudViewportWidth => _hudViewportWidth;
        public float HudViewportHeight => _hudViewportHeight;
        public float HudSafeInsetX => _hudSafeInsetX;
        public float HudSafeInsetY => _hudSafeInsetY;

        /// <summary>Live fuel-bar switch (for the F10 HUD menu).</summary>
        public bool FuelBarEnabled => _config.FuelBar;

        /// <summary>Moves the HUD live and persists to extinction.ini.</summary>
        public void NudgeHud(float dx, float dy)
        {
            _config.OffsetX = Math.Max(-1260f, Math.Min(1260f, _config.OffsetX + dx));
            _config.OffsetY = Math.Max(-700f, Math.Min(700f, _config.OffsetY + dy));
            PersistHud();
        }

        /// <summary>Changes the HUD scale live and persists (0.5..2.0).</summary>
        public void ChangeHudScale(float delta)
        {
            _config.Scale = Math.Max(0.5f, Math.Min(2f, _config.Scale + delta));
            PersistHud();
        }

        /// <summary>Resets position/scale live and persists.</summary>
        public void ResetHud()
        {
            _config.OffsetX = 0f;
            _config.OffsetY = 0f;
            _config.Scale = 1f;
            PersistHud();
        }

        /// <summary>Toggles the fuel bar live and persists.</summary>
        public void ToggleFuelBar()
        {
            _config.FuelBar = !_config.FuelBar;
            PersistHud();
        }

        private void PersistHud()
        {
            try
            {
                var path = _context.Configuration?.FilePath;
                if (string.IsNullOrEmpty(path) || !System.IO.File.Exists(path)) return;
                string content = System.IO.File.ReadAllText(path);
                var invariant = System.Globalization.CultureInfo.InvariantCulture;
                content = Core.IniFile.SetValue(content, "Hud", "OffsetX", _config.OffsetX.ToString("0.0", invariant));
                content = Core.IniFile.SetValue(content, "Hud", "OffsetY", _config.OffsetY.ToString("0.0", invariant));
                content = Core.IniFile.SetValue(content, "Hud", "Scale", _config.Scale.ToString("0.0", invariant));
                content = Core.IniFile.SetValue(content, "Hud", "FuelBar", _config.FuelBar ? "true" : "false");
                Core.SaveFiles.WriteAtomic(path, content);
            }
            catch (Exception ex) { Logger.Debug("HUD persist failed: {0}", ex.Message); }
        }

        private void RefreshViewport(long nowMs)
        {
            if (_viewportReady && Core.GameClock.ElapsedMs(nowMs, _lastViewportRefreshMs) < 1000) return;
            _lastViewportRefreshMs = nowMs;
            _viewportReady = true;

            try
            {
                float width = GTA.UI.Screen.ScaledWidth;
                float height = GTA.UI.Screen.Height;
                float safeZoneSize = GTA.Native.Function.Call<float>(GTA.Native.Hash.GET_SAFE_ZONE_SIZE);
                var safeInsets = HudPolicy.SafeZoneInsets(width, height, safeZoneSize);
                _hudViewportWidth = width;
                _hudViewportHeight = height;
                _hudSafeInsetX = safeInsets.X;
                _hudSafeInsetY = safeInsets.Y;
            }
            catch (Exception ex)
            {
                if (!_viewportWarningLogged)
                {
                    Logger.Warning("HUD viewport detection failed; using 1280x720 defaults: {0}", ex.Message);
                    _viewportWarningLogged = true;
                }
            }
        }

        /// <summary>
        /// Full-width fuel bar below the icon row, shown only while driving
        /// a fueled vehicle. Replaces the legacy text gauge position.
        /// </summary>
        private void DrawFuelBar(long nowMs)
        {
            if (!_config.FuelBar || _config.Layout != "IconOnlyRight") return;
            if (_fuelManager == null) return;
            double fraction;
            try
            {
                if (!_fuelManager.TryGetPlayerFuel(out fraction)) return;
            }
            catch { return; }
            fraction = HudPolicy.Clamp01(fraction);
            var g = HudPolicy.FuelBarLayout(
                _config.Scale, _config.OffsetX, _config.OffsetY, _config.Layout,
                _hudViewportHeight, _hudSafeInsetX, _hudSafeInsetY);
            if (g.Width <= 0f) return;

            var bg = new ContainerElement(new PointF(g.X, g.Y), new SizeF(g.Width, g.Height), _theme.Slot);
            try { bg.Draw(); } catch { }

            float fillW = HudPolicy.FillWidth(g.Width, fraction);
            if (fillW > 0.001f)
            {
                var fill = new ContainerElement(new PointF(g.X, g.Y), new SizeF(fillW, g.Height),
                    Color.FromArgb(_config.Opacity, HudPolicy.BarColor(fraction)));
                try { fill.Draw(); } catch { }
            }

            if (_config.ShowValues)
            {
                var pctText = $"{(int)Math.Round(fraction * 100)}%";
                float pctScale = 0.22f * _config.Scale;
                var pctPos = new PointF(g.LabelX, g.LabelY);
                try
                {
                    var txt = new TextElement(pctText, pctPos, pctScale, _theme.Text,
                        GTA.UI.Font.ChaletLondon, Alignment.Center, true, true);
                    txt.Draw();
                }
                catch { }
            }
        }

        private void DrawStatusBadge(string iconPath, bool iconLoaded, double fraction, string badgeText, HudPolicy.BarGeometry g, long nowMs, bool isCritical, Color badgeColor)
        {
            fraction = HudPolicy.Clamp01(fraction);

            if (_config.Layout == "IconOnlyRight" && _config.Icons && iconLoaded && !string.IsNullOrEmpty(iconPath))
            {
                float statusSize = Math.Max(8f, g.Width - 5f);
                var iconSize = new SizeF(statusSize * _config.IconScale, statusSize * _config.IconScale);
                var iconPos = new PointF(g.IconX - iconSize.Width / 2f, g.IconY - iconSize.Height / 2f);
                try
                {
                    var icon = new CustomSprite(iconPath, iconSize, iconPos, Color.FromArgb(_config.Opacity, badgeColor));
                    icon.Draw();
                }
                catch { }
            }

            string label = badgeText;
            if (isCritical && !HudPolicy.ShouldBlink(nowMs)) label = string.Empty;
            if (string.IsNullOrEmpty(label)) return;

            float textScale = 0.22f * _config.Scale * _config.IconScale;
            var pos = new PointF(g.LabelX, g.LabelY);
            try
            {
                var txt = new TextElement(label, pos, textScale, badgeColor, GTA.UI.Font.ChaletLondon, Alignment.Center, true, true);
                txt.Draw();
            }
            catch { }
        }

        private void DrawBar(string name, double fraction, double displayValue, HudPolicy.BarGeometry g, long nowMs, bool isCritical, string criticalWord, Color barColor)
        {
            fraction = HudPolicy.Clamp01(fraction);

            // Skip background/fill bars for IconOnlyRight layout
            if (_config.Layout != "IconOnlyRight")
            {
                var bg = new ContainerElement(new PointF(g.X, g.Y), new SizeF(g.Width, g.Height), _theme.Slot);
                try { bg.Draw(); } catch { }

                if (_config.Layout == "VerticalLeft")
                {
                    // Vertical bar: fill from bottom up
                    float fillH = HudPolicy.FillHeight(g.Height, fraction);
                    if (fillH > 0.001f)
                    {
                        float fillY = g.Y + g.Height - fillH;
                        var fill = new ContainerElement(new PointF(g.X, fillY), new SizeF(g.Width, fillH), Color.FromArgb(_config.Opacity, barColor));
                        try { fill.Draw(); } catch { }
                    }
                }
                else
                {
                    // Horizontal bar: fill from left
                    float fillW = HudPolicy.FillWidth(g.Width, fraction);
                    if (fillW > 0.001f)
                    {
                        var fill = new ContainerElement(new PointF(g.X, g.Y), new SizeF(fillW, g.Height), Color.FromArgb(_config.Opacity, barColor));
                        try { fill.Draw(); } catch { }
                    }
                }
            }

            // Draw icon if enabled and loaded
            if (_config.Icons && _iconsLoaded && !string.IsNullOrEmpty(_config.IconMode)
                && !string.Equals(_config.IconMode, "None", StringComparison.OrdinalIgnoreCase))
            {
                var iconPath = GetIconPathForBar(name);
                if (!string.IsNullOrEmpty(iconPath))
                {
                    var iconSize = new SizeF(g.Width * _config.IconScale, g.Height * _config.IconScale);
                    var iconPos = new PointF(g.IconX - iconSize.Width / 2f, g.IconY - iconSize.Height / 2f);

                    Color iconTint;
                    if (_config.IconMode.Equals("DayZ", StringComparison.OrdinalIgnoreCase))
                    {
                        iconTint = Color.FromArgb(_config.Opacity, HudPolicy.IconTint(fraction));
                    }
                    else
                    {
                        iconTint = Color.FromArgb(_config.Opacity, 255, 255, 255);
                    }

                    try
                    {
                        var icon = new CustomSprite(iconPath, iconSize, iconPos, iconTint);
                        icon.Draw();
                    }
                    catch { }
                }

                // Percentage text on/under icon for Percent mode (independent
                // of the PNG: missing icons still show their value, e.g. VEST
                // until vest.png is added).
                if (_config.IconMode.Equals("Percent", StringComparison.OrdinalIgnoreCase))
                {
                    var pctText = $"{(int)Math.Round(fraction * 100)}%";
                    Color pctColor;
                    if (isCritical)
                    {
                        pctColor = MenuTheme.WithOpacity(_theme.Danger, HudPolicy.ShouldBlink(nowMs) ? 255 : 0);
                    }
                    else
                    {
                        pctColor = Color.FromArgb(255, HudPolicy.IconTint(fraction));
                    }
                    float pctScale = 0.22f * _config.Scale * _config.IconScale;
                    var pctPos = new PointF(g.LabelX, g.LabelY);
                    try
                    {
                        var txt = new TextElement(pctText, pctPos, pctScale, pctColor, GTA.UI.Font.ChaletLondon, Alignment.Center, true, true);
                        txt.Draw();
                    }
                    catch { }
                }
            }

            // Text labels for classic layouts and the icon-only text fallback
            if (_config.Layout != "IconOnlyRight" || IsIconOnlyTextFallback)
            {
                string label;
                if (isCritical)
                {
                    label = HudPolicy.ShouldBlink(nowMs) ? criticalWord : string.Empty;
                    if (string.IsNullOrEmpty(label)) return;
                }
                else
                {
                    label = _config.ShowValues ? $"{name} {(int)Math.Round(displayValue)}" : name;
                }

                Color textColor = isCritical ? _theme.Danger : _theme.Text;
                float textScale = 0.27f * _config.Scale;
                var pos = new PointF(g.LabelX, g.LabelY);

                try
                {
                    var txt = new TextElement(label, pos, textScale, textColor, GTA.UI.Font.ChaletLondon, Alignment.Center, true, true);
                    txt.Draw();
                }
                catch { }
            }
        }

        private string GetIconPathForBar(string name)
        {
            if (_bloodIconLoaded && name == "BLOOD") return _bloodIconPath;
            if (name == "VEST") return _vestIconPath;
            return name switch
            {
                "HP" => _hpIconPath,
                "FOOD" => _foodIconPath,
                "WATER" => _waterIconPath,
                "FATIGUE" => _fatigueIconPath,
                _ => null
            };
        }

        public void Shutdown() { }
    }
}
