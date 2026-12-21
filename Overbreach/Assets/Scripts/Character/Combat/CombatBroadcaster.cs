using System;
using System.Collections.Generic;
using Normal.Realtime.Serialization;
using Classes;
using Core.Managers;
using Interfaces;
using Cysharp.Threading.Tasks;
using Enums;
using Models;
using Normal.Realtime;
using Stats;
using UnityEngine;

namespace Character.Combat
{
    [RequireComponent(typeof(RealtimeView))]
    [RequireComponent(typeof(StatsController))]
    public class CombatBroadcaster : RealtimeComponent<CombatModel>
    {
        public delegate void DamageReceivedHandler(int attackerID, int targetID, float damage, bool isCritical, DamageType damageType);

        public static event DamageReceivedHandler OnGlobalDamageEvent;
        public event        Action<CombatHitData> OnLocalHitCaused;

        private HealthController _myHealthController;
        private uint             _nextHitID;

        private void Awake()
        {
            _myHealthController = GetComponent<HealthController>();
        }

        public void BroadcastHits(List<CombatHitData> hits)
        {
            if(hits == null) return;
            foreach(var hit in hits) BroadcastHit(hit);
        }

        public void BroadcastHit(CombatHitData hit, Vector3 destination = default)
        {
            if(model == null || !realtimeView.isOwnedLocallySelf) return;

            var stream = model.hits;
            var entry = new CombatHitModel
                        {
                            attackerEntityID = _myHealthController != null ? _myHealthController.EntityID : 0,
                            targetEntityID   = hit.TargetEntityID,
                            damageAmount     = hit.Damage,
                            isCritical       = hit.IsCritical,
                            destination      = destination,
                            damageType       = (int)hit.DamageType
                        };
            while(stream.TryGetValue(++_nextHitID, out _))
            {
            }
            uint id = _nextHitID;
            stream.Add(id, entry);
            RetireHitAsync(stream, id).Forget();
            if(hit.DamageType is not (DamageType.Heal or DamageType.Guard or DamageType.Intervene or DamageType.Swap or DamageType.Knockback))
                OnLocalHitCaused?.Invoke(hit);
        }

        // Keep only recent events in the room. Removal never applies damage.
        private async UniTask RetireHitAsync(RealtimeDictionary<CombatHitModel> stream, uint id)
        {
            await UniTask.Delay(1000, ignoreTimeScale: true, cancellationToken: destroyCancellationToken);
            if(model?.hits == stream && realtimeView.isOwnedLocallySelf)
                stream.Remove(id);
        }

        protected override void OnRealtimeModelReplaced(CombatModel previousModel, CombatModel currentModel)
        {
            if(previousModel != null)
                previousModel.hits.modelAdded -= OnHitAdded;

            // Subscribe to new additions only, never replay the initial snapshot.
            if(currentModel != null)
                currentModel.hits.modelAdded += OnHitAdded;
        }

        private void OnHitAdded(RealtimeDictionary<CombatHitModel> stream, uint id, CombatHitModel hit, bool remote)
        {
            // Support shares the reliable hit stream, but must never trigger damage or tower aggro.
            var kind = (DamageType)hit.damageType;
            if(kind is DamageType.Swap or DamageType.Knockback)
            {
                var victim = EntityRegistry.GetTransform(hit.targetEntityID);
                if(!victim || !victim.TryGetComponent(out CharacterCore hero) || !hero.IsInitialized ||
                   !hero.RealtimeView.isOwnedLocallySelf || hero.HealthController.IsDead ||
                   !TryGetComponent(out CharacterCore source) || source.PlayerTeam == Team.Neutral ||
                   source.PlayerTeam == hero.PlayerTeam || hero.PlayerTeam == Team.Neutral) return;
                if(kind == DamageType.Swap && source.CombatSystem is RiftwalkerCombat &&
                   (hero.transform.position - hit.destination).sqrMagnitude <= 30f * 30f)
                    hero.Warp(hit.destination);
                if(kind == DamageType.Knockback && source.CombatSystem is DragonKnightCombat)
                    hero.Blink(Vector3.ProjectOnPlane(hero.transform.position - hit.destination, Vector3.up), 4f);
                return;
            }
            if(kind == DamageType.Burn)
            {
                var target = EntityRegistry.GetTransform(hit.targetEntityID);
                if(target && target.TryGetComponent(out StatusEffectController effects)) effects.RefreshBurn();
            }
            if(kind is DamageType.Heal or DamageType.Guard or DamageType.Intervene)
            {
                var target = EntityRegistry.GetTransform(hit.targetEntityID);
                if(!target || !target.TryGetComponent(out HealthController health) || health.IsDead ||
                   !health.realtimeView.isOwnedLocallySelf || hit.damageAmount <= 0f) return;
                var team = GetComponent<ITeamable>()?.Team ?? Team.Neutral;
                if(team == Team.Neutral || target.GetComponent<ITeamable>()?.Team != team) return;
                if(kind == DamageType.Intervene)
                {
                    if(GetComponent<PaladinCombat>() && (target.GetComponent<CharacterCore>() ||
                                                         target.TryGetComponent<AI.MinionSync>(out var minion) && minion.IsActive))
                        health.Shield(PaladinCombat.ShieldAmount);
                }
                else if(kind == DamageType.Heal) health.Heal(hit.damageAmount);
                else if(target.TryGetComponent(out StatusEffectController effects))
                    effects.ApplyEffect(StatusEffectType.Guard, new List<(StatType, StatModifier)>
                                                                {
                                                                    (StatType.Armor, new StatModifier(hit.damageAmount, StatModType.Flat, 100, effects))
                                                                }, 5f);
                return;
            }
            OnGlobalDamageEvent?.Invoke(hit.attackerEntityID, hit.targetEntityID, hit.damageAmount,
                hit.isCritical, (DamageType)hit.damageType);
        }
    }
}
