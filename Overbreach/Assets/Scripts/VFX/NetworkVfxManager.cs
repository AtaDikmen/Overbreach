using System.Collections.Generic;
using Enums;
using Models;
using Normal.Realtime;
using Normal.Realtime.Serialization;
using UnityEngine;
using VContainer;

namespace VFX
{
    public class NetworkVfxManager : RealtimeComponent<VfxModel>
    {
        private          VfxPoolManager                  _poolManager;
        private readonly Queue<(uint id, float expires)> _sent = new();
        private          ushort                          _sequence;

        [Inject]
        public void Construct(VfxPoolManager poolManager) => _poolManager = poolManager;

        public void BroadcastVfx(VfxType type, Vector3 pos, Quaternion rot, int attachedEntityId = 0, Vector3 scale = default)
        {
            Send(type, pos, rot, attachedEntityId, false, scale: scale);
        }

        public void BroadcastStopVfx(VfxType type, int attachedEntityId)
        {
            Send(type, Vector3.zero, Quaternion.identity, attachedEntityId, true);
        }

        public void BroadcastTransit(Vector3 from, Vector3 to, bool gate) =>
            Send(gate ? VfxType.GateTransit : VfxType.RiftBlink, from, Quaternion.identity, 0, false, to);

        public void BroadcastTeslaArc(Vector3 start, Vector3 end, int bounce)
        {
            Send(VfxType.Chain_Tesla, start, Quaternion.identity, 0, false, end, bounce);
        }

        // Keep the caster and target distinct, even when two mages mark the same enemy.
        public void BroadcastRune(VfxType type, int caster, int target, int stacks, float duration) =>
            Send(type, Vector3.zero, Quaternion.identity, caster, false, bounce: target,
                scale: new Vector3(stacks, duration, 0));

        public void BroadcastSentryShot(int owner, Vector3 origin, Vector3 end, int bounce) =>
            Send(VfxType.SentryShot, origin, Quaternion.identity, owner, false, end, bounce);

        private void Send(VfxType type,             Vector3 position,   Quaternion rotation, int entity, bool stop,
            Vector3               arcEnd = default, int     bounce = 0, Vector3    scale = default)
        {
            if(model == null || type == VfxType.None || realtime.clientID < 0) return;

            // Multiple clients share this manager. Keep each sender's keys separate.
            uint prefix = (uint)realtime.clientID << 16;
            uint id     = prefix | ++_sequence;
            if(model.events.TryGetValue(id, out _)) return;

            model.events.Add(id, new VfxEventModel
                                 {
                                     typeId = (int)type, position = position, rotation = rotation, entityId = entity, stop = stop,
                                     arcEnd = arcEnd, bounce      = bounce, scale      = scale
                                 });
            _sent.Enqueue((id, Time.unscaledTime + 1f));
        }

        private void Update()
        {
            while(_sent.Count > 0 && _sent.Peek().expires <= Time.unscaledTime)
                model.events.Remove(_sent.Dequeue().id);
        }

        protected override void OnRealtimeModelReplaced(VfxModel previousModel, VfxModel currentModel)
        {
            _sent.Clear();
            if(previousModel != null) previousModel.events.modelAdded -= OnEvent;
            if(currentModel != null) currentModel.events.modelAdded   += OnEvent;
        }

        private void OnEvent(RealtimeDictionary<VfxEventModel> events, uint id, VfxEventModel entry, bool remote)
        {
            var type = (VfxType)entry.typeId;
            if(entry.stop) _poolManager.StopVfx(type, entry.entityId);
            else if(type is VfxType.MageLeap or VfxType.MeteorShower or VfxType.Status_MageSecondary or VfxType.Skill_Detonation)
            {
                var hero = Core.Managers.EntityRegistry.GetTransform(entry.entityId);
                if(hero && hero.TryGetComponent<MageEffects>(out var mage))
                    mage.Play(type, entry.position, entry.bounce, entry.scale);
            }
            else if(type is VfxType.EvasiveRoll or VfxType.BowCharge or VfxType.BowRelease or VfxType.BowCancel)
            {
                // The owner starts the pose immediately, before sending the event.
                if(!remote) return;
                var hero = Core.Managers.EntityRegistry.GetTransform(entry.entityId);
                if(hero && hero.TryGetComponent<Character.Animation.ArcherEffects>(out var effects))
                    effects.Play(type, entry.rotation, entry.scale.x);
            }
            else if(type == VfxType.RocketBoots)
            {
                var hero = Core.Managers.EntityRegistry.GetTransform(entry.entityId);
                if(hero && hero.TryGetComponent<Character.Combat.EngineerCombat>(out var engineer))
                    engineer.IgniteBoots();
            }
            else if(type == VfxType.GhostStep)
            {
                var hero = Core.Managers.EntityRegistry.GetTransform(entry.entityId);
                if(hero && hero.TryGetComponent<Character.Combat.NecromancerCombat>(out var necromancer))
                    necromancer.EnterGhostForm();
            }
            else if(type == VfxType.LeafStorm)
            {
                var hero = Core.Managers.EntityRegistry.GetTransform(entry.entityId);
                if(hero && hero.TryGetComponent<Character.Combat.DruidCombat>(out var druid))
                    druid.PlayLeafStorm(_poolManager);
            }
            else if(type is VfxType.GateTransit or VfxType.RiftBlink)
                HeroPulse.Transit(entry.position, entry.arcEnd, type == VfxType.GateTransit);
            else if(type == VfxType.RiftImpact)
                HeroPulse.RiftImpact(entry.position, entry.rotation);
            else if(type == VfxType.DragonWave)
                HeroPulse.Wave(entry.position, entry.rotation, entry.scale.x, entry.scale.y, entry.scale.z > 0);
            else if(type == VfxType.SentryShot)
                _poolManager.PlaySentryShot(entry.entityId, entry.position, entry.arcEnd, entry.bounce);
            else if(type == VfxType.Chain_Tesla)
                _poolManager.PlayTeslaArc(entry.position, entry.arcEnd, entry.bounce);
            else _poolManager.PlayVfx(type, entry.position, entry.rotation, entry.entityId, entry.scale);
        }
    }
}
