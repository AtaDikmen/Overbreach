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
        [SerializeField] private Transform _firePoint;
        [SerializeField] private float _meteorDuration = 3.0f;

        protected override void ExecuteBasicAttack()
        {
            _animator.SetTrigger("Attack");
            // Basic orb atar. Bu orb çarptığı kişiye "MageStack" scripti ekler.
            SpawnProjectile(_magicOrbPrefab);
        }

        protected override void ExecuteSecondaryAttack()
        {
            _animator.SetTrigger("SecondaryAttack");
            
            // EKRANDAKİ TÜM DÜŞMANLARI TARA VE PATLAT
            // Bu kısım performans için optimize edilmeli (Örn: static bir liste tutulabilir)
            // Şimdilik temsili mantık:
            Debug.Log("Detonating Stacks on all enemies!");
            
            // Logic:
            // var enemies = FindObjectsOfType<Enemy>();
            // foreach(enemy in enemies) { if(enemy.HasStack) enemy.TakeDamage(StackCount * Damage); }
        }

        protected override void ExecuteUltimate()
        {
            StartCoroutine(MeteorShowerRoutine());
        }

        private IEnumerator MeteorShowerRoutine()
        {
            _animator.SetBool("IsChanneling", true); // Eller havada
            
            float timer = 0;
            while(timer < _meteorDuration)
            {
                // Rastgele bir pozisyona meteor düşür (Alan içinde)
                Vector3 randomPos = transform.position + (Random.insideUnitSphere * 5f);
                randomPos.y = transform.position.y + 10f; // Yukarıdan düşsün

                Realtime.InstantiateOptions options = new Realtime.InstantiateOptions
                {
                    ownedByClient = true,
                    useInstance = _realtimeView.realtime
                };
                
                // Normcore ile meteor spawn et
                if(_meteorPrefab != null)
                    Realtime.Instantiate(_meteorPrefab.name, randomPos, Quaternion.identity, options);

                yield return new WaitForSeconds(0.5f); // 0.5 saniyede bir meteor
                timer += 0.5f;
            }

            _animator.SetBool("IsChanneling", false);
        }

        private void SpawnProjectile(GameObject prefab)
        {
             if(prefab == null) return;
             // Normcore Instantiate logic (Archer ile aynı)
             Realtime.InstantiateOptions options = new Realtime.InstantiateOptions
             {
                 ownedByClient = true,
                 useInstance = _realtimeView.realtime
             };
             Realtime.Instantiate(prefab.name, _firePoint.position, _firePoint.rotation, options);
        }
    }
}