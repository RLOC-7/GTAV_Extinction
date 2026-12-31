using System;
using System.Collections.Generic;
using System.IO;
using Extinction.Core;
using Extinction.Progression;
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
    /// Funcionalidades:
    /// 1. Carrega modelo Freemode masculino ou feminino (menu F10 -> Personagem Freemode).
    /// 2. Salva/restaura a aparência (componentes, props, cabelo) em JSON; o player
    ///    pode ajustar o rosto/roupas no jogo e salvar via menu.
    /// 3. Restaura automaticamente a aparência ao (re)aplicar o modelo (nova vida).
    /// 4. Ao morrer: perde inventário e armas (quando PreserveInventory=false),
    ///    sofre penalidade de experiência (skills NUNCA são penalizadas) e pode
    ///    iniciar uma "nova vida" reaplicando o modelo Freemode.
    /// 5. Habilidades começam zeradas e sobem jogando (via ProgressionManager);
    ///    ao morrer as skills são preservadas.
    ///
    /// ⚠️ Limitação do Story Mode: trocar o player para um modelo Freemode pode
    /// fazer o jogo/SHVDN tentar chamar nativos do modo online que não existem
    /// no executável do Story Mode (ex.: "Can't find native ..."). Isso é disparado
    /// pelo motor, não pelo nosso código, e não pode ser evitado removendo a chamada.
    /// Toda aplicação de modelo/aparência fica envolta em try/catch para não travar
    /// o mod.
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
        private bool _autoRestoreAppearance = true;
        private double _deathPenaltyXpPercent = 10.0;
        private bool _deathClearAppearanceOnNewLife = false;

        // Caminho para salvar aparência (JSON, fora dos saves de jogador extinction_*.ini).
        private string _appearanceSavePath;

        // Contador de mortes para penalidade de experiência
        private int _deathCount = 0;

        // Detecção de morte / renascimento (EveryFrame)
        private bool _deathProcessed = false;
        private int _lastPlayerHandle = 0;

        // Cooldown para reaplicar modelo Freemode apos a morte, evitando
        // SET_PLAYER_MODEL durante a tela de carregamento do hospital.
        private long _deathRespawnMs = 0;
        private bool _modelReapplyPending = false;
        private const long ModelReapplyCooldownMs = 2000;

        // Rastreia quando o player ficou vivo pela ultima vez, para nao aplicar
        // o modelo Freemode imediatamente apos um renascimento durante o
        // carregamento do hospital (evita carregamento infinito).
        private long _lastAliveMs = 0;
        private const long AliveGracePeriodMs = 1500;

        // Indica se ja existe um save de aparencia (modo "carregar" vs "criar do zero").
        private bool _hasAppearanceSave = false;

        // Genero preferido persistente (Male / Female / None).
        private string _preferredGender = "Male";

        // Controle de spawn delay (usa _spawnDelayMs do config).
        private bool _spawnDelayElapsed = false;
        private long _spawnStartMs = 0;

        public FreemodePlayer(GameContext context, SurvivalManager survival)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _survival = survival ?? throw new ArgumentNullException(nameof(survival));
        }

        public TickFrequency TickFrequency => TickFrequency.EveryFrame;

        public bool Enabled
        {
            get => _enabled;
            set
            {
                if (_enabled == value) return;
                _enabled = value;
                // Quando ativado pelo menu ou por persistência, força a reaplicação
                // no próximo tick (ou imediatamente se o player já existir).
                if (_enabled && !_applied)
                {
                    _lastPlayerHandle = 0;
                    var player = GamePlayer.TryGetPed(_context.Logger);
                    if (player != null && player.Exists()) _applied = false;
                }
            }
        }

        public bool AutoRestoreAppearance
        {
            get => _autoRestoreAppearance;
            set { _autoRestoreAppearance = value; }
        }

        public string PreferredGender
        {
            get => _preferredGender;
            set
            {
                if (string.Equals(value, "Male", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(value, "Female", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(value, "None", StringComparison.OrdinalIgnoreCase))
                {
                    _preferredGender = value;
                }
            }
        }

        public bool IsApplied => _applied;

        public void Initialize()
        {
            _enabled = _context.Configuration.GetBool("FreemodePlayer", "Enabled", false);
            _maleModel = _context.Configuration.GetString("FreemodePlayer", "MaleModel", "MP_M_Freemode_01");
            _femaleModel = _context.Configuration.GetString("FreemodePlayer", "FemaleModel", "MP_F_Freemode_01");
            _preserveInventory = _context.Configuration.GetBool("FreemodePlayer", "PreserveInventory", true);
            _preserveHealth = _context.Configuration.GetBool("FreemodePlayer", "PreserveHealth", true);
            _spawnDelayMs = Math.Max(500, _context.Configuration.GetInt("FreemodePlayer", "SpawnDelayMs", 1000));
            _autoRestoreAppearance = _context.Configuration.GetBool("FreemodePlayer", "AutoRestoreAppearance", true);
            _deathPenaltyXpPercent = Math.Min(Math.Max(
                _context.Configuration.GetDouble("FreemodePlayer", "DeathPenaltyXpPercent", 10.0), 0.0), 100.0);
            _deathClearAppearanceOnNewLife =
                _context.Configuration.GetBool("FreemodePlayer", "DeathClearInventoryOnNewLife", false);

            string scriptsDir = Path.GetDirectoryName(_context.Configuration.FilePath) ?? AppDomain.CurrentDomain.BaseDirectory;
            _appearanceSavePath = Path.Combine(scriptsDir, "config", "extinction_freemode_appearance.json");

            // Genero preferido: Male, Female ou None (usa ultimo aplicado).
            _preferredGender = _context.Configuration.GetString("FreemodePlayer", "PreferredGender", "Male");
            if (!string.Equals(_preferredGender, "Male", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(_preferredGender, "Female", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(_preferredGender, "None", StringComparison.OrdinalIgnoreCase))
            {
                _preferredGender = "Male";
                _context.Logger.Warning("PreferredGender invalido, usando padrao: Male.");
            }

            // Modo de criacao: se ja existe um save de aparencia, carrega (player ja criado).
            // Caso contrario, e um "new player" que deve ser criado do zero.
            _hasAppearanceSave = File.Exists(_appearanceSavePath);
            _spawnDelayElapsed = false;
            _spawnStartMs = 0;
            _context.Logger.Info("Freemode player initialized (enabled={0}, model={1}/{2}, gender={3}, autoRestore={4}, deathXpPenalty={5}%, hasAppearanceSave={6}).",
                _enabled, _maleModel, _femaleModel, _preferredGender, _autoRestoreAppearance, _deathPenaltyXpPercent, _hasAppearanceSave);
        }

        public void Tick()
        {
            if (!_enabled) return;

            var player = GamePlayer.TryGetPed(_context.Logger);
            if (player == null || !player.Exists()) return;

            // Nao mexer no player durante troca de personagem (Story Mode).
            if (GamePlayer.IsSwitchInProgress()) return;

            // Detectou troca de ped (renascimento apos a morte ou aplicacao manual).
            if (player.Handle != _lastPlayerHandle)
            {
                _lastPlayerHandle = player.Handle;
                _deathProcessed = false;
                _applied = false;
                _modelReapplyPending = true;
                _spawnDelayElapsed = false;
                _spawnStartMs = Environment.TickCount;
            }

            // Player morto: processar a rotina de morte uma unica vez por morte.
            // Nao aplicar modelo Freemode enquanto estiver morto.
            if (player.IsDead)
            {
                if (!_deathProcessed)
                {
                    _deathProcessed = true;
                    _deathRespawnMs = Environment.TickCount;
                    _applied = false; // Forca reaplicacao apos renascimento
                    OnPlayerDeath(player);
                }
                return;
            }

            // Player vivo: marcar o instante em que ficou vivo.
            _lastAliveMs = Environment.TickCount;

            // Aplica spawn delay antes de qualquer modelo (usa _spawnDelayMs do config).
            if (!_spawnDelayElapsed)
            {
                if (Core.GameClock.ElapsedMs(Environment.TickCount, _spawnStartMs) >= _spawnDelayMs)
                    _spawnDelayElapsed = true;
                else
                    return; // Ainda no delay de spawn: aguarda.
            }

            // Vivo: se houve troca de ped apos a morte, aguarda o cooldown
            // e um grace period apos ficar vivo antes de aplicar o modelo.
            if (_modelReapplyPending && !_applied)
            {
                long nowMs = Environment.TickCount;
                bool cooldownOk = Core.GameClock.ElapsedMs(nowMs, _deathRespawnMs) >= ModelReapplyCooldownMs;
                bool graceOk = Core.GameClock.ElapsedMs(nowMs, _lastAliveMs) >= AliveGracePeriodMs;
                if (cooldownOk && graceOk)
                {
                    ApplyFreemodeModel(player);
                    _modelReapplyPending = false;
                    _applied = true;
                }
                return;
            }

            // Vivo e ainda nao aplicado neste ped -> aplica o modelo Freemode.
            if (!_applied)
            {
                ApplyFreemodeModel(player);
            }
        }

        public void ApplyNow()
        {
            var player = GamePlayer.TryGetPed(_context.Logger);
            if (player != null && player.Exists())
            {
                _applied = false;
                ApplyFreemodeModel(player);
            }
        }

        /// <summary>
        /// Aplica um modelo Freemode específico no player atual (usado pelo menu F10).
        /// Respeita cooldown e grace period para evitar aplicar durante carregamento.
        /// </summary>
        public void ApplyModel(string modelName)
        {
            if (string.IsNullOrEmpty(modelName)) return;
            var player = GamePlayer.TryGetPed(_context.Logger);
            if (player == null || !player.Exists()) return;
            if (player.IsDead)
            {
                _context.Logger.Debug("ApplyModel: player morto, ignorando.");
                return;
            }
            _maleModel = modelName;
            _applied = false;
            _modelReapplyPending = true;
            _deathRespawnMs = Environment.TickCount;
            _lastAliveMs = Environment.TickCount;
            _spawnDelayElapsed = false;
            _spawnStartMs = Environment.TickCount;
            // Nao aplica imediatamente: deixa o Tick() lidar com o cooldown/grace period.
        }

        /// <summary>
        /// Força uma "nova vida": reseta o estado de aplicação para que o modelo
        /// Freemode seja reaplicado no ped atual (ou no próximo nascimento).
        /// </summary>
        public void ForceNewLife()
        {
            _applied = false;
            _deathProcessed = false;
            _modelReapplyPending = false;
            _context.Logger.Info("Freemode new life requested; model will be reapplied.");
        }

        private void ApplyFreemodeModel(Ped player)
        {
            try
            {
                // Nao aplicar modelo durante troca de personagem nem se o player estiver morto.
                // Isso evita criar um ped freemode no meio da tela de Wasted / carregamento,
                // que resulta em personagem invisível ou morto.
                if (GamePlayer.IsSwitchInProgress())
                {
                    _context.Logger.Debug("ApplyFreemodeModel: personagem em troca, ignorando.");
                    return;
                }
                if (player == null || !player.Exists() || player.IsDead)
                {
                    _context.Logger.Debug("ApplyFreemodeModel: player morto ou invalido, ignorando.");
                    return;
                }

                if (_deathClearAppearanceOnNewLife)
                {
                    try
                    {
                        if (File.Exists(_appearanceSavePath)) File.Delete(_appearanceSavePath);
                        _hasAppearanceSave = false;
                    }
                    catch { }
                }

                int savedHealth = 0;
                int savedArmor = 0;

                // Preservar vida/armadura apenas se o player estiver vivo no momento da troca.
                if (_preserveHealth && !player.IsDead)
                {
                    savedHealth = player.Health;
                    savedArmor = player.Armor;
                }

                // Seleciona modelo baseado no genero preferido.
                string targetModel;
                if (string.Equals(_preferredGender, "Female", StringComparison.OrdinalIgnoreCase))
                    targetModel = _femaleModel;
                else if (string.Equals(_preferredGender, "None", StringComparison.OrdinalIgnoreCase))
                    targetModel = player.Model.Hash.ToString().Contains("MP_F_") ? _femaleModel : _maleModel;
                else
                    targetModel = _maleModel;

                // Nao reaplicar se o player ja tem o modelo alvo (evita SET_PLAYER_MODEL
                // desnecessario que pode matar o ped ou deixa-lo invisível).
                int targetHash = new Model(targetModel).Hash;
                if (player.Model.Hash == targetHash)
                {
                    _context.Logger.Debug("ApplyFreemodeModel: modelo ja aplicado ({0}), ignorando.", targetModel);
                    _applied = true;
                    _modelReapplyPending = false;
                    _spawnDelayElapsed = true;
                    return;
                }

                _context.Logger.Info("Applying Freemode model: {0} (gender={1}) at {2}", targetModel, _preferredGender, player.Position);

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

                // SET_PLAYER_MODEL troca o modelo do player ped existente (mesmo handle),
                // evitando depender de GTA.World.CreatePed nem de Player.Character (readonly).
                int playerId = Function.Call<int>(Hash.PLAYER_ID);
                Function.Call(Hash.SET_PLAYER_MODEL, playerId, newModel.Hash);

                // Aguarda o modelo Freemode carregar no ped e o player voltar a ficar vivo.
                // O GTA pode matar o ped durante a troca de modelo; se isso acontecer,
                // revivemos antes de aplicar componentes para evitar personagem invisível.
                var modelHash = newModel.Hash;
                start = Environment.TickCount;
                bool modelApplied = false;
                while (Environment.TickCount - start < 8000)
                {
                    var pedCheck = GamePlayer.TryGetPed(_context.Logger);
                    if (pedCheck != null && pedCheck.Exists() && pedCheck.Model.Hash == modelHash)
                    {
                        // Se o ped nasceu morto, reviver antes de prosseguir.
                        if (pedCheck.IsDead)
                        {
                            try { Function.Call(Hash.REVIVE_INJURED_PED, pedCheck); }
                            catch { }
                            pedCheck.Health = pedCheck.MaxHealth;
                            pedCheck.Armor = 0;
                        }
                        modelApplied = true;
                        break;
                    }
                    GTA.Script.Yield();
                }

                if (!modelApplied)
                {
                    _context.Logger.Warning("Freemode model {0} not applied to player within timeout!", targetModel);
                    return;
                }

                var newPed = GamePlayer.TryGetPed(_context.Logger);
                if (newPed == null || !newPed.Exists())
                {
                    _context.Logger.Warning("Player ped unavailable after model change!");
                    return;
                }

                newPed.IsPersistent = true;
                Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, newPed, true, true);

                // Restaurar vida/armadura apenas se salvamos valores validos (player estava vivo).
                if (_preserveHealth && savedHealth > 0)
                {
                    newPed.Health = savedHealth;
                    newPed.Armor = savedArmor;
                }
                else
                {
                    // Novo player ou player estava morto: iniciar com vida cheia.
                    newPed.Health = newPed.MaxHealth;
                    newPed.Armor = 0;
                }

                // Após trocar o modelo via SET_PLAYER_MODEL, o GTA pode transferir
                // armas do personagem anterior (Story Mode) para o Freemode.
                // Garantir que não herde armas quando não estamos preservando inventário.
                if (!_preserveInventory)
                {
                    try { Function.Call(Hash.REMOVE_ALL_PED_WEAPONS, newPed, true); } catch { }
                }

                _lastPlayerHandle = newPed.Handle;
                _applied = true;
                _context.Logger.Info("Freemode model applied successfully: {0}.", targetModel);
                try { GTA.UI.Notification.Show($"~g~Personagem Freemode aplicado! ({_preferredGender})"); } catch { }

                // Modo criacao: se nao tem save de aparencia, e um "new player" - nao carrega
                // aparência (cria do zero). Se tem save, carrega a aparência salva.
                if (_autoRestoreAppearance && _hasAppearanceSave && File.Exists(_appearanceSavePath))
                {
                    try { LoadAppearance(newPed); }
                    catch (Exception ex) { _context.Logger.Warning("Failed to restore saved appearance: {0}", ex.Message); }
                }
                else if (_autoRestoreAppearance && !_hasAppearanceSave)
                {
                    _context.Logger.Info("New player: no saved appearance, created from scratch.");
                }

                // Sempre grava o estado atual (so se o player estiver vivo).
                if (!newPed.IsDead)
                {
                    SaveAppearance(newPed);
                    _hasAppearanceSave = true;
                }
            }
            catch (Exception ex)
            {
                _context.Logger.Error("Failed to apply Freemode model: {0}", ex.Message);
                try { GTA.UI.Notification.Show("~r~Erro ao aplicar personagem Freemode!"); } catch { }
            }
        }

        #region Morte e penalidades

        /// <summary>
        /// Rotina executada uma única vez quando o player Freemode morre.
        /// - Limpa inventário e armas quando PreserveInventory está desligado.
        /// - Aplica penalidade de experiência (skills nunca são afetadas).
        /// - Salva a aparência para reaplicar na "nova vida".
        /// </summary>
        private void OnPlayerDeath(Ped player)
        {
            if (!_enabled) return;

            _deathCount++;

            if (_survival != null && !_preserveInventory)
            {
                try { _survival.Inventory.Clear(); } catch { }
                try { Function.Call(Hash.REMOVE_ALL_PED_WEAPONS, player, true); } catch { }
                _context.Logger.Info("Morte #{0}: inventário e armas perdidos.", _deathCount);
                GTA.UI.Notification.Show("~r~Você perdeu todo o seu equipamento!");
            }

            ApplyDeathXpPenalty();

            // Nao salvar aparencia enquanto o player esta morto (pode salvar estado invalido).
            if (!player.IsDead)
            {
                SaveAppearance(player);
            }

            if (_deathClearAppearanceOnNewLife)
            {
                try
                {
                    if (File.Exists(_appearanceSavePath)) File.Delete(_appearanceSavePath);
                }
                catch { }
            }

            _context.Logger.Info("Morte #{0} registrada. Skills preservadas. Nova vida disponível.", _deathCount);
            GTA.UI.Notification.Show("~y~Morreu. Crie um novo personagem para continuar!");
        }

        private void ApplyDeathXpPenalty()
        {
            if (_deathPenaltyXpPercent <= 0.0) return;

            var progression = _context.Services.Resolve<ProgressionManager>();
            if (progression == null) return;

            var state = progression.State;
            var config = progression.Config;

            var outcome = FreemodeDeathPolicy.ApplyXpPenalty(
                state.TotalXp,
                state.XpIntoLevel,
                state.Level,
                config.XpBase,
                config.XpExponent,
                _deathPenaltyXpPercent);

            if (outcome.XpLost <= 0) return;

            progression.RemoveXp(outcome.XpLost);
            _context.Logger.Info(
                "Morte #{0}: penalidade de XP -{1} (total {2}->{3}, nivel {4}->{5}, niveis perdidos {6}).",
                _deathCount, outcome.XpLost, state.TotalXp, outcome.NewTotalXp, state.Level, outcome.NewLevel, outcome.LevelsLost);
        }

        #endregion

        #region Aparência

        public void SaveAppearance(Ped ped)
        {
            if (ped == null || !ped.Exists() || ped.IsDead) return;

            try
            {
                var lines = new List<string>();
                lines.Add("{");
                lines.Add(string.Format("  \"ModelHash\": \"{0}\",", ped.Model.Hash));
                lines.Add(string.Format("  \"Position\": {{ \"X\": {0}, \"Y\": {1}, \"Z\": {2} }},", ped.Position.X, ped.Position.Y, ped.Position.Z));
                lines.Add(string.Format("  \"Heading\": {0},", ped.Heading));
                lines.Add(string.Format("  \"Health\": {0},", ped.Health));
                lines.Add(string.Format("  \"Armor\": {0},", ped.Armor));

                lines.Add("  \"Components\": {");
                bool firstComponent = true;
                for (int compId = 0; compId < 11; compId++)
                {
                    try
                    {
                        int drawable = Function.Call<int>(Hash.GET_PED_DRAWABLE_VARIATION, ped, compId);
                        int texture = Function.Call<int>(Hash.GET_PED_TEXTURE_VARIATION, ped, compId);
                        int palette = Function.Call<int>(Hash.GET_PED_PALETTE_VARIATION, ped, compId);

                        if (drawable == 0 && texture == 0 && palette == 0) continue;

                        if (!firstComponent) lines.Add(",");
                        lines.Add(string.Format("    \"{0}\": {{ \"Drawable\": {1}, \"Texture\": {2}, \"Palette\": {3} }}", compId, drawable, texture, palette));
                        firstComponent = false;
                    }
                    catch { }
                }
                lines.Add("  },");

                lines.Add("  \"Props\": {");
                bool firstProp = true;
                for (int propId = 0; propId < 10; propId++)
                {
                    try
                    {
                        int drawable = Function.Call<int>(Hash.GET_PED_DRAWABLE_VARIATION, ped, propId);
                        int texture = Function.Call<int>(Hash.GET_PED_TEXTURE_VARIATION, ped, propId);

                        if (drawable == 0 && texture == 0) continue;

                        if (!firstProp) lines.Add(",");
                        lines.Add(string.Format("    \"{0}\": {{ \"Drawable\": {1}, \"Texture\": {2} }}", propId, drawable, texture));
                        firstProp = false;
                    }
                    catch { }
                }
                lines.Add("  }");

                lines.Add("}");

                string json = string.Join("\n", lines);
                string dir = Path.GetDirectoryName(_appearanceSavePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);
                File.WriteAllText(_appearanceSavePath, json);

                _context.Logger.Info("Aparência salva em: {0}", _appearanceSavePath);
            }
            catch (Exception ex)
            {
                _context.Logger.Error("Failed to save appearance: {0}", ex.Message);
            }
        }

        public bool LoadAppearance(Ped ped)
        {
            if (ped == null || !ped.Exists()) return false;
            if (!File.Exists(_appearanceSavePath)) return false;

            try
            {
                string json = File.ReadAllText(_appearanceSavePath);
                if (string.IsNullOrWhiteSpace(json))
                {
                    _context.Logger.Warning("Appearance file is empty; ignoring.");
                    TryDeleteCorruptAppearance();
                    return false;
                }

                // Validação basica de integridade JSON antes de tentar parsear.
                if (!IsValidAppearanceJson(json))
                {
                    _context.Logger.Warning("Appearance file is corrupt; ignoring and deleting.");
                    TryDeleteCorruptAppearance();
                    return false;
                }

                int health = ExtractInt(json, "Health");
                int armor = ExtractInt(json, "Armor");

                // NOTA: Position/Heading são ignorados na carga para evitar
                // teleporte indesejado. A aparência é restaurada no local onde
                // o player está.
                ped.Health = health;
                ped.Armor = armor;

                Dictionary<int, ComponentData> comps = ExtractComponents(json);
                foreach (var kv in comps)
                {
                    try
                    {
                        Function.Call(Hash.SET_PED_COMPONENT_VARIATION, ped, kv.Key,
                            kv.Value.Drawable, kv.Value.Texture, kv.Value.Palette);
                    }
                    catch { }
                }

                Dictionary<int, PropData> props = ExtractProps(json);
                foreach (var kv in props)
                {
                    try
                    {
                        Function.Call(Hash.SET_PED_PROP_INDEX, ped, kv.Key,
                            kv.Value.Drawable, kv.Value.Texture, false);
                    }
                    catch { }
                }

                _context.Logger.Info("Aparência carregada de: {0}", _appearanceSavePath);
                return true;
            }
            catch (Exception ex)
            {
                _context.Logger.Error("Failed to load appearance: {0}", ex.Message);
                TryDeleteCorruptAppearance();
                return false;
            }
        }

        private bool IsValidAppearanceJson(string json)
        {
            try
            {
                // Verifica se contem as chaves essenciais do nosso formato.
                return json.Contains("\"Components\"") &&
                       json.Contains("\"Props\"") &&
                       json.Contains("\"ModelHash\"");
            }
            catch { return false; }
        }

        private void TryDeleteCorruptAppearance()
        {
            try
            {
                if (File.Exists(_appearanceSavePath))
                {
                    File.Delete(_appearanceSavePath);
                    _hasAppearanceSave = false;
                    _context.Logger.Info("Corrupt appearance file deleted; player will be treated as new.");
                }
            }
            catch { }
        }

        private Dictionary<int, ComponentData> ExtractComponents(string json)
        {
            var result = new Dictionary<int, ComponentData>();
            try
            {
                int start = json.IndexOf("\"Components\"");
                if (start < 0) return result;
                int braceStart = json.IndexOf("{", start);
                int braceEnd = FindMatchingBrace(json, braceStart);
                if (braceStart < 0 || braceEnd < 0) return result;

                string compsJson = json.Substring(braceStart, braceEnd - braceStart + 1);

                int idx = 0;
                while (idx < compsJson.Length)
                {
                    int propStart = compsJson.IndexOf("\"", idx);
                    if (propStart < 0) break;
                    int propEnd = compsJson.IndexOf("\"", propStart + 1);
                    if (propEnd < 0) break;

                    string propIdStr = compsJson.Substring(propStart + 1, propEnd - propStart - 1);
                    int compId;
                    if (!int.TryParse(propIdStr, out compId)) break;

                    int drawable = ExtractInt(compsJson, propIdStr + ": { \"Drawable\":");
                    int texture = ExtractInt(compsJson, propIdStr + ": { \"Drawable\": " + drawable + ", \"Texture\":");
                    int palette = ExtractInt(compsJson, "\"Texture\": " + texture + ", \"Palette\":");

                    result[compId] = new ComponentData { Drawable = drawable, Texture = texture, Palette = palette };

                    idx = propEnd + 1;
                }
            }
            catch { }
            return result;
        }

        private Dictionary<int, PropData> ExtractProps(string json)
        {
            var result = new Dictionary<int, PropData>();
            try
            {
                int start = json.IndexOf("\"Props\"");
                if (start < 0) return result;
                int braceStart = json.IndexOf("{", start);
                int braceEnd = FindMatchingBrace(json, braceStart);
                if (braceStart < 0 || braceEnd < 0) return result;

                string propsJson = json.Substring(braceStart, braceEnd - braceStart + 1);

                int propStart = propsJson.IndexOf("\"");
                while (propStart > 0 && propStart < propsJson.Length - 1)
                {
                    int propEnd = propsJson.IndexOf("\"", propStart + 1);
                    if (propEnd < 0) break;
                    string propIdStr = propsJson.Substring(propStart + 1, propEnd - propStart - 1);
                    int propId;
                    if (!int.TryParse(propIdStr, out propId)) break;

                    int drawable = ExtractInt(propsJson, propIdStr + ": { \"Drawable\":");
                    int texture = ExtractInt(propsJson, propIdStr + ": { \"Drawable\": " + drawable + ", \"Texture\":");

                    result[propId] = new PropData { Drawable = drawable, Texture = texture };

                    propStart = propsJson.IndexOf("\"", propEnd + 1);
                }
            }
            catch { }
            return result;
        }

        private int ExtractInt(string json, string key)
        {
            try
            {
                int idx = json.IndexOf(key);
                if (idx < 0) return 0;
                int colonIdx = json.IndexOf(':', idx);
                if (colonIdx < 0) return 0;
                int endIdx = json.IndexOfAny(new char[] { ',', '}', '\n' }, colonIdx + 1);
                if (endIdx < 0) return 0;
                string valStr = json.Substring(colonIdx + 1, endIdx - colonIdx - 1).Trim();
                return int.Parse(valStr);
            }
            catch { return 0; }
        }

        private int FindMatchingBrace(string json, int start)
        {
            int depth = 0;
            for (int i = start; i < json.Length; i++)
            {
                if (json[i] == '{') depth++;
                else if (json[i] == '}')
                {
                    depth--;
                    if (depth == 0) return i;
                }
            }
            return -1;
        }

        #endregion

        #region Habilidades e progressão

        /// <summary>
        /// Garante que o personagem comece com habilidades zeradas (nível 1 / pontos 0).
        /// Na prática o ProgressionManager já inicia assim e nunca reseta skills na morte:
        /// apenas XP/nível são afetados pela penalidade de morte. Este método apenas
        /// registra a intenção de design; não zera habilidades existentes.
        /// </summary>
        public void InitializeSkills()
        {
            _context.Logger.Info("Habilidades do personagem Freemode inicializadas (nível 1, sem penalidade na morte).");
        }

        public void IncreaseSkill(string skillName, int amount = 1)
        {
            // O ganho de habilidade acontece através do ProgressionManager (XP -> nível -> pontos livres -> skill).
            // Este método apenas telemetria; não altera estado de jogo para evitar duplicar a progressão.
            _context.Logger.Debug("Habilidade {0} aumentada em {1} (telemetria).", skillName, amount);
        }

        #endregion

        public void Shutdown()
        {
            _applied = false;
            _deathProcessed = false;
            _modelReapplyPending = false;
            _spawnDelayElapsed = false;
            _lastPlayerHandle = 0;
        }

        public bool IsPlayerFreemode()
        {
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists()) return false;

            string modelHash = player.Model.Hash.ToString();
            return modelHash.Contains("MP_M_Freemode") || modelHash.Contains("MP_F_Freemode");
        }
    }

    #region Classes de Dados para Serialização

    public sealed class AppearanceData
    {
        public string ModelHash { get; set; }
        public WorldPosition Position { get; set; }
        public float Heading { get; set; }
        public int Health { get; set; }
        public int Armor { get; set; }
        public Dictionary<int, ComponentData> Components { get; set; } = new Dictionary<int, ComponentData>();
        public Dictionary<int, PropData> Props { get; set; } = new Dictionary<int, PropData>();
    }

    public sealed class ComponentData
    {
        public int Drawable { get; set; }
        public int Texture { get; set; }
        public int Palette { get; set; }
    }

    public sealed class PropData
    {
        public int Drawable { get; set; }
        public int Texture { get; set; }
    }

    #endregion
}
