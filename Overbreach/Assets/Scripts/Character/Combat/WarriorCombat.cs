using UnityEngine;
using System.Collections;

namespace Character.Combat
{
    public class WarriorCombat : CharacterCombat
    {
        [Header("Warrior Stats")]
        [SerializeField] private float _attackRadius = 2.0f;
        [SerializeField] private float _coneAngle = 45.0f;
        [SerializeField] private float _spinDuration = 4.0f;
        
        // Kombo Sistemi
        private int _comboStep = 0;
        private float _lastAttackTime;
        private float _comboResetTime = 1.0f;

        protected override void ExecuteBasicAttack()
        {
            // Kombo mantığı
            if (Time.time - _lastAttackTime > _comboResetTime) _comboStep = 0;
            _comboStep = (_comboStep % 3) + 1;
            _lastAttackTime = Time.time;

            _animator.SetInteger("ComboStep", _comboStep);
            _animator.SetTrigger("Attack");

            // Hasar verme işlemi animasyonun tam vurduğu anda (Animation Event) yapılmalı ama şimdilik burada:
            // Gerçek hasarı burada değil, Animation Event ile çağrılan fonksiyonda ver.
            Debug.Log($"Warrior Basic Attack: Step {_comboStep}");
        }

        protected override void ExecuteSecondaryAttack()
        {
            _animator.SetTrigger("SecondaryAttack");
            
            // Koni Alan Hesabı (Gizmos ile çizdirmek gerekir görmek için)
            Collider[] hits = Physics.OverlapSphere(transform.position, _attackRadius);
            foreach (var hit in hits)
            {
                Vector3 directionToTarget = (hit.transform.position - transform.position).normalized;
                if (Vector3.Angle(transform.forward, directionToTarget) < _coneAngle / 2)
                {
                    // Burası Koni içindedir.
                    // IDamageable interface'i olanlara hasar ver.
                    Debug.Log($"Cone Hit: {hit.name}");
                }
            }
        }

        protected override void ExecuteUltimate()
        {
            StartCoroutine(SpinToWin());
        }

        private IEnumerator SpinToWin()
        {
            Debug.Log("Warrior Ultimate Started! Armor UP!");
            _animator.SetBool("IsSpinning", true);
            
            // Hızı artırabiliriz veya yavaşlatabiliriz
            // _stateMachine.SetSpeedModifier(1.2f); 

            float timer = 0;
            while (timer < _spinDuration)
            {
                // Etrafındaki herkese sürekli hasar ver (Tick Damage)
                Collider[] hits = Physics.OverlapSphere(transform.position, _attackRadius);
                // foreach(hit in hits) Damage...
                
                timer += Time.deltaTime;
                yield return null;
            }

            _animator.SetBool("IsSpinning", false);
            // _stateMachine.SetSpeedModifier(1.0f);
            Debug.Log("Warrior Ultimate Ended.");
        }
    }
}