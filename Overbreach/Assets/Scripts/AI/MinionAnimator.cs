using Character;
using Enums;
using Normal.Realtime;
using UnityEngine;

namespace AI
{
    [RequireComponent(typeof(Animator))]
    public class MinionAnimator : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private MinionAICore minionAICore;

        [Header("SFX")]
        [SerializeField] private SoundType attack;
        [SerializeField] private SoundType footstep;

        [Tooltip("Ejderhanın ağzına child olarak eklenmiş Particle System.")]
        [SerializeField] private ParticleSystem dragonBreathVFX;

        private Animator _animator;

        private readonly static int StateHash     = Animator.StringToHash("State");
        private readonly static int DeathTypeHash = Animator.StringToHash("DeathType");

        private void Awake()
        {
            _animator = GetComponent<Animator>();

            if(dragonBreathVFX != null)
            {
                dragonBreathVFX.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                dragonBreathVFX.gameObject.SetActive(false);
            }
        }

        private void OnEnable()
        {
            minionAICore.MinionSync.OnStateChanged += HandleStateChanged;
            HandleStateChanged(minionAICore.MinionSync.CurrentStateEnum);
        }

        private void OnDisable()
        {
            minionAICore.MinionSync.OnStateChanged -= HandleStateChanged;
            if(dragonBreathVFX != null) dragonBreathVFX.Stop();
        }

        /// <summary>
        /// Normcore üzerinden yeni bir durum geldiğinde (Tüm client'larda) tetiklenir.
        /// </summary>
        private void HandleStateChanged(MinionStateEnum newState)
        {
            _animator.SetInteger(StateHash, (int)newState);

            if(newState != MinionStateEnum.Attacking)
            {
                if(dragonBreathVFX != null)
                {
                    dragonBreathVFX.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    dragonBreathVFX.gameObject.SetActive(false);
                }
            }

            if(newState == MinionStateEnum.Dead)
            {
                var   health         = GetComponentInParent<HealthController>();
                float deathTypeValue = (health.EntityID % 2 == 0) ? 0f : 1f;
                _animator.SetFloat(DeathTypeHash, deathTypeValue);
            }
        }

        // =========================================================
        // ANIMATION EVENTS (Unity Animasyon Penceresinden Çağrılacak)
        // =========================================================

        /// <summary>
        /// Animation Event (Kılıç değdiği an veya ok fırladığı an çağrılır)
        /// </summary>
        public void OnAttackAction()
        {
            minionAICore.AudioPool.PlayLocalSound(attack, transform.position);

            if(minionAICore.MinionCombat.MinionType == MinionType.Caraxes && dragonBreathVFX != null)
            {
                dragonBreathVFX.gameObject.SetActive(true);
                dragonBreathVFX.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                dragonBreathVFX.Play(true);
            }

            // Hasarı veya mermiyi yolla (veya DoT döngüsünü başlat)
            minionAICore.MinionCombat.ExecuteAttack();
        }

        public void PlayFootstepSFX()
        {
            minionAICore.AudioPool.PlayLocalSound(footstep, transform.position);
        }
    }
}
