using System.Collections.Generic;
using Normal.Realtime;
using UnityEngine;
using System.Threading;
using Character.Combat.Projectile;
using Classes;
using Core.Managers;
using Cysharp.Threading.Tasks;
using Enums;

namespace Character.Combat
{
    public class MageCombat : CharacterCombat
    {
        [Header("Mage Settings")]
        [SerializeField] private GameObject magicOrbPrefab;
        [SerializeField] private GameObject meteorPrefab;

        [Header("Passive Mark Settings")]
        [SerializeField] private float markDuration = 6.0f;
        [SerializeField] private int   maxMarks                 = 5;
        [SerializeField] private float baseDetonationMultiplier = 0.5f;
        [SerializeField] private float damageMultiplierPerMark  = 0.25f;

        [SerializeField] private VfxType statusVfxType;
        [SerializeField] private VfxType detonateVfxType;

        [Header("Ultimate Settings")]
        [SerializeField] private float ultimateRange = 20f;
        [SerializeField] private float meteorDuration   = 3.0f;
        [SerializeField] private int   meteorsPerSecond = 4;
        [SerializeField] private float meteorHeight     = 15f;
        [SerializeField] private float spawnRadius      = 8f;

        [Header("Fire Points")]
        [SerializeField] private Transform leftHandFirePoint;
        [SerializeField] private Transform rightHandFirePoint;

        private bool _useRightHand   = false;
        private bool _spawnFromRight = false;

        private CombatMarkTracker _passiveMarks;

        private readonly static int IsRightHand     = Animator.StringToHash("IsRightHand");
        private readonly static int Attack          = Animator.StringToHash("Attack");
        private readonly static int SecondaryAttack = Animator.StringToHash("SecondaryAttack");
        private readonly static int Ultimate        = Animator.StringToHash("Ultimate");
        private readonly static int Mobility        = Animator.StringToHash("Mobility");

        protected override void Awake()
        {
            base.Awake();
            _passiveMarks = new CombatMarkTracker(markDuration, maxMarks);
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            if(Core?.CombatBroadcaster != null)
                Core.CombatBroadcaster.OnLocalHitCaused += OnTargetHit;

            // Hedef öldüğünde mark tracker'dan temizle
            EntityRegistry.OnEntityDied += HandleEntityDeath;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if(Core?.CombatBroadcaster != null)
                Core.CombatBroadcaster.OnLocalHitCaused -= OnTargetHit;

            EntityRegistry.OnEntityDied -= HandleEntityDeath;
        }

        private void HandleEntityDeath(int entityId)
        {
            // Eğer ölen adam listemizdeyse anında temizle. Sağ tık artık onu hedefleyemez.
            _passiveMarks?.RemoveTarget(entityId);
        }

        protected override void Update()
        {
            base.Update();

            if(Core.RealtimeView.isOwnedLocallySelf && _passiveMarks != null)
            {
                var expiredMarks = _passiveMarks.UpdateAndGetExpired();
                foreach(int targetId in expiredMarks)
                {
                    if(statusVfxType != VfxType.None && Core.VfxManager != null)
                        Core.VfxManager.BroadcastStopVfx(statusVfxType, targetId);
                }
            }
        }

        private void OnTargetHit(CombatHitData hit)
        {
            if(!EntityRegistry.IsAlive(hit.TargetEntityID)) return;

            if(hit.DamageType == DamageType.BasicAttack)
            {
                int currentStacks = _passiveMarks.AddMark(hit.TargetEntityID);

                if(currentStacks == 1 && statusVfxType != VfxType.None && Core.VfxManager != null)
                    Core.VfxManager.BroadcastVfx(statusVfxType, Vector3.zero, Quaternion.identity, hit.TargetEntityID);
            }
        }

        protected override SkillTargetType GetSkillTargetType(SkillType type)
        {
            return type switch
                   {
                       SkillType.Basic     => SkillTargetType.Directional,
                       SkillType.Secondary => SkillTargetType.Instant,
                       SkillType.Ultimate  => SkillTargetType.AoE,
                       SkillType.Mobility  => SkillTargetType.Instant,
                       _                   => SkillTargetType.Instant
                   };
        }

        protected override IndicatorData GetIndicatorData(SkillType type)
        {
            return type switch
                   {
                       SkillType.Basic    => new IndicatorData { Range = 0f, Radius            = 0f },
                       SkillType.Ultimate => new IndicatorData { Range = ultimateRange, Radius = spawnRadius },
                       _                  => new IndicatorData { Range = 0f, Radius            = 0f }
                   };
        }

