using System;
using System.Collections.Generic;
using System.Drawing;
using Extinction.Core;
using GTA;
using GTA.UI;

namespace Extinction.Progression
{
    public sealed class ProgressionHud : IGameSystem, IFrequencyTickable
    {
        private readonly GameContext _context;
        private ProgressionManager _progressionManager;
        private int _cursor;
        private int _maxRank;
        private bool _maxRankScanned;
        private float _hudScale = 1f;
        private float _hudOffsetX;
        private float _hudOffsetY;
        private string _hudLayout = "IconOnlyRight";

        public ProgressionHud(GameContext context) { _context = context; }

        public TickFrequency TickFrequency => TickFrequency.EveryFrame;

        public bool IsOpen { get; private set; }

        private Logger Logger => _context.Logger;

        public void Initialize()
        {
            var cfg = _context.Configuration;
            _hudScale = Math.Max(0.5f, Math.Min(2f, (float)cfg.GetDouble("Hud", "Scale", 1.0)));
            _hudOffsetX = (float)cfg.GetDouble("Hud", "OffsetX", 0.0);
            _hudOffsetY = (float)cfg.GetDouble("Hud", "OffsetY", 0.0);
            _hudLayout = cfg.GetString("Hud", "Layout", "IconOnlyRight");
            Logger.Info("Progression HUD initialized.");
        }

        public void Toggle()
        {
            IsOpen = !IsOpen;
            _cursor = 0;
        }

        public void Close()
        {
            IsOpen = false;
        }

        public void MoveCursor(int delta)
        {
            if (!IsOpen) return;
            _cursor = Math.Max(0, Math.Min(5, _cursor + delta));
        }

        public void SpendSelected()
        {
            if (!IsOpen) return;
            var progression = Progression();
            if (progression == null) return;
            if (progression.SpendSkillPoint((SkillId)_cursor))
            {
                Logger.Info("Skill point spent on {0}.", (SkillId)_cursor);
                Notification.Show($"{(SkillId)_cursor} +1!");
            }
        }

        public void Tick()
        {
            var progression = Progression();
            if (progression == null) return;
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead)
            {
                if (IsOpen) Close();
                return;
            }
            DrawRankBar(progression);
            if (IsOpen) DrawSkillPanel(progression);
        }

        private void DrawRankBar(ProgressionManager progression)
        {
            var state = progression.State;
            string iconPath = RankIconPath(state.Level);
            var hp = Survival.HudPolicy.HudLayout(0, _hudScale, _hudOffsetX, _hudOffsetY, _hudLayout);
            float size = 16f * _hudScale;
            float gap = 6f * _hudScale;
            float x = hp.X - size - gap;
            float y = hp.IconY - size / 2f;
            try
            {
                if (!string.IsNullOrEmpty(iconPath))
                {
                    var icon = new CustomSprite(iconPath, new SizeF(size, size), new PointF(x, y), Color.FromArgb(220, 255, 255, 255));
                    icon.Draw();
                }
                string label = $"Nv {state.Level}" + (state.FreePoints > 0 ? $" (+{state.FreePoints} U)" : string.Empty);
                var txt = new TextElement(label, new PointF(x + size / 2f, y + size), 0.2f * _hudScale, Color.FromArgb(255, 240, 240, 240), GTA.UI.Font.ChaletLondon, Alignment.Center, true, true);
                txt.Draw();
            }
            catch { }
        }

        private void DrawSkillPanel(ProgressionManager progression)
        {
            var state = progression.State;
            var config = progression.Config;
            float x = 20f;
            float y = 180f;
            float w = 260f;
            float lineH = 24f;
            float h = lineH * 9 + 12f;
            try
            {
                var bg = new ContainerElement(new PointF(x, y), new SizeF(w, h), Color.FromArgb(150, 0, 0, 0));
                bg.Draw();
            }
            catch { }
            DrawLine($"SKILLS ({state.FreePoints} pts - Enter +1)", x + w / 2f, y + 8f, 0.26f, Color.FromArgb(255, 240, 240, 240));
            for (int i = 0; i < 6; i++)
            {
                var skill = (SkillId)i;
                state.Skills.TryGetValue(skill.ToString(), out var pts);
                bool selected = i == _cursor;
                bool maxed = pts >= config.SkillMax;
                string line = (selected ? "> " : "  ") + $"{skill} {pts}/{config.SkillMax} (+{pts * config.SkillStep:P0})" + (maxed ? " MAX" : string.Empty);
                DrawLine(line, x + 12f, y + 8f + lineH * (i + 1), 0.24f,
                    selected ? Color.FromArgb(255, 255, 220, 100) : Color.FromArgb(255, 240, 240, 240), Alignment.Left);
            }
        }

        private static void DrawLine(string text, float x, float topY, float textScale, Color color, Alignment align = Alignment.Center)
        {
            try
            {
                var txt = new TextElement(text, new PointF(x, topY), textScale, color, GTA.UI.Font.ChaletLondon, align, false, true);
                txt.Draw();
            }
            catch { }
        }

        private string RankIconPath(int level)
        {
            try
            {
                var basePath = RankAssetsPath();
                if (string.IsNullOrEmpty(basePath)) return null;
                if (!_maxRankScanned)
                {
                    _maxRankScanned = true;
                    for (int i = 30; i >= 1; i--)
                    {
                        if (System.IO.File.Exists(System.IO.Path.Combine(basePath, "rank_" + i + ".png")))
                        {
                            _maxRank = i;
                            break;
                        }
                    }
                }
                int rank = Math.Max(1, Math.Min(_maxRank > 0 ? _maxRank : level, level));
                string candidate = System.IO.Path.Combine(basePath, "rank_" + rank + ".png");
                return System.IO.File.Exists(candidate) ? candidate : null;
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
