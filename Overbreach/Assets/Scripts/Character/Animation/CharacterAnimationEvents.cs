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

        // ----------------------------------------------------------------
        // UNITY ANIMATION EVENT TARAFINDAN ÇAĞRILACAK FONKSİYONLAR
        // ----------------------------------------------------------------

        // Basic Attack (Sol Tık) animasyonunun tam "vuruş/ateş" anında çağrılmalı.
        public void OnAttackTrigger(int side)
        {
            _core.NetworkAudio.BroadcastPlaySound(basicAttackSound, transform.position);
            _core.CombatSystem.PerformAttackLogic(side);
        }

        // Secondary Attack (Sağ Tık / Skill 1) için
        public void OnSecondaryAttackTrigger()
        {
            _core.NetworkAudio.BroadcastPlaySound(secondarySound, transform.position);
            _core.CombatSystem.PerformSecondaryLogic();
        }

        // Ultimate (Skill 2) için
        public void OnUltimateTrigger()
        {
            _core.NetworkAudio.BroadcastPlaySound(ultimateSound, transform.position);
            _core.CombatSystem.PerformUltimateLogic();
        }

        // İsteğe bağlı: Okçu yayını çekerken ses çalmak vb. için
        public void OnDrawBow()
        {
            // Ses veya efekt kodu...
        }
    }
}
