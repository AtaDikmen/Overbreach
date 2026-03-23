using Normal.Realtime;
using UnityEngine;
using System.Threading;
using Character.Combat.Projectile;
using Cysharp.Threading.Tasks;
using Enums;

namespace Character.Combat
{
    public class MageCombat : CharacterCombat
    {
        [Header("Mage Settings")]
        [SerializeField] private GameObject magicOrbPrefab;
        [SerializeField] private GameObject meteorPrefab;

        [Header("Ultimate Settings")]
        [SerializeField] private float ultimateRange = 20f;
        [SerializeField] private float meteorDuration   = 3.0f;
        [SerializeField] private int   meteorsPerSecond = 4;
        [SerializeField] private float meteorHeight     = 15f;
        [SerializeField] private float spawnRadius      = 8f;

        [Header("Fire Points")]
        [SerializeField] private Transform leftHandFirePoint;
        [SerializeField] private Transform rightHandFirePoint;

        private bool _useRightHand = false;

        private readonly static int IsRightHand     = Animator.StringToHash("IsRightHand");
        private readonly static int Attack          = Animator.StringToHash("Attack");
        private readonly static int SecondaryAttack = Animator.StringToHash("SecondaryAttack");
        private readonly static int Ultimate        = Animator.StringToHash("Ultimate");
        private readonly static int Mobility        = Animator.StringToHash("Mobility");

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
            Core.Animator.SetTrigger(Mobility);
        }

        protected override void SpawnBasicAttack(int side)
        {
            var selectedFirePoint = (side == 1) ? rightHandFirePoint : leftHandFirePoint;
            if(selectedFirePoint == null)
                selectedFirePoint = leftHandFirePoint != null ? leftHandFirePoint : transform;

            SpawnProjectileWithAim(magicOrbPrefab, selectedFirePoint);
        }

        protected override void SpawnSecondaryAttack()
        {
            Debug.Log("Mage: Detonating Stacks!");
        }

        protected override void SpawnUltimate()
        {
            var token = this.GetCancellationTokenOnDestroy();

            // LastAimedPosition değerini CharacterCombat sınıfından alıp hedef merkez yapıyoruz.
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

            // Eğer bir şekilde hedef alınmamışsa (Fallback)
            if(targetCenter == Vector3.zero)
                targetCenter = transform.position + transform.forward * ultimateRange;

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
                        meteor.Initialize(Core.CombatBroadcaster, Core.VfxManager, Vector3.down);
                }

                await UniTask.Delay(delayMs, cancellationToken: token);
                timer += (delayMs / 1000f);
            }
        }

        private void SpawnProjectileWithAim(GameObject prefab, Transform originPoint)
        {
            if(prefab == null || Core.MainCameraTransform == null) return;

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
                projectile.Initialize(Core.CombatBroadcaster, Core.VfxManager, direction);
        }
    }
}
