using System;
using System.Drawing;
using Extinction.Core;
using Extinction.UI;
using GTA;
using GTA.Math;
using GTA.Native;
using GTA.UI;

namespace Extinction.Survivors
{
    /// <summary>
    /// Recruits neutral street peds as followers by proximity prompt (press
    /// ENTER near a civilian). Pure game adapter; rules live in
    /// <see cref="SurvivorPolicy"/> and <see cref="SurvivorManager"/>.
    /// </summary>
    public sealed class StreetRecruitment : IGameSystem, IFrequencyTickable
    {
        private readonly GameContext _context;
        private const float InteractDistance = 1.5f;
        private const string PromptLabel = "E Recrutar ped";

        private bool _enabled = true;
        private Logger Logger => _context.Logger;

        public StreetRecruitment(GameContext context) { _context = context; }

        public TickFrequency TickFrequency => TickFrequency.EveryFrame;

        public bool Enabled
        {
            get => _enabled;
            set { _enabled = value; }
        }

        public void Initialize()
        {
            _enabled = _context.Configuration.GetBool("Survivors", "StreetRecruitmentEnabled", true);
            Logger.Info("Street recruitment initialized (enabled={0}).", _enabled);
        }

        public void Tick()
        {
            if (!_enabled) return;
            var player = GamePlayer.TryGetPed(_context.Logger);
            if (player == null || !player.Exists() || player.IsDead || player.IsInVehicle()) return;

            var playerPos = ToWorld(player.Position);
            Ped closest = null;
            float closestDist = InteractDistance;

            Ped[] nearby;
            try { nearby = GTA.World.GetNearbyPeds(player.Position, InteractDistance + 1f); }
            catch { return; }

            foreach (var ped in nearby)
            {
                try
                {
                    if (ped == null || !ped.Exists() || ped.IsDead) continue;
                    if (ped.Handle == player.Handle) continue;
                    if (ped.IsInCombatAgainst(player)) continue;
                    if (World.AnimalPed.IsAnimal(ped)) continue;
                    if (Function.Call<bool>(Hash.IS_ENTITY_A_MISSION_ENTITY, ped)) continue;

                    var survivorMgr = _context.Services.Resolve<SurvivorManager>();
                    if (survivorMgr != null && survivorMgr.IsSurvivor(ped.Handle)) continue;

                    float d = playerPos.DistanceTo(ToWorld(ped.Position));
                    if (d < closestDist) { closestDist = d; closest = ped; }
                }
                catch { }
            }

            if (closest == null) return;

            try
            {
                Game.DisableControlThisFrame(Control.Enter);
                MenuChrome.DrawPrompt(MenuTheme.Default(), PromptLabel, new PointF(640f, 560f), 0.35f);

                if (Game.IsControlJustPressed(Control.Enter))
                {
                    var survivorMgr = _context.Services.Resolve<SurvivorManager>();
                    if (survivorMgr == null) return;
                    if (!survivorMgr.RecruitStreetPed(closest))
                    {
                        if (survivorMgr.FollowerCount >= survivorMgr.GetMaxFollowers())
                            Notify.Show($"Grupo cheio ({survivorMgr.FollowerCount}/{survivorMgr.GetMaxFollowers()})");
                    }
                }
            }
            catch { }
        }

        public void Shutdown()
        {
        }

        private static WorldPosition ToWorld(Vector3 v) => new WorldPosition(v.X, v.Y, v.Z);
    }
}
