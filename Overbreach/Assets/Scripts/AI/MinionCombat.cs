using System.Collections.Generic;
using Character;
using Character.Combat;
using Classes;
using Combat;
using Core.Data;
using Core.Managers;
using Enums;
using Interfaces;
using Normal.Realtime;
using Stats;
using UnityEngine;
using VFX;
using VContainer;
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
        [Header("Core Data")]
        [SerializeField] private MinionData minionData;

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

        private          RealtimeView      _realtimeView;
        private          CombatBroadcaster _broadcaster;
        private          StatsController   _stats;
        private          MinionAICore      _core;
        [Inject] private VfxPoolManager    _vfxPool;
        [Inject] private MinionPool        _pool;

        internal Transform BreathOrigin => aoeOriginPoint;

        private MinionAttackType _attackType;
        public  MinionType       MinionType { get; private set; }
        public  MinionAttackType AttackType => _attackType;

        public MinionData Data => minionData;

        public void SendHeal(int entityID, float amount)
        {
            _broadcaster.BroadcastHit(new CombatHitData
                                      {
                                          TargetEntityID = entityID,
                                          Damage         = amount,
                                          DamageType     = DamageType.Heal
                                      });
        }

        // AoE Data
        private          float        _aoeConeAngle;
        private          float        _aoeTickRate;
        private          bool         _breathing;
        private          float        _untilNextTick;
        private readonly HashSet<int> _damaged      = new();
        private readonly Collider[]   _aoeHitBuffer = new Collider[64];

        private void Awake()
        {
            _realtimeView = GetComponent<RealtimeView>();
            _broadcaster  = GetComponent<CombatBroadcaster>();
            _stats        = GetComponent<StatsController>();
            _core         = GetComponent<MinionAICore>();
        }

        // Client objeyi ağdan aldığında kendi datasını okur ve başlatır.
        private void Start()
        {
            // MinionData verilerini model'de senkronlamak yerine statik veri olduğu için remote client manuel setliyor
            if(minionData != null && MinionType == 0)
                InitializeCombat(minionData);
        }

        private float _dashAvailable, _dashUntil;
        private int _dashTarget;

        internal bool TryDash(Vector3 goal)
        {
            if(MinionType != MinionType.Assassin || !_core.Agent.isOnNavMesh) return false;
            var target = _core.Targeting;
            var delta = goal - transform.position;
            delta.y = 0;
            if(Time.time >= _dashAvailable)
            {
                if(target.Distance > 6f || _core.Agent.Raycast(goal, out _)) return false;
                _dashAvailable = Time.time + 6f;
                _dashUntil = Time.time + 0.32f;
                _dashTarget = target.TargetId;
                _core.Agent.ResetPath();
            }
            if(Time.time >= _dashUntil || _dashTarget != target.TargetId) return false;
            _core.Agent.Move(Vector3.ClampMagnitude(delta, 22f * Time.deltaTime));
            return true;
        }

        private float DashStrike(int targetId, float damage)
        {
            if(_dashTarget == 0 || targetId != _dashTarget || Time.time >= _dashUntil + 1.5f) return damage;
            _dashTarget = 0;
            return damage * 2f;
        }

        public void InitializeCombat(MinionData data)
        {
            _dashAvailable = _dashUntil = 0;
            _dashTarget = 0;
            minionData    = data;
            MinionType    = data.Type;
            _attackType   = data.AttackType;
            _aoeConeAngle = data.AoeConeAngle;
            _aoeTickRate  = data.AoeTickRate;
        }

        public void ExecuteAttack()
        {
            bool isHost       = _realtimeView.isOwnedLocallySelf;
            var  actualTarget = _core.CurrentTarget;

            // --- Yapay zeka bende çalışmıyorsa hedefi ağdan bul ---
            if(!isHost)
            {
                int targetID = _core.MinionSync.TargetEntityID;
                if(targetID != 0)
                    actualTarget = EntityRegistry.GetTransform(targetID);
            }

            // Hem host hem de client için geçerli bir hedef yoksa dön
            if(actualTarget == null) return;

            var targetHealth = actualTarget.GetComponentInParent<HealthController>();

            if(targetHealth == null || targetHealth.IsDead) return;

            float damageAmount = _stats.Damage?.Value ?? 10f;

            switch(_attackType)
            {
                case MinionAttackType.Melee:
                    var shape   = actualTarget.GetComponent<Collider>();
                    var contact = shape != null ? shape.ClosestPoint(transform.position + Vector3.up) : actualTarget.position;
                    if(MinionType == MinionType.Golem) _core.MinionSync.Feedback?.Slam(contact);
                    _vfxPool?.PlayVfx(VfxType.SparkHit, contact, Quaternion.identity,
                        scale: Vector3.one * (MinionType == MinionType.Golem ? 1.2f : 0.38f));
                    if(isHost && targetHealth.EntityID != 0)
                    {
                        if(MinionType == MinionType.Assassin)
                            damageAmount = DashStrike(targetHealth.EntityID, damageAmount);
                        SendDirectDamage(targetHealth, damageAmount);
                        if(MinionType == MinionType.Assassin && targetHealth.IsDead)
                            _dashAvailable = 0;
                    }
                    break;
                case MinionAttackType.Ranged:
                    FireProjectile(damageAmount, isHost, actualTarget, targetHealth);
                    break;
                case MinionAttackType.AoE:
                    if(isHost && !_breathing && _aoeTickRate > 0f)
                    {
                        _breathing     = true;
                        _untilNextTick = _aoeTickRate;
                        ApplyAoEDamage(damageAmount);
                    }
                    break;
            }
        }

        public void StopAttack() => _breathing = false;

        private void SendDirectDamage(HealthController targetHealth, float damageAmount)
        {
            if(targetHealth == null || targetHealth.EntityID == 0 || targetHealth.IsDead) return;

            var hitData = new CombatHitData
                          {
                              TargetEntityID = targetHealth.EntityID,
                              Damage         = damageAmount,
                              DamageType     = DamageType.Default,
                              IsCritical     = false
                          };
            _broadcaster.BroadcastHit(hitData);
        }

        private void FireProjectile(float damageAmount, bool isHost, Transform targetTransform, HealthController targetHealth)
        {
            if(projectilePrefab == null || projectileSpawnPoint == null || targetTransform == null)
                return;

            var proj = _pool.RentProjectile(projectilePrefab, projectileSpawnPoint);
            proj.Initialize(targetTransform, targetHealth.EntityID, damageAmount, _broadcaster, isHost, _vfxPool);
        }

        private void Update()
        {
            if(!_breathing) return;
            if(!_realtimeView.isOwnedLocallySelf || !_core.MinionSync.IsActive ||
               _core.CurrentTarget == null || _core.MinionSync.CurrentStateEnum != MinionStateEnum.Attacking)
            {
                StopAttack();
                return;
            }

            // Tick in clip time so slowing the attack also slows the breath ticks.
            _untilNextTick -= Time.deltaTime * _stats.AttackSpeedMultiplier;
            if(_untilNextTick > 0f) return;
            _untilNextTick += _aoeTickRate;
            ApplyAoEDamage(_stats.Damage.Value);
        }

        private void ApplyAoEDamage(float damageAmount)
        {
            if(aoeOriginPoint == null) return;

            int hitCount = Physics.OverlapSphereNonAlloc(aoeOriginPoint.position, _core.AttackRange, _aoeHitBuffer, enemyLayer, QueryTriggerInteraction.Ignore);
            _damaged.Clear();
            Team myTeam = _core.MinionSync.Team;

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
                        if(targetHealth != null && !targetHealth.IsDead && targetHealth.EntityID != 0 &&
                           _damaged.Add(targetHealth.EntityID))
                        {
                            _broadcaster.BroadcastHit(new CombatHitData
                                                      {
                                                          TargetEntityID = targetHealth.EntityID,
                                                          Damage         = damageAmount,
                                                          DamageType     = DamageType.Default
                                                      });
                        }
                    }
                }
            }
        }

        private void OnDisable()
        {
            StopAttack();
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
