using UnityEngine;

namespace Character.Combat
{
    public class ArcherCombat : CharacterCombat
    {
        [SerializeField] private GameObject arrowPrefab;
        [SerializeField] private Transform  bowStringPos;
        private                  bool       isAiming = false;

        private void Update()
        {
            HandleAttackInput();
        }

        public override void HandleAttackInput()
        {
            // Sağ tık ile nişan al (Aim)
            if (Input.GetMouseButtonDown(1))
            {
                isAiming = true;
                _animator.SetBool("IsAiming", true); // UpperBody Layer'da "Draw Bow" animasyonunu tetikler
            
                // Ok çekerken koşma hızını düşürelim (Combat ve Locomotion iletişimi)
                _movementSystem.SetSpeedModifier(0.5f); 
            }

            if (Input.GetMouseButtonUp(1))
            {
                isAiming = false;
                _animator.SetBool("IsAiming", false);
                _movementSystem.SetSpeedModifier(1.0f); // Hızı normale döndür
            }

            // Sol tık ile ateş et (Fire)
            if (isAiming && Input.GetMouseButtonDown(0))
            {
                ShootArrow();
            }
        }

        private void ShootArrow()
        {
            _animator.SetTrigger("Fire"); // UpperBody Layer'da "Recoil" animasyonu
            // Ok oluşturma ve fırlatma mantığı...
            Debug.Log("Ok Fırlatıldı!");
        }

        public override void HandleSpecialAbility()
        {
            // Örn: Zıplarken geri takla atarak ok sıkma
        }
    }
}
