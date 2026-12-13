using System;
using Extinction.Core;

namespace Extinction.World.Events
{
    /// <summary>
    /// Posts the escort that guards a landed supply drop: the military guard
    /// squad plus its Jeep, and the optional hostile wave converging on the
    /// same point. Peds and vehicles are registered on the drop itself, so
    /// <see cref="SupplyDropEvent"/> and <see cref="AirdropEvac"/> keep
    /// owning their lifetime; every game call goes through
    /// <see cref="ISupplyDropWorld"/>.
    /// </summary>
    internal sealed class AirdropGuards
    {
        private readonly GameContext _context;
        private readonly SupplyDropConfig _config;
        private readonly Random _rng;
        private readonly ISupplyDropWorld _world;

        public AirdropGuards(GameContext context, SupplyDropConfig config, Random rng, ISupplyDropWorld world)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _rng = rng ?? throw new ArgumentNullException(nameof(rng));
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        /// <summary>Posts the guard squad (and its Jeep) at the landing point.</summary>
        public void Spawn(AirdropDropState drop)
        {
            if (_config.GuardCount <= 0) return;
            var guards = _world.SpawnGuards(drop.Target);
            if (guards == null) return;
            foreach (var guard in guards) drop.Peds.Add(guard);
            var jeep = _world.SpawnJeep(drop.Target);
            if (jeep != null) drop.Vehicles.Add(jeep);
            _context.Logger.Info("Event: {0} military guards at drop.", _config.GuardCount);
        }

        /// <summary>
        /// Rolls the hostile wave (chance read live from the ini) and reports
        /// how many are converging.
        /// </summary>
        public void MaybeSpawnHostiles(AirdropDropState drop)
        {
            double chance = _world.HostilesChance();
            if (_rng.NextDouble() >= chance) return;
            int count = SupplyDropPolicy.RollHostiles(_rng.NextDouble(), _config.HostileMin, _config.HostileMax);
            var hostiles = _world.SpawnHostiles(drop.Target, count);
            if (hostiles == null) return;
            foreach (var hostile in hostiles) drop.Peds.Add(hostile);
            if (hostiles.Count > 0)
            {
                _context.Logger.Info("Event: {0} hostiles converging on drop.", hostiles.Count);
                _world.Notify(_config.NotifyHostiles);
            }
        }
    }
}
