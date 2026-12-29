using Classes;
using Enums;
using UnityEngine;

namespace Character.Combat
{
    public sealed class AssassinCombat : WarriorCombat
    {
        private const            float             MarkDuration = 5f;
        private                  float             _refreshUntil;
        private                  bool              _backstabReady, _ultimateRefreshed;
        private                  GUIStyle          _cue;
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

        private bool Behind(Transform victim)
        {
            var delta = (transform.position - victim.position).normalized;
            return Vector3.Dot(victim.forward, delta) < -0.4f;
        }

        protected override float MeleeDamage(HealthController target, float damage)
        {
            if(target.TryGetComponent<CharacterCore>(out _) && Behind(target.transform))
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
            if(!AI.BotTactics.SafeAbility(Core, _landing) || !Core.Warp(_landing)) return;
            _returnUntil = Time.time + Modified(PerkStat.AssassinRecall);
            var victim = _target.HealthController;
            Core.Effect(VfxType.Skill_Dash, _origin);
            Core.Apply(victim, DamageType.SkillTargeted, MeleeDamage(victim, Core.StatsController.Damage.Value));
        }

        protected override void SpawnUltimate(SoundType sound)
        {
            Reveal();
            _marked = _target.HealthController;
            if(Core.Perks?.Has(PerkStat.AssassinExecution) == true && _marked.CurrentHealth < _marked.MaxHealth * .35f)
                ResetCooldown(SkillType.Secondary);
            Core.Sync.State.markedEnemy = _marked.EntityID;
            _markUntil                  = Time.time + MarkDuration;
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
                bool dead  = Core.HealthController.IsDead;
                var  aimed = dead ? null : Core.Target(BasicReach);
                _backstabReady = aimed && Behind(aimed.transform) && InSwingArea(aimed.transform.position);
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
                        _refreshUntil      = Time.time + 1.35f;
                        _ultimateRefreshed = false;
                        if(!_chain && Modified(PerkStat.AssassinChainKill) > 0)
                        {
                            _chain = true;
                            ResetCooldown(SkillType.Ultimate);
                            _ultimateRefreshed = true;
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
            if(Core.IsLocalHuman)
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

        private void DrawCue(Rect box, string label, Color accent, float progress)
        {
            _cue ??= new GUIStyle(GUI.skin.label)
                     {
                         alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = 15
                     };
            var original = GUI.color;
            GUI.color = new Color(.06f, .025f, .09f, .92f);
            GUI.DrawTexture(box, Texture2D.whiteTexture);
            GUI.color = accent;
            GUI.DrawTexture(new Rect(box.x, box.yMax - 3, box.width * Mathf.Clamp01(progress), 3), Texture2D.whiteTexture);
            GUI.Label(box, label, _cue);
            GUI.color = original;
        }

        private void OnGUI()
        {
            if(!Core.IsInitialized || !Core.IsLocalHuman) return;
            if(Core.HealthController.IsDead || Event.current.type != EventType.Repaint) return;
            float x  = Screen.width * .5f, y = Screen.height * .5f;
            bool  tr = SkillReadout.Turkish;
            if(_backstabReady)
            {
                var gold = new Color(1f, .77f, .32f);
                DrawCue(new Rect(x - 64, y + 22, 128, 27), tr ? "ARKADAN VUR" : "BACKSTAB", gold, 1);
                var original = GUI.color;
                GUI.color = gold;
                for(int i = -1; i <= 1; i += 2)
                    GUI.DrawTexture(new Rect(x + i * 14 - 2, y - 7, 4, 14), Texture2D.whiteTexture);
                GUI.color = original;
            }
            float flash = (_refreshUntil - Time.time) / 1.35f;
            if(flash > 0)
            {
                string keys = (tr ? "SAĞ TIK + SHIFT" : "RMB + SHIFT") + (_ultimateRefreshed ? " + R" : "");
                DrawCue(new Rect(x - 135, y - 85 - 15 * (1 - flash), 270, 32),
                    keys + (tr ? "  YENİLENDİ" : "  REFRESHED"), new Color(.42f, 1, .8f), flash);
            }
            if(Time.time < _returnUntil)
                GUI.Box(new Rect(Screen.width / 2 - 65, Screen.height * 0.66f, 130, 26), $"RMB   ↩   {_returnUntil - Time.time:0.0}");
            if(Hidden)
            {
                float left = Mathf.Max(0, _hiddenUntil - Time.time);
                SkillReadout.Draw((tr ? "GÖRÜNMEZSİN" : "INVISIBLE") + $"   {left:0.0} s",
                    tr ? "Saldırınca görünürsün. Kuleler seni görebilir." : "Attacking reveals you. Towers can still see you.",
                    new Color(0.4f, 0.92f, 1), left / _hiddenDuration);
            }
            if(!_marked || !Camera.main) return;
            var p = Camera.main.WorldToScreenPoint(_marked.transform.position + Vector3.up * 3);
            if(p.z <= 0) return;
            float remaining = Mathf.Max(0, _markUntil - Time.time);
            var   tint      = remaining > 1.5f ? new Color(1, .54f, .65f) : new Color(1, .32f, .2f);
            DrawCue(new Rect(p.x - 66, Screen.height - p.y, 132, 32),
                (tr ? "İŞARET" : "MARK") + $"   {remaining:0.0} s", tint, remaining / MarkDuration);
        }
    }
}
