using UnityEngine;

namespace Character.StateMachine.States
{
    public class GroundedState : CharacterState
    {
        // Hareket yumuşatma değişkenleri
        private float _currentSpeedValues; // BlendTree'ye giden ham değer (0 ile 2 arası)
        private float _velocitySmoothing; // SmoothDamp için ref değişkeni

        public GroundedState(CharacterStateMachine ctx, CharacterStateFactory factory) : base(ctx, factory)
        {
        }

        public override void EnterState()
        {
            _ctx.Animator.SetBool(_ctx.AnimIDIsGrounded, true);
            _ctx.Animator.SetBool(_ctx.AnimIDJump, false);
        }

        public override void UpdateState()
        {
            CheckSwitchStates();
            HandleLocomotion();
        }

        public override void ExitState() { }

        public override void CheckSwitchStates()
        {
            if (_ctx.IsJumpPressed && _ctx.Controller.isGrounded)
            {
                SwitchState(_factory.Jump());
            }

            if (!_ctx.Controller.isGrounded)
            {
                SwitchState(_factory.Jump());
            }
        }

        private void HandleLocomotion()
        {
            // 1. INPUT HESAPLAMA
            // ---------------------------------------------------------
            // Kameraya göre yön bul
            Vector3 viewDir = Camera.main.transform.forward; viewDir.y = 0; viewDir.Normalize();
            Vector3 rightDir = Camera.main.transform.right; rightDir.y = 0; rightDir.Normalize();

            Vector3 targetMoveDirection = (viewDir * _ctx.CurrentMovementInput.y + rightDir * _ctx.CurrentMovementInput.x).normalized;

            // 2. HIZ HESAPLAMA (Walk -> Run -> Sprint)
            // ---------------------------------------------------------
            // Hedef Hız Değeri (Animator Blend Tree için):
            // 0 = Idle, 0.5 = Walk, 1.0 = Run, 2.0 = Sprint
            float targetBlendValue = 0f;
            float targetMoveSpeed = 0f;

            if (_ctx.CurrentMovementInput.magnitude > 0.05f) // Eğer tuşa basılıyorsa
            {
                if (_ctx.IsSprintPressed)
                {
                    targetBlendValue = 2.0f; // Sprint Katmanı
                    targetMoveSpeed = _ctx.SprintSpeed;
                }
                else
                {
                    targetBlendValue = 1.0f; // Run Katmanı (Varsayılan)
                    targetMoveSpeed = _ctx.RunSpeed;
                }
            }
            
            // Eğer Walk için ayrı bir tuşun yoksa ve WASD ile yavaşça hızlansın istiyorsan
            // SmoothTime'ı artırarak Walk -> Run geçişini hissedebilirsin.
            float smoothTime = 0.15f; 
            _currentSpeedValues = Mathf.SmoothDamp(_currentSpeedValues, targetBlendValue, ref _velocitySmoothing, smoothTime);


            // 3. ROTASYON VE HAREKET
            // ---------------------------------------------------------
            if (targetMoveDirection != Vector3.zero)
            {
                // Karakteri hareket yönüne döndür
                Quaternion targetRotation = Quaternion.LookRotation(targetMoveDirection);
                _ctx.transform.rotation = Quaternion.Slerp(_ctx.transform.rotation, targetRotation, _ctx.RotationSpeed * Time.deltaTime);
            }

            // Hareketi uygula (Yerçekimi CharacterStateMachine Update içinde uygulanıyor olabilir ama Y eksenini korumalıyız)
            float finalSpeed = (_currentSpeedValues / 1.0f) * _ctx.RunSpeed; // Basit bir oran orantı ile hızı uygula
            
            // Daha hassas hız kontrolü:
            if (_currentSpeedValues > 1.1f) finalSpeed = Mathf.Lerp(_ctx.RunSpeed, _ctx.SprintSpeed, (_currentSpeedValues - 1f));
            else finalSpeed = Mathf.Lerp(0, _ctx.RunSpeed, _currentSpeedValues);

            _ctx.CurrentMovement = new Vector3(targetMoveDirection.x * finalSpeed, _ctx.CurrentMovement.y, targetMoveDirection.z * finalSpeed);
            _ctx.Controller.Move(_ctx.CurrentMovement * Time.deltaTime);


            // 4. ANIMATOR GÜNCELLEME (6 YÖNLÜ DESTEK)
            // ---------------------------------------------------------
            // Input değerlerini karakterin yerel eksenine çeviriyoruz ki yan koşma animasyonları çalışsın.
            // Karakter döndüğü için, ileri tuşuna basmak her zaman karakterin yerel Z eksenidir.
            // Bu yüzden 6 yönlü animasyonlar sadece STRAFE modunda veya ani dönüşlerde görünür.
            
            // Buradaki matematik: Karakterin Input vektörünü, Karakterin baktığı yöne göre local vektöre çevir
            // Örnek: Karakter Kuzeye bakıyor, biz Doğuya basıyoruz -> Local (1, 0) -> Run Right oynar.
            // Ama yukarıda karakteri zaten Doğuya döndürdüğümüz için Local (0, 1) olur -> Run Fwd oynar.
            
            // EĞER 6 Yönlü animasyonları görmek istiyorsan, Rotation hızını düşür veya Strafe modu ekle.
            // Mevcut Adventure modunda (Gittiği yere dönen), animatöre sadece Forward hızını göndermek daha temizdir:
            
            _ctx.Animator.SetFloat(_ctx.AnimIDInputZ, _currentSpeedValues); // Sadece İleri hızını kullan
            _ctx.Animator.SetFloat(_ctx.AnimIDInputX, 0); // Dönüşü kod yapıyor
            
            // NOT: Eğer "Strafe" (Kameraya bakarak yürüme) istiyorsan, yukarıdaki Rotation kodunu
            // sadece sağ tık basılıyken çalışacak şekilde if içine almalısın.
            // O zaman burayı şöyle açmalısın:
            /*
            Vector3 localInput = _ctx.transform.InverseTransformDirection(targetMoveDirection);
            _ctx.Animator.SetFloat(_ctx.AnimIDInputX, localInput.x * _currentSpeedValues);
            _ctx.Animator.SetFloat(_ctx.AnimIDInputZ, localInput.z * _currentSpeedValues);
            */
        }
    }
}