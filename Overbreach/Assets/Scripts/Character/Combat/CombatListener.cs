using System.Collections.Generic;
using Classes;
using Enums;
using Normal.Realtime;
using Stats;
using UnityEngine;

namespace Character.Combat
{
    [RequireComponent(typeof(RealtimeView))]
    [RequireComponent(typeof(HealthController))]
    [RequireComponent(typeof(StatusEffectController))]
    public class CombatListener : MonoBehaviour
    {
        private RealtimeView           _realtimeView;
        private HealthController       _healthController;
        private StatusEffectController _statusEffectController;

        private void Awake()
        {
            _realtimeView           = GetComponent<RealtimeView>();
            _healthController       = GetComponent<HealthController>();
            _statusEffectController = GetComponent<StatusEffectController>();
        }

        private void OnEnable()
        {
            CombatBroadcaster.OnGlobalDamageEvent += HandleDamageEvent;
        }

        private void OnDisable()
        {
            CombatBroadcaster.OnGlobalDamageEvent -= HandleDamageEvent;
        }

        private void HandleDamageEvent(int attackerID, int targetID, float damage, bool isCritical, DamageType damageType)
        {
            if(!_realtimeView.isOwnedLocallySelf) return;

            if(_healthController.EntityID == targetID)
            {
                //Debug.Log($"<color=red>[HIT]</color> Entity {targetID} hasar aldı. Vuran: {attackerID}, Miktar: {damage}");
                _healthController.TakeDamage(damage, isCritical, attackerID);

                ProcessStatusEffects(damageType);
            }
        }

        private void ProcessStatusEffects(DamageType damageType)
        {
            // İleride farklı hasar tipleri (Örn: Ateş için Burn, Elektrik için Stun) geldiğinde 
            // buradaki Switch yapısını genişletebilirsin.
            switch(damageType)
            {
                case DamageType.Ice:
                    ApplyCryoSlow();
                    break;
                case DamageType.Brambles:
                    _statusEffectController?.ApplyEffect(StatusEffectType.Brambles,
                        new List<(StatType, StatModifier)>
                        {
                            (StatType.MoveSpeed, new StatModifier(-0.65f, StatModType.PercentAdd, 200, _statusEffectController))
                        }, 2.5f);
                    break;
            }
        }

        private void ApplyCryoSlow()
        {
            var cryoModifiers = new List<(StatType, StatModifier)>
                                {
                                    (StatType.MoveSpeed, new StatModifier(-0.30f, StatModType.PercentAdd, 200, this)),  // %30 Yavaşlatma
                                    (StatType.AttackSpeed, new StatModifier(-0.20f, StatModType.PercentAdd, 200, this)) // %20 Saldırı Hızı Düşürme
                                };

            _statusEffectController.ApplyEffect(StatusEffectType.CryoSlow, cryoModifiers, 3.0f);
        }
    }
}
