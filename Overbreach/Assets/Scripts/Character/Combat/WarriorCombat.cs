using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using Classes;
using Interfaces;
using Normal.Realtime;

namespace Character.Combat
{
    public class WarriorCombat : CharacterCombat
    {
        [Header("Warrior Stats")]
        [SerializeField] private float _attackRadius = 2.0f;
        [SerializeField] private float _attackRange          = 1.5f;
        [SerializeField] private float _spinDamageMultiplier = 0.5f;

        // Combo
        private int   _comboStep     = 0;
        private float _lastComboTime = 0f;

        private Collider[] _hitBuffer = new Collider[10];

        protected override void StartAttackAnimation()
        {
            if(Time.time - _lastComboTime > 1.5f) _comboStep = 0;

            _comboStep     = (_comboStep % 3) + 1;
            _lastComboTime = Time.time;

            _core.Animator.SetInteger("ComboStep", _comboStep);
            _core.Animator.SetTrigger("Attack");
        }

        protected override void StartSecondaryAnimation()
        {
            _core.Animator.SetTrigger("SecondaryAttack");
        }

        protected override void StartUltimateAnimation()
        {
            _core.Animator.SetTrigger("Ultimate");
        }

        protected override void SpawnBasicAttack(int side)
        {
            float damage = _core.StatsController.Damage.Value;
            DetectAndDamage(damage, _attackRange, _attackRadius, 360f); // 360 derece (küre)
        }

        protected override void SpawnSecondaryAttack()
        {
            float damage = _core.StatsController.Damage.Value * 1.5f;      // %150 hasar
            DetectAndDamage(damage, _attackRange, _attackRadius * 2, 45f); // 45 derece koni
        }

        protected override void SpawnUltimate()
        {
            StartCoroutine(SpinToWinRoutine());
        }

        private IEnumerator SpinToWinRoutine()
        {
            _core.Animator.SetBool("IsSpinning", true);
            float duration = 4.0f;
            float timer    = 0;
            float tickRate = 0.5f; // Saniyede 2 vuruş
            float nextTick = 0;

            while(timer < duration)
            {
                if(Time.time >= nextTick)
                {
                    float damage = _core.StatsController.Damage.Value * _spinDamageMultiplier;
                    DetectAndDamage(damage, 0f, _attackRadius, 360f);
                    nextTick = Time.time + tickRate;
                }

                timer += Time.deltaTime;
                yield return null;
            }
            _core.Animator.SetBool("IsSpinning", false);
        }

        private void DetectAndDamage(float damageAmount, float forwardOffset, float radius, float angle)
        {
            List<CombatHitData> hitList = new List<CombatHitData>();

            Vector3 center = transform.position + (transform.forward * forwardOffset);

            int hitCount = Physics.OverlapSphereNonAlloc(center, radius, _hitBuffer);

            for(int i = 0; i < hitCount; i++)
            {
                Collider hit = _hitBuffer[i];
                if(hit.gameObject == gameObject) continue;

                Vector3 dirToTarget = (hit.transform.position - transform.position).normalized;
                if(Vector3.Angle(transform.forward, dirToTarget) > angle / 2) continue;

                HealthController targetHealth = hit.GetComponent<HealthController>();

                if(targetHealth != null && targetHealth.EntityID != 0)
                {
                    CombatHitData data = new CombatHitData
                                         {
                                             TargetEntityID = targetHealth.EntityID,
                                             Damage         = damageAmount,
                                             DamageType     = 0,
                                             IsCritical     = false
                                         };

                    hitList.Add(data);
                }
            }

            if(hitList.Count > 0)
                _broadcaster.BroadcastHits(hitList);
        }

        // Gizmos ile vuruş alanını görelim
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position + (transform.forward * _attackRange), _attackRadius);
        }
    }
}
