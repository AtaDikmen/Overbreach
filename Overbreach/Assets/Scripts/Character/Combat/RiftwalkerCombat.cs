using Classes;
using Core.Managers;
using Enums;
using TowerSystem;
using UnityEngine;

namespace Character.Combat
{
    public sealed class RiftwalkerCombat : CasterCombat
    {
        [SerializeField] private GameObject    portal;
        private                  CharacterCore _victim;
        private                  Transform     _grip, _tip;
        private                  Quaternion    _restGrip;
        private                  float         _castStarted, _castLength;
        private static readonly  int           StaffCast = Animator.StringToHash("Basic Attack Right");

        protected override void Awake()
        {
            base.Awake();
            foreach(var bone in GetComponentsInChildren<Transform>(true))
            {
                if(bone.name != "R_equip_joint") continue;
                _grip     = bone;
                _restGrip = bone.localRotation;
                _tip      = new GameObject("Void focus").transform;
                _tip.SetParent(_grip, false);
                // The Sorcerer staff runs along the equip bone's negative X axis.
                _tip.localPosition = Vector3.left * 0.94f;
                break;
            }
        }

        protected override bool BufferBasicTap => true;

        protected override void StartAttackAnimation()
        {
            _castStarted = Time.time;
            _castLength  = 0.49f / Mathf.Max(CurrentAttackSpeed, 0.1f);
            Core.Animator.SetFloat(AnimIDAttackSpeedMult, CurrentAttackSpeed);
            Core.Animator.SetBool("IsRightHand", true);
            Core.Animator.CrossFadeInFixedTime(StaffCast, 0.07f, 1, 0);
            ScheduleImpact(_castLength, SoundType.Sfx_Cast_Fireball);
        }

        // Pose the staff after hand IK but before ProjectileAim samples its muzzle.
        private void LateUpdate()
        {
            if(!_grip || !Core.IsInitialized) return;
            _grip.localRotation = _restGrip;
            if(Core.HealthController.IsDead) return;
            var  state = Core.Animator.GetCurrentAnimatorStateInfo(1);
            bool local = Core.RealtimeView.isOwnedLocallySelf;
            float t = local && _castLength > 0   ? (Time.time - _castStarted) / _castLength :
                state.shortNameHash == StaffCast ? state.normalizedTime / 0.41f : 2;
            float lift      = Mathf.SmoothStep(0, 1, t * 2.2f);
            float thrust    = Mathf.SmoothStep(0, 1, (t - 0.48f) * 2.3f);
            float recovery  = Mathf.SmoothStep(0, 1, (t - 1.08f) * 1.8f);
            var   aim       = local && Core.MainCameraTransform ? Core.MainCameraTransform.forward : transform.forward;
            var   raised    = (Vector3.up + transform.forward * 0.28f + transform.right * 0.24f).normalized;
            var   direction = Vector3.Slerp(raised, aim, thrust);
            var   rotation  = Quaternion.FromToRotation(-_grip.right, direction) * _grip.rotation;
            _grip.rotation = Quaternion.Slerp(_grip.rotation, rotation, lift * (1 - recovery));
        }

        protected override void SpawnBasicAttack(int side) => Aim.Queue(magicOrbPrefab, _tip, Damage);

        private static void Transit(CharacterCore traveler, Vector3 from, bool gate)
        {
            var to = traveler.transform.position;
            traveler.VfxManager.BroadcastTransit(from, to, gate);
            traveler.NetworkAudio.BroadcastPlaySound(gate ? SoundType.Sfx_RuneBurst : SoundType.Sfx_Dash, to);
            traveler.StateMachine.PulseCamera(gate ? 0.85f : 0.52f);
        }
        private        TowerSocket[] _sockets;
        private        TowerSocket   _choice,    _active;
        private        Vector3       _entry,     _exit;
        private        GameObject    _a,         _b;
        private        bool          _selecting, _near, _speed, _second;
        private        float         _refill;
        private        double        _expiry, _shieldUsed;
        private static int           _travelFrame;
        private        bool          Turkish => SkillReadout.Turkish;

        protected override float           Damage                             => base.Damage * Modified(PerkStat.RiftwalkerVoidPower, 1);
        protected override SkillTargetType GetSkillTargetType(SkillType type) => SkillTargetType.Instant;
        protected override IndicatorData   GetIndicatorData(SkillType   type) => default;
        protected override void StartMobilityAnimation()
        {
        }

        public override void OnUltimateInput(bool pressed)
        {
            if(!pressed) return;
            if(_selecting)
            {
                CloseMap();
                return;
            }
            if(!Core.IsInitialized || !Core.RealtimeView.isOwnedLocallySelf || Core.HealthController.IsDead ||
               IsCasting || IsInvulnerable || Time.time < LastUltimateTime + _ultimateCooldown ||
               Cursor.lockState != CursorLockMode.Locked) return;
            CancelAllActions();
            _choice    = null;
            _sockets   = FindObjectsByType<TowerSocket>(FindObjectsSortMode.None);
            _selecting = true;
            LockMovement();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible   = true;
        }

