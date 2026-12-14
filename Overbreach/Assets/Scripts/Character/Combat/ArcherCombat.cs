using Classes;
using Enums;
using UnityEngine;
using Cysharp.Threading.Tasks;
using System.Threading;
using Character.Animation;

namespace Character.Combat
{
    public class ArcherCombat : CharacterCombat
    {
        private  float BasicPower     => Modified(PerkStat.ArcherArrowPower, 1f);
        private  float PiercePower    => Modified(PerkStat.ArcherPiercePower, 2.5f);
        internal int   BonusBounces   => Mathf.RoundToInt(Modified(PerkStat.ArcherBounces));
        internal float BounceReach    => Modified(PerkStat.ArcherBounceRange);
        internal float RetentionBonus => Modified(PerkStat.ArcherRetention);

        [Header("Prefabs")]
        [SerializeField] private GameObject normalArrowPrefab;
        [SerializeField] private GameObject ricochetArrowPrefab;
        [SerializeField] private GameObject piercingArrowPrefab;

        [Header("Archer Settings")]
        [SerializeField] private Transform firePoint;
        [SerializeField] private float ultimateChargeTime = 1.5f;
        private                  float UltimateChargeTime => Modified(PerkStat.ArcherChargeTime, ultimateChargeTime);

        [Header("Animation Correction")]
        [SerializeField] private ArcherSpineCorrection spineCorrection;
        [SerializeField] private float aimResetDelay = 0.8f;

        private float _chargeStart = -1f;

        public float ChargeProgress => _chargeStart < 0f ? -1f :
            Mathf.Clamp01((Time.time - _chargeStart) / Mathf.Max(0.01f, UltimateChargeTime));

        private StatModifier            _ultimateSlowModifier;
        private CancellationTokenSource _ultCts;
        private CancellationTokenSource _aimCts;

        private readonly static int Attack          = Animator.StringToHash("Attack");
        private readonly static int SecondaryAttack = Animator.StringToHash("SecondaryAttack");
        private readonly static int UltimateLoad    = Animator.StringToHash("UltimateLoad");
        private readonly static int UltimateRelease = Animator.StringToHash("UltimateRelease");
        private readonly static int Mobility        = Animator.StringToHash("Mobility");

        protected override void Awake()
        {
            base.Awake();
            if(spineCorrection == null) spineCorrection = GetComponentInChildren<ArcherSpineCorrection>();

            // %20 Yavaşlatma Modifier'ı
            _ultimateSlowModifier = new StatModifier(0.8f, StatModType.PercentMult, 1, this);
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            CleanUpStates();
        }

        protected override SkillTargetType GetSkillTargetType(SkillType type)
        {
            return type switch
                   {
                       SkillType.Basic     => SkillTargetType.Instant,
                       SkillType.Secondary => SkillTargetType.Instant,
                       SkillType.Ultimate  => SkillTargetType.Directional,
                       SkillType.Mobility  => SkillTargetType.Instant,
                       _                   => SkillTargetType.Instant
                   };
        }

        protected override IndicatorData GetIndicatorData(SkillType type) => default;

        protected override bool PreviewFlight(SkillType type)
        {
            if(type != SkillType.Ultimate || piercingArrowPrefab == null) return false;
            Aim.Preview(piercingArrowPrefab, firePoint);
            return true;
        }

        public override void SetMainAttackInput(bool isPressed)
        {
            base.SetMainAttackInput(isPressed);

            if(PreparingUltimate) return;
            if(isPressed)
            {
                _aimCts?.Cancel();
                spineCorrection?.SetAiming(true);
            }
            else
                TriggerAimResetDelay();
        }

        protected override void StartAttackAnimation()
        {
            _aimCts?.Cancel();
            spineCorrection?.SetAiming(true);
            Core.Animator.SetTrigger(Attack);
        }

        protected override void StartSecondaryAnimation()
        {
            _aimCts?.Cancel();
            spineCorrection?.SetAiming(true);
            Core.Animator.SetTrigger(SecondaryAttack);
        }

        protected override void StartUltimateAnimation()
        {
            CleanUpStates();

            spineCorrection?.SetAiming(true);
            Core.AudioPool.PlayLocalSound(SoundType.Sfx_BowTension, transform.position);

            if(Core.StatsController != null)
            {
                Core.StatsController.MoveSpeed.RemoveModifier(_ultimateSlowModifier);
                Core.StatsController.MoveSpeed.AddModifier(_ultimateSlowModifier);
            }

            _ultCts = new CancellationTokenSource();
            HandleUltimateSequenceAsync(_ultCts.Token).Forget();
        }

        private async UniTaskVoid HandleUltimateSequenceAsync(CancellationToken token)
        {
            _chargeStart = Time.time;
            Core.Animator.SetTrigger(UltimateLoad);

            bool canceled = await UniTask.Delay(System.TimeSpan.FromSeconds(UltimateChargeTime), cancellationToken: token).SuppressCancellationThrow();
            if(canceled) return;

            Core.Animator.SetTrigger(UltimateRelease);
        }

        protected override void StartMobilityAnimation()
        {
            CleanUpStates();
            Core.Animator.SetTrigger(Mobility);
        }

        protected override void SpawnBasicAttack(int side)
        {
            SpawnProjectile(normalArrowPrefab, BasicPower);
        }

        protected override void SpawnSecondaryAttack()
        {
            SpawnProjectile(ricochetArrowPrefab, 1f);
            TriggerAimResetDelay();
        }

        protected override void SpawnUltimate(SoundType sound)
        {
            _chargeStart = -1f;
            SpawnProjectile(piercingArrowPrefab, PiercePower);
            TriggerAimResetDelay();

            if(Core.StatsController != null)
                Core.StatsController.MoveSpeed.RemoveModifier(_ultimateSlowModifier); // Başarıyla bitti, yavaşlatmayı kaldır
        }

        protected override void ExecuteMobility()
        {
            base.ExecuteMobility();
        }

        private void SpawnProjectile(GameObject prefab, float skillDamageMultiplier)
        {
            if(prefab != null)
                Aim.Queue(prefab, firePoint, Core.StatsController.Damage.Value * skillDamageMultiplier);
        }

        private void TriggerAimResetDelay()
        {
            _aimCts?.Cancel();
            _aimCts = new CancellationTokenSource();

            ResetAimingWithDelayAsync(_aimCts.Token).Forget();
        }

        private async UniTaskVoid ResetAimingWithDelayAsync(CancellationToken token)
        {
            bool canceled = await UniTask.Delay(System.TimeSpan.FromSeconds(aimResetDelay), cancellationToken: token).SuppressCancellationThrow();
            if(canceled || PreparingUltimate) return;

            spineCorrection?.SetAiming(false);
        }

        public override void CancelAllActions()
        {
            base.CancelAllActions();
            Core.Animator.ResetTrigger(UltimateLoad);
            Core.Animator.ResetTrigger(UltimateRelease);
            CleanUpStates();
        }

        private void CleanUpStates()
        {
            _chargeStart = -1f;
            _aimCts?.Cancel();
            _ultCts?.Cancel();

            if(spineCorrection != null)
                spineCorrection.SetAiming(false);

            if(Core != null && Core.StatsController != null && _ultimateSlowModifier != null)
                Core.StatsController.MoveSpeed.RemoveModifier(_ultimateSlowModifier);
        }
    }
}
