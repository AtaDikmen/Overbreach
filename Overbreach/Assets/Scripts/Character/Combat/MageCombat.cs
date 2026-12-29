using System.Collections.Generic;
using Normal.Realtime;
using UnityEngine;
using System.Threading;
using Character.Combat.Projectile;
using Classes;
using Core.Managers;
using Cysharp.Threading.Tasks;
using Enums;

namespace Character.Combat
{
    public class MageCombat : CharacterCombat
    {
        private float Siphon   => Modified(PerkStat.MageHealPerMark);
        private float OrbPower => Modified(PerkStat.MageOrbPower, 1f);

        [Header("Mage Settings")]
        [SerializeField] private GameObject magicOrbPrefab;
        [SerializeField] private GameObject meteorPrefab;

        [Header("Passive Mark Settings")]
        [SerializeField] private float markDuration = 6.0f;
        [SerializeField] private int   maxMarks                 = 5;
        [SerializeField] private float baseDetonationMultiplier = 0.5f;
        private                  float BaseDetonationMultiplier => Modified(PerkStat.MageDetonationPower, baseDetonationMultiplier);
        [SerializeField] private float damageMultiplierPerMark = 0.25f;
        private                  float DamageMultiplierPerMark => Modified(PerkStat.MageMarkPower, damageMultiplierPerMark);

        [SerializeField] private VfxType statusVfxType;
        [SerializeField] private VfxType detonateVfxType;

        [Header("Ultimate Settings")]
        [SerializeField] private float ultimateRange = 20f;
        private                  float UltimateRange => Modified(PerkStat.MageMeteorRange, ultimateRange);
        [SerializeField] private float meteorDuration   = 3.0f;
        [SerializeField] private int   meteorsPerSecond = 4;
        private                  int   MeteorsPerSecond => Mathf.Max(1, Mathf.RoundToInt(Modified(PerkStat.MageMeteorRate, meteorsPerSecond)));
        [SerializeField] private float meteorHeight = 15f;
        [SerializeField] private float spawnRadius  = 8f;

        [Header("Fire Points")]
        [SerializeField] private Transform leftHandFirePoint;
        [SerializeField] private Transform rightHandFirePoint;

        private bool _useRightHand = false;


        private CombatMarkTracker _passiveMarks;
        public  CombatMarkTracker Marks        => _passiveMarks;
        public  float             MarkDuration => markDuration;

        private readonly static int   IsRightHand     = Animator.StringToHash("IsRightHand");
        private readonly static int   Attack          = Animator.StringToHash("Attack");
        private readonly static int   SecondaryAttack = Animator.StringToHash("SecondaryAttack");
        private readonly static int   Ultimate        = Animator.StringToHash("Ultimate");
        protected override      Color AreaTint => new Color(1f, .36f, .08f, .72f);

        protected override void Awake()
        {
            base.Awake();
            _passiveMarks = new CombatMarkTracker(markDuration, maxMarks);
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            GetComponent<CombatBroadcaster>().OnLocalHitCaused += OnTargetHit;

            // Hedef öldüğünde mark tracker'dan temizle
            EntityRegistry.OnEntityDied += HandleEntityDeath;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            GetComponent<CombatBroadcaster>().OnLocalHitCaused -= OnTargetHit;

            EntityRegistry.OnEntityDied -= HandleEntityDeath;
        }

        private void HandleEntityDeath(int entityId)
        {
            // Eğer ölen adam listemizdeyse anında temizle. Sağ tık artık onu hedefleyemez.
            _passiveMarks?.RemoveTarget(entityId);
        }

        protected override void Update()
        {
            base.Update();

            if(Core.RealtimeView.isOwnedLocallySelf) RemoveExpiredMarks();
        }

        private void RemoveExpiredMarks()
        {
            var expiredMarks = _passiveMarks.UpdateAndGetExpired();
            foreach(int targetId in expiredMarks)
            {
                if(statusVfxType != VfxType.None && Core.VfxManager != null)
                    SendRune(statusVfxType, targetId, 0);
            }
        }

        private void OnTargetHit(CombatHitData hit)
        {
            if(!EntityRegistry.IsAlive(hit.TargetEntityID)) return;

            if(hit.DamageType == DamageType.BasicAttack) AddRune(hit.TargetEntityID);
        }

        internal void Resonance(int targetId)
        {
            if(isActiveAndEnabled && (_passiveMarks.HasMark(targetId) || Core.Perks?.Has(PerkStat.MageMeteorRange) == true))
                AddRune(targetId);
        }

        private void AddRune(int targetId)
        {
            int stacks = _passiveMarks.AddMark(targetId);
            SendRune(statusVfxType, targetId, stacks);
        }

        private void SendRune(VfxType type, int targetId, int stacks)
        {
            if(type != VfxType.None && Core.VfxManager)
                Core.VfxManager.BroadcastRune(type, Core.HealthController.EntityID, targetId, stacks, markDuration);
        }

        protected override SkillTargetType GetSkillTargetType(SkillType type)
        {
            return type switch
                   {
                       SkillType.Basic     => SkillTargetType.Directional,
                       SkillType.Secondary => SkillTargetType.Instant,
                       SkillType.Ultimate  => SkillTargetType.AoE,
                       SkillType.Mobility  => SkillTargetType.Instant,
                       _                   => SkillTargetType.Instant
                   };
        }

