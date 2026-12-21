using Classes;
using Enums;
using UnityEngine;

namespace Character.Combat
{
    public sealed class AssassinCombat : WarriorCombat
    {
        [SerializeField] private GameObject        smoke;
        private                  CharacterCore     _target;
        private                  HealthController  _marked;
        private                  float             _markUntil, _hiddenUntil, _returnUntil;
        private                  Vector3           _origin,    _landing;
        private                  bool              _invisible, _flurry, _chain;
        private readonly         object            _haste = new();
        private                  Renderer[]        _body;
        private                  Material          _veil;
        private                  Material[][]      _outfit;
        private                  float             _hiddenDuration;
        private                  UI.WorldHealthBar _bar;
        internal                 bool              Hidden => Core.Sync.State?.heroState == 1;

        protected override bool            TimedSwing                         => true;
        protected override bool            BufferBasicTap                     => true;
        protected override SkillTargetType GetSkillTargetType(SkillType type) => SkillTargetType.Instant;
        protected override bool            PreviewFlight(SkillType      type) => false;
        protected override bool            UltimateSoundOnImpact              => false;
        protected override void            StartUltimateAnimation()           => Core.Animator.SetTrigger("Ultimate");
        protected override void StartMobilityAnimation()
        {
        }

        protected override bool CanCommit(SkillType type)
        {
            if(type == SkillType.Basic) return true;
            _target = Core.Target(type == SkillType.Ultimate ? 22 : 15);
            if(!_target) return false;
            return type == SkillType.Ultimate || HeroMovement.Ground(
                _target.transform.position - _target.transform.forward * 1.4f, out _landing);
        }

        protected override float MeleeDamage(HealthController target, float damage)
        {
            var delta = (transform.position - target.transform.position).normalized;
            if(target.TryGetComponent<CharacterCore>(out _) && Vector3.Dot(target.transform.forward, delta) < -0.4f)
                damage *= Modified(PerkStat.AssassinBackstab, 1.4f);
            if(target == _marked && target.CurrentHealth < target.MaxHealth * 0.35f)
                damage *= Modified(PerkStat.AssassinExecution, 1);
            return damage;
        }

        protected override void SpawnBasicAttack(int side)
        {
            Reveal();
            base.SpawnBasicAttack(side);
        }

        public override void OnSecondaryAttackInput(bool pressed)
        {
            if(pressed && Time.time < _returnUntil && !IsCasting && !Core.HealthController.IsDead)
            {
                if(Core.Warp(_origin)) _returnUntil = 0;
                return;
            }
            base.OnSecondaryAttackInput(pressed);
        }

        protected override void SpawnSecondaryAttack()
        {
            Reveal();
            _origin = transform.position;
            if(!Core.Warp(_landing)) return;
            _returnUntil = Time.time + Modified(PerkStat.AssassinRecall);
            var victim = _target.HealthController;
            Core.Effect(VfxType.Skill_Dash, _origin);
            Core.Apply(victim, DamageType.SkillTargeted, MeleeDamage(victim, Core.StatsController.Damage.Value));
        }

        protected override void SpawnUltimate(SoundType sound)
        {
            Reveal();
            _marked                     = _target.HealthController;
            Core.Sync.State.markedEnemy = _marked.EntityID;
            _markUntil                  = Time.time + 5;
            Core.Effect(VfxType.SoulDrain, _marked.transform.position);
        }

        protected override void ExecuteMobility()
        {
            _hiddenDuration = Modified(PerkStat.AssassinVanish, 2);
            _hiddenUntil    = Time.time + _hiddenDuration;
            if(Hidden) Reveal();
            Core.Sync.State.heroState = 1;
            Core.StatsController.AddModifier(StatType.MoveSpeed, new StatModifier(0.35f, StatModType.PercentAdd, 200, _haste));
        }

        private void Reveal()
        {
            if(!Hidden) return;
            Core.Sync.State.heroState = 0;
            Core.StatsController.RemoveAllModifiersFromSource(StatType.MoveSpeed, _haste);
        }

