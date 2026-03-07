using UnityEngine;
using System.Collections;
using Interfaces;

namespace Character.Combat
{
    public class WarriorCombat : CharacterCombat
    {
        [Header("Warrior Specifics")]
        [SerializeField] private float _attackRadius = 2.0f;
        [SerializeField] private float _attackRange  = 1.5f;
        [SerializeField] private float _damageAmount = 25f;
        [SerializeField] private float _spinDuration = 4.0f;
        [SerializeField] private int   _spinDamage   = 10;

        // Combo Takibi
        private int   _comboStep      = 0;
        private float _lastComboTime  = 0f;
        private float _comboResetTime = 1.5f;

        protected override void Awake()
        {
            base.Awake();
            _isAutoAttackEnabled = false;
        }

        protected override void StartAttackAnimation()
        {
            if(Time.time - _lastComboTime > _comboResetTime)
                _comboStep = 0;

            _comboStep     = (_comboStep % 3) + 1;
            _lastComboTime = Time.time;

            _core.Animator.SetInteger("ComboStep", _comboStep);
            _core.Animator.SetTrigger("Attack");
        }

        protected override void StartSecondaryAnimation()
        {
            _core.Animator.SetTrigger("SecondaryAttack");
        }

        protected override void StartUltimateAnimation()
        {
            _core.Animator.SetTrigger("Ultimate");
        }

        protected override void SpawnBasicAttack(int side)
        {
            Vector3    hitPoint     = transform.position + (transform.forward * _attackRange);
            Collider[] hitColliders = Physics.OverlapSphere(hitPoint, _attackRadius);

            foreach(var hit in hitColliders)
            {
                if(hit.gameObject == gameObject) continue;

                var damageable = hit.GetComponent<IDamageable>();
                if(damageable != null)
                {
                    damageable.TakeDamage(_damageAmount);
                    Debug.Log($"Warrior vurdu: {hit.name}");
                }
            }
        }

        // Event: Kalkan çarpma veya özel vuruş anı
        protected override void SpawnSecondaryAttack()
        {
            // Koni (Cone) Hasar Mantığı
            float      coneAngle    = 45f;
            Collider[] hitColliders = Physics.OverlapSphere(transform.position, _attackRadius * 2);

            foreach(var hit in hitColliders)
            {
                Vector3 dirToTarget = (hit.transform.position - transform.position).normalized;
                if(Vector3.Angle(transform.forward, dirToTarget) < coneAngle / 2)
                {
                    if(hit.gameObject == gameObject) continue;

                    var damageable = hit.GetComponent<IDamageable>();
                    if(damageable != null)
                    {
                        damageable.TakeDamage(_damageAmount);
                        Debug.Log($"Warrior vurdu: {hit.name}");
                    }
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
            _core.Animator.SetBool("IsSpinning", true);

            float timer = 0;
            while(timer < _spinDuration)
            {
                Collider[] hitColliders = Physics.OverlapSphere(transform.position, _attackRadius);
                foreach(var hit in hitColliders)
                {
                    if(hit.gameObject == gameObject) continue;
                    
                    var damageable = hit.GetComponent<IDamageable>();
                    if(damageable != null)
                    {
                        damageable.TakeDamage(_damageAmount);
                        Debug.Log($"Warrior vurdu: {hit.name}");
                    }
                }

                timer += Time.deltaTime;
                yield return null;
            }

            _core.Animator.SetBool("IsSpinning", false);
        }

        // Gizmos ile vuruş alanını görelim
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position + (transform.forward * _attackRange), _attackRadius);
        }
    }
}
