using Normal.Realtime;
using UnityEngine;
using System.Collections;

namespace Character.Combat
{
    public class ArcherCombat : CharacterCombat
    {
        [Header("Prefabs (Must be in Normcore Resources)")]
        [SerializeField] private GameObject _normalArrowPrefab;
        [SerializeField] private GameObject _ricochetArrowPrefab;
        [SerializeField] private GameObject _piercingArrowPrefab;

        [Header("Spawn Points")]
        [SerializeField] private Transform _firePoint;

        protected override void ExecuteBasicAttack()
        {
            _animator.SetTrigger("Attack");
            // Animasyon Event'i ile spawn etmek daha görsel doğruluğu sağlar
            SpawnProjectile(_normalArrowPrefab);
        }

        protected override void ExecuteSecondaryAttack()
        {
            _animator.SetTrigger("SecondaryAttack");
            SpawnProjectile(_ricochetArrowPrefab);
            Debug.Log("Fired Ricochet Arrow!");
        }

        protected override void ExecuteUltimate()
        {
            // Ulti biraz bekleyip ateşleniyor (Wind-up time)
            StartCoroutine(FireUltimateRoutine());
        }

        private IEnumerator FireUltimateRoutine()
        {
            // Hareket kısıtlanabilir
            _stateMachine.SetSpeedModifier(0.2f);
            
            _animator.SetTrigger("Ultimate"); // Yay germe animasyonu
            
            // Animasyon süresi kadar bekle (Örn: 1 saniye)
            yield return new WaitForSeconds(1.0f);

            SpawnProjectile(_piercingArrowPrefab);
            Debug.Log("Fired GIANT PIERCING ARROW!");

            _stateMachine.SetSpeedModifier(1.0f);
        }

        private void SpawnProjectile(GameObject prefab)
        {
            if(prefab == null) return;

            Realtime.InstantiateOptions options = new Realtime.InstantiateOptions
            {
                ownedByClient = true,
                useInstance = _realtimeView.realtime
            };

            Realtime.Instantiate(prefab.name, _firePoint.position, _firePoint.rotation, options);
        }
    }
}