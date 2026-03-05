using Normal.Realtime;
using UnityEngine;
using System.Collections;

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
            // Okçu basılı tutunca saydırır
            _isAutoAttackEnabled = true; 
        }

        protected override void ExecuteBasicAttack()
        {
            // Sadece Trigger çekiyoruz. Animator transition ayarı sayesinde
            // Hızlı basılırsa animasyon baştan başlar veya hızlanır.
            _animator.SetTrigger("Attack");
            SpawnProjectile(_normalArrowPrefab);
        }

        protected override void ExecuteSecondaryAttack()
        {
            _animator.SetTrigger("SecondaryAttack");
            SpawnProjectile(_ricochetArrowPrefab);
        }

        protected override void ExecuteUltimate()
        {
            StartCoroutine(FireUltimateRoutine());
        }

        private IEnumerator FireUltimateRoutine()
        {
            _stateMachine.SetSpeedModifier(0.2f);
            _animator.SetTrigger("Ultimate");
            
            yield return new WaitForSeconds(1.0f);

            SpawnProjectile(_piercingArrowPrefab);
            _stateMachine.SetSpeedModifier(1.0f);
        }

        private void SpawnProjectile(GameObject prefab)
        {
            if(prefab == null) return;
            Realtime.InstantiateOptions options = new Realtime.InstantiateOptions
                                                  {
                                                      ownedByClient = true,
                                                      useInstance   = _realtimeView.realtime
                                                  };
            Realtime.Instantiate(prefab.name, _firePoint.position, _firePoint.rotation, options);
        }
    }
}
