using System.Collections;
using Classes;
using Enums;
using UnityEngine;

namespace Character.Combat
{
    public sealed class DragonKnightCombat : WarriorCombat
    {
        [SerializeField] private GameObject[]          dragons;
        [SerializeField] private GameObject            fireball;
        [SerializeField] private SkinnedMeshRenderer   drakePlate;
        private                  DragonRageView        _rageView;
        protected override       float                 BladeLength => 1.61f;
        private                  float                 _fury,  _until, _actionUntil, _lastGain;
        private                  int                   _shown, _action;
        private                  Animator              _dragon;
        private                  SkinnedMeshRenderer[] _human;
        private                  Vector3               _lastPosition;
        private                  string                _pose;
        private                  bool                  _windingUp, _breathHeld;
        private readonly         DragonBreath          _breath = new();
        protected override       bool                  Channeling        => _breath.Active;
        protected override       float                 SecondaryCooldown => Form == 1 ? 8f : base.SecondaryCooldown;
        private const            float                 BannerRange = 24f;
        private                  float                 BannerRadius => Modified(PerkStat.DragonKnightBannerRadius, 5f);
        private readonly         BurningStandard       _standard = new();

        public float RageProgress => Form == 0 ? _fury / 100f :
            Mathf.Clamp01((_until - Time.time) / Modified(PerkStat.DragonKnightDuration, 12));

        private int   Form  => Core.Sync.State?.heroState ?? 0;
        private float Power => Core.StatsController.Damage.Value * Modified(PerkStat.DragonKnightPower, 1);

        protected override void Start()
        {
            base.Start();
            _rageView = new DragonRageView(drakePlate, swordJoint);
        }

        protected override void OnDestroy()
        {
            _rageView?.Dispose();
            base.OnDestroy();
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            GetComponent<CombatBroadcaster>().OnLocalHitCaused += OnHit;
        }

        protected override void OnDisable()
        {
            _rageView?.Show(0);
            StopAllCoroutines();
            _standard.Clear();
            _breath.Clear(Core);
            _breathHeld                                        =  false;
            GetComponent<CombatBroadcaster>().OnLocalHitCaused -= OnHit;
            base.OnDisable();
        }

        private void OnHit(CombatHitData hit)
        {
            if(Core.HealthController.IsDead || hit.Damage <= 0 || hit.DamageType == DamageType.Burn) return;
            if(Form == 2) Core.HealthController.Heal(hit.Damage * 0.12f);
            if(Form != 0 || Time.time < _lastGain) return;
            _lastGain = Time.time + 0.25f;
            _fury     = Mathf.Min(100, _fury + Modified(PerkStat.DragonKnightFuryGain, 15));
        }

        protected override bool TimedSwing     => true;
        protected override bool BufferBasicTap => true;
        protected override SkillTargetType GetSkillTargetType(SkillType type) =>
            type == SkillType.Secondary && Form == 0 ? SkillTargetType.AoE : SkillTargetType.Instant;

        protected override IndicatorData GetIndicatorData(SkillType type) =>
            new IndicatorData { Range = BannerRange, Radius = BannerRadius };

        protected override Color AreaTint                      => new Color(1f, 0.4f, 0.055f);
        protected override bool  PreviewFlight(SkillType type) => false;
        protected override bool  UltimateSoundOnImpact         => false;
        protected override bool CanCommit(SkillType type)
        {
            if(type == SkillType.Secondary && Form == 1) return Core.IsBot || _breathHeld;
            if(type == SkillType.Ultimate) return _fury >= 100 && Form == 0;
            if(type != SkillType.Secondary || Form != 0) return true;
            if((!Core.IsBot && !Core.MainCameraTransform) || !Physics.Raycast(LastAimedPosition + Vector3.up, Vector3.down,
                   out var ground, 3f, groundLayerMask, QueryTriggerInteraction.Ignore)) return false;
            var offset = ground.point - transform.position;
            if(new Vector2(offset.x, offset.z).magnitude > BannerRange + 1 || ground.normal.y < 0.65f) return false;
            LastAimedPosition = ground.point;
            return true;
        }
        protected override void  StartUltimateAnimation()                           => Core.Animator.SetTrigger("Ultimate");
        protected override float MeleeDamage(HealthController target, float damage) => Power;

        public override void OnUltimateInput(bool pressed)
        {
            if(pressed && Form != 0 && !IsCasting && !_windingUp)
            {
                EndForm();
                return;
            }
            base.OnUltimateInput(pressed);
        }