        protected override IndicatorData GetIndicatorData(SkillType type)
        {
            return type switch
                   {
                       SkillType.Basic    => new IndicatorData { Range = 0f, Radius            = 0f },
                       SkillType.Ultimate => new IndicatorData { Range = UltimateRange, Radius = spawnRadius },
                       _                  => new IndicatorData { Range = 0f, Radius            = 0f }
                   };
        }

        protected override bool CanCommit(SkillType type)
        {
            if(type != SkillType.Secondary) return true;
            RemoveExpiredMarks();
            if(_passiveMarks.HasActiveMarks()) return true;
            if(!Core.IsBot) Core.AudioPool.PlayLocalSound(SoundType.Sfx_EmptyRune, transform.position);
            return false;
        }

        public override void CancelAllActions()
        {
            base.CancelAllActions();
            Core.Animator.ResetTrigger(Ultimate);
        }

        protected override void StartAttackAnimation()
        {
            _useRightHand = !_useRightHand;
            Core.Animator.SetBool(IsRightHand, _useRightHand);
            Core.Animator.ResetTrigger(Attack);
            Core.Animator.SetTrigger(Attack);
        }

        protected override void StartSecondaryAnimation()
        {
            Core.Animator.SetTrigger(SecondaryAttack);
        }

        protected override void StartUltimateAnimation()
        {
            Core.Animator.SetTrigger(Ultimate);
        }

        protected override void StartMobilityAnimation()
        {
            Core.Animator.SetBool(Core.StateMachine.AnimIDIsGrounded, false);
            Core.Animator.SetTrigger(Core.StateMachine.AnimIDJump);
        }

        protected override void SpawnBasicAttack(int side)
        {
            var selectedFirePoint = side == 1 ? rightHandFirePoint : leftHandFirePoint;
            if(selectedFirePoint == null)
                selectedFirePoint = leftHandFirePoint != null ? leftHandFirePoint : transform;

            if(magicOrbPrefab != null) Aim.Queue(magicOrbPrefab, selectedFirePoint, Core.StatsController.Damage.Value * OrbPower);
        }

        protected override void SpawnSecondaryAttack()
        {
            var consumedTargets = _passiveMarks.ConsumeAllMarks();

            if(consumedTargets.Count == 0) return;

            var   detonationHits  = new List<CombatHitData>();
            float baseStatsDamage = Core.StatsController != null ? Core.StatsController.Damage.Value : 0f;

            int consumed = 0;
            foreach((int targetId, int stacks) in consumedTargets)
            {
                consumed += stacks;
                float baseDetonationDamage  = baseStatsDamage * BaseDetonationMultiplier;
                float markDamage            = stacks * (baseStatsDamage * DamageMultiplierPerMark);
                float totalDetonationDamage = baseDetonationDamage + markDamage;

                detonationHits.Add(new CombatHitData
                                   {
                                       TargetEntityID = targetId,
                                       Damage         = totalDetonationDamage,
                                       DamageType     = DamageType.Detonation,
                                       IsCritical     = false
                                   });

                SendRune(detonateVfxType, targetId, stacks);
            }

            Core.CombatBroadcaster.BroadcastHits(detonationHits);
            if(Siphon > 0f) Core.HealthController.Heal(Mathf.Min(Modified(PerkStat.MageHealPerMarkCap), consumed * Siphon));
        }

        protected override void SpawnUltimate(SoundType sound)
        {
            Core.VfxManager.BroadcastVfx(VfxType.MeteorShower, LastAimedPosition, Quaternion.identity,
                Core.HealthController.EntityID, new Vector3(spawnRadius, meteorDuration, 0));
            var token = this.GetCancellationTokenOnDestroy();
            MeteorShowerAsync(LastAimedPosition, token).Forget();
        }

        protected override void ExecuteMobility()
        {
            base.ExecuteMobility();
        }

        private async UniTaskVoid MeteorShowerAsync(Vector3 targetCenter, CancellationToken token)
        {
            int   rate  = MeteorsPerSecond;
            int   count = Mathf.CeilToInt(meteorDuration * rate);
            float start = Time.time;

            float meteorDamage = Core.StatsController.Damage.Value * 1.5f;

            for(int i = 0; i < count; i++)
            {
                if(token.IsCancellationRequested) return;

                var randomCircle = i % rate == 0 && Core.Perks?.Has(PerkStat.MageMeteorRate) == true
                    ? Vector2.zero : Random.insideUnitCircle * spawnRadius;
                var spawnPos = targetCenter + new Vector3(randomCircle.x, meteorHeight, randomCircle.y);

                var options = new Realtime.InstantiateOptions
                              {
                                  ownedByClient = true,
                                  useInstance   = Core.RealtimeView.realtime
                              };

                if(meteorPrefab != null)
                {
                    var meteorObj = Realtime.Instantiate("Projectile/" + meteorPrefab.name, spawnPos, Quaternion.Euler(90, 0, 0), options);
                    var meteor    = meteorObj.GetComponent<MeteorProjectile>();

                    if(meteor != null)
                        meteor.Initialize(Core.CombatBroadcaster, Core.VfxManager, Vector3.down, meteorDamage);
                }

                if(i + 1 == count) break;
                // Keep the last meteor inside the forecast, including the faster perk.
                float next = start + (i + 1f) / rate;
                while(Time.time < next)
                {
                    if(token.IsCancellationRequested) return;
                    await UniTask.Yield();
                }
            }
        }
    }
}
