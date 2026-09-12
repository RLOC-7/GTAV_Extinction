using System;
using System.Drawing;
using Extinction.Core;
using GTA.UI;

namespace Extinction.UI
{
    public sealed class NotifyHud : IGameSystem, IFrequencyTickable
    {
        private readonly GameContext _context;
        private MenuTheme _theme = MenuTheme.Default();
        private bool _enabled = true;

        public NotifyHud(GameContext context) { _context = context; }

        public TickFrequency TickFrequency => TickFrequency.EveryFrame;

        private Logger Logger => _context.Logger;

        public void Initialize()
        {
            var cfg = _context.Configuration;
            _theme = MenuTheme.FromConfig(cfg);
            _enabled = cfg.GetBool("Notify", "Enabled", true);
            Notify.Configure(cfg.GetInt("Notify", "DurationMs", 4000), cfg.GetInt("Notify", "Max", 5));
            Logger.Info("Notify HUD initialized (enabled={0}).", _enabled);
        }

        public void Tick()
        {
            if (!_enabled) return;
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists()) return;
            long nowMs = Environment.TickCount;
            var items = Notify.Queue.Visible(nowMs);
            if (items.Count == 0) return;
            float s = _theme.Scale;
            float lineH = 30f * s;
            float w = 380f * s;
            float x = 20f * s;
            float y = 20f * s;
            for (int i = 0; i < items.Count; i++)
            {
                DrawToast(items[i].Text, x, y + lineH * i, w, lineH, s);
            }
        }

        private void DrawToast(string text, float x, float y, float w, float h, float s)
        {
            try
            {
                new ContainerElement(new PointF(x, y), new SizeF(w, h), _theme.Background).Draw();
            }
            catch { }
            try
            {
                new ContainerElement(new PointF(x, y), new SizeF(4f * s, h), _theme.Accent).Draw();
            }
            catch { }
            try
            {
                new TextElement(text, new PointF(x + 12f * s, y + 6f * s), 0.26f * s,
                    _theme.Text, GTA.UI.Font.ChaletLondon, Alignment.Left, false, true).Draw();
            }
            catch { }
        }

        public void Shutdown()
        {
            Notify.Queue.Clear();
        }
    }
}
