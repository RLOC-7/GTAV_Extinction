using System;
using System.Collections.Generic;
using System.Drawing;
using Extinction.Core;
using Extinction.Survival;
using Extinction.UI;
using GTA;
using GTA.Math;
using GTA.Native;
using GTA.UI;

namespace Extinction.Loot
{
    /// <summary>
    /// Caixa de armas no mapa: deposita e saca armas entre o player e o crate.
    /// Cada crate tem seu próprio inventário de armas (WeaponHash + munição).
    /// </summary>
    public sealed class WeaponCrate : IGameSystem, IFrequencyTickable
    {
        private readonly GameContext _context;
        private const float InteractDistance = 2.5f;

        private bool _enabled = true;
        private bool _menuOpen;
        private int _selectedIndex = 0;
        private WeaponCrateInstance _hovered;
        private readonly List<WeaponCrateInstance> _crates = new List<WeaponCrateInstance>();

        private Logger Logger => _context.Logger;

        public WeaponCrate(GameContext context) { _context = context; }

        public TickFrequency TickFrequency => TickFrequency.EveryFrame;

        public bool Enabled
        {
            get => _enabled;
            set { _enabled = value; }
        }

        public void Initialize()
        {
            _enabled = _context.Configuration.GetBool("Loot", "WeaponCrateEnabled", true);
            Logger.Info("Weapon crate initialized (enabled={0}).", _enabled);
        }

        public void Tick()
        {
            if (!_enabled) return;
            var player = GamePlayer.TryGetPed(_context.Logger);
            if (player == null || !player.Exists() || player.IsDead || player.IsInVehicle()) return;

            if (_menuOpen && _hovered != null)
            {
                DrawCrateMenu();
                HandleCrateInput(player);
                return;
            }

            // Procura crate próximo
            _hovered = FindNearestCrate(player);
            if (_hovered != null)
            {
                Game.DisableControlThisFrame(Control.Context);
                MenuChrome.DrawPrompt(MenuTheme.Default(), "E Caixa de armas",
                    new PointF(640f, 640f), 0.35f);

                if (Game.IsControlJustPressed(Control.Context))
                {
                    _menuOpen = true;
                    _selectedIndex = 0;
                }
            }
        }

        private WeaponCrateInstance FindNearestCrate(Ped player)
        {
            WeaponCrateInstance nearest = null;
            float nearestDist = InteractDistance;
            var playerPos = ToWorld(player.Position);

            foreach (var crate in _crates)
            {
                try
                {
                    if (!crate.Prop.Exists()) continue;
                    float d = playerPos.DistanceTo(crate.Position);
                    if (d < nearestDist) { nearestDist = d; nearest = crate; }
                }
                catch { }
            }
            return nearest;
        }

        private void DrawCrateMenu()
        {
            if (_hovered == null || !_hovered.Prop.Exists()) { _menuOpen = false; return; }

            var theme = MenuTheme.Default();
            float scale = theme.Scale;
            float panelW = 440f * scale;
            float panelH = 80f + Math.Max(1, _hovered.Weapons.Count) * 26f * scale;
            float x = 1920f / 2f - panelW / 2f;
            float y = 1080f / 3f;

            MenuChrome.DrawPanel(theme, new System.Drawing.RectangleF(x, y, panelW, panelH),
                "Caixa de armas", $"Armas: {_hovered.Weapons.Count}", "↑/↓ selecionar | Depositar/Sacar | Esc fechar");

            // Lista armas no crate
            int idx = 0;
            foreach (var kv in _hovered.Weapons)
            {
                bool selected = idx == _selectedIndex;
                var prefix = selected ? "► " : "  ";
                var label = $"{prefix}{kv.Key} x{kv.Value}";
                MenuChrome.DrawPrompt(theme, label,
                    new PointF(x + 20f * scale, y + 50f * scale + idx * 26f * scale), 0.35f * scale);
                idx++;
            }

            // Opção de depositar arma equipada
            var player = GamePlayer.TryGetPed();
            if (player != null && player.Exists())
            {
                var equipIdx = idx;
                var prefix = _selectedIndex == equipIdx ? "► " : "  ";
                MenuChrome.DrawPrompt(theme, prefix + "Depositar arma equipada",
                    new PointF(x + 20f * scale, y + 50f * scale + equipIdx * 26f * scale), 0.35f * scale);
            }
        }

