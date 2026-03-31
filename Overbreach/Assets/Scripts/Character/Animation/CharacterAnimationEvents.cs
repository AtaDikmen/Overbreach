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
            _core.AudioPool.PlayLocalSound(basicAttackSound, transform.position);
            _core.CombatSystem.PerformAttackLogic(side);
        }

        public void OnSecondaryAttackTrigger()
        {
            _core.AudioPool.PlayLocalSound(secondarySound, transform.position);
            _core.CombatSystem.PerformSecondaryLogic();
        }

        public void OnUltimateTrigger()
        {
            _core.AudioPool.PlayLocalSound(ultimateSound, transform.position);
            _core.CombatSystem.PerformUltimateLogic();
        }

        // İsteğe bağlı: Okçu yayını çekerken ses çalmak vb. için
        public void OnDrawBow()
        {
            // Ses veya efekt kodu...
        }
    }
}
