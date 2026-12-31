using System;
using System.Collections.Generic;
using Extinction.Core;
using GTA;
using GTA.Native;

namespace Extinction.World.Events.Adapters
{
    /// <summary>
    /// Shared adapter helper for motorized hostile events (Hunters, Raiders
    /// and Convoy): hostile relationship group + alertness/combat attitude,
    /// squad PedGroups, dynamic blips and per-ped cleanup primitives. Each
    /// event adapter owns one instance so PedGroups are isolated per event.
    /// </summary>
    internal sealed class HostileMotorizedAdapter
    {
        private readonly EventManager _manager;
        private readonly Dictionary<int, PedGroup> _groups = new Dictionary<int, PedGroup>();
        private RelationshipGroup _group;
        private int _linkedPlayerGroup;
        private bool _relationshipsReady;

        public HostileMotorizedAdapter(EventManager manager)
        {
            _manager = manager ?? throw new ArgumentNullException(nameof(manager));
        }

        /// <summary>
        /// Puts a ped in the shared hostile relationship group and applies the
        /// AlwaysFight/FullyAlert combat attitude. Idempotent.
        /// </summary>
        public void ApplyHostileAttitude(Ped ped)
        {
            if (ped == null) return;
            var group = EnsureGroup();
            try
            {
                if (!ped.Exists()) return;
                if (group != null) ped.RelationshipGroup = group;
                Function.Call(Hash.SET_PED_ALERTNESS, ped, HostileMotorizedPolicy.FullyAlert);
                Function.Call(Hash.SET_PED_COMBAT_ATTRIBUTES, ped, HostileMotorizedPolicy.AlwaysFightAttribute, true);
                Function.Call(Hash.SET_PED_COMBAT_ATTRIBUTES, ped, HostileMotorizedPolicy.CanFightArmedAttribute, true);
            }
            catch (Exception ex)
            {
                _manager.Logger.Debug("Hostile attitude failed: {0}", ex.Message);
            }
            if (group != null) EnsureRelationships(group);
        }

        private RelationshipGroup EnsureGroup()
        {
            if (_group != null) return _group;
            try
            {
                string name = HostileMotorizedPolicy.RelationshipGroupName(_manager._hostileRelationshipGroup);
                _group = GTA.World.AddRelationshipGroup(name);
            }
            catch (Exception ex)
            {
                _manager.Logger.Debug("Hostile relationship group failed: {0}", ex.Message);
            }
            return _group;
        }

        private void EnsureRelationships(RelationshipGroup group)
        {
            if (group == null) return;
            try
            {
                int playerGroup = 0;
                var player = GamePlayer.TryGetPed();
                if (player != null && player.Exists()) playerGroup = player.RelationshipGroup.Hash;
                if (_relationshipsReady && playerGroup != 0 && _linkedPlayerGroup == playerGroup) return;

                int hostile = group.Hash;
                int zombies = GTA.World.AddRelationshipGroup("EXT_ZOMBIES").Hash;
                int survivors = GTA.World.AddRelationshipGroup("EXT_SURVIVORS").Hash;
                int bandits = GTA.World.AddRelationshipGroup("EXT_BANDITS").Hash;
                if (playerGroup != 0)
                {
                    SetRelation(Relationship.Hate, hostile, playerGroup);
                    SetRelation(Relationship.Hate, playerGroup, hostile);
                }
                SetRelation(Relationship.Hate, hostile, zombies);
                SetRelation(Relationship.Hate, zombies, hostile);
                SetRelation(Relationship.Hate, hostile, survivors);
                SetRelation(Relationship.Hate, survivors, hostile);
                SetRelation(Relationship.Hate, hostile, bandits);
                SetRelation(Relationship.Hate, bandits, hostile);
                _linkedPlayerGroup = playerGroup;
                _relationshipsReady = playerGroup != 0;
            }
            catch (Exception ex)
            {
                _manager.Logger.Debug("Hostile relationship failed: {0}", ex.Message);
            }
        }

        private static void SetRelation(Relationship rel, int a, int b)
        {
            try { Function.Call(Hash.SET_RELATIONSHIP_BETWEEN_GROUPS, rel, a, b); }
            catch { }
        }

        public Blip CreateEntityBlip(Entity entity, BlipSprite sprite, BlipColor color, string name, string label)
        {
            try
            {
                if (entity == null || !entity.Exists()) return null;
                var blip = Function.Call<Blip>(Hash.ADD_BLIP_FOR_ENTITY, entity.Handle);
                blip.Sprite = sprite;
                blip.Color = color;
                if (!string.IsNullOrEmpty(name)) blip.Name = name;
                return blip;
            }
            catch (Exception ex)
            {
                _manager.Logger.Debug("{0} blip failed: {1}", label, ex.Message);
                return null;
            }
        }

        public Blip CreatePedBlip(Ped ped)
        {
            return CreateEntityBlip(ped, BlipSprite.Enemy, BlipColor.Red,
                HostileMotorizedPolicy.PedBlipName, "Hostile ped");
        }

        public void SetBlipAlpha(Blip blip, int alpha)
        {
            try
            {
                if (blip == null) return;
                if (alpha < 0) alpha = 0;
                if (alpha > 255) alpha = 255;
                blip.Alpha = alpha;
            }
            catch { }
        }

        public void BindGroup(Ped leader, IReadOnlyList<Ped> members, int maxMembers)
        {
            maxMembers = HostileMotorizedPolicy.ClampPedGroupMax(maxMembers);
            if (leader == null || maxMembers <= 0) return;
            int key;
            try
            {
                if (!leader.Exists()) return;
                key = leader.Handle;
            }
            catch { return; }
            ReleaseGroup(key);
            try
            {
                var group = new PedGroup();
                group.Add(leader, true);
                int count = 1;
                if (members != null)
                {
                    for (int i = 0; i < members.Count; i++)
                    {
                        var member = members[i];
                        if (member == null || ReferenceEquals(member, leader)) continue;
                        if (!HostileMotorizedPolicy.ShouldJoinGroup(count, maxMembers)) break;
                        try
                        {
                            if (!member.Exists()) continue;
                            group.Add(member, false);
                            count++;
                        }
                        catch { }
                    }
                }
                _groups[key] = group;
            }
            catch (Exception ex)
            {
                _manager.Logger.Debug("Hostile ped group bind failed: {0}", ex.Message);
            }
        }

        public void ReleaseGroup(Ped leader)
        {
            if (leader == null) return;
            int key;
            try { key = leader.Handle; }
            catch { return; }
            ReleaseGroup(key);
        }

        private void ReleaseGroup(int key)
        {
            PedGroup group;
            if (!_groups.TryGetValue(key, out group)) return;
            _groups.Remove(key);
            try
            {
                if (group != null && group.Exists()) group.Delete();
            }
            catch { }
        }

        public bool IsInVehicle(Ped ped)
        {
            try { return ped != null && ped.Exists() && ped.IsInVehicle(); }
            catch { return false; }
        }

        public bool IsInCombat(Ped ped)
        {
            try { return ped != null && ped.Exists() && ped.IsInCombat; }
            catch { return false; }
        }

        public WorldPosition PedPos(Ped ped)
        {
            try
            {
                if (ped == null || !ped.Exists()) return WorldPosition.Zero;
                return EventManager.ToWorld(ped.Position);
            }
            catch { return WorldPosition.Zero; }
        }
    }
}