        private void HandleCrateInput(Ped player)
        {
            try
            {
                Game.DisableControlThisFrame(Control.FrontendUp);
                Game.DisableControlThisFrame(Control.FrontendDown);
                Game.DisableControlThisFrame(Control.FrontendAccept);
                Game.DisableControlThisFrame(Control.FrontendCancel);
                Game.DisableControlThisFrame(Control.Enter);
                Game.DisableControlThisFrame(Control.Attack);

                var totalOptions = _hovered.Weapons.Count + (player != null && player.Exists() ? 1 : 0);

                if (Game.IsControlJustPressed(Control.FrontendUp))
                {
                    _selectedIndex = (_selectedIndex - 1 + totalOptions) % totalOptions;
                }
                else if (Game.IsControlJustPressed(Control.FrontendDown))
                {
                    _selectedIndex = (_selectedIndex + 1) % totalOptions;
                }
                else if (Game.IsControlJustPressed(Control.FrontendAccept) || Game.IsControlJustPressed(Control.Enter))
                {
                    if (_selectedIndex < _hovered.Weapons.Count)
                    {
                        // Sacar arma do crate
                        int i = 0;
                        foreach (var kv in _hovered.Weapons)
                        {
                            if (i == _selectedIndex)
                            {
                                TryTakeWeapon(kv.Key, kv.Value);
                                break;
                            }
                            i++;
                        }
                    }
                    else
                    {
                        // Depositar arma equipada
                        TryDepositWeapon(player);
                    }
                }
                else if (Game.IsControlJustPressed(Control.Attack))
                {
                    // Atacar = remover uma unidade da arma selecionada (sacar com munição reduzida)
                    if (_selectedIndex < _hovered.Weapons.Count)
                    {
                        int i = 0;
                        foreach (var kv in new List<KeyValuePair<string, int>>(_hovered.Weapons))
                        {
                            if (i == _selectedIndex)
                            {
                                TryTakeWeapon(kv.Key, 1);
                                break;
                            }
                            i++;
                        }
                    }
                }
                else if (Game.IsControlJustPressed(Control.FrontendCancel))
                {
                    _menuOpen = false;
                    _hovered = null;
                }
            }
            catch { }
        }

        private void TryTakeWeapon(string weaponId, int qty)
        {
            if (_hovered == null) return;
            if (!_hovered.Weapons.TryGetValue(weaponId, out var current) || current <= 0) return;

            var survival = _context.Services.Resolve<SurvivalManager>();
            if (survival == null) return;

            int toTake = Math.Min(qty, current);
            _hovered.Weapons[weaponId] = current - toTake;
            if (_hovered.Weapons[weaponId] <= 0) _hovered.Weapons.Remove(weaponId);

            // Adiciona ao inventário do player como item de arma
            survival.Inventory.Add(weaponId, toTake);
            Notify.Show($"Sacado: {weaponId} x{toTake}");
            Logger.Info("Weapon crate: took {0} x{1}.", weaponId, toTake);
        }

        private void TryDepositWeapon(Ped player)
        {
            if (_hovered == null) return;
            var survival = _context.Services.Resolve<SurvivalManager>();
            if (survival == null) return;

            // Tenta encontrar a arma equipada atualmente no player
            try
            {
                var currentWeapon = player.Weapons.Current;
                if (currentWeapon == null || currentWeapon.Hash == WeaponHash.Unarmed)
                {
                    Notify.Show("Sem arma equipada!");
                    return;
                }

                string weaponId = "WEAPON_" + currentWeapon.Hash.ToString();
                int ammo = currentWeapon.Ammo;

                // Remove do player
                player.Weapons.Remove(currentWeapon.Hash);

                // Adiciona ao crate
                if (!_hovered.Weapons.ContainsKey(weaponId))
                    _hovered.Weapons[weaponId] = 0;
                _hovered.Weapons[weaponId] += 1; // 1 arma (a munição fica na arma)

                Notify.Show($"Depositado: {weaponId}");
                Logger.Info("Weapon crate: deposited {0}.", weaponId);
            }
            catch (Exception ex)
            {
                Logger.Debug("Weapon crate deposit failed: {0}", ex.Message);
            }
        }

        /// <summary>
        /// Adiciona um crate no mundo (chamado por outros sistemas ou buildable).
        /// </summary>
        public void AddCrate(WorldPosition position, Prop prop)
        {
            if (prop == null || !prop.Exists()) return;
            _crates.Add(new WeaponCrateInstance(prop, position));
            Logger.Info("Weapon crate added at {0}.", position);
        }

        public void Shutdown()
        {
        }

        private static WorldPosition ToWorld(Vector3 v) => new WorldPosition(v.X, v.Y, v.Z);

        private sealed class WeaponCrateInstance
        {
            public Prop Prop { get; }
            public WorldPosition Position { get; }
            public readonly Dictionary<string, int> Weapons = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            public WeaponCrateInstance(Prop prop, WorldPosition position)
            {
                Prop = prop;
                Position = position;
            }
        }
    }
}
