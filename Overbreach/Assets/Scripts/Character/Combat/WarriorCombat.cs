using UnityEngine;
using System.Collections.Generic;
using System.Threading;
using Classes;
using Cysharp.Threading.Tasks;
using Enums;

namespace Character.Combat
{
    public class WarriorCombat : CharacterCombat
    {
        [Header("Warrior Stats")]
        [SerializeField] private float attackRadius = 2.0f;
        [SerializeField] private float attackRange          = 1.5f;
        [SerializeField] private float spinDamageMultiplier = 0.5f;

        // Combo
        private int   _comboStep     = 0;
        private float _lastComboTime = 0f;

        private readonly Collider[] _hitBuffer = new Collider[10];

        private CancellationTokenSource _spinCts;

        private readonly static int ComboStep       = Animator.StringToHash("ComboStep");
        private readonly static int Attack          = Animator.StringToHash("Attack");
        private readonly static int SecondaryAttack = Animator.StringToHash("SecondaryAttack");
        private readonly static int Ultimate        = Animator.StringToHash("Ultimate");
        private readonly static int IsSpinning      = Animator.StringToHash("IsSpinning");

        protected override void StartAttackAnimation()
        {
            if(Time.time - _lastComboTime > 1.5f) _comboStep = 0;

            _comboStep     = (_comboStep % 3) + 1;
            _lastComboTime = Time.time;

            Core.Animator.SetFloat(ComboStep, _comboStep);
            Core.Animator.SetTrigger(Attack);
        }

        protected override void StartSecondaryAnimation()
        {
            Core.Animator.SetTrigger(SecondaryAttack);
        }

        protected override void StartUltimateAnimation()
        {
            Core.Animator.SetTrigger(Ultimate);
        }

        protected override void SpawnBasicAttack(int side)
        {
            float damage = Core.StatsController.Damage.Value;
            DetectAndDamage(damage, attackRange, attackRadius, 360f); // 360 derece (küre)
        }

        protected override void SpawnSecondaryAttack()
        {
            float damage = Core.StatsController.Damage.Value * 1.5f;     // %150 hasar
            DetectAndDamage(damage, attackRange, attackRadius * 2, 45f); // 45 derece koni
        }

        protected override void SpawnUltimate()
        {
            _spinCts?.Cancel();
            _spinCts = new CancellationTokenSource();
            SpinToWinAsync(_spinCts.Token).Forget();
        }

        private async UniTaskVoid SpinToWinAsync(CancellationToken token)
        {
            if(Core.Animator) Core.Animator.SetBool(IsSpinning, true);

            float duration    = 4.0f;
            float timer       = 0;
            int   tickDelayMs = 500; // 0.5 saniye

            while(timer < duration)
            {
                if(token.IsCancellationRequested) break;

                float damage = Core.StatsController.Damage.Value * spinDamageMultiplier;
                DetectAndDamage(damage, 0f, attackRadius, 360f); // Etrafına vur

                await UniTask.Delay(tickDelayMs, cancellationToken: token);
                timer += (tickDelayMs / 1000f);
            }

            if(Core.Animator) Core.Animator.SetBool(IsSpinning, false);
        }

        private void DetectAndDamage(float damageAmount, float forwardOffset, float radius, float angle)
        {
            if(Core.CombatBroadcaster == null) return;

            List<CombatHitData> hitList = new List<CombatHitData>();

            Vector3 center = transform.position + (transform.forward * forwardOffset);

            int hitCount = Physics.OverlapSphereNonAlloc(center, radius, _hitBuffer);

            for(int i = 0; i < hitCount; i++)
            {
                Collider hit = _hitBuffer[i];
                if(hit.gameObject == gameObject) continue;

                Vector3 dirToTarget = (hit.transform.position - transform.position).normalized;
                if(Vector3.Angle(transform.forward, dirToTarget) > angle / 2) continue;

                HealthController targetHealth = hit.GetComponentInParent<HealthController>();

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
                Core.CombatBroadcaster.BroadcastHits(hitList);
        }

        protected override void StartMobilityAnimation()
        {
            Core.Animator.SetTrigger("Mobility");
        }

        protected override void ExecuteMobility()
        {
            Debug.Log("Warrior: Leap / Charge!");
        }

        protected override SkillTargetType GetSkillTargetType(SkillType type)
        {
            return SkillTargetType.Instant;
        }
        
        protected override IndicatorData GetIndicatorData(SkillType type)
        {
            return new IndicatorData();
        }

        // Gizmos ile vuruş alanını görelim
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position + (transform.forward * attackRange), attackRadius);
        }
    }
}