        protected override void StartAttackAnimation()
        {
            _useRightHand = !_useRightHand;
            Core.Animator.SetBool(IsRightHand, _useRightHand);
            Core.Animator.ResetTrigger(Attack);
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

        protected override void StartMobilityAnimation()
        {
        }

        protected override void SpawnBasicAttack(int side)
        {
            _spawnFromRight = !_spawnFromRight;

            var selectedFirePoint = _spawnFromRight ? rightHandFirePoint : leftHandFirePoint;
            if(selectedFirePoint == null)
                selectedFirePoint = leftHandFirePoint != null ? leftHandFirePoint : transform;

            SpawnProjectileWithAim(magicOrbPrefab, selectedFirePoint);
        }

        protected override void SpawnSecondaryAttack()
        {
            var consumedTargets = _passiveMarks.ConsumeAllMarks();

            if(consumedTargets.Count == 0) return;

            var   detonationHits  = new List<CombatHitData>();
            float baseStatsDamage = Core.StatsController != null ? Core.StatsController.Damage.Value : 0f;

            foreach((int targetId, int stacks) in consumedTargets)
            {
                float baseDetonationDamage  = baseStatsDamage * baseDetonationMultiplier;
                float markDamage            = stacks * (baseStatsDamage * damageMultiplierPerMark);
                float totalDetonationDamage = baseDetonationDamage + markDamage;

                detonationHits.Add(new CombatHitData
                                   {
                                       TargetEntityID = targetId,
                                       Damage         = totalDetonationDamage,
                                       DamageType     = DamageType.Detonation,
                                       IsCritical     = false
                                   });

                if(statusVfxType != VfxType.None)
                    Core.VfxManager.BroadcastStopVfx(statusVfxType, targetId);

                if(detonateVfxType != VfxType.None)
                    Core.VfxManager.BroadcastVfx(detonateVfxType, Vector3.zero, Quaternion.identity, targetId);
            }

            Core.CombatBroadcaster.BroadcastHits(detonationHits);
        }

        protected override void SpawnUltimate()
        {
            var token = this.GetCancellationTokenOnDestroy();
            MeteorShowerAsync(LastAimedPosition, token).Forget();
        }

        protected override void ExecuteMobility()
        {
            base.ExecuteMobility();
        }

        private async UniTaskVoid MeteorShowerAsync(Vector3 targetCenter, CancellationToken token)
        {
            float timer   = 0;
            int   delayMs = (int)(1000f / meteorsPerSecond);

            if(targetCenter == Vector3.zero)
                targetCenter = transform.position + transform.forward * ultimateRange;

            float meteorDamage = Core.StatsController.Damage.Value * 1.5f;

            while(timer < meteorDuration)
            {
                if(token.IsCancellationRequested) return;

                var randomCircle = Random.insideUnitCircle * spawnRadius;
                var spawnPos     = targetCenter + new Vector3(randomCircle.x, meteorHeight, randomCircle.y);

                var options = new Realtime.InstantiateOptions
                              {
                                  ownedByClient = true,
                                  useInstance   = Core.RealtimeView.realtime
                              };

                if(meteorPrefab != null)
                {
                    var meteorObj = Realtime.Instantiate("Projectile/" + meteorPrefab.name, spawnPos, Quaternion.Euler(90, 0, 0), options);
                    var meteor    = meteorObj.GetComponent<MeteorProjectile>();

                    if(meteor != null)
                        meteor.Initialize(Core.CombatBroadcaster, Core.VfxManager, Vector3.down, meteorDamage);
                }

                await UniTask.Delay(delayMs, cancellationToken: token);
                timer += (delayMs / 1000f);
            }
        }

        private void SpawnProjectileWithAim(GameObject prefab, Transform originPoint)
        {
            if(prefab == null || Core.MainCameraTransform == null) return;

            float absoluteDamage = Core.StatsController.Damage.Value;

            var ray       = new Ray(Core.MainCameraTransform.position, Core.MainCameraTransform.forward);
            int layerMask = ~LayerMask.GetMask("Player", "Ignore Raycast");

            var targetPoint = Physics.Raycast(ray, out RaycastHit hitInfo, 100f, layerMask) ? hitInfo.point : ray.GetPoint(100f);

            var direction    = (targetPoint - originPoint.position).normalized;
            var lookRotation = Quaternion.LookRotation(direction);

            var options = new Realtime.InstantiateOptions
                          {
                              ownedByClient = true,
                              useInstance   = Core.RealtimeView.realtime
                          };

            var newProjectileObj = Realtime.Instantiate("Projectile/" + prefab.name, originPoint.position, lookRotation, options);
            var projectile       = newProjectileObj.GetComponent<BaseProjectile>();

            if(projectile != null)
                projectile.Initialize(Core.CombatBroadcaster, Core.VfxManager, direction, absoluteDamage);
        }
    }
}
