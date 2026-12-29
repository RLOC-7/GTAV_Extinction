using System;
using Extinction.Core;
using Extinction.Survival;
using GTA;
using GTA.Math;
using GTA.Native;
using GTA.UI;

namespace Extinction.Survival
{
    /// <summary>
    /// Sistema de personagem Freemode para o modo sobrevivência.
    /// Quando habilitado, substitui o modelo do player (Michael/Franklin/Trevor)
    /// por um personagem Freemode (MP_M_Freemode_01 ou MP_F_Freemode_01) ao entrar
    /// no jogo, permitindo mais slots de acessórios (mochila, colete, etc.) sem
    /// conflito de componente no GTA Story Mode.
    ///
    /// Isso é seguro para um mod de sobrevivência zumbi que não depende das
    /// missões vanilla do Story Mode.
    /// </summary>
    public sealed class FreemodePlayer : IGameSystem, IFrequencyTickable
    {
        private readonly GameContext _context;
        private readonly Random _rng = new Random();
        private readonly SurvivalManager _survival;

        private bool _enabled = false;
        private bool _applied = false;
        private string _maleModel = "MP_M_Freemode_01";
        private string _femaleModel = "MP_F_Freemode_01";
        private bool _preserveInventory = true;
        private bool _preserveHealth = true;
        private int _spawnDelayMs = 1000;

        public FreemodePlayer(GameContext context, SurvivalManager survival)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _survival = survival ?? throw new ArgumentNullException(nameof(survival));
        }

        public TickFrequency TickFrequency => TickFrequency.EveryFrame;

        /// <summary>Whether freemode mode is enabled.</summary>
        public bool Enabled
        {
            get => _enabled;
            set { _enabled = value; }
        }

        /// <summary>True when the freemode model has been applied.</summary>
        public bool IsApplied => _applied;

        public void Initialize()
        {
            _enabled = _context.Configuration.GetBool("FreemodePlayer", "Enabled", false);
            _maleModel = _context.Configuration.GetString("FreemodePlayer", "MaleModel", "MP_M_Freemode_01");
            _femaleModel = _context.Configuration.GetString("FreemodePlayer", "FemaleModel", "MP_F_Freemode_01");
            _preserveInventory = _context.Configuration.GetBool("FreemodePlayer", "PreserveInventory", true);
            _preserveHealth = _context.Configuration.GetBool("FreemodePlayer", "PreserveHealth", true);
            _spawnDelayMs = Math.Max(500, _context.Configuration.GetInt("FreemodePlayer", "SpawnDelayMs", 1000));

            _context.Logger.Info("Freemode player initialized (enabled={0}, model={1}/{2}).",
                _enabled, _maleModel, _femaleModel);
        }

        public void Tick()
        {
            if (!_enabled || _applied) return;

            var player = GamePlayer.TryGetPed(_context.Logger);
            if (player == null || !player.Exists()) return;

            ApplyFreemodeModel(player);
        }

        /// <summary>
        /// Forces application of the freemode model (called manually or via debug).
        /// </summary>
        public void ApplyNow()
        {
            var player = GamePlayer.TryGetPed(_context.Logger);
            if (player != null && player.Exists())
            {
                ApplyFreemodeModel(player);
            }
        }

        private void ApplyFreemodeModel(Ped player)
        {
            try
            {
                // Save state before swapping model
                int savedHealth = 0;
                int savedArmor = 0;
                bool savedInvincible = false;

                if (_preserveHealth)
                {
                    savedHealth = player.Health;
                    savedArmor = player.Armor;
                    savedInvincible = player.IsInvincible;
                }

                // Determine which model to use based on current player gender
                string targetModel = _maleModel;
                try
                {
                    // In GTA there's no direct way to know ped gender via SHVDN,
                    // so we default to male freemode
                    targetModel = _maleModel;
                }
                catch { }

                _context.Logger.Info("Applying Freemode model: {0} (health={1}, armor={2}).",
                    targetModel, savedHealth, savedArmor);

                // Create the new model
                Model newModel = new Model(targetModel);
                if (!newModel.IsInCdImage)
                {
                    _context.Logger.Warning("Freemode model {0} not in CD image!", targetModel);
                    return;
                }

                newModel.Request(5000);
                long start = Environment.TickCount;
                while (!newModel.IsLoaded && Environment.TickCount - start < 5000)
                {
                    GTA.Script.Yield();
                }

                if (!newModel.IsLoaded)
                {
                    _context.Logger.Warning("Freemode model {0} failed to load!", targetModel);
                    return;
                }

                // Save position and heading of current player
                Vector3 pos = player.Position;
                float heading = player.Heading;

                // Swap the player model
                Function.Call((Hash)0x013C4E24A7CE6BD2, player, newModel.Hash);

                // Wait for model to be applied
                GTA.Script.Yield();

                // Verify the ped still exists after model change
                if (!player.Exists())
                {
                    _context.Logger.Warning("Player ped lost after model change!");
                    return;
                }

                // Restore health and armor
                if (_preserveHealth)
                {
                    player.Health = savedHealth;
                    player.Armor = savedArmor;
                    player.IsInvincible = savedInvincible;
                }

                // Restore position and heading
                player.Position = pos;
                player.Heading = heading;

                // Set the new ped as player
                Function.Call((Hash)0x2B7D15F02024B6A7, player, false);

                _applied = true;
                _context.Logger.Info("Freemode model applied successfully: {0}.", targetModel);

                // Notify user
                GTA.UI.Notification.Show("~g~Personagem Freemode aplicado!");
            }
            catch (Exception ex)
            {
                _context.Logger.Error("Failed to apply Freemode model: {0}", ex.Message);
                GTA.UI.Notification.Show("~r~Erro ao aplicar personagem Freemode!");
            }
        }

        public void Shutdown()
        {
            _applied = false;
        }

        /// <summary>
        /// Checks if the current player is already a freemode model.
        /// </summary>
        public bool IsPlayerFreemode()
        {
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists()) return false;

            string modelName = player.Model.Hash.ToString();
            return modelName.Contains("MP_M_Freemode") || modelName.Contains("MP_F_Freemode");
        }
    }
}