        protected override void Update()
        {
            base.Update();
            if(!Core.IsInitialized || Core.Sync.State == null) return;
            if(Core.RealtimeView.isOwnedLocallySelf)
            {
                bool dead = Core.HealthController.IsDead;
                if(dead || Time.time >= _hiddenUntil) Reveal();
                if(dead) _returnUntil = 0;
                if(!_flurry && Modified(PerkStat.AssassinFlurry) > 0)
                {
                    _flurry = true;
                    Core.StatsController.AddModifier(StatType.AttackSpeed,
                        new StatModifier(Modified(PerkStat.AssassinFlurry), StatModType.PercentAdd, 200, this));
                }
                if(Core.Sync.State.markedEnemy != 0 && (dead || !_marked || _marked.IsDead || Time.time >= _markUntil))
                {
                    if(!dead && _marked && _marked.IsDead && Time.time <= _markUntil)
                    {
                        ResetCooldown(SkillType.Secondary);
                        ResetCooldown(SkillType.Mobility);
                        if(!_chain && Modified(PerkStat.AssassinChainKill) > 0)
                        {
                            _chain = true;
                            ResetCooldown(SkillType.Ultimate);
                        }
                        else _chain = false;
                    }
                    else _chain = false;
                    _marked                     = null;
                    Core.Sync.State.markedEnemy = 0;
                }
            }
            if(_invisible == Hidden) return;
            _invisible = Hidden;
            if(smoke) Destroy(Instantiate(smoke, transform.position, Quaternion.identity), 2);
            _body ??= GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if(Core.RealtimeView.isOwnedLocallySelf)
            {
                ShowVeil(_invisible);
                Core.AudioPool.PlayLocalSound(_invisible ? SoundType.Sfx_MageDissolve : SoundType.Sfx_WindSlash, transform.position);
                return;
            }
            foreach(var part in _body) part.forceRenderingOff = _invisible;
            if(!_bar) _bar                                    = GetComponentInChildren<UI.WorldHealthBar>(true);
            if(_bar) _bar.gameObject.SetActive(!_invisible);
        }

        private void ShowVeil(bool active)
        {
            if(active)
            {
                if(!_veil) _veil = new Material(Resources.Load<Shader>("AssassinVeil"));
                _outfit = new Material[_body.Length][];
                for(int i = 0; i < _body.Length; i++)
                {
                    if(!_body[i].gameObject.activeInHierarchy) continue;
                    var materials = _body[i].sharedMaterials;
                    _outfit[i]               = materials;
                    _body[i].sharedMaterials = System.Array.ConvertAll(materials, _ => _veil);
                }
            }
            else if(_outfit != null)
            {
                for(int i = 0; i < _body.Length; i++)
                    if(_body[i] && _outfit[i] != null)
                        _body[i].sharedMaterials = _outfit[i];
                _outfit = null;
            }
        }

        protected override void OnDestroy()
        {
            if(_veil) Destroy(_veil);
            base.OnDestroy();
        }

        private void OnGUI()
        {
            if(!Core.IsInitialized || !Core.RealtimeView.isOwnedLocallySelf) return;
            if(Time.time < _returnUntil)
                GUI.Box(new Rect(Screen.width / 2 - 65, Screen.height * 0.66f, 130, 26), $"RMB   ↩   {_returnUntil - Time.time:0.0}");
            if(Hidden)
            {
                float left = Mathf.Max(0, _hiddenUntil - Time.time);
                bool  tr   = SkillReadout.Turkish;
                SkillReadout.Draw((tr ? "GÖRÜNMEZSİN" : "INVISIBLE") + $"   {left:0.0} s",
                    tr ? "Saldırınca görünürsün. Kuleler seni görebilir." : "Attacking reveals you. Towers can still see you.",
                    new Color(0.4f, 0.92f, 1), left / _hiddenDuration);
            }
            if(!_marked || !Camera.main) return;
            var p = Camera.main.WorldToScreenPoint(_marked.transform.position + Vector3.up * 3);
            if(p.z > 0) GUI.Box(new Rect(p.x - 48, Screen.height - p.y, 96, 25), $"✕  {_markUntil - Time.time:0.0}");
        }
    }
}
