using System;
using System.Collections.Generic;
using System.Drawing;
using Extinction.Core;
using Extinction.Loot;
using Extinction.Survival;
using GTA;
using GTA.Native;
using GTA.UI;

namespace Extinction.Shelter
{
    public sealed class ShelterHud : IGameSystem, IFrequencyTickable
    {
        private enum PanelMode
        {
            Main = 0,
            Chest = 1,
            Workbench = 2
        }

        private readonly GameContext _context;
        private ShelterManager _shelterManager;
        private SurvivalManager _survivalManager;
        private PanelMode _mode = PanelMode.Main;
        private int _cursor;
        private readonly List<ChestRow> _chestRows = new List<ChestRow>();
        private readonly List<ChestRow> _stashRows = new List<ChestRow>();
        private readonly ChestView _chestView = new ChestView();
        private readonly InventoryView _wbView = new InventoryView { PageSize = 6 };

        public void CycleChestQty()
        {
            if (!IsOpen || _mode != PanelMode.Chest) return;
            _chestView.CycleQty();
        }

        public void SwitchChestFocus()
        {
            if (!IsOpen || _mode != PanelMode.Chest) return;
            RefreshChest();
            _chestView.SwitchFocus();
        }

        public void PageLeftRight(int delta)
        {
            if (!IsOpen) return;
            if (_mode == PanelMode.Chest) SwitchChestFocus();
            else ChangePage(delta);
        }

        public ShelterHud(GameContext context) { _context = context; }

        public TickFrequency TickFrequency => TickFrequency.EveryFrame;

        public bool IsOpen { get; private set; }

        private Logger Logger => _context.Logger;

        public void Initialize()
        {
            Logger.Info("Shelter HUD initialized.");
        }

        public void Open()
        {
            IsOpen = true;
            _mode = PanelMode.Main;
            _cursor = 0;
        }

        public void OpenWorkbench()
        {
            IsOpen = true;
            _mode = PanelMode.Workbench;
            _cursor = 0;
            _wbView.Reset();
        }

        public void Close()
        {
            IsOpen = false;
        }

        public void MoveCursor(int delta)
        {
            if (!IsOpen) return;
            var shelter = Shelter();
            if (_mode == PanelMode.Workbench && shelter != null)
            {
                _wbView.MoveCursor(delta, shelter.Recipes.Count);
                return;
            }
            if (_mode == PanelMode.Chest)
            {
                RefreshChest();
                _chestView.Move(delta, _chestRows.Count, _stashRows.Count);
                return;
            }
            int count = RowCount();
            if (count <= 0) return;
            _cursor = Math.Max(0, Math.Min(count - 1, _cursor + delta));
        }

        public void ChangePage(int delta)
        {
            if (!IsOpen || _mode != PanelMode.Workbench) return;
            var shelter = Shelter();
            if (shelter == null) return;
            if (delta > 0) _wbView.NextPage(shelter.Recipes.Count);
            else _wbView.PrevPage(shelter.Recipes.Count);
        }

        public void Select()
        {
            if (!IsOpen) return;
            var shelter = Shelter();
            if (shelter == null || !shelter.HasShelter) { Close(); return; }
            if (_mode == PanelMode.Main)
            {
                switch (_cursor)
                {
                    case 0: shelter.Sleep(); break;
                    case 1: _mode = PanelMode.Chest; _cursor = 0; _chestView.Reset(); break;
                    case 2: _mode = PanelMode.Workbench; _cursor = 0; _wbView.Reset(); break;
                    case 3: shelter.Upgrade(); break;
                    case 4: if (shelter.PickupTent()) Close(); break;
                }
                return;
            }
            if (_mode == PanelMode.Chest)
            {
                RefreshChest();
                int qty = _chestView.Quantity;
                if (_chestView.RightFocus)
                {
                    if (_chestView.RightCursor < 0 || _chestView.RightCursor >= _stashRows.Count) return;
                    shelter.Withdraw(_stashRows[_chestView.RightCursor].Id, qty);
                }
                else
                {
                    if (_chestView.LeftCursor < 0 || _chestView.LeftCursor >= _chestRows.Count) return;
                    shelter.Deposit(_chestRows[_chestView.LeftCursor].Id, qty);
                }
                RefreshChest();
                return;
            }
            if (_mode == PanelMode.Workbench)
            {
                int index = _wbView.SelectedIndex(shelter.Recipes.Count);
                if (index < 0) return;
                shelter.Craft(shelter.Recipes[index].Name);
            }
        }

