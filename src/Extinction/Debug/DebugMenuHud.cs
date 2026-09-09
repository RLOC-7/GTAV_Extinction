using System;
using System.Collections.Generic;
using System.Drawing;
using Extinction.Core;
using GTA;
using GTA.UI;

namespace Extinction.Debug
{
    public sealed class DebugMenuHud : IGameSystem, IFrequencyTickable
    {
        private readonly GameContext _context;
        private readonly DebugManager _debugManager;
        private readonly List<MenuTab> _tabs = new List<MenuTab>();
        private int _tab;
        private int _cursor;

        public DebugMenuHud(GameContext context, DebugManager debugManager)
        {
            _context = context;
            _debugManager = debugManager;
        }

        public TickFrequency TickFrequency => TickFrequency.EveryFrame;

        public bool IsOpen { get; private set; }

        private Logger Logger => _context.Logger;

        public void Initialize()
        {
            _tabs.Add(new MenuTab("Zumbis", new List<MenuItem>
            {
                new MenuItem("Spawn 5 zumbis", () => _debugManager.SpawnZombies(5)),
                new MenuItem("Spawn 20 zumbis", () => _debugManager.SpawnZombies(20)),
                new MenuItem("Spawn horda", () => _debugManager.SpawnHorde()),
                new MenuItem("Limpar zumbis", () => _debugManager.ClearAllZombies()),
                new MenuItem("Contar (log)", () => _debugManager.LogZombies())
            }));
            RebuildEventsTab();
            _tabs.Add(new MenuTab("Player", new List<MenuItem>
            {
                new MenuItem("Curar tudo", () => _debugManager.CheatHeal()),
                new MenuItem("Curar status", () => _debugManager.CheatCure()),
                new MenuItem("Comer", () => _debugManager.CheatEat()),
                new MenuItem("Beber", () => _debugManager.CheatDrink()),
                new MenuItem("+1000 XP", () => _debugManager.CheatXp(1000)),
                new MenuItem("Debug: ON/OFF", () => _debugManager.ToggleDebug()),
                new MenuItem("Overlay: ON/OFF", () => _debugManager.ToggleOverlay())
            }));
            _tabs.Add(new MenuTab("Itens", new List<MenuItem>
            {
                new MenuItem("Bandage x5", () => _debugManager.GiveItem("Bandage", 5)),
                new MenuItem("Antibiotic x3", () => _debugManager.GiveItem("Antibiotic", 3)),
                new MenuItem("Medkit x2", () => _debugManager.GiveItem("Medkit", 2)),
                new MenuItem("Morphine x2", () => _debugManager.GiveItem("Morphine", 2)),
                new MenuItem("Soro x2", () => _debugManager.GiveItem("SalineBag", 2)),
                new MenuItem("Sulfato x3", () => _debugManager.GiveItem("IronTablets", 3)),
                new MenuItem("Comida x5", () => _debugManager.GiveItem("CannedFood", 5)),
                new MenuItem("Agua x5", () => _debugManager.GiveItem("WaterBottle", 5)),
                new MenuItem("Ouro x20", () => _debugManager.GiveItem("Gold", 20)),
                new MenuItem("Tecido x10", () => _debugManager.GiveItem("Cloth", 10)),
                new MenuItem("Sucata x10", () => _debugManager.GiveItem("Scrap", 10)),
                new MenuItem("Metal x5", () => _debugManager.GiveItem("Metal", 5)),
                new MenuItem("Tabua x10", () => _debugManager.GiveItem("Plank", 10)),
                new MenuItem("Areia x10", () => _debugManager.GiveItem("Sand", 10)),
                new MenuItem("Pedra x10", () => _debugManager.GiveItem("Stone", 10)),
                new MenuItem("Cimento x5", () => _debugManager.GiveItem("Cement", 5)),
                new MenuItem("Corda x5", () => _debugManager.GiveItem("Rope", 5)),
                new MenuItem("Lona x5", () => _debugManager.GiveItem("Canvas", 5)),
                new MenuItem("Fita x5", () => _debugManager.GiveItem("DuctTape", 5)),
                new MenuItem("Cloro x3", () => _debugManager.GiveItem("Chlorine", 3)),
                new MenuItem("Kit reparo x3", () => _debugManager.GiveItem("RepairKit", 3)),
                new MenuItem("Mochila x1", () => _debugManager.GiveItem("Backpack", 1)),
                new MenuItem("Colete x1", () => _debugManager.GiveItem("Vest", 1)),
                new MenuItem("Silenciador x1", () => _debugManager.GiveItem("Suppressor", 1)),
                new MenuItem("Tenda x1", () => _debugManager.GiveItem("Tent", 1))
            }));
            _tabs.Add(new MenuTab("Mundo", new List<MenuItem>
            {
                new MenuItem("Noise burst", () => _debugManager.BurstNoise()),
                new MenuItem("Zona atual (log)", () => _debugManager.LogZone()),
                new MenuItem("Status (log)", () => _debugManager.LogStatus())
            }));
            Logger.Info("Debug menu initialized ({0} tabs).", _tabs.Count);
        }

