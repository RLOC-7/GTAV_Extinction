using System;
using System.Collections.Generic;
using System.Drawing;
using Extinction.Core;
using Extinction.UI;
using GTA;
using GTA.UI;

namespace Extinction.Progression
{
    public sealed class ProgressionHud : IGameSystem, IFrequencyTickable
    {
        private readonly GameContext _context;
        private MenuTheme _theme = MenuTheme.Default();
        private ProgressionManager _progressionManager;
        private int _maxRank;
        private float _hudScale = 1f;
        private float _hudOffsetX;
        private float _hudOffsetY;
        private string _hudLayout = "IconOnlyRight";
        private Survival.SurvivalHud _survivalHud;
        private float _hudViewportWidth = 1280f;
        private float _hudViewportHeight = 720f;
        private float _hudSafeInsetX;
        private float _hudSafeInsetY;

        public ProgressionHud(GameContext context) { _context = context; }

        public TickFrequency TickFrequency => TickFrequency.EveryFrame;

        private Logger Logger => _context.Logger;

        public void Initialize()
        {
            _theme = MenuTheme.FromConfig(_context.Configuration);
            RefreshHudTransform();
            Logger.Info("Progression HUD initialized.");
        }

        /// <summary>
        /// Re-reads the shared [Hud] transform every tick so the rank badge
        /// follows F10 moves/scale live (SurvivalHud persists them).
        /// </summary>
        private void RefreshHudTransform()
        {
            try
            {
                var cfg = _context.Configuration;
                if (cfg == null) return;
                _hudScale = Math.Max(0.5f, Math.Min(2f, (float)cfg.GetDouble("Hud", "Scale", 1.0)));
                _hudOffsetX = (float)cfg.GetDouble("Hud", "OffsetX", 0.0);
                _hudOffsetY = (float)cfg.GetDouble("Hud", "OffsetY", 0.0);
                var layout = cfg.GetString("Hud", "Layout", "IconOnlyRight");
                if (!string.IsNullOrEmpty(layout)) _hudLayout = layout;

                if (_survivalHud == null)
                {
                    _survivalHud = _context.Services.Resolve<Survival.SurvivalHud>();
                }
                if (_survivalHud != null)
                {
                    _hudViewportWidth = _survivalHud.HudViewportWidth;
                    _hudViewportHeight = _survivalHud.HudViewportHeight;
                    _hudSafeInsetX = _survivalHud.HudSafeInsetX;
                    _hudSafeInsetY = _survivalHud.HudSafeInsetY;
                }
            }
            catch { }
        }

        public void Tick()
        {
            RefreshHudTransform();
            var progression = Progression();
            if (progression == null) return;
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) return;
            DrawRankBar(progression);
        }

        private void DrawRankBar(ProgressionManager progression)
        {
            var state = progression.State;
            string iconPath = RankIconPath(state.Level);
            var hp = Survival.HudPolicy.HudLayout(
                0, _hudScale, _hudOffsetX, _hudOffsetY, _hudLayout,
                _hudViewportWidth, _hudViewportHeight, _hudSafeInsetX, _hudSafeInsetY);
            float size = 16f * _hudScale;
            float gap = 6f * _hudScale;
            float x = hp.X - size - gap;
            float y = hp.IconY - size / 2f;
            try
            {
                if (!string.IsNullOrEmpty(iconPath))
                {
                    var icon = new CustomSprite(iconPath, new SizeF(size, size), new PointF(x, y), MenuTheme.WithOpacity(_theme.Text, 220));
                    icon.Draw();
                }
                string label = $"Nv {state.Level}" + (state.FreePoints > 0 ? $" (+{state.FreePoints} U)" : string.Empty);
                var labelColor = state.FreePoints > 0 ? _theme.Accent : _theme.Muted;
                var txt = new TextElement(label, new PointF(x + size / 2f, y + size), 0.2f * _hudScale, labelColor, GTA.UI.Font.ChaletLondon, Alignment.Center, true, true);
                txt.Draw();
            }
            catch { }
        }

        private string _rankBasePath;
        private bool _rankPathResolved;
        private int _cachedIconLevel = -1;
        private string _cachedIconPath;

        private string RankIconPath(int level)
        {
            try
            {
                if (!_rankPathResolved)
                {
                    _rankPathResolved = true;
                    _rankBasePath = RankAssetsPath();
                    if (!string.IsNullOrEmpty(_rankBasePath))
                    {
                        for (int i = 102; i >= 1; i--)
                        {
                            if (System.IO.File.Exists(System.IO.Path.Combine(_rankBasePath, "rank_" + i + ".png")))
                            {
                                _maxRank = i;
                                break;
                            }
                        }
                    }
                }
                if (string.IsNullOrEmpty(_rankBasePath)) return null;
                if (level == _cachedIconLevel) return _cachedIconPath;
                _cachedIconLevel = level;
                int rank = Math.Max(1, Math.Min(_maxRank > 0 ? _maxRank : level, level));
                string candidate = System.IO.Path.Combine(_rankBasePath, "rank_" + rank + ".png");
                _cachedIconPath = System.IO.File.Exists(candidate) ? candidate : null;
                return _cachedIconPath;
            }
            catch { return null; }
        }

        private string RankAssetsPath()
        {
            try
            {
                var cfgPath = _context.Configuration?.FilePath;
                if (!string.IsNullOrEmpty(cfgPath))
                {
                    var scriptsDir = System.IO.Path.GetDirectoryName(System.IO.Path.GetDirectoryName(cfgPath));
                    if (!string.IsNullOrEmpty(scriptsDir))
                    {
                        var deployed = System.IO.Path.Combine(scriptsDir, "assets", "ranks");
                        if (System.IO.Directory.Exists(deployed)) return deployed;
                    }
                }
                var local = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "ranks");
                if (System.IO.Directory.Exists(local)) return local;
            }
            catch { }
            return null;
        }

        private ProgressionManager Progression()
        {
            try
            {
                if (_progressionManager == null) _progressionManager = _context.Services.Resolve<ProgressionManager>();
                return _progressionManager;
            }
            catch { return null; }
        }

        public void Shutdown() { }
    }
}
