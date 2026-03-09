using Normal.Realtime;
using UnityEngine;
using System.Threading;
using Character.Combat.Projectile;
using Cysharp.Threading.Tasks;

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

        private void OnDestroy()
        {
            _meteorCts?.Cancel();
            _meteorCts?.Dispose();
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

        protected override void SpawnBasicAttack(int side)
        {
            Transform selectedFirePoint = (side == 1) ? rightHandFirePoint : leftHandFirePoint;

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

        private async UniTaskVoid MeteorShowerAsync(CancellationToken token)
        {
            float timer   = 0;
            int   delayMs = (int)(1000f / meteorsPerSecond);

            Vector3 centerPos = transform.position + (transform.forward * 10f);

            try
            {
                while(timer < meteorDuration)
                {
                    if(token.IsCancellationRequested) return;

                    Vector2 randomCircle = Random.insideUnitCircle * spawnRadius;
                    Vector3 spawnPos     = centerPos + new Vector3(randomCircle.x, meteorHeight, randomCircle.y);

                    Realtime.InstantiateOptions options = new Realtime.InstantiateOptions
                                                          {
                                                              ownedByClient = true,
                                                              useInstance   = Core.RealtimeView.realtime
                                                          };

                    if(meteorPrefab != null)
                    {
                        // Meteor aşağı bakarak doğsun (Quaternion.Euler(90, 0, 0))
                        GameObject meteorObj = Realtime.Instantiate(meteorPrefab.name, spawnPos, Quaternion.Euler(90, 0, 0), options);

                        MeteorProjectile meteorScript = meteorObj.GetComponent<MeteorProjectile>();
                        meteorScript.Initialize(Core.CombatBroadcaster, Core.VfxManager, Vector3.down);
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

            Ray ray       = new Ray(Core.MainCameraTransform.position, Core.MainCameraTransform.forward);
            int layerMask = ~LayerMask.GetMask("Player", "Ignore Raycast");

            Vector3 targetPoint = Physics.Raycast(ray, out RaycastHit hitInfo, 100f, layerMask) ? hitInfo.point : ray.GetPoint(100f);

            Vector3    direction    = (targetPoint - originPoint.position).normalized;
            Quaternion lookRotation = Quaternion.LookRotation(direction);

            Realtime.InstantiateOptions options = new Realtime.InstantiateOptions
                                                  {
                                                      ownedByClient = true,
                                                      useInstance   = Core.RealtimeView.realtime
                                                  };

            GameObject     newProjectileObj = Realtime.Instantiate(prefab.name, originPoint.position, lookRotation, options);
            BaseProjectile projectile       = newProjectileObj.GetComponent<BaseProjectile>();

            if(projectile != null)
                projectile.Initialize(Core.CombatBroadcaster, Core.VfxManager, direction);
        }
    }
}
