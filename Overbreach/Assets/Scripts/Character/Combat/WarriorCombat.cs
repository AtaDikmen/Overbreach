using UnityEngine;
using System.Collections;

namespace Character.Combat
{
    public class WarriorCombat : CharacterCombat
    {
        [Header("Warrior Specifics")]
        [SerializeField] private float _attackRadius = 2.0f;
        [SerializeField] private float _attackRange  = 1.5f;
        [SerializeField] private float _spinDuration = 4.0f;
        [SerializeField] private int   _spinDamage   = 10;

        // Combo Takibi
        private int   _comboStep      = 0;
        private float _lastComboTime  = 0f;
        private float _comboResetTime = 1.5f;

        protected override void Awake()
        {
            base.Awake();
            _isAutoAttackEnabled = false; // Tıklama ile çalışır
        }

        // ----------------------------------------------------------------
        // AŞAMA 1: ANİMASYON BAŞLATMA (Input Anı)
        // ----------------------------------------------------------------
        protected override void StartAttackAnimation()
        {
            // Kombo zamanlaması kontrolü
            if (Time.time - _lastComboTime > _comboResetTime)
            {
                _comboStep = 0;
            }

            _comboStep = (_comboStep % 3) + 1;
            _lastComboTime = Time.time;

            _animator.SetInteger("ComboStep", _comboStep);
            _animator.SetTrigger("Attack");
        }

        protected override void StartSecondaryAnimation()
        {
            _animator.SetTrigger("SecondaryAttack");
        }

        protected override void StartUltimateAnimation()
        {
            _animator.SetTrigger("Ultimate");
        }

        // ----------------------------------------------------------------
        // AŞAMA 2: EYLEM (Animation Event Anı)
        // ----------------------------------------------------------------
        
        // Event: Kılıç tam savrulduğunda çalışır
        protected override void SpawnBasicAttack(int side)
        {
            // Melee Hit Logic
            Vector3 hitPoint = transform.position + (transform.forward * _attackRange);
            
            // Sadece düşmanları (Layer) algıla
            Collider[] hitColliders = Physics.OverlapSphere(hitPoint, _attackRadius);
            
            foreach (var hit in hitColliders)
            {
                // Kendimize vurmayalım
                if (hit.gameObject == gameObject) continue;

                // IDamageable arayüzü veya Health scripti ara
                // var damageable = hit.GetComponent<IDamageable>();
                // if(damageable != null) damageable.TakeDamage(10);
                
                Debug.Log($"Warrior Hit: {hit.name}");
            }
        }

        // Event: Kalkan çarpma veya özel vuruş anı
        protected override void SpawnSecondaryAttack()
        {
            // Koni (Cone) Hasar Mantığı
            float coneAngle = 45f;
            Collider[] hitColliders = Physics.OverlapSphere(transform.position, _attackRadius * 2);
            
            foreach (var hit in hitColliders)
            {
                Vector3 dirToTarget = (hit.transform.position - transform.position).normalized;
                if (Vector3.Angle(transform.forward, dirToTarget) < coneAngle / 2)
                {
                     Debug.Log($"Warrior Cone Hit: {hit.name}");
                     // Hasar ver...
                }
            }
        }

        // Event: Spin animasyonu başladığında çalışır
        protected override void SpawnUltimate()
        {
            StartCoroutine(SpinToWinRoutine());
        }

        private IEnumerator SpinToWinRoutine()
        {
            _animator.SetBool("IsSpinning", true);
            
            float timer = 0;
            while(timer < _spinDuration)
            {
                // Dönme sırasında etraftakilere sürekli hasar ver
                Collider[] hitColliders = Physics.OverlapSphere(transform.position, _attackRadius);
                foreach (var hit in hitColliders)
                {
                    if (hit.gameObject != gameObject)
                    {
                        // hit.TakeDamage(_spinDamage * Time.deltaTime);
                    }
                }

                timer += Time.deltaTime;
                yield return null;
            }
            
            _animator.SetBool("IsSpinning", false);
        }
        
        // Gizmos ile vuruş alanını görelim
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position + (transform.forward * _attackRange), _attackRadius);
        }
    }
}