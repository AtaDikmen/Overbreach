using Character.Combat.Projectile;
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
            _stateMachine.SetSpeedModifier(0.2f);
            _animator.SetTrigger("Ultimate");
        }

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
            _stateMachine.SetSpeedModifier(1.0f);
        }

        private void SpawnProjectile(GameObject prefab)
        {
            if(prefab == null) return;
            if(_stateMachine.MainCameraTransform == null) return;

            Ray ray       = new Ray(_stateMachine.MainCameraTransform.position, _stateMachine.MainCameraTransform.forward);
            int layerMask = ~LayerMask.GetMask("Player", "Ignore Raycast");

            Vector3    targetPoint  = Physics.Raycast(ray, out RaycastHit hitInfo, 100f, layerMask) ? hitInfo.point : ray.GetPoint(100f);
            Vector3    direction    = (targetPoint - _firePoint.position).normalized;
            Quaternion lookRotation = Quaternion.LookRotation(direction);

            Realtime.InstantiateOptions options = new Realtime.InstantiateOptions
                                                  {
                                                      ownedByClient = true,
                                                      useInstance   = _realtimeView.realtime
                                                  };
            GameObject     newProjectileObj = Realtime.Instantiate(prefab.name, _firePoint.position, lookRotation, options);
            BaseProjectile projectileScript = newProjectileObj.GetComponent<BaseProjectile>();

            if(projectileScript != null)
                projectileScript.OwnerBroadcaster = _broadcaster;
        }
    }
}
