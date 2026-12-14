using Enums;
using UnityEngine;

namespace Character.Animation
{
    public class CharacterAnimationEvents : MonoBehaviour
    {
        private CharacterCore _core;

        [SerializeField] private SoundType basicAttackSound;
        [SerializeField] private SoundType secondarySound;
        [SerializeField] private SoundType ultimateSound;

        private void Awake()
        {
            _core = GetComponentInParent<CharacterCore>();

            if(_core == null)
                Debug.LogError("CharacterAnimationEvents: CharacterCore bulunamadı!");
        }

        public void OnAttackTrigger(int side)
        {
            var sound = _core.CombatSystem is Combat.WarriorCombat && _core.Animator.GetFloat("ComboStep") == 3f
                ? SoundType.Sfx_BladeFinish : basicAttackSound;
            _core.CombatSystem.Release(SkillType.Basic, sound, side);
        }

        public void OnSecondaryAttackTrigger()
        {
            _core.CombatSystem.Release(SkillType.Secondary, secondarySound);
        }

        public void OnUltimateTrigger()
        {
            _core.CombatSystem.Release(SkillType.Ultimate, ultimateSound);
        }

        // İsteğe bağlı: Okçu yayını çekerken ses çalmak vb. için
        public void OnDrawBow()
        {
            // Ses veya efekt kodu...
        }
    }
}
