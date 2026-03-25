using System.Collections.Generic;
using System.Threading;
using Character;
using Character.Combat;
using Classes;
using Combat;
using Core.Data;
using Cysharp.Threading.Tasks;
using Enums;
using Interfaces;
using Normal.Realtime;
using Stats;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace AI
{
    [RequireComponent(typeof(RealtimeView))]
    [RequireComponent(typeof(CombatBroadcaster))]
    [RequireComponent(typeof(CombatListener))]
    [RequireComponent(typeof(StatsController))]
    public class MinionCombat : MonoBehaviour
    {
        [Header("Ranged Settings (If Applicable)")]
        [SerializeField] private MinionProjectile projectilePrefab;
        [SerializeField] private Transform projectileSpawnPoint;

        [Header("Dragon Settings (Mouth Bone)")]
        [Tooltip("Ateşin çıktığı, yönün hesaplanacağı referans nokta (Ağız Kemiği)")]
        [SerializeField] private Transform aoeOriginPoint;
        [SerializeField] private LayerMask enemyLayer;

        [Header("Debug")]
        [Tooltip("Sahne ekranında AoE (Alan Hasarı) konisini çizdirir.")]
        [SerializeField] private bool drawAoEGizmo = true;

        private RealtimeView      _realtimeView;
        private CombatBroadcaster _broadcaster;
        private StatsController   _stats;
        private MinionAICore      _core;

        private MinionAttackType _attackType;
        public  MinionType       MinionType { get; private set; }
        public  MinionAttackType AttackType => _attackType;

        // AoE Data
        private          float                   _aoeConeAngle;
        private          float                   _aoeTickRate;
        private          CancellationTokenSource _aoeCts;
        private readonly Collider[]              _aoeHitBuffer = new Collider[20];

        private void Awake()
        {
            _realtimeView = GetComponent<RealtimeView>();
            _broadcaster  = GetComponent<CombatBroadcaster>();
            _stats        = GetComponent<StatsController>();
            _core         = GetComponent<MinionAICore>();
        }
        public void InitializeCombat(MinionData data)
        {
            MinionType    = data.Type;
            _attackType   = data.AttackType;
            _aoeConeAngle = data.AoeConeAngle;
            _aoeTickRate  = data.AoeTickRate;
        }

        public void ExecuteAttack()
        {
            if(_core.CurrentTarget == null) return;

            var targetHealth = _core.CurrentTarget.GetComponentInParent<HealthController>();
            if(targetHealth == null || targetHealth.EntityID == 0 || targetHealth.IsDead) return;

            float damageAmount = _stats.Damage?.Value ?? 10f;
            bool  isHost       = _realtimeView.isOwnedLocallySelf;

            switch(_attackType)
            {
                case MinionAttackType.Melee:
                    {
                        if(isHost)
                            SendDirectDamage(damageAmount);
                        break;
                    }
                case MinionAttackType.Ranged:
                    FireProjectile(damageAmount, isHost);
                    break;
                case MinionAttackType.AoE:
                    {
                        if(_aoeCts == null || _aoeCts.IsCancellationRequested)
                        {
                            _aoeCts = new CancellationTokenSource();
                            if(isHost) DragonBreathDamageRoutineAsync(damageAmount, _aoeCts.Token).Forget();
                        }
                        break;
                    }
            }
        }

        public void StopAttack()
        {
            if(_aoeCts != null)
            {
                _aoeCts.Cancel();
                _aoeCts.Dispose();
                _aoeCts = null;
            }
        }


        private void SendDirectDamage(float damageAmount)
        {
            var targetHealth = _core.CurrentTarget.GetComponentInParent<HealthController>();
            if(targetHealth == null || targetHealth.EntityID == 0 || targetHealth.IsDead) return;

            var hitData = new CombatHitData
                          {
                              TargetEntityID = targetHealth.EntityID,
                              Damage         = damageAmount,
                              DamageType     = DamageType.Default,
                              IsCritical     = false
                          };
            _broadcaster.BroadcastHits(new List<CombatHitData> { hitData });
        }

        private void FireProjectile(float damageAmount, bool isHost)
        {
            if(projectilePrefab != null && projectileSpawnPoint != null)
            {
                var targetHealth = _core.CurrentTarget.GetComponentInParent<HealthController>();
                if(targetHealth == null) return;

                var proj = Instantiate(projectilePrefab, projectileSpawnPoint.position, projectileSpawnPoint.rotation);
                proj.Initialize(_core.CurrentTarget, targetHealth.EntityID, damageAmount, _broadcaster, isHost);
            }
        }

        private async UniTaskVoid DragonBreathDamageRoutineAsync(float damageAmount, CancellationToken token)
        {
            while(!token.IsCancellationRequested && _core.CurrentTarget != null)
            {
                ApplyAoEDamage(damageAmount);
                // Inspector'dan ayarlanan süre kadar bekle (Örn: 0.5s)
                await UniTask.Delay(System.TimeSpan.FromSeconds(_aoeTickRate), cancellationToken: token);
            }
        }

        private void ApplyAoEDamage(float damageAmount)
        {
            if(aoeOriginPoint == null) return;

            int  hitCount        = Physics.OverlapSphereNonAlloc(aoeOriginPoint.position, _core.AttackRange, _aoeHitBuffer, enemyLayer, QueryTriggerInteraction.Ignore);
            var  hitsToBroadcast = new List<CombatHitData>();
            Team myTeam          = _core.MinionSync.Team;

            for(int i = 0; i < hitCount; i++)
            {
                Collider hitCollider = _aoeHitBuffer[i];
                if(hitCollider.gameObject == gameObject) continue;

                var targetTeamable = hitCollider.GetComponentInParent<ITeamable>();
                if(targetTeamable != null && targetTeamable.Team != myTeam && targetTeamable.Team != Team.Neutral)
                {
                    // Koni Açısı Kontrolü (Ağzın baktığı yön ile hedefin yönü arasındaki açı)
                    Vector3 dirToTarget = (hitCollider.transform.position - aoeOriginPoint.position).normalized;
                    if(Vector3.Angle(aoeOriginPoint.forward, dirToTarget) <= _aoeConeAngle / 2f)
                    {
                        var targetHealth = hitCollider.GetComponentInParent<HealthController>();
                        if(targetHealth != null && !targetHealth.IsDead && targetHealth.EntityID != 0)
                        {
                            hitsToBroadcast.Add(new CombatHitData
                                                {
                                                    TargetEntityID = targetHealth.EntityID,
                                                    Damage         = damageAmount,
                                                    DamageType     = DamageType.Default,
                                                    IsCritical     = false
                                                });
                        }
                    }
                }
            }

            if(hitsToBroadcast.Count > 0)
            {
                _broadcaster.BroadcastHits(hitsToBroadcast);
            }
        }

        private void OnDisable()
        {
            StopAttack(); // Minyon ölürse veya kapanırsa DoT döngüsünü kesin durdur.
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            if(!drawAoEGizmo || aoeOriginPoint == null) return;

            // Play Mode'da gerçek değerler, değilse varsayılan değerler
            float angle = Application.isPlaying && _aoeConeAngle > 0 ? _aoeConeAngle : 45f;

            MinionAICore core  = _core != null ? _core : GetComponent<MinionAICore>();
            float        range = core != null ? core.AttackRange : 5f;

            Vector3 origin  = aoeOriginPoint.position;
            Vector3 forward = aoeOriginPoint.forward;

            // --- 3D KONİ (CONE) ÇİZİMİ ---

            // Koninin uç kısmındaki dairenin merkeze olan uzaklığı ve yarıçapını trigonometri ile buluyoruz
            float halfAngleRad   = (angle / 2f) * Mathf.Deg2Rad;
            float circleDistance = Mathf.Cos(halfAngleRad) * range;
            float circleRadius   = Mathf.Sin(halfAngleRad) * range;

            Vector3 circleCenter = origin + forward * circleDistance;

            // 1. Koninin uç dairesini çiz (3D hissiyatı verir)
            Handles.color = new Color(1f, 0.5f, 0f, 0.8f);
            Handles.DrawWireDisc(circleCenter, forward, circleRadius);

            // 2. Orijinden dairenin 4 köşesine (Üst, Alt, Sağ, Sol) çizgiler çek
            Vector3 upEdge    = circleCenter + aoeOriginPoint.up * circleRadius;
            Vector3 downEdge  = circleCenter - aoeOriginPoint.up * circleRadius;
            Vector3 rightEdge = circleCenter + aoeOriginPoint.right * circleRadius;
            Vector3 leftEdge  = circleCenter - aoeOriginPoint.right * circleRadius;

            Gizmos.color = new Color(1f, 0.2f, 0f, 0.8f);
            Gizmos.DrawLine(origin, upEdge);
            Gizmos.DrawLine(origin, downEdge);
            Gizmos.DrawLine(origin, rightEdge);
            Gizmos.DrawLine(origin, leftEdge);

            // 3. (Opsiyonel) Hasar hesaplanan kürenin tam sınırını hafif transparan çizelim
            Gizmos.color = new Color(1f, 0f, 0f, 0.05f);
            Gizmos.DrawSphere(origin, range);
        }
#endif
    }
}
