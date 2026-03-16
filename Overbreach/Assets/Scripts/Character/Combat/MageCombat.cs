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
        [SerializeField] private float meteorDuration = 3.0f;
        [SerializeField] private int   meteorsPerSecond = 4;
        [SerializeField] private float meteorHeight     = 15f;
        [SerializeField] private float spawnRadius      = 8f;

        [Header("Fire Points")]
        [SerializeField] private Transform leftHandFirePoint;
        [SerializeField] private Transform rightHandFirePoint;

        private bool _useRightHand = false;
        private bool _isUltActive  = false;

        private CancellationTokenSource _meteorCts;

        private readonly static int IsRightHand     = Animator.StringToHash("IsRightHand");
        private readonly static int Attack          = Animator.StringToHash("Attack");
        private readonly static int SecondaryAttack = Animator.StringToHash("SecondaryAttack");
        private readonly static int IsChanneling    = Animator.StringToHash("IsChanneling");
        private readonly static int Ultimate        = Animator.StringToHash("Ultimate");
        private readonly static int Mobility        = Animator.StringToHash("Mobility");

        private void OnDestroy()
        {
            _meteorCts?.Cancel();
            _meteorCts?.Dispose();
        }

        protected override SkillTargetType GetSkillTargetType(SkillType type)
        {
            return type switch
                   {
                       SkillType.Basic     => SkillTargetType.Directional,
                       SkillType.Secondary => SkillTargetType.Instant, // Detonating Stacks instant olabilir
                       SkillType.Ultimate  => SkillTargetType.AoE,     // Meteor için alan göstergesi şart!
                       SkillType.Mobility  => SkillTargetType.Instant, // Blink/Teleport Instant atılabilir
                       _                   => SkillTargetType.Instant
                   };
        }
        
        protected override IndicatorData GetIndicatorData(SkillType type)
        {
            return type switch
                   {
                       // Basic Attack (Orb): İleriye 15 birim menzilli, 0.5 yarıçaplı (1 birim kalınlığında) bir çizgi
                       SkillType.Basic     => new IndicatorData { Range = 15f, Radius = 0.5f },
                
                       // Ultimate (Meteor): Menzile gerek yok (0), Yarıçap Inspector'daki 'spawnRadius' değişkeninden geliyor!
                       SkillType.Ultimate  => new IndicatorData { Range = 0f, Radius = spawnRadius },
                
                       _                   => new IndicatorData { Range = 0f, Radius = 0f }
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
            if(_isUltActive) return;
            Core.Animator.SetBool(IsChanneling, true);
            Core.Animator.SetTrigger(Ultimate);
        }

        protected override void StartMobilityAnimation()
        {
            Core.Animator.SetTrigger(Mobility);
        }

        protected override void SpawnBasicAttack(int side)
        {
            Transform selectedFirePoint                     = (side == 1) ? rightHandFirePoint : leftHandFirePoint;
            if(selectedFirePoint == null) selectedFirePoint = leftHandFirePoint != null ? leftHandFirePoint : transform;

            SpawnProjectileWithAim(magicOrbPrefab, selectedFirePoint);
        }

        protected override void SpawnSecondaryAttack()
        {
            Debug.Log("Mage: Detonating Stacks!");
        }

        protected override void SpawnUltimate()
        {
            if(_isUltActive) return;
            _isUltActive = true;

            _meteorCts?.Cancel();
            _meteorCts = new CancellationTokenSource();

            MeteorShowerAsync(_meteorCts.Token).Forget();
        }

        protected override void ExecuteMobility()
        {
            Debug.Log("Mage: Blink Executed!");
            // TODO: Normcore RealtimeTransform üzerinden pozisyon güncellemesi eklenecek.
        }

        private async UniTaskVoid MeteorShowerAsync(CancellationToken token)
        {
            float timer   = 0;
            int   delayMs = (int)(1000f / meteorsPerSecond);

            // Hedeflenen noktayı almak için kamera raycast kullanıyoruz
            var ray       = new Ray(Core.MainCameraTransform.position, Core.MainCameraTransform.forward);
            int layerMask = ~LayerMask.GetMask("Player", "Ignore Raycast");
            var centerPos = Physics.Raycast(ray, out RaycastHit hit, 100f, layerMask) ? hit.point : transform.position + (transform.forward * 10f);

            try
            {
                while(timer < meteorDuration)
                {
                    if(token.IsCancellationRequested) return;

                    var randomCircle = Random.insideUnitCircle * spawnRadius;
                    var spawnPos     = centerPos + new Vector3(randomCircle.x, meteorHeight, randomCircle.y);

                    var options = new Realtime.InstantiateOptions
                                  {
                                      ownedByClient = true,
                                      useInstance   = Core.RealtimeView.realtime
                                  };

                    if(meteorPrefab != null)
                    {
                        var meteorObj = Realtime.Instantiate("Projectile/" + meteorPrefab.name, spawnPos, Quaternion.Euler(90, 0, 0), options);
                        var meteor    = meteorObj.GetComponent<MeteorProjectile>();
                        meteor.Initialize(Core.CombatBroadcaster, Core.VfxManager, Vector3.down);
                    }

                    await UniTask.Delay(delayMs, cancellationToken: token);
                    timer += (delayMs / 1000f);
                }
            }
            finally
            {
                if(Core != null && Core.Animator != null)
                    Core.Animator.SetBool(IsChanneling, false);

                _isUltActive = false;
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
