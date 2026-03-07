using Normal.Realtime;
using UnityEngine;
using System.Collections;
using Character.Combat.Projectile;

namespace Character.Combat
{
    public class MageCombat : CharacterCombat
    {
        [Header("Mage Settings")]
        [SerializeField] private GameObject _magicOrbPrefab;
        [SerializeField] private GameObject _meteorPrefab;

        [Header("Fire Points")]
        [SerializeField] private Transform _leftHandFirePoint; // Sol elindeki nokta
        [SerializeField] private Transform _rightHandFirePoint;

        [SerializeField] private float _meteorDuration = 3.0f;

        private bool _useRightHand = false;

        protected override void Awake()
        {
            base.Awake();
            _isAutoAttackEnabled = true; // Basılı tutarak saldırabilir
        }

        protected override void StartAttackAnimation()
        {
            _useRightHand = !_useRightHand;

            _core.Animator.SetBool("IsRightHand", _useRightHand);

            _core.Animator.SetTrigger("Attack");
        }

        protected override void StartSecondaryAnimation()
        {
            _core.Animator.SetTrigger("SecondaryAttack");
        }

        protected override void StartUltimateAnimation()
        {
            _core.Animator.SetBool("IsChanneling", true);
            _core.Animator.SetTrigger("Ultimate");
        }

        protected override void SpawnBasicAttack(int side)
        {
            Transform selectedFirePoint = (side == 1) ? _rightHandFirePoint : _leftHandFirePoint;

            if(selectedFirePoint == null) selectedFirePoint = _leftHandFirePoint != null ? _leftHandFirePoint : transform;

            SpawnProjectileWithAim(_magicOrbPrefab, selectedFirePoint);
        }

        protected override void SpawnSecondaryAttack()
        {
            Debug.Log("Mage: Detonating Stacks!");
        }

        protected override void SpawnUltimate()
        {
            StartCoroutine(MeteorShowerRoutine());
        }

        private IEnumerator MeteorShowerRoutine()
        {
            float timer = 0;
            while(timer < _meteorDuration)
            {
                // Oyuncunun baktığı yere veya rastgele çevreye meteor yağdır
                Vector3 randomOffset = Random.insideUnitSphere * 8f;
                randomOffset.y = 0;
                Vector3 targetPos = transform.position + (transform.forward * 5f) + randomOffset;

                // Meteor yukarıdan düşsün
                Vector3 spawnPos = targetPos + Vector3.up * 15f;

                Realtime.InstantiateOptions options = new Realtime.InstantiateOptions
                                                      {
                                                          ownedByClient = true,
                                                          useInstance   = _core.RealtimeView.realtime
                                                      };

                if(_meteorPrefab != null)
                {
                    Realtime.Instantiate(_meteorPrefab.name, spawnPos, Quaternion.identity, options);
                }

                yield return new WaitForSeconds(0.4f); // Sıklık
                timer += 0.4f;
            }

            _core.Animator.SetBool("IsChanneling", false);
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
