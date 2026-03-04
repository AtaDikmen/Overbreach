using UnityEngine;

namespace Character.Combat
{
    public class WarriorCombat : CharacterCombat
    {
        private int   comboCount    = 0;
        private float lastClickTime = 0;
        private float maxComboDelay = 1.0f;

        private void Update()
        {
            // Combo zaman aşımı kontrolü
            if(Time.time - lastClickTime > maxComboDelay)
            {
                comboCount = 0;
                _animator.SetInteger("ComboStep", 0);
            }

            HandleAttackInput();
        }

        public override void HandleAttackInput()
        {
            if(_movementSystem.IsAttackPressed)
            {
                lastClickTime = Time.time;
                comboCount++;

                comboCount = Mathf.Clamp(comboCount, 1, 3);

                _animator.SetInteger("ComboStep", comboCount);
                _animator.SetTrigger("Attack");
            }
        }
        public override void HandleSpecialAbility()
        {
            throw new System.NotImplementedException();
        }
    }
}
