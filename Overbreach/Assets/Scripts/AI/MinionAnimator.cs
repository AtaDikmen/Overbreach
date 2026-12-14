using Character;
using Enums;
using UnityEngine;

namespace AI
{
    [RequireComponent(typeof(Animator))]
    public class MinionAnimator : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private MinionAICore minionAICore;

        [Tooltip("Ejderhanın ağzına child olarak eklenmiş Particle System.")]
        [SerializeField] private ParticleSystem dragonBreathVFX;

        private Animator   _animator;
        private MinionSync _sync;
        private int        _pendingFoot;

        private readonly static int StateHash     = Animator.StringToHash("State");
        private readonly static int DeathTypeHash = Animator.StringToHash("DeathType");

        private static readonly int AttackSpeedHash = Animator.StringToHash("AttackSpeedMult");

        private void Update()
        {
            if(_sync.CurrentStateEnum == MinionStateEnum.Attacking)
                _animator.SetFloat(AttackSpeedHash, minionAICore.Stats.AttackSpeedMultiplier);
        }

        private static readonly int   AttackState = Animator.StringToHash("shield_04_attack_A");
        public const            float FlameStart  = 0.2735849f;

        private void LateUpdate()
        {
            // Animation events run before the final bone transforms are written.
            if(_pendingFoot != 0)
            {
                bool left = _pendingFoot == 1;
                _pendingFoot = 0;
                if(_sync.IsActive && _sync.CurrentStateEnum == MinionStateEnum.Walking)
                {
                    var foot = _animator.GetBoneTransform(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
                    var toes = _animator.GetBoneTransform(left ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes);
                    if(foot) _sync.Feedback?.Step(toes ? (foot.position + toes.position) * 0.5f : foot.position);
                    PlayFootstepSFX();
                }
            }

            if(dragonBreathVFX == null || _sync.CurrentStateEnum != MinionStateEnum.Attacking) return;
            var   state = _animator.IsInTransition(0) ? _animator.GetNextAnimatorStateInfo(0) : _animator.GetCurrentAnimatorStateInfo(0);
            float phase = Mathf.Repeat(state.normalizedTime, 1f);
            if(state.shortNameHash == AttackState && phase < FlameStart)
                _sync.Feedback?.Warn(phase / FlameStart);
            else _sync.Feedback?.Hide();
        }

        private void Awake()
        {
            _animator = GetComponent<Animator>();
            _sync     = minionAICore.GetComponent<MinionSync>();

            if(dragonBreathVFX != null)
            {
                dragonBreathVFX.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                dragonBreathVFX.gameObject.SetActive(false);
            }
        }

        private void OnEnable()
        {
            _sync.OnStateChanged += HandleStateChanged;
            HandleStateChanged(_sync.CurrentStateEnum);
        }

        private void OnDisable()
        {
            _pendingFoot = 0;
            if(_sync != null) _sync.OnStateChanged -= HandleStateChanged;
            OnBreathEnd();
        }

        /// <summary>
        /// Normcore üzerinden yeni bir durum geldiğinde (Tüm client'larda) tetiklenir.
        /// </summary>
        private void HandleStateChanged(MinionStateEnum newState)
        {
            _animator.SetInteger(StateHash, (int)newState);

            if(newState != MinionStateEnum.Attacking) OnBreathEnd();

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
            if(!_sync.IsActive ||
               _sync.CurrentStateEnum != MinionStateEnum.Attacking) return;
            minionAICore.VoiceController.PlayAttackSfx();

            if(minionAICore.MinionCombat.MinionType == MinionType.Caraxes && dragonBreathVFX != null)
            {
                dragonBreathVFX.gameObject.SetActive(true);
                dragonBreathVFX.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                dragonBreathVFX.Play(true);
            }

            // Hasarı veya mermiyi yolla (veya DoT döngüsünü başlat)
            minionAICore.MinionCombat.ExecuteAttack();
        }

        public void OnBreathEnd()
        {
            if(minionAICore != null) minionAICore.MinionCombat?.StopAttack();
            if(dragonBreathVFX == null) return;
            dragonBreathVFX.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            dragonBreathVFX.gameObject.SetActive(false);
        }

        public void OnGolemStep(int foot) => _pendingFoot = foot;

        public void PlayFootstepSFX()
        {
            if(!_sync.IsActive || _sync.CurrentStateEnum != MinionStateEnum.Walking) return;
            minionAICore.VoiceController.PlayFootstepSfx();
        }
    }
}
