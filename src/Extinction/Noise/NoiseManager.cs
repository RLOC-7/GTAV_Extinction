using System;
using Extinction.Core;
using GTA;
using GTA.Native;

namespace Extinction.Noise
{
    /// <summary>
    /// Game adapter that turns the player's actions around the world into
    /// <see cref="NoiseEvent"/>s on the shared <see cref="NoiseEventBus"/>.
    /// Runs at a modest cadence and throttles each source so continuous fire
    /// does not spam the bus. Also the service zombies and hordes resolve to
    /// query what they can hear.
    /// </summary>
    public sealed class NoiseManager : IGameSystem, IFrequencyTickable
    {
        private readonly GameContext _context;
        private NoiseConfig _config = new NoiseConfig();

        private bool _wasShooting;
        private bool _wasInMovingVehicle;
        private long _lastGunshotMs;
        private long _lastFootstepMs;
        private long _lastVehicleIdleMs;
        private long _lastVehicleAccelMs;
        private long _lastVehicleSpeedMs;
        private long _lastVehicleHonkMs;
        private long _lastVehicleCrashMs;
        private float _lastVehicleSpeed;
        private long _flareUntilMs;
        private long _lastFlareEmitMs;
        private WorldPosition _flarePos;
        private Survival.SurvivalManager _survivalManager;

        /// <summary>Initializes the noise system bound to a game context.</summary>
        public NoiseManager(GameContext context)
        {
            _context = context;
        }

        /// <inheritdoc />
        public TickFrequency TickFrequency => TickFrequency.Slow;

        /// <summary>The shared event bus used by every listener.</summary>
        public NoiseEventBus Bus { get; private set; }

        /// <summary>Master switch; when off no noise is emitted or heard.</summary>
        public bool Enabled { get; set; } = true;

        /// <summary>Max distance at which a zombie can pick up a noise.</summary>
        public float HearingDistance => _config.HearingDistance;

        private Logger Logger => _context.Logger;

        /// <inheritdoc />
        public void Initialize()
        {
            var config = _context.Configuration;

            _config = new NoiseConfig
            {
                Enabled = config.GetBool("Noise", "Enabled", true),
                GunshotRadius = ReadFloat(config, "Noise", "GunshotRadius", 90f),
                SilencerRadius = Math.Max(0f, ReadFloat(config, "Noise", "SilencerRadius", 15f)),
                GunshotCooldownMs = config.GetInt("Noise", "GunshotCooldownMs", 150),
                FootstepRadius = ReadFloat(config, "Noise", "FootstepRadius", 25f),
                FootstepCooldownMs = config.GetInt("Noise", "FootstepCooldownMs", 1000),
                VehicleRadius = ReadFloat(config, "Noise", "VehicleRadius", 45f),
                VehicleCooldownMs = config.GetInt("Noise", "VehicleCooldownMs", 1000),
                HearingDistance = ReadFloat(config, "Noise", "HearingDistance", 80f),
                EventLifetimeMs = config.GetInt("Noise", "EventLifetimeMs", 4000),
                FlareRadius = ReadFloat(config, "Noise", "FlareRadius", 60f),
                FlareLifetimeMs = config.GetInt("Noise", "FlareLifetimeMs", 30000),
                FlareRefreshMs = config.GetInt("Noise", "FlareRefreshMs", 3000),
                FlareThrowDistance = ReadFloat(config, "Noise", "FlareThrowDistance", 20f)
            };

            Enabled = _config.Enabled;
            Bus = new NoiseEventBus(128, _config.EventLifetimeMs);

            try { _survivalManager = _context.Services.Resolve<Survival.SurvivalManager>(); } catch { }

            Logger.Info(
                "Noise system initialized (enabled={0}, gunshot={1}m, footstep={2}m, vehicle={3}m, hearing={4}m).",
                Enabled,
                _config.GunshotRadius,
                _config.FootstepRadius,
                _config.VehicleRadius,
                _config.HearingDistance);
        }

