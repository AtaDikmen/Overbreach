using Normal.Realtime;
using UnityEngine;
using System.Collections;

namespace Character.Combat
{
    public class MageCombat : CharacterCombat
    {
        [Header("Mage Settings")]
        [SerializeField] private GameObject _magicOrbPrefab;
        [SerializeField] private GameObject _meteorPrefab;
        [SerializeField] private Transform  _firePoint;
        [SerializeField] private float      _meteorDuration = 3.0f;

        protected override void Awake()
        {
            base.Awake();
            _isAutoAttackEnabled = true; // Basılı tutarak saldırabilir
        }

        // ----------------------------------------------------------------
        // AŞAMA 1: ANİMASYON BAŞLATMA
        // ----------------------------------------------------------------
        protected override void StartAttackAnimation()
        {
            _animator.SetTrigger("Attack");
        }

        protected override void StartSecondaryAnimation()
        {
            _animator.SetTrigger("SecondaryAttack");
        }

        protected override void StartUltimateAnimation()
        {
            // Meteor atma pozu (Channeling)
            _animator.SetBool("IsChanneling", true);
            _animator.SetTrigger("Ultimate");
        }

        // ----------------------------------------------------------------
        // AŞAMA 2: EYLEM (Animation Event)
        // ----------------------------------------------------------------

        // Event: Asa savrulup büyü çıktığı an
        protected override void SpawnBasicAttack()
        {
            SpawnProjectileWithAim(_magicOrbPrefab);
        }

        // Event: Patlatma hareketi yapıldığı an
        protected override void SpawnSecondaryAttack()
        {
            // Detonate Logic
            Debug.Log("Mage: Detonating Stacks!");
            // Tüm düşmanları bul ve stack varsa patlat
        }

        // Event: Eller yukarı kalktığı an
        protected override void SpawnUltimate()
        {
            StartCoroutine(MeteorShowerRoutine());
        }

        private IEnumerator MeteorShowerRoutine()
        {
            float timer = 0;
            while (timer < _meteorDuration)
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
                    useInstance = _realtimeView.realtime
                };

                if (_meteorPrefab != null)
                {
                    Realtime.Instantiate(_meteorPrefab.name, spawnPos, Quaternion.identity, options);
                }

                yield return new WaitForSeconds(0.4f); // Sıklık
                timer += 0.4f;
            }

            _animator.SetBool("IsChanneling", false);
        }

        // RAYCAST AIM LOGIC (Mage İçin Özel)
        private void SpawnProjectileWithAim(GameObject prefab)
        {
            if (prefab == null || _stateMachine.MainCameraTransform == null) return;

            // 1. Raycast ile hedef belirle
            Ray ray = new Ray(_stateMachine.MainCameraTransform.position, _stateMachine.MainCameraTransform.forward);
            int layerMask = ~LayerMask.GetMask("Player", "Ignore Raycast", "Projectile"); // Kendine çarpmasın

            Vector3 targetPoint;
            if (Physics.Raycast(ray, out RaycastHit hitInfo, 100f, layerMask))
            {
                targetPoint = hitInfo.point;
            }
            else
            {
                targetPoint = ray.GetPoint(100f);
            }

            // 2. FirePoint'ten Hedefe Yönel
            Vector3 direction = (targetPoint - _firePoint.position).normalized;
            Quaternion lookRotation = Quaternion.LookRotation(direction);

            // 3. Normcore Instantiate
            Realtime.InstantiateOptions options = new Realtime.InstantiateOptions
            {
                ownedByClient = true,
                useInstance = _realtimeView.realtime
            };
            
            Realtime.Instantiate(prefab.name, _firePoint.position, lookRotation, options);
        }
    }
}