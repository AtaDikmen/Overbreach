using Normal.Realtime;
using UnityEngine;

namespace Character.Combat
{
    public class ArcherCombat : CharacterCombat
    {
        [Header("Prefabs")]
        [SerializeField] private GameObject _normalArrowPrefab;
        [SerializeField] private GameObject _ricochetArrowPrefab;
        [SerializeField] private GameObject _piercingArrowPrefab;
        [SerializeField] private Transform  _firePoint;

        protected override void Awake()
        {
            base.Awake();
            _isAutoAttackEnabled = true; 
            
            ModifyAttackSpeed(1.2f);
        }

        // --- AŞAMA 1: Sadece Animasyon ---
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
            // Ultimate logic'i biraz daha kompleks olabilir (Coroutine vs.)
            // Ama temel atışı yine event yapabilir.
             _stateMachine.SetSpeedModifier(0.2f);
            _animator.SetTrigger("Ultimate");
        }

        // --- AŞAMA 2: Gerçek Spawn İşlemi (Animation Event Çağırır) ---
        
        protected override void SpawnBasicAttack(int side)
        {
            SpawnProjectile(_normalArrowPrefab);
        }

        protected override void SpawnSecondaryAttack()
        {
            SpawnProjectile(_ricochetArrowPrefab);
        }

        protected override void SpawnUltimate()
        {
            SpawnProjectile(_piercingArrowPrefab);
            _stateMachine.SetSpeedModifier(1.0f); // Hızı geri düzelt
        }

        // RAYCAST ILE AIM ALAN SPAWN METODU (Önceki cevaptaki Aim Logic)
        private void SpawnProjectile(GameObject prefab)
        {
            if (prefab == null) return;
            if (_stateMachine.MainCameraTransform == null) return;

            // 1. Aim Noktası Bul
            Ray ray = new Ray(_stateMachine.MainCameraTransform.position, _stateMachine.MainCameraTransform.forward);
            int layerMask = ~LayerMask.GetMask("Player", "Ignore Raycast");
            
            Vector3 targetPoint;
            if (Physics.Raycast(ray, out RaycastHit hitInfo, 100f, layerMask))
                targetPoint = hitInfo.point;
            else
                targetPoint = ray.GetPoint(100f);

            // 2. Rotasyon Hesapla
            Vector3 directionToTarget = (targetPoint - _firePoint.position).normalized;
            Quaternion lookRotation = Quaternion.LookRotation(directionToTarget);

            // 3. Normcore Instantiate
            Realtime.InstantiateOptions options = new Realtime.InstantiateOptions
            {
                ownedByClient = true,
                useInstance   = _realtimeView.realtime
            };
            Realtime.Instantiate(prefab.name, _firePoint.position, lookRotation, options);
        }
    }
}