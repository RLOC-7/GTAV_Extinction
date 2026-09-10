using System;
using System.Collections.Generic;
using System.Drawing;
using Extinction.Core;
using GTA;
using GTA.Native;
using GTA.UI;

namespace Extinction.Debug
{
    public sealed class SystemMenuHud : IGameSystem, IFrequencyTickable
    {
        private readonly GameContext _context;
        private int _cursor;
        private bool _blackout;

        public SystemMenuHud(GameContext context) { _context = context; }

        public TickFrequency TickFrequency => TickFrequency.EveryFrame;

        public bool IsOpen { get; private set; }

        private Logger Logger => _context.Logger;

        public void Initialize()
        {
            Logger.Info("System menu initialized (F10).");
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
            _cursor = Math.Max(0, Math.Min(RowCount() - 1, _cursor + delta));
        }

        public void Select()
        {
            Select(false);
        }

        public void Select(bool shift)
        {
            if (!IsOpen) return;
            int row = _cursor;
            if (row == 0) ToggleInfection();
            else if (row == 1) ToggleBlackout();
            else if (row >= 2 && row <= 6) ToggleVehicleSlot(row - 2, shift);
            else if (row == 7) ShowStatus();
        }

        private int RowCount()
        {
            return 8;
        }

        private void ToggleInfection()
        {
            try
            {
                var infection = _context.Services.Resolve<Zombies.Infection.InfectionManager>();
                if (infection == null) return;
                infection.SetEnabled(!infection.IsEnabled);
                Logger.Info("Global infection {0}.", infection.IsEnabled ? "ON" : "OFF");
                Notification.Show("Infeccao global " + (infection.IsEnabled ? "ON" : "OFF"));
            }
            catch { }
        }

        private void ToggleBlackout()
        {
            _blackout = !_blackout;
            try { Function.Call(Hash.SET_ARTIFICIAL_LIGHTS_STATE, !_blackout); } catch { }
            Logger.Info("Blackout {0}.", _blackout ? "ON" : "OFF");
            Notification.Show("Blackout " + (_blackout ? "ON" : "OFF"));
        }

        private void ToggleVehicleSlot(int index)
        {
            ToggleVehicleSlot(index, false);
        }

        private void ToggleVehicleSlot(int index, bool shift)
        {
            try
            {
                var garage = _context.Services.Resolve<World.VehicleGarage>();
                if (garage == null) return;
                if (garage.SlotLabel(index) == "Vazio")
                {
                    if (garage.SaveSlot(index)) Notification.Show($"Veiculo salvo [{index}]!");
                    else Notification.Show("Sem veiculo perto!");
                }
                else if (shift)
                {
                    if (garage.ClearSlot(index)) Notification.Show($"Slot [{index}] livre!");
                }
                else
                {
                    if (garage.SpawnSlot(index)) Notification.Show($"Veiculo [{index}] chamado!");
                    else Notification.Show("Falhou!");
                }
            }
            catch { }
        }

        private void ShowStatus()
        {
            try
            {
                var player = GamePlayer.TryGetPed();
                var survival = _context.Services.Resolve<Survival.SurvivalManager>();
                var progression = _context.Services.Resolve<Progression.ProgressionManager>();
                var s = survival?.Stats;
                var p = progression?.State;
                _context.Logger.Info("Status: hp={0} H={1:F0} T={2:F0} F={3:F0} B={4:F0} lvl={5} pos={6}.",
                    player != null ? player.Health : -1,
                    s != null ? s.Hunger : -1, s != null ? s.Thirst : -1,
                    s != null ? s.Fatigue : -1, s != null ? s.Blood : -1,
                    p != null ? p.Level : -1,
                    player != null ? player.Position.ToString() : "?");
                Notification.Show("Status no log!");
            }
            catch { }
        }

        public void Tick()
        {
            if (!IsOpen) return;
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists()) { Close(); return; }
            Draw();
        }

        private void Draw()
        {
            bool infectionOn = true;
            string[] slots = { "-", "-", "-", "-", "-" };
            try
            {
                var infection = _context.Services.Resolve<Zombies.Infection.InfectionManager>();
                if (infection != null) infectionOn = infection.IsEnabled;
                var garage = _context.Services.Resolve<World.VehicleGarage>();
                if (garage != null)
                {
                    for (int i = 0; i < 5; i++) slots[i] = garage.SlotLabel(i);
                }
            }
            catch { }
            string[] rows =
            {
                "Infeccao global: " + (infectionOn ? "ON" : "OFF"),
                "Blackout: " + (_blackout ? "ON" : "OFF"),
                "Slot 0: " + slots[0],
                "Slot 1: " + slots[1],
                "Slot 2: " + slots[2],
                "Slot 3: " + slots[3],
                "Slot 4: " + slots[4],
                "Status (log)"
            };
            float x = 340f;
            float y = 140f;
            float w = 300f;
            float lineH = 24f;
            string statusLine = StatusLine();
            float h = lineH * (rows.Length + 3) + 12f;
            try
            {
                var bg = new ContainerElement(new PointF(x, y), new SizeF(w, h), Color.FromArgb(150, 0, 0, 0));
                bg.Draw();
            }
            catch { }
            DrawLine("SISTEMA (F10 fecha)", x + w / 2f, y + 8f, 0.28f, Color.FromArgb(255, 240, 240, 240));
            for (int i = 0; i < rows.Length; i++)
            {
                bool selected = i == _cursor;
                DrawLine((selected ? "> " : "  ") + rows[i], x + 12f, y + 8f + lineH * (i + 1), 0.24f,
                    selected ? Color.FromArgb(255, 255, 220, 100) : Color.FromArgb(255, 240, 240, 240), Alignment.Left);
            }
            DrawLine(statusLine, x + w / 2f, y + 8f + lineH * (rows.Length + 1), 0.2f, Color.FromArgb(255, 180, 180, 180));
        }

        private string StatusLine()
        {
            try
            {
                var player = GamePlayer.TryGetPed();
                var survival = _context.Services.Resolve<Survival.SurvivalManager>();
                var progression = _context.Services.Resolve<Progression.ProgressionManager>();
                var s = survival?.Stats;
                var p = progression?.State;
                return $"HP:{(player != null ? player.Health : 0)} H:{s?.Hunger ?? 0:F0} T:{s?.Thirst ?? 0:F0} Nv:{p?.Level ?? 1}";
            }
            catch { return string.Empty; }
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

        public void Shutdown() { }
    }
}