        /// <inheritdoc />
        public void Tick()
        {
            Bus.Expire((long)Environment.TickCount);

            if (!Enabled)
            {
                return;
            }

            var player = GamePlayer.TryGetPed(_context.Logger);
            if (player == null || !player.Exists())
            {
                return;
            }

            var nowMs = (long)Environment.TickCount;
            var position = ToWorld(player.Position);

            float stealthScale = StealthNoiseScale();
            var shooting = player.IsShooting;
            var weaponName = CurrentWeaponName(player);
            bool shootingEdge = shooting && !_wasShooting;
            if (shootingEdge && Core.GameClock.ElapsedMs(nowMs, _lastGunshotMs) >= _config.GunshotCooldownMs)
            {
                double radius = CurrentWeaponSuppressed(player)
                    ? _config.SilencerRadius
                    : WeaponNoisePolicy.GunshotRadius(weaponName, _config.GunshotRadius);
                Emit(NoiseType.Gunshot, position, (float)radius * stealthScale);
                _lastGunshotMs = nowMs;

                // Weapon durability wear on shot.
                if (_survivalManager != null && !string.IsNullOrEmpty(weaponName))
                {
                    string weaponId = "WEAPON_" + weaponName.ToUpperInvariant();
                    var isHeavy = WeaponNoisePolicy.IsHeavyWeapon(weaponName);
                    _survivalManager.WearWeapon(weaponId, isHeavy);
                }
            }

            _wasShooting = shooting;

            if (FlareNoisePolicy.ShouldStart(weaponName, shootingEdge))
            {
                var fwd = player.ForwardVector;
                _flarePos = FlareNoisePolicy.Landing(position.X, position.Y, position.Z, fwd.X, fwd.Y, _config.FlareThrowDistance);
                _flareUntilMs = nowMs + _config.FlareLifetimeMs;
            }

            if (FlareNoisePolicy.IsActive(nowMs, _flareUntilMs)
                && FlareNoisePolicy.ShouldRefresh(nowMs, _lastFlareEmitMs, _config.FlareRefreshMs))
            {
                Emit(NoiseType.Flare, _flarePos, _config.FlareRadius * stealthScale);
                _lastFlareEmitMs = nowMs;
            }
            else if (!FlareNoisePolicy.IsActive(nowMs, _flareUntilMs))
            {
                _lastFlareEmitMs = 0;
            }

            var inVehicle = player.IsInVehicle();
            var vehicleSpeed = 0f;
            var engineRunning = false;
            var collided = false;
            var honking = false;

            if (inVehicle)
            {
                var vehicle = player.CurrentVehicle;
                if (vehicle != null && vehicle.Exists())
                {
                    engineRunning = vehicle.IsEngineRunning;
                    vehicleSpeed = vehicle.Speed;
                    try { collided = Function.Call<bool>(Hash.HAS_ENTITY_COLLIDED_WITH_ANYTHING, vehicle); } catch { collided = false; }
                    // Honk detection via native removed: hash 0x1219EB83E6E88347 (IS_VEHICLE_HORN_ON)
                    // does not exist in SHVDN3 and causes a crash on vehicle enter.
                    honking = false;
                }
            }

            var isIdling = engineRunning && vehicleSpeed <= 1f;
            var isAccelerating = engineRunning && vehicleSpeed > 1f && vehicleSpeed < 20f && _lastVehicleSpeed > 0f && vehicleSpeed > _lastVehicleSpeed;
            var isSpeeding = engineRunning && vehicleSpeed >= 20f;
            var isMoving = engineRunning && vehicleSpeed > 1f;

            // Idle: motor ligado, parado.
            if (isIdling && Core.GameClock.ElapsedMs(nowMs, _lastVehicleIdleMs) >= _config.VehicleIdleCooldownMs)
            {
                Emit(NoiseType.Vehicle, position, _config.VehicleIdleRadius * stealthScale);
                _lastVehicleIdleMs = nowMs;
            }

            // Acceleration: ganhando velocidade.
            if (isAccelerating && Core.GameClock.ElapsedMs(nowMs, _lastVehicleAccelMs) >= _config.VehicleAccelCooldownMs)
            {
                Emit(NoiseType.Vehicle, position, _config.VehicleAccelRadius * stealthScale);
                _lastVehicleAccelMs = nowMs;
            }

            // High speed: veículo em movimento rápido.
            if (isSpeeding && Core.GameClock.ElapsedMs(nowMs, _lastVehicleSpeedMs) >= _config.VehicleSpeedCooldownMs)
            {
                Emit(NoiseType.Vehicle, position, _config.VehicleSpeedRadius * stealthScale);
                _lastVehicleSpeedMs = nowMs;
            }

            // Horn: buzina.
            if (honking && Core.GameClock.ElapsedMs(nowMs, _lastVehicleHonkMs) >= _config.VehicleHonkCooldownMs)
            {
                Emit(NoiseType.Vehicle, position, _config.VehicleHonkRadius * stealthScale);
                _lastVehicleHonkMs = nowMs;
            }

            // Crash: colisão detectada.
            if (collided && Core.GameClock.ElapsedMs(nowMs, _lastVehicleCrashMs) >= _config.VehicleCrashCooldownMs)
            {
                Emit(NoiseType.Vehicle, position, _config.VehicleCrashRadius * stealthScale);
                _lastVehicleCrashMs = nowMs;
            }

            _lastVehicleSpeed = vehicleSpeed;
            _wasInMovingVehicle = isMoving;

            var sprinting = !inVehicle && player.IsSprinting;
            var running = !inVehicle && !sprinting && player.IsRunning;
            var walking = !inVehicle && !sprinting && !running && player.IsWalking;
            double stepRadius = WeaponNoisePolicy.MovementRadius(sprinting, running, walking);
            if (stepRadius > 0 && Core.GameClock.ElapsedMs(nowMs, _lastFootstepMs) >= _config.FootstepCooldownMs)
            {
                Emit(NoiseType.Footstep, position, (float)stepRadius * stealthScale);
                _lastFootstepMs = nowMs;
            }
        }

