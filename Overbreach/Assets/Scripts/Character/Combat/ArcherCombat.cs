using Classes;
using Enums;
using UnityEngine;
using Cysharp.Threading.Tasks;
using System.Threading;
using Character.Animation;
using Core.Managers;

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

        private readonly static int           Attack          = Animator.StringToHash("Attack");
        private readonly static int           SecondaryAttack = Animator.StringToHash("SecondaryAttack");
        private readonly static int           UltimateLoad    = Animator.StringToHash("UltimateLoad");
        private readonly static int           UltimateRelease = Animator.StringToHash("UltimateRelease");
        private                 ArcherEffects _effects;
        private                 bool          _empowered;
        private                 int           _lastHero, _streak;

        protected override void Awake()
        {
            base.Awake();
            _effects = gameObject.AddComponent<ArcherEffects>();
            _effects.Initialize(GetComponentInChildren<Animator>(), firePoint.Find("BowRig/bowJoint"));
            if(spineCorrection == null) spineCorrection = GetComponentInChildren<ArcherSpineCorrection>();

            // %20 Yavaşlatma Modifier'ı
            _ultimateSlowModifier = new StatModifier(0.8f, StatModType.PercentMult, 1, this);
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            GetComponent<CombatBroadcaster>().OnLocalHitCaused += EagleEye;
            GetComponent<HealthController>().OnDeath.AddListener(ResetArcher);
        }

        private void EagleEye(CombatHitData hit)
        {
            if(hit.Damage <= 0 || Core.HealthController.IsDead) return;
            var target = EntityRegistry.GetTransform(hit.TargetEntityID);
            if(!target || !target.TryGetComponent<CharacterCore>(out var hero) || hero.PlayerTeam == Core.PlayerTeam ||
               !hero.IsInitialized || hero.HealthController.IsDead)
            {
                _streak = _lastHero = 0;
                return;
            }
            _streak   = _lastHero == hit.TargetEntityID ? _streak + 1 : 1;
            _lastHero = hit.TargetEntityID;
            if(_streak < 3) return;
            _streak = 0;
            _effects.Mark(hero);
        }

        private void ResetArcher()
        {
            _streak    = _lastHero = 0;
            _empowered = false;
            CleanUpStates();
            if(_effects) _effects.Clear();
        }

        protected override void OnDisable()
        {
            GetComponent<CombatBroadcaster>().OnLocalHitCaused -= EagleEye;
            GetComponent<HealthController>().OnDeath.RemoveListener(ResetArcher);
            base.OnDisable();
            ResetArcher();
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
                if(Core.Perks?.Has(PerkStat.ArcherChargeTime) != true)
                    Core.StatsController.MoveSpeed.AddModifier(_ultimateSlowModifier);
            }

            _ultCts = new CancellationTokenSource();
            HandleUltimateSequenceAsync(_ultCts.Token).Forget();
        }

        private async UniTaskVoid HandleUltimateSequenceAsync(CancellationToken token)
        {
            _chargeStart = Time.time;
            Signal(VfxType.BowCharge, Quaternion.identity, UltimateChargeTime);
            Core.Animator.SetTrigger(UltimateLoad);

            bool canceled = await UniTask.Delay(System.TimeSpan.FromSeconds(UltimateChargeTime), cancellationToken: token).SuppressCancellationThrow();
            if(canceled) return;

            Core.Animator.SetTrigger(UltimateRelease);
        }

        protected override void StartMobilityAnimation() => CleanUpStates();

        internal void BeginRoll(Vector3 direction)
        {
            _empowered = true;
            Signal(VfxType.EvasiveRoll, Quaternion.LookRotation(direction), DashDuration);
        }

        private void Signal(VfxType type, Quaternion rotation, float duration = 0f)
        {
            if(!Core || !Core.RealtimeView || !Core.RealtimeView.isOwnedLocallySelf) return;
            if(_effects) _effects.Play(type, rotation, duration);
            if(Core.VfxManager && Core.HealthController)
                Core.VfxManager.BroadcastVfx(type, transform.position, rotation, Core.HealthController.EntityID,
                    Vector3.one * duration);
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
            bool refundRoll = _empowered && Core.Perks?.Has(PerkStat.ArcherPiercePower) == true;
            SpawnProjectile(piercingArrowPrefab, PiercePower);
            if(refundRoll) ResetCooldown(SkillType.Mobility);
            TriggerAimResetDelay();

            if(Core.StatsController != null)
                Core.StatsController.MoveSpeed.RemoveModifier(_ultimateSlowModifier); // Başarıyla bitti, yavaşlatmayı kaldır
        }

        private void SpawnProjectile(GameObject prefab, float skillDamageMultiplier)
        {
            if(!prefab) return;
            if(_empowered || prefab == piercingArrowPrefab)
                Signal(VfxType.BowRelease, Quaternion.identity);
            float bonus = _empowered ? 1.3f : 1f;
            _empowered = false;
            Aim.Queue(prefab, firePoint, Core.StatsController.Damage.Value * skillDamageMultiplier * bonus);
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
            if(_chargeStart >= 0) Signal(VfxType.BowCancel, Quaternion.identity);
            _chargeStart = -1f;
            _aimCts?.Cancel();
            _ultCts?.Cancel();

            if(spineCorrection != null)
                spineCorrection.SetAiming(false);

            if(Core != null && Core.StatsController != null && Core.StatsController.IsInitialized && _ultimateSlowModifier != null)
                Core.StatsController.MoveSpeed.RemoveModifier(_ultimateSlowModifier);
        }
    }
}
