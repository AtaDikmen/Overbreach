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

        [Header("Fire Points")]
        [SerializeField] private Transform leftHandFirePoint; // Sol elindeki nokta
        [SerializeField] private Transform rightHandFirePoint;

        [SerializeField] private float meteorDuration = 3.0f;

        private bool _useRightHand = false;

        private CancellationTokenSource _meteorCts;

        private readonly static int IsRightHand     = Animator.StringToHash("IsRightHand");
        private readonly static int Attack          = Animator.StringToHash("Attack");
        private readonly static int SecondaryAttack = Animator.StringToHash("SecondaryAttack");
        private readonly static int IsChanneling    = Animator.StringToHash("IsChanneling");
        private readonly static int Ultimate        = Animator.StringToHash("Ultimate");

        protected override void Awake()
        {
            base.Awake();
            _isAutoAttackEnabled = true; // Basılı tutarak saldırabilir
        }

        private void OnDestroy()
        {
            _meteorCts?.Cancel();
            _meteorCts?.Dispose();
        }

        protected override void StartAttackAnimation()
        {
            _useRightHand = !_useRightHand;
            _core.Animator.SetBool(IsRightHand, _useRightHand);
            _core.Animator.SetTrigger(Attack);
        }

        protected override void StartSecondaryAnimation()
        {
            _core.Animator.SetTrigger(SecondaryAttack);
        }

        protected override void StartUltimateAnimation()
        {
            _core.Animator.SetBool(IsChanneling, true);
            _core.Animator.SetTrigger(Ultimate);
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
            _meteorCts?.Cancel();
            _meteorCts = new CancellationTokenSource();

            MeteorShowerAsync(_meteorCts.Token).Forget();
        }

        private async UniTaskVoid MeteorShowerAsync(CancellationToken token)
        {
            float timer = 0;
            // 0.4 saniye bekleme süresi
            int delayMs = 400;

            while(timer < meteorDuration)
            {
                if(token.IsCancellationRequested) return;

                Vector3 randomOffset = Random.insideUnitSphere * 8f;
                randomOffset.y = 0;

                Vector3 targetPos = transform.position + (transform.forward * 5f) + randomOffset;
                Vector3 spawnPos  = targetPos + Vector3.up * 15f;

                Realtime.InstantiateOptions options = new Realtime.InstantiateOptions
                                                      {
                                                          ownedByClient = true,
                                                          useInstance   = _core.RealtimeView.realtime
                                                      };

                if(meteorPrefab != null)
                {
                    Realtime.Instantiate(meteorPrefab.name, spawnPos, Quaternion.identity, options);
                }

                // await UniTask.Delay kullanıyoruz (GC oluşturmaz)
                await UniTask.Delay(delayMs, cancellationToken: token);
                timer += (delayMs / 1000f);
            }

            if(_core != null && _core.Animator != null)
                _core.Animator.SetBool(IsChanneling, false);
        }

        private void SpawnProjectileWithAim(GameObject prefab, Transform originPoint)
        {
            if(prefab == null || _core.MainCameraTransform == null) return;

            Ray ray       = new Ray(_core.MainCameraTransform.position, _core.MainCameraTransform.forward);
            int layerMask = ~LayerMask.GetMask("Player", "Ignore Raycast");

            Vector3 targetPoint = Physics.Raycast(ray, out RaycastHit hitInfo, 100f, layerMask) ? hitInfo.point : ray.GetPoint(100f);

            Vector3    direction    = (targetPoint - originPoint.position).normalized;
            Quaternion lookRotation = Quaternion.LookRotation(direction);

            Realtime.InstantiateOptions options = new Realtime.InstantiateOptions
                                                  {
                                                      ownedByClient = true,
                                                      useInstance   = _core.RealtimeView.realtime
                                                  };

            GameObject     newProjectileObj = Realtime.Instantiate(prefab.name, originPoint.position, lookRotation, options);
            BaseProjectile projectileScript = newProjectileObj.GetComponent<BaseProjectile>();

            if(projectileScript != null)
                projectileScript.OwnerBroadcaster = _broadcaster;
        }
    }
}