        /// <inheritdoc />
        public void Shutdown()
        {
            Bus?.Clear();
            Logger.Debug("Noise system shut down.");
        }

        private static bool CurrentWeaponSuppressed(Ped player)
        {
            try
            {
                var arg = new GTA.Native.OutputArgument();
                GTA.Native.Function.Call(GTA.Native.Hash.GET_CURRENT_PED_WEAPON, player, arg, true);
                uint current = arg.GetResult<uint>();
                foreach (var component in Survival.WeaponSuppressorPolicy.SuppressorComponents)
                {
                    try
                    {
                        if (GTA.Native.Function.Call<bool>(GTA.Native.Hash.HAS_PED_GOT_WEAPON_COMPONENT, player, current, component))
                            return true;
                    }
                    catch { }
                }
            }
            catch { }
            return false;
        }

        private static string CurrentWeaponName(Ped player)
        {
            try
            {
                var arg = new GTA.Native.OutputArgument();
                GTA.Native.Function.Call(GTA.Native.Hash.GET_CURRENT_PED_WEAPON, player, arg, true);
                return Enum.GetName(typeof(GTA.WeaponHash), arg.GetResult<uint>());
            }
            catch { return null; }
        }

        private Progression.ProgressionManager _progressionManager;

        private float StealthNoiseScale()
        {
            try
            {
                if (_progressionManager == null) _progressionManager = _context.Services.Resolve<Progression.ProgressionManager>();
                if (_progressionManager == null) return 1f;
                return (float)Math.Max(0.5, 1.0 - _progressionManager.SkillBonus(Progression.SkillId.Stealth));
            }
            catch { return 1f; }
        }

        /// <summary>Registers a noise occurrence on the shared bus.</summary>
        public void Emit(NoiseType type, WorldPosition position, float radius)
        {
            if (!Enabled || Bus == null)
            {
                return;
            }

            Bus.Add(new NoiseEvent(type, position, radius, (long)Environment.TickCount));
        }

        /// <summary>Debug helper: fires a loud gunshot noise at the player.</summary>
        public void EmitBurst()
        {
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists())
            {
                return;
            }

            Emit(NoiseType.Gunshot, ToWorld(player.Position), _config.GunshotRadius);
        }

        /// <summary>
        /// Queries the loudest noise a listener can hear right now. Returns
        /// false when nothing is hearable.
        /// </summary>
        public bool TryHearLoudest(
            WorldPosition listener,
            long nowMs,
            float maxHearingDistance,
            out NoiseEvent heard,
            out float distance)
        {
            if (!Enabled || Bus == null)
            {
                heard = default;
                distance = float.MaxValue;
                return false;
            }

            return Bus.TryHearLoudest(listener, nowMs, maxHearingDistance, out heard, out distance);
        }

        private static WorldPosition ToWorld(GTA.Math.Vector3 v)
        {
            return new WorldPosition(v.X, v.Y, v.Z);
        }

        private static float ReadFloat(Configuration config, string section, string key, float fallback)
        {
            return (float)config.GetDouble(section, key, fallback);
        }
    }
}