        protected override void SpawnUltimate(SoundType sound)
        {
            _fury                     = 0;
            _until                    = Time.time + Modified(PerkStat.DragonKnightDuration, 12);
            Core.Sync.State.heroState = Modified(PerkStat.DragonKnightSoulEater) > 0 ? 2 : Modified(PerkStat.DragonKnightNightmare) > 0 ? 3 : 1;
            if(Form == 3)
            {
                Core.StatsController.AddModifier(StatType.Health, new StatModifier(250, StatModType.Flat, 100, this));
                Core.StatsController.AddModifier(StatType.Armor, new StatModifier(40, StatModType.Flat, 100, this));
                Core.HealthController.Heal(250);
            }
            Core.Effect(VfxType.Hit_Meteor, transform.position);
        }

        private void EndForm()
        {
            _breath.Stop(Core);
            _breathHeld               = false;
            Core.Sync.State.heroState = 0;
            Core.StatsController.RemoveAllModifiersFromSource(StatType.Health, this);
            Core.StatsController.RemoveAllModifiersFromSource(StatType.Armor, this);
        }

        private void Animate(int slot) => Core.Sync.State.dragonAction = ((Core.Sync.State.dragonAction / 4) + 1) * 4 + slot;

        protected override void StartAttackAnimation()
        {
            if(Form == 0)
            {
                base.StartAttackAnimation();
                return;
            }
            _windingUp = true;
            Animate(1);
            ScheduleImpact(Mathf.Min(CalculatedMainCooldown * 0.45f, Form == 2 ? 0.32f : 0.23f),
                Form == 2 ? SoundType.Sfx_Cast_Fireball : SoundType.Sfx_BladeFinish);
        }

        public override void OnSecondaryAttackInput(bool pressed)
        {
            _breathHeld = pressed && Core.IsInitialized && Form == 1;
            if(!pressed) _breath.Stop(Core);
            base.OnSecondaryAttackInput(pressed);
        }

        protected override void StartSecondaryAnimation()
        {
            if(Form == 1)
            {
                Release(SkillType.Secondary, SoundType.None);
                return;
            }
            _windingUp = true;
            if(Form == 0)
                Core.Animator.CrossFadeInFixedTime("Combat Layer.Secondary Attack", 0.055f, 1, 0);
            else Animate(2);
            ScheduleImpact(Form == 3 ? 0.16f : 0.33f, Form switch
                                                      {
                                                          0 => SoundType.Sfx_GroundBreak,
                                                          2 => SoundType.Sfx_WindSlash, _ => SoundType.Sfx_Golem_Attack
                                                      });
        }

        public override void CancelAllActions()
        {
            _windingUp  = false;
            _breathHeld = false;
            _breath.Stop(Core);
            base.CancelAllActions();
        }

        protected override void SpawnBasicAttack(int side)
        {
            _windingUp = false;
            if(Form == 0)
            {
                base.SpawnBasicAttack(side);
                return;
            }
            if(Form == 2) Aim.Queue(fireball, null, Power * 1.6f);
            else Strike(5, 65, Form == 3 ? 1.8f : 1.5f);
        }

        protected override void SpawnSecondaryAttack()
        {
            _windingUp = false;
            Core.StateMachine.PulseCamera(0.8f);
            if(Form == 0)
            {
                _standard.Plant(Core, LastAimedPosition, BannerRadius, Power);
                Core.Effect(VfxType.Hit_Meteor, LastAimedPosition);
                return;
            }
            if(Form == 1)
            {
                _breath.Start(Core, Power);
            }
            else if(Form == 2)
            {
                Wave(7, 180);
                Strike(7, 180, 1.6f, DamageType.Knockback);
            }
            else StartCoroutine(Rush(10, 2.2f, false, true));
        }

        private void Wave(float range, float halfAngle) =>
            Core.VfxManager.BroadcastVfx(VfxType.DragonWave, transform.position, transform.rotation,
                scale: new Vector3(range, halfAngle, Form == 2 ? 1 : 0));

        private IEnumerator Rush(float range, float multiplier, bool leap, bool horn = false)
        {
            var start     = transform.position;
            var direction = transform.forward;
            if(!AI.BotTactics.SafeAbility(Core, start + direction * range)) yield break;
            var   controller = Core.CharacterController;
            float duration   = leap ? 0.48f : 0.24f;
            float progress   = 0;
            LockMovement();
            Core.Effect(VfxType.Skill_Dash, start);
            while(progress < 1)
            {
                if(!IsCasting) yield break;
                if(Core.HealthController.IsDead || !controller.enabled)
                {
                    UnlockMovement();
                    yield break;
                }
                float next = Mathf.Min(1, progress + Time.deltaTime / duration);
                float lift = leap ? 1.5f * (Mathf.Sin(next * Mathf.PI) - Mathf.Sin(progress * Mathf.PI)) : 0;
                controller.Move(direction * ((next - progress) * range) + Vector3.up * lift);
                progress = next;
                yield return null;
            }
            UnlockMovement();
            if(Core.HealthController.IsDead) yield break;
            if(leap)
            {
                Core.Effect(VfxType.Hit_Meteor, transform.position);
                Strike(4, 180, multiplier);
                yield break;
            }
            if(horn)
            {
                Wave(2.5f, 180);
                Core.Effect(VfxType.Hit_Meteor, transform.position);
                Core.StateMachine.PulseCamera(1f);
            }
            var path = transform.position - start;
            foreach(var enemy in Core.Nearby(start + path / 2, path.magnitude / 2 + 2.5f, false))
            {
                var delta   = enemy.transform.position - start;
                var closest = path.normalized * Mathf.Clamp(Vector3.Dot(delta, path.normalized), 0, path.magnitude);
                if((delta - closest).magnitude > 2.5f) continue;
                Core.Apply(enemy, DamageType.SkillArea, Power * multiplier);
            }
        }

