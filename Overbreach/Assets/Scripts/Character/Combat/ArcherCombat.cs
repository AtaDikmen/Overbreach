using Character.Combat.Projectile;
using Classes;
using Enums;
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

        private StatModifier _ultimateSlowModifier;

        protected override void Awake()
        {
            base.Awake();
            _isAutoAttackEnabled = true;

            _ultimateSlowModifier = new StatModifier(0.2f, StatModType.PercentMult, 1, this);
        }
        
        private void OnDisable()
        {
            if (_core != null && _core.StatsController != null)
                _core.StatsController.MoveSpeed.RemoveModifier(_ultimateSlowModifier);
        }

        protected override void StartAttackAnimation()
        {
            _core.Animator.SetTrigger("Attack");
        }

        protected override void StartSecondaryAnimation()
        {
            _core.Animator.SetTrigger("SecondaryAttack");
        }

        protected override void StartUltimateAnimation()
        {
            if(_core.StatsController != null)
                _core.StatsController.MoveSpeed.AddModifier(_ultimateSlowModifier);

            _core.Animator.SetTrigger("Ultimate");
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
            if(_core.StatsController != null)
                _core.StatsController.MoveSpeed.RemoveModifier(_ultimateSlowModifier);
        }

        private void SpawnProjectile(GameObject prefab)
        {
            if(prefab == null) return;
            if(_core.MainCameraTransform == null) return;

            Ray ray       = new Ray(_core.MainCameraTransform.position, _core.MainCameraTransform.forward);
            int layerMask = ~LayerMask.GetMask("Player", "Ignore Raycast");

            Vector3    targetPoint  = Physics.Raycast(ray, out RaycastHit hitInfo, 100f, layerMask) ? hitInfo.point : ray.GetPoint(100f);
            Vector3    direction    = (targetPoint - _firePoint.position).normalized;
            Quaternion lookRotation = Quaternion.LookRotation(direction);

            Realtime.InstantiateOptions options = new Realtime.InstantiateOptions
                                                  {
                                                      ownedByClient = true,
                                                      useInstance   = _core.RealtimeView.realtime
                                                  };
            GameObject     newProjectileObj = Realtime.Instantiate(prefab.name, _firePoint.position, lookRotation, options);
            BaseProjectile projectileScript = newProjectileObj.GetComponent<BaseProjectile>();

            if(projectileScript != null)
                projectileScript.OwnerBroadcaster = _broadcaster;
        }
    }
}
