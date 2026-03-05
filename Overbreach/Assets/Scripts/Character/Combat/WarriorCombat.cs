using UnityEngine;
using System.Collections;

namespace Character.Combat
{
    public class WarriorCombat : CharacterCombat
    {
        [Header("Warrior Specifics")]
        [SerializeField] private float _attackRadius = 2.0f;
        [SerializeField] private float _coneAngle    = 45.0f;
        [SerializeField] private float _spinDuration = 4.0f;

        private int   _comboStep      = 0;
        private float _comboResetTime = 1.0f;

        protected override void Awake()
        {
            base.Awake();
            // Warrior manuel tıklama ister
            _isAutoAttackEnabled = false;
        }

        protected override void ExecuteBasicAttack()
        {
            // Eğer son saldırıdan çok süre geçtiyse komboyu sıfırla
            // Not: _lastMainAttackTime base class'ta güncelleniyor, burada farkına bakıyoruz.
            if(Time.time - _lastMainAttackTime > _comboResetTime + _mainAttackCooldown)
                _comboStep = 0;

            _comboStep = (_comboStep % 3) + 1;

            _animator.SetInteger("ComboStep", _comboStep);
            _animator.SetTrigger("Attack");

            Debug.Log($"Warrior Combo: {_comboStep}");
        }

        protected override void ExecuteSecondaryAttack()
        {
            _animator.SetTrigger("SecondaryAttack");
            // Koni hasar mantığı...
        }

        protected override void ExecuteUltimate()
        {
            StartCoroutine(SpinToWin());
        }

        private IEnumerator SpinToWin()
        {
            _animator.SetBool("IsSpinning", true);
            float timer = 0;
            while(timer < _spinDuration)
            {
                // Hasar ver...
                timer += Time.deltaTime;
                yield return null;
            }
            _animator.SetBool("IsSpinning", false);
        }
    }
}