        protected override void ExecuteMobility()
        {
            if(Form == 0)
            {
                StartCoroutine(Rush(7, 0.9f, false));
                return;
            }
            Animate(3);
            if(Form == 3)
            {
                StartCoroutine(Rush(8, 1, true));
            }
            else base.ExecuteMobility();
        }

        private void Strike(float radius, float angle, float multiplier, DamageType effect = DamageType.Default)
        {
            foreach(var enemy in Core.Nearby(transform.position, radius, false, true))
            {
                var delta = enemy.transform.position - transform.position;
                if(Vector3.Angle(transform.forward, delta) > angle ||
                   ProjectileAim.WorldHit(new Ray(transform.position, delta), delta.magnitude,
                       0.05f, transform, Core.PlayerTeam, out _)) continue;
                Core.Apply(enemy, DamageType.SkillArea, Power * multiplier);
                if(effect != DamageType.Default && enemy.TryGetComponent<CharacterCore>(out _))
                    Core.CombatBroadcaster.BroadcastHit(new CombatHitData
                                                        {
                                                            TargetEntityID = enemy.EntityID, DamageType = effect
                                                        }, transform.position);
            }
        }

        protected override void Update()
        {
            base.Update();
            if(!Core.IsInitialized || Core.Sync.State == null) return;
            _standard.Tick(Core);
            var state = Core.Sync.State;
            if(Core.RealtimeView.isOwnedLocallySelf)
            {
                int stage                                    = _fury >= 100f ? 2 : _fury >= 50f ? 1 : 0;
                if(state.rageStage != stage) state.rageStage = stage;
            }
            _rageView?.Show(Form == 0 && !Core.HealthController.IsDead ? state.rageStage : 0);
            if(Core.RealtimeView.isOwnedLocallySelf && Form != 0 && ((Time.time >= _until && !_windingUp) || Core.HealthController.IsDead))
                EndForm();
            if(Form != _shown)
            {
                _human ??= GetComponentsInChildren<SkinnedMeshRenderer>(true);
                foreach(var part in _human) part.forceRenderingOff = Form != 0;
                if(_dragon)
                {
                    Destroy(_dragon.gameObject);
                    _dragon = null;
                }
                _shown = Form;
                if(Form == 0) return;
                var body = Instantiate(dragons[Form - 1], transform, false);
                body.transform.SetLocalPositionAndRotation(Vector3.down, Quaternion.identity);
                body.transform.localScale = Vector3.one * (Form == 1 ? 0.36f : 0.46f);
                _dragon                   = body.GetComponent<Animator>();
                _dragon.applyRootMotion   = false;
                _action                   = Core.Sync.State.dragonAction;
                Pose("Scream", 0.65f);
            }
            if(Form == 0 || !_dragon) return;
            if(Form == 1 && _breath.Animate(Core, _dragon))
            {
                _pose        = null;
                _actionUntil = 0;
                return;
            }
            if(_action != Core.Sync.State.dragonAction)
            {
                _action = Core.Sync.State.dragonAction;
                Pose((_action % 4) switch
                     {
                         1 => Form == 2 ? "Fireball Shoot" : "Claw Attack",
                         2 => Form == 2 ? "Tail Attack" : Form == 3 ? "Horn Attack" : "Flame Attack",
                         _ => Form == 3 ? "Jump" : "Fly Forward"
                     }, 0.68f);
            }
            else if(Time.time >= _actionUntil)
            {
                var pose = (transform.position - _lastPosition).sqrMagnitude > 0.0001f ? "Run" : Form == 1 ? "Idle01" : "Idle";
                if(_pose != pose || _dragon.GetCurrentAnimatorStateInfo(0).normalizedTime >= 1) Pose(pose, 0.15f);
            }
            _lastPosition = transform.position;
        }

        protected override void LateUpdate()
        {
            base.LateUpdate();
            if(Core.IsInitialized && Core.Sync.State != null)
                _breath.Tick(Core, Form == 1 && _dragon);
        }

        private void Pose(string pose, float seconds)
        {
            _pose        = pose;
            _actionUntil = Time.time + seconds;
            _dragon.CrossFadeInFixedTime(pose, 0.08f, 0, 0);
        }
    }
}