        internal bool CancelMap()
        {
            if(!_selecting) return false;
            CloseMap();
            return true;
        }

        private void CloseMap()
        {
            if(!_selecting) return;
            _selecting = false;
            UnlockMovement();
            SetMainAttackInput(false);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible   = false;
        }

        public override void CancelAllActions()
        {
            CloseMap();
            _castLength = 0;
            base.CancelAllActions();
        }

        protected override bool CanCommit(SkillType type)
        {
            if(type == SkillType.Basic) return true;
            if(type == SkillType.Secondary)
            {
                _victim = Core.Target(Modified(PerkStat.RiftwalkerSwapRange, 16));
                return _victim && HeroMovement.Ground(transform.position, out _entry) &&
                       HeroMovement.Ground(_victim.transform.position, out _exit);
            }
            if(!_choice || !_choice.AllowsGate(Core.PlayerTeam) || !HeroMovement.Ground(transform.position, out _entry))
                return false;
            for(int i = 0; i < 8; ++i)
            {
                var offset = Quaternion.Euler(0, i * 45, 0) * Vector3.forward * 5;
                if(HeroMovement.Ground(_choice.transform.position + offset, out _exit)) return true;
            }
            return false;
        }

        protected override void SpawnSecondaryAttack()
        {
            if(!Core.Warp(_exit))
            {
                ResetCooldown(SkillType.Secondary);
                return;
            }
            Core.CombatBroadcaster.BroadcastHit(new CombatHitData
                                                {
                                                    TargetEntityID = _victim.HealthController.EntityID, DamageType = DamageType.Swap
                                                }, _entry);
            Core.Effect(VfxType.Skill_Dash, _entry);
            Core.Effect(VfxType.Skill_Dash, _exit);
        }

        protected override void SpawnUltimate(SoundType sound)
        {
            var state = Core.Sync.State;
            state.gateStart  = _entry;
            state.gateEnd    = _exit;
            state.gateSocket = _choice.SocketID;
            state.gateShield = Modified(PerkStat.RiftwalkerGateShield);
            state.gateExpiry = Core.RealtimeView.realtime.room.time + Modified(PerkStat.RiftwalkerGateDuration, 15);
        }

        protected override void ExecuteMobility()
        {
            var input = Core.StateMachine.CurrentMovementInput;
            var dir   = input.sqrMagnitude > 0.01f ? transform.right * input.x + transform.forward * input.y : transform.forward;
            var from  = transform.position;
            Core.Blink(dir, 9);
            if((transform.position - from).sqrMagnitude < 0.01f)
            {
                ResetCooldown(SkillType.Mobility);
                return;
            }
            Transit(Core, from, false);
            if(Modified(PerkStat.RiftwalkerDoubleBlink) <= 0) return;
            if(!_second || Time.time >= _refill)
            {
                _refill = Time.time + _mobilityCooldown;
                _second = true;
                ResetCooldown(SkillType.Mobility);
            }
            else
            {
                LastMobilityTime = _refill - _mobilityCooldown;
                _second          = false;
            }
        }

        protected override void Update()
        {
            base.Update();
            _near = false;
            if(!Core.IsInitialized || Core.Sync.State == null) return;
            if(_selecting && (Core.HealthController.IsDead || Input.GetMouseButtonDown(1) || !Core.StateMachine.InputEnabled)) CloseMap();
            if(!_speed && Core.RealtimeView.isOwnedLocallySelf && Modified(PerkStat.RiftwalkerVoidSpeed) > 0)
            {
                _speed = true;
                Core.StatsController.AddModifier(StatType.AttackSpeed,
                    new StatModifier(Modified(PerkStat.RiftwalkerVoidSpeed), StatModType.PercentAdd, 200, this));
            }
            var state = Core.Sync.State;
            if(state.gateExpiry <= 0 || Core.RealtimeView.realtime.room.time >= state.gateExpiry)
            {
                if(_a || _b) ClearGates();
                return;
            }
            if(_expiry != state.gateExpiry)
            {
                ClearGates();
                _expiry = state.gateExpiry;
                _active = System.Array.Find(FindObjectsByType<TowerSocket>(FindObjectsSortMode.None),
                    s => s.SocketID == state.gateSocket);
            }
            if(!_active || !_active.AllowsGate(Core.PlayerTeam))
            {
                if(_a || _b) ClearGates();
                return;
            }
            if(!_a)
            {
                _a = Instantiate(portal, state.gateStart, Quaternion.identity);
                _b = Instantiate(portal, state.gateEnd, Quaternion.identity);
            }
            foreach(var player in PlayerRegistry.Players)
            {
                if(!player || !player.IsInitialized || !player.RealtimeView.isOwnedLocallySelf ||
                   player.PlayerTeam != Core.PlayerTeam || player.HealthController.IsDead ||
                   player.CombatSystem.IsCasting || !player.StateMachine.InputEnabled || Cursor.lockState != CursorLockMode.Locked) continue;
                bool forward = Vector3.Distance(player.transform.position, state.gateStart) < 2.6f;
                if(!forward && Vector3.Distance(player.transform.position, state.gateEnd) >= 2.6f) continue;
                _near = true;
                var from = player.transform.position;
                if(!Input.GetKeyDown(KeyCode.F) || _travelFrame == Time.frameCount ||
                   !player.Warp(forward ? state.gateEnd : state.gateStart)) break;
                _travelFrame = Time.frameCount;
                Transit(player, from, true);
                if(state.gateShield > 0 && _shieldUsed != _expiry)
                {
                    player.HealthController.Shield(state.gateShield);
                    _shieldUsed = _expiry;
                    player.Effect(VfxType.Guard, player.transform.position);
                }
                break;
            }
        }

