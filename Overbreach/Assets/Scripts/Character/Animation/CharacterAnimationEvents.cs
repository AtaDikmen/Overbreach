using Character.Combat;
using UnityEngine;

namespace Character.Animation
{
    public class CharacterAnimationEvents : MonoBehaviour
    {
        private CharacterCombat _combatSystem;

        private void Awake()
        {
            _combatSystem = GetComponentInParent<CharacterCombat>();

            if(_combatSystem == null)
                Debug.LogError("CharacterAnimationEvents: CharacterCombat bulunamadı! Lütfen hiyerarşiyi kontrol et.");
        }

        // ----------------------------------------------------------------
        // UNITY ANIMATION EVENT TARAFINDAN ÇAĞRILACAK FONKSİYONLAR
        // ----------------------------------------------------------------

        // Basic Attack (Sol Tık) animasyonunun tam "vuruş/ateş" anında çağrılmalı.
        public void OnAttackTrigger(int side)
        {
            if (_combatSystem != null) 
                _combatSystem.PerformAttackLogic(side);
        }

        // Secondary Attack (Sağ Tık / Skill 1) için
        public void OnSecondaryAttackTrigger()
        {
            if(_combatSystem != null)
                _combatSystem.PerformSecondaryLogic();
        }

        // Ultimate (Skill 2) için
        public void OnUltimateTrigger()
        {
            if(_combatSystem != null)
                _combatSystem.PerformUltimateLogic();
        }

        // İsteğe bağlı: Okçu yayını çekerken ses çalmak vb. için
        public void OnDrawBow()
        {
            // Ses veya efekt kodu...
        }
    }
}
