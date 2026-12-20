using Extinction.Core;
using GTA;
using GTA.Math;
using GTA.Native;

namespace Extinction.World.Events.Adapters
{
    internal sealed class LootersWorldAdapter : ILootersWorld
    {
        private readonly EventManager _manager;

        public LootersWorldAdapter(EventManager manager) { _manager = manager; }

        public WorldPosition? NearestSpot(WorldPosition playerPos, float radius)
        {
            var loot = _manager.Loot();
            if (loot == null) return null;
            return loot.NearestSpotPosition(playerPos, radius);
        }

        public WorldPosition? RingPoint(WorldPosition center, float minD, float maxD)
        {
            return _manager.RingPoint(center, minD, maxD);
        }

        public Ped SpawnPed(string model, WorldPosition pos)
        {
            return _manager.SpawnPed(model, pos, 0f);
        }

        public void MakeMission(Ped ped)
        {
            try { Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, ped, true, true); } catch { }
        }

        public bool IsAlive(Ped ped)
        {
            try { return ped != null && ped.Exists() && !ped.IsDead; } catch { return false; }
        }

        public WorldPosition PedPos(Ped ped) => EventManager.ToWorld(ped.Position);

        public void OrderCombat(Ped ped, Ped player)
        {
            try { Function.Call(Hash.TASK_COMBAT_PED, ped, player, 0, 16); } catch { }
        }

        public void OrderGo(Ped ped, WorldPosition target, float speed)
        {
            try { Function.Call(Hash.TASK_GO_STRAIGHT_TO_COORD, ped, target.X, target.Y, target.Z, speed, 10000, 0f, 0.5f); } catch { }
        }

        public void Wander(Ped ped)
        {
            try { ped.Task.WanderAround(); } catch { }
        }

        public void Release(Ped ped) => EventManager.DeleteAndUnregister(_manager, ped);

        public bool StripSpot(WorldPosition target, long nowMs, float radius)
        {
            var loot = _manager.Loot();
            if (loot == null) return false;
            return loot.ForceCooldownNearest(target, nowMs, radius);
        }

        public bool HasLineOfSight(WorldPosition from, WorldPosition to)
        {
            try
            {
                // HAS_LOS_BETWEEN_COORDS native (0x022491E3)
                return Function.Call<bool>((Hash)0x022491E3,
                    from.X, from.Y, from.Z,
                    to.X, to.Y, to.Z,
                    false, false, false, false, false);
            }
            catch { return false; }
        }

        public bool IsSafePosition(WorldPosition pos)
        {
            try { return _manager.IsPositionSafe(pos); } catch { return false; }
        }

        public void Notify(string text) => _manager.NotifyEvent(text);
    }
}