        public void Toggle()
        {
            IsOpen = !IsOpen;
            _tab = 0;
            _cursor = 0;
            if (IsOpen) RebuildEventsTab();
        }

        private void RebuildEventsTab()
        {
            var statuses = _debugManager.EventStatuses();
            var items = new List<MenuItem>();
            string[] names = { "SupplyDrop", "Outbreak", "Convoy", "Helicopter", "Looters", "Rescue" };
            string[] labels = { "Supply drop", "Surto", "Comboio", "Helicoptero", "Saqueadores", "Resgate" };
            for (int i = 0; i < names.Length; i++)
            {
                string id = names[i];
                string suffix = string.Empty;
                foreach (var s in statuses)
                {
                    if (s.Type.ToString() == id)
                    {
                        if (!s.Enabled) suffix = " [OFF]";
                        else if (s.ActiveCount > 0) suffix = $" (ativo {s.ActiveCount})";
                        else if (s.CooldownLeftMs > 0) suffix = $" ({s.CooldownLeftMs / 1000}s)";
                        break;
                    }
                }
                items.Add(new MenuItem(labels[i] + suffix, () => _debugManager.FireEvent(id)));
            }
            for (int i = 0; i < _tabs.Count; i++)
            {
                if (_tabs[i].Name == "Eventos") { _tabs[i] = new MenuTab("Eventos", items); return; }
            }
            _tabs.Insert(1, new MenuTab("Eventos", items));
        }

        public void Close()
        {
            IsOpen = false;
        }

        public void MoveCursor(int delta)
        {
            if (!IsOpen || _tabs.Count == 0) return;
            var items = _tabs[_tab].Items;
            if (items.Count == 0) return;
            _cursor = Math.Max(0, Math.Min(items.Count - 1, _cursor + delta));
        }

        public void ChangeTab(int delta)
        {
            if (!IsOpen || _tabs.Count == 0) return;
            _tab = (_tab + delta + _tabs.Count) % _tabs.Count;
            _cursor = 0;
        }

        public void Activate()
        {
            if (!IsOpen || _tabs.Count == 0) return;
            var items = _tabs[_tab].Items;
            if (_cursor < 0 || _cursor >= items.Count) return;
            try { items[_cursor].Action(); } catch { }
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
            float x = 340f;
            float y = 140f;
            float w = 300f;
            float lineH = 24f;
            var items = _tabs[_tab].Items;
            float h = lineH * (items.Count + 3) + 12f;

            try
            {
                var bg = new ContainerElement(new PointF(x, y), new SizeF(w, h), Color.FromArgb(150, 0, 0, 0));
                bg.Draw();
            }
            catch { }

            string tabs = string.Empty;
            for (int i = 0; i < _tabs.Count; i++)
            {
                tabs += (i == _tab ? "[" + _tabs[i].Name + "] " : _tabs[i].Name + " ");
            }
            DrawLine("ADMIN", x + w / 2f, y + 8f, 0.3f, Color.FromArgb(255, 255, 220, 100));
            DrawLine(tabs.Trim(), x + w / 2f, y + 8f + lineH, 0.2f, Color.FromArgb(255, 180, 180, 180));

            for (int i = 0; i < items.Count; i++)
            {
                bool selected = i == _cursor;
                DrawLine((selected ? "> " : "  ") + items[i].Label, x + 12f, y + 8f + lineH * (i + 2), 0.24f,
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

        public void Shutdown() { }

        private sealed class MenuTab
        {
            public string Name;
            public List<MenuItem> Items;

            public MenuTab(string name, List<MenuItem> items)
            {
                Name = name;
                Items = items;
            }
        }

        private sealed class MenuItem
        {
            public string Label;
            public Action Action;

            public MenuItem(string label, Action action)
            {
                Label = label;
                Action = action;
            }
        }
    }
}