        private long _lastGhostMs;

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        private static bool IsDown(System.Windows.Forms.Keys key)
        {
            try { return (GetAsyncKeyState((int)key) & 0x8000) != 0; }
            catch { return false; }
        }

        public void Tick()
        {
            var shelter = Shelter();
            if (shelter != null && shelter.IsPlacing)
            {
                PollPlacement(shelter);
                DrawPlacementHint();
                return;
            }
            if (!IsOpen) return;
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) { Close(); return; }
            try { if (player.IsInVehicle()) { Close(); return; } } catch { }
            Draw();
        }

        private void PollPlacement(ShelterManager shelter)
        {
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists()) return;
            long nowMs = Environment.TickCount;
            float dt = _lastGhostMs <= 0 ? 0.016f : Math.Min(0.1f, (nowMs - _lastGhostMs) / 1000f);
            _lastGhostMs = nowMs;

            shelter.RestorePlacedWeapon(player);
            try
            {
                Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, (int)GTA.Control.WeaponWheelNext, true);
                Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, (int)GTA.Control.WeaponWheelPrev, true);
            }
            catch { }
            shelter.UpdateAimGhost(player, ToPlayerPos(player));

            bool fine = IsDown(System.Windows.Forms.Keys.ShiftKey);
            float moveSpeed = fine ? 0.2f : 1.0f;
            float rotSpeed = fine ? 10f : 45f;

            float dx = 0f;
            float dy = 0f;
            float dz = 0f;
            float rot = 0f;
            try
            {
                var fwd = player.ForwardVector;
                var right = player.RightVector;
                float step = moveSpeed * dt;
                if (IsDown(System.Windows.Forms.Keys.Up)) { dx += fwd.X * step; dy += fwd.Y * step; }
                if (IsDown(System.Windows.Forms.Keys.Down)) { dx -= fwd.X * step; dy -= fwd.Y * step; }
                if (IsDown(System.Windows.Forms.Keys.Left)) { dx -= right.X * step; dy -= right.Y * step; }
                if (IsDown(System.Windows.Forms.Keys.Right)) { dx += right.X * step; dy += right.Y * step; }
                if (IsDown(System.Windows.Forms.Keys.PageUp)) dz += (fine ? 0.2f : 1.0f) * dt;
                if (IsDown(System.Windows.Forms.Keys.PageDown)) dz -= (fine ? 0.2f : 1.0f) * dt;
                if (IsDown(System.Windows.Forms.Keys.Z)) rot -= rotSpeed * dt;
                if (IsDown(System.Windows.Forms.Keys.X)) rot += rotSpeed * dt;
                if (IsWheel(GTA.Control.WeaponWheelNext)) rot += fine ? 5f : 15f;
                if (IsWheel(GTA.Control.WeaponWheelPrev)) rot -= fine ? 5f : 15f;
            }
            catch { }
            if (dx != 0f || dy != 0f || rot != 0f) shelter.UpdateGhost(dx, dy, rot);
            if (dz != 0f) shelter.UpdateGhostHeight(dz);
        }

        private static bool IsWheel(GTA.Control control)
        {
            try { return Function.Call<bool>(Hash.IS_CONTROL_JUST_PRESSED, 0, (int)control); }
            catch { return false; }
        }

        private static WorldPosition ToPlayerPos(Ped player)
        {
            var p = player.Position;
            return new WorldPosition(p.X, p.Y, p.Z);
        }

        private void DrawPlacementHint()
        {
            var shelter = Shelter();
            string anchor = shelter != null && shelter.AimFollow ? "MIRA LIVRE" : "ANCORADO";
            DrawLine($"[{anchor}] Mira posiciona | Scroll gira | PgUp/PgDn altura | R ancora | Enter confirma | E recolhe | Backspace cancela",
                640f, 600f, 0.28f, Color.FromArgb(255, 240, 240, 240));
        }

        private int RowCount()
        {
            var shelter = Shelter();
            if (shelter == null) return 0;
            if (_mode == PanelMode.Main) return 5;
            if (_mode == PanelMode.Chest) { RefreshChest(); return Math.Max(1, Math.Max(_chestRows.Count, _stashRows.Count)) + 1; }
            _wbView.Clamp(shelter.Recipes.Count);
            return Math.Max(1, Math.Min(6, shelter.Recipes.Count - _wbView.Page * 6)) + 1;
        }

        private void RefreshChest()
        {
            _chestRows.Clear();
            _stashRows.Clear();
            var shelter = Shelter();
            var survival = Survival();
            if (shelter == null || survival == null) return;
            var inv = new List<KeyValuePair<string, int>>(survival.Inventory.Counts);
            inv.Sort((a, b) => string.Compare(a.Key, b.Key, StringComparison.OrdinalIgnoreCase));
            foreach (var kv in inv) _chestRows.Add(new ChestRow { Id = kv.Key, Count = kv.Value, FromStorage = false });
            var stored = new List<KeyValuePair<string, int>>(shelter.Storage);
            stored.Sort((a, b) => string.Compare(a.Key, b.Key, StringComparison.OrdinalIgnoreCase));
            foreach (var kv in stored) _stashRows.Add(new ChestRow { Id = kv.Key, Count = kv.Value, FromStorage = true });
            _chestView.Clamp(_chestRows.Count, _stashRows.Count);
        }

        private void Draw()
        {
            var shelter = Shelter();
            if (shelter == null || (!shelter.HasShelter && _mode != PanelMode.Workbench)) { Close(); return; }
            bool chestMode = _mode == PanelMode.Chest;
            float w = chestMode ? 340f : 260f;
            float x = 1260f - w;
            float y = 180f;
            float lineH = 24f;
            int rows = RowCount();
            float h = lineH * (rows + (chestMode ? 4 : 3)) + 12f;

            try
            {
                var bg = new ContainerElement(new PointF(x, y), new SizeF(w, h), Color.FromArgb(150, 0, 0, 0));
                bg.Draw();
            }
            catch { }

            string title = _mode == PanelMode.Main ? $"ABRIGO nv.{shelter.Level} (I fecha)"
                : _mode == PanelMode.Chest ? "BAU" : "BANCADA (Enter fabrica)";
            DrawLine(title, x + w / 2f, y + 8f, 0.28f, Color.FromArgb(255, 240, 240, 240));
            if (_mode == PanelMode.Chest)
            {
                DrawLine("MOCHILA            BAU", x + w / 2f, y + 8f + lineH, 0.2f, Color.FromArgb(255, 200, 200, 200));
                DrawLine($"Qtd: {_chestView.QuantityLabel} (Q) | Enter transfere | Backspace volta", x + w / 2f, y + 8f + lineH * 2, 0.2f, Color.FromArgb(255, 180, 180, 180));
            }
            else
            {
                DrawLine("Voltar: Backspace", x + w / 2f, y + 8f + lineH, 0.2f, Color.FromArgb(255, 180, 180, 180));
            }

            if (_mode == PanelMode.Main)
            {
                string[] options = { "Dormir (cura total)", "Bau", "Bancada", shelter.Level >= shelter.MaxLevel ? "Nivel maximo" : "Melhorar abrigo", "Recolher tenda" };
                for (int i = 0; i < options.Length; i++)
                {
                    bool selected = i == _cursor;
                    DrawLine((selected ? "> " : "  ") + options[i], x + 12f, y + 8f + lineH * (i + 2), 0.26f,
                        selected ? Color.FromArgb(255, 255, 220, 100) : Color.FromArgb(255, 240, 240, 240), Alignment.Left);
                }
                return;
            }

            if (_mode == PanelMode.Chest)
            {
                DrawLine($"TU x{_chestRows.Count} | BAU x{_stashRows.Count} | Qtd: {_chestView.QuantityLabel} (Q troca)", x + w / 2f, y + 8f + lineH, 0.2f, Color.FromArgb(255, 180, 180, 180));
                int both = Math.Max(_chestRows.Count, _stashRows.Count);
                if (both == 0)
                {
                    DrawLine("Vazio", x + w / 2f, y + 8f + lineH * 3, 0.24f, Color.FromArgb(255, 180, 180, 180));
                    return;
                }
                float midX = x + w / 2f;
                for (int i = 0; i < both; i++)
                {
                    if (i < _chestRows.Count)
                    {
                        var row = _chestRows[i];
                        bool selected = !_chestView.RightFocus && i == _chestView.LeftCursor;
                        string line = (selected ? "> " : "  ") + InventoryLabels.DisplayName(row.Id) + " x" + row.Count;
                        DrawLine(line, x + 12f, y + 8f + lineH * (i + 3), 0.2f,
                            selected ? Color.FromArgb(255, 255, 220, 100) : Color.FromArgb(255, 240, 240, 240), Alignment.Left);
                    }
                    if (i < _stashRows.Count)
                    {
                        var row = _stashRows[i];
                        bool selected = _chestView.RightFocus && i == _chestView.RightCursor;
                        string line = (selected ? "> " : "  ") + InventoryLabels.DisplayName(row.Id) + " x" + row.Count;
                        DrawLine(line, midX + 6f, y + 8f + lineH * (i + 3), 0.2f,
                            selected ? Color.FromArgb(255, 255, 220, 100) : Color.FromArgb(255, 240, 240, 240), Alignment.Left);
                    }
                }
                return;
            }

            var survival = Survival();
            _wbView.Clamp(shelter.Recipes.Count);
            int pages = _wbView.PageCount(shelter.Recipes.Count);
            DrawLine($"Pag {_wbView.Page + 1}/{pages} (setas + Enter)", x + w / 2f, y + 8f + lineH, 0.2f, Color.FromArgb(255, 180, 180, 180));
            int visible = Math.Min(6, shelter.Recipes.Count - _wbView.Page * 6);
            if (visible < 0) visible = 0;
            for (int i = 0; i < visible; i++)
            {
                int index = _wbView.Page * 6 + i;
                var recipe = shelter.Recipes[index];
                bool selected = i == _wbView.Cursor;
                bool can = survival != null && CraftingPolicy.CanCraft(survival.Inventory.Counts, recipe);
                string line = (selected ? "> " : "  ") + InventoryLabels.DisplayName(recipe.Result) + " (" + CostLabel(recipe) + ")";
                var color = selected ? Color.FromArgb(255, 255, 220, 100)
                    : can ? Color.FromArgb(255, 240, 240, 240) : Color.FromArgb(255, 140, 140, 140);
                DrawLine(line, x + 12f, y + 8f + lineH * (i + 2), 0.24f, color, Alignment.Left);
            }
        }

        private static string CostLabel(Recipe recipe)
        {
            var parts = new List<string>();
            foreach (var kv in recipe.Ingredients) parts.Add(kv.Value + " " + InventoryLabels.DisplayName(kv.Key));
            return string.Join(" + ", parts);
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

        private ShelterManager Shelter()
        {
            try
            {
                if (_shelterManager == null) _shelterManager = _context.Services.Resolve<ShelterManager>();
                return _shelterManager;
            }
            catch { return null; }
        }

        private SurvivalManager Survival()
        {
            try
            {
                if (_survivalManager == null) _survivalManager = _context.Services.Resolve<SurvivalManager>();
                return _survivalManager;
            }
            catch { return null; }
        }

        private sealed class ChestRow
        {
            public string Id;
            public int Count;
            public bool FromStorage;
        }

        public void Shutdown() { }
    }
}
