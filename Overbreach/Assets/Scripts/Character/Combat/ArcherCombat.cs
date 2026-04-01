using Character.Combat.Projectile;
using Classes;
using Enums;
using Normal.Realtime;
using UnityEngine;
using Cysharp.Threading.Tasks;
using System.Threading;
using Character.Animation;

namespace Character.Combat
{
    public class ArcherCombat : CharacterCombat
    {
        [Header("Prefabs")]
        [SerializeField] private GameObject normalArrowPrefab;
        [SerializeField] private GameObject ricochetArrowPrefab;
        [SerializeField] private GameObject piercingArrowPrefab;

        [Header("Archer Settings")]
        [SerializeField] private Transform firePoint;
        [SerializeField] private float ultimateChargeTime = 1.5f; // Ulti germe süresi

        [Header("Animation Correction")]
        [SerializeField] private ArcherSpineCorrection spineCorrection;
        [SerializeField] private float aimResetDelay = 0.8f;

        private StatModifier            _ultimateSlowModifier;
        private CancellationTokenSource _ultCts;
        private CancellationTokenSource _aimCts;

        // Animator Hash'leri (Mevcut State Machine'ine göre isimleri ayarla)
        private readonly static int Attack          = Animator.StringToHash("Attack");
        private readonly static int SecondaryAttack = Animator.StringToHash("SecondaryAttack");
        private readonly static int UltimateLoad    = Animator.StringToHash("UltimateLoad");    // Yayı germe animasyonu
        private readonly static int UltimateRelease = Animator.StringToHash("UltimateRelease"); // Oku bırakma animasyonu
        private readonly static int Mobility        = Animator.StringToHash("Mobility");

        protected override void Awake()
        {
            base.Awake();
            if(spineCorrection == null) spineCorrection = GetComponentInChildren<ArcherSpineCorrection>();

            // Ulti atarken karakteri %20 yavaşlatır
            _ultimateSlowModifier = new StatModifier(0.2f, StatModType.PercentMult, 1, this);
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            _ultCts?.Cancel();

            spineCorrection.SetAiming(false);

            if(Core != null && Core.StatsController != null)
                Core.StatsController.MoveSpeed.RemoveModifier(_ultimateSlowModifier);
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

        protected override IndicatorData GetIndicatorData(SkillType type)
        {
            // if(type == SkillType.Ultimate)
            // {
            //     // Delip geçen okun göstergesi: 30 metre uzunluk, 1 metre genişlik (Çap=2)
            //     return new IndicatorData { Range = 30f, Radius = 1f };
            // }

            return new IndicatorData { Range = 0f, Radius = 0f };
        }

        public override void SetMainAttackInput(bool isPressed)
        {
            base.SetMainAttackInput(isPressed);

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
            Core.Animator.SetTrigger(Attack);
        }

        protected override void StartSecondaryAnimation()
        {
            spineCorrection.SetAiming(true);
            Core.Animator.SetTrigger(SecondaryAttack);
        }

        protected override void StartUltimateAnimation()
        {
            spineCorrection.SetAiming(true);

            if(Core.StatsController != null)
                Core.StatsController.MoveSpeed.AddModifier(_ultimateSlowModifier);

            _ultCts?.Cancel();
            _ultCts = new CancellationTokenSource();

            HandleUltimateSequenceAsync(_ultCts.Token).Forget();
        }

        private async UniTaskVoid HandleUltimateSequenceAsync(CancellationToken token)
        {
            // 1. Germe (Load) Animasyonunu Başlat
            Core.Animator.SetTrigger(UltimateLoad);

            // 2. Bekle (Şarj süresi)
            bool canceled = await UniTask.Delay(System.TimeSpan.FromSeconds(ultimateChargeTime), cancellationToken: token).SuppressCancellationThrow();
            if(canceled) return;

            // 3. Fırlatma (Release) Animasyonunu Başlat
            Core.Animator.SetTrigger(UltimateRelease);

            // Not: Animasyon üzerindeki Event (OnUltimateTrigger) çalışıp SpawnUltimate()'i çağıracak.
        }

        protected override void StartMobilityAnimation()
        {
            Core.Animator.SetTrigger(Mobility);
        }

        protected override void SpawnBasicAttack(int side)
        {
            SpawnProjectile(normalArrowPrefab, 1f);
        }

        protected override void SpawnSecondaryAttack()
        {
            SpawnProjectile(ricochetArrowPrefab, 1f);
            TriggerAimResetDelay();
        }

        protected override void SpawnUltimate()
        {
            SpawnProjectile(piercingArrowPrefab, 2.5f);
            TriggerAimResetDelay();

            if(Core.StatsController != null)
                Core.StatsController.MoveSpeed.RemoveModifier(_ultimateSlowModifier);
        }

        protected override void ExecuteMobility()
        {
            base.ExecuteMobility();
        }

        private void SpawnProjectile(GameObject prefab, float skillDamageMultiplier)
        {
            if(prefab == null || Core.MainCameraTransform == null) return;

            float baseDamage     = Core.StatsController != null ? Core.StatsController.Damage.Value : 0f;
            float absoluteDamage = baseDamage * skillDamageMultiplier;

            var ray       = new Ray(Core.MainCameraTransform.position, Core.MainCameraTransform.forward);
            int layerMask = ~LayerMask.GetMask("Player", "Ignore Raycast");

            var targetPoint  = Physics.Raycast(ray, out var hitInfo, 100f, layerMask) ? hitInfo.point : ray.GetPoint(100f);
            var direction    = (targetPoint - firePoint.position).normalized;
            var lookRotation = Quaternion.LookRotation(direction);

            var options = new Realtime.InstantiateOptions
                          {
                              ownedByClient = true,
                              useInstance   = Core.RealtimeView.realtime
                          };

            var newProjectileObj = Realtime.Instantiate("Projectile/" + prefab.name, firePoint.position, lookRotation, options);
            var projectile       = newProjectileObj.GetComponent<BaseProjectile>();

            if(projectile != null)
                projectile.Initialize(Core.CombatBroadcaster, Core.VfxManager, direction, absoluteDamage);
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
            if(canceled) return;

            spineCorrection?.SetAiming(false);
        }

        public override void CancelAllActions()
        {
            base.CancelAllActions();
            CleanUpStates();
        }

        private void CleanUpStates()
        {
            _ultCts?.Cancel();

            spineCorrection?.SetAiming(false);

            if(Core != null && Core.StatsController != null && _ultimateSlowModifier != null)
                Core.StatsController.MoveSpeed.RemoveModifier(_ultimateSlowModifier);
        }
    }
}
