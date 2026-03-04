using Character.StateMachine;
using UnityEngine;

namespace Character.Combat
{
    public abstract class CharacterCombat : MonoBehaviour
    {
        protected Animator              _animator;
        protected CharacterStateMachine _movementSystem; // Hareket sistemine erişim (Hızı kısmak için vs.)

        [Header("Base Stats")]
        [SerializeField] protected float attackCooldown = 1.0f;
        protected float lastAttackTime;

        protected virtual void Awake()
        {
            _animator       = GetComponentInChildren<Animator>();
            _movementSystem = GetComponent<CharacterStateMachine>();
        }

        // Her sınıfın kendi saldırı mantığı olacak
        public abstract void HandleAttackInput();

        // Opsiyonel: Özel yetenek (Skill)
        public abstract void HandleSpecialAbility();
    }
}