        private void ClearGates()
        {
            if(_a) Destroy(_a);
            if(_b) Destroy(_b);
        }

        protected override void OnDisable()
        {
            CloseMap();
            ClearGates();
            base.OnDisable();
        }

        private static void Panel(Rect rect, Color tint)
        {
            var old = GUI.color;
            GUI.color = tint;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = old;
        }

        private void OnGUI()
        {
            if(_near)
                GUI.Box(new Rect(Screen.width / 2 - 105, Screen.height * 0.62f, 210, 32),
                    Turkish ? "[F] Geçidi kullan" : "[F] Use gate");
            if(!_selecting) return;
            float size = Mathf.Min(Screen.width, Screen.height) * 0.8f;
            GUI.BeginGroup(new Rect((Screen.width - size) / 2, (Screen.height - size) / 2, size, size));
            Panel(new Rect(0, 0, size, size), new Color(0.035f, 0.065f, 0.13f, 0.97f));
            Panel(new Rect(0, 0, size, 3), new Color(0.3f, 0.88f, 1f));
            var title = new GUIStyle(GUI.skin.label)
                        {
                            alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold,
                            fontSize  = Mathf.Clamp((int)(size * 0.032f), 13, 23)
                        };
            GUI.Label(new Rect(0, 5, size, size * 0.08f),
                Turkish ? "İKİZ GEÇİTLER   /   Dost soket seç" : "TWIN GATES   /   Choose an allied socket", title);
            for(int i = 1; i < 10; ++i)
            {
                float x    = size * i / 10;
                var   grid = new Color(0.4f, 0.6f, 0.85f, 0.12f);
                Panel(new Rect(x, size * 0.1f, 1, size * 0.78f), grid);
                Panel(new Rect(size * 0.07f, x, size * 0.86f, 1), grid);
            }
            var bounds = new Bounds(transform.position, Vector3.zero);
            foreach(var socket in _sockets)
                if(socket)
                    bounds.Encapsulate(socket.transform.position);

            Vector2 Map(Vector3 pos) => new(size * Mathf.Lerp(0.09f, 0.91f, Mathf.InverseLerp(bounds.min.x, bounds.max.x, pos.x)),
                size * Mathf.Lerp(0.85f, 0.11f, Mathf.InverseLerp(bounds.min.z, bounds.max.z, pos.z)));

            var origin = Map(transform.position);
            Panel(new Rect(origin.x - 5, origin.y - 5, 10, 10), new Color(1, 0.75f, 0.2f));
            var oldEnabled    = GUI.enabled;
            var oldBackground = GUI.backgroundColor;
            foreach(var socket in _sockets)
            {
                if(!socket) continue;
                var pos = Map(socket.transform.position);
                GUI.enabled         = socket.AllowsGate(Core.PlayerTeam);
                GUI.backgroundColor = GUI.enabled ? Color.cyan : Color.gray;
                if(GUI.enabled) Panel(new Rect(pos.x - 19, pos.y - 15, 38, 30), new Color(0.04f, 0.49f, 0.68f));
                if(GUI.Button(new Rect(pos.x - 18, pos.y - 14, 36, 28), socket.SocketID.ToString()))
                {
                    _choice = socket;
                    CloseMap();
                    base.OnUltimateInput(true);
                }
            }
            GUI.enabled         = oldEnabled;
            GUI.backgroundColor = oldBackground;
            if(GUI.Button(new Rect(size / 2 - 70, size - 42, 140, 30), Turkish ? "İptal  [R]" : "Cancel  [R]")) CloseMap();
            GUI.EndGroup();
        }
    }
}
