using Character;
using Character.Combat;
using System.Collections.Generic;
using Core.Managers;
using Cysharp.Threading.Tasks;
using Enums;
using PrimeTween;
using System.Threading;
using UnityEngine;
using UnityEngine.UIElements;

namespace UI.Pages
{
    public class PlayerHUDPage : UIPage
    {
        public override UIPageType PageType => UIPageType.PlayerHUD;

        private VisualElement _pageRoot;
        private Label         _handoff, _ping;
        private float         _nextPing;

        private void UpdatePing()
        {
            if(Time.unscaledTime < _nextPing || !_connectedCore) return;
            _nextPing = Time.unscaledTime + 1f;
            var network = _connectedCore.RealtimeView.realtime;
            if(!network || !network.connected || network.room.offlineMode)
            {
                if(_ping != null) _ping.style.display = DisplayStyle.None;
                return;
            }
            if(network.room.GetConnectionStatistics() is not { } stats) return;
            if(_ping == null)
            {
                _ping                       = new Label { pickingMode = PickingMode.Ignore };
                _ping.style.position        = Position.Absolute;
                _ping.style.right           = 14;
                _ping.style.bottom          = 10;
                _ping.style.fontSize        = 14;
                _ping.style.backgroundColor = new Color(0.02f, 0.06f, 0.11f, 0.78f);
                _ping.style.paddingLeft     = _ping.style.paddingRight = 6;
                _pageRoot.Add(_ping);
            }
            var ms = stats.connection.ping;
            _ping.style.display = DisplayStyle.Flex;
            _ping.style.color   = ms >= 180 ? new Color(1f, 0.65f, 0.28f) : Color.white;
            _ping.text = ms >= 180
                ? (SkillReadout.Turkish ? "Yüksek gecikme · " : "High latency · ") + $"{ms:0} ms"
                : $"{ms:0} ms";
        }

        internal void ShowHandoff(bool waiting)
        {
            if(_pageRoot == null) return;
            if(_handoff == null)
            {
                if(!waiting) return;
                _handoff                       = new Label { pickingMode = PickingMode.Ignore };
                _handoff.style.position        = Position.Absolute;
                _handoff.style.top             = Length.Percent(16);
                _handoff.style.left            = Length.Percent(30);
                _handoff.style.right           = Length.Percent(30);
                _handoff.style.unityTextAlign  = TextAnchor.MiddleCenter;
                _handoff.style.backgroundColor = new Color(0.02f, 0.06f, 0.11f, 0.92f);
                _handoff.style.color           = Color.white;
                _handoff.style.fontSize        = 19;
                _handoff.style.height          = 42;
                _pageRoot.Add(_handoff);
            }
            _handoff.style.display = waiting ? DisplayStyle.Flex : DisplayStyle.None;
            _handoff.text          = SkillReadout.Turkish ? "Maç yönetimi devrediliyor…" : "Transferring match control…";
        }
        private BattleMap     _battleMap;
        private Label         _swapMarker;
        private CharacterCore _swapTarget;
        private float         _nextSwapCheck;
        private VisualElement _healthFillBar;
        private Label         _healthText;
        private Label         _teamGoldText;
        private Label         _countdownText;
        private VisualElement _damageOverlay;
        private VisualElement _healthTrail;
        private Label         _damageAmount;
        private float         _burstDamage, _lastHit, _trailPercent, _healthPercent;

        // Skill Slotları
        private SkillSlotUI _basicAttackSlot;
        private SkillSlotUI _secondarySkillSlot;
        private SkillSlotUI _ultimateSkillSlot;
        private SkillSlotUI _mobilitySkillSlot;

        private CharacterCore           _connectedCore;
        private PerkPanel               _perkPanel;
        private EconomyManager          _economyManager;
        private CancellationTokenSource _countdownCts;

        private          Tween         _damageTween;
        private          VisualElement _drawMeter;
        private          VisualElement _drawFill;
        private          Label         _sentryTimer;
        private          int           _shownSeconds = -1;
        private          VisualElement _faithMeter, _faithFill;
        private readonly List<Label>   _markLabels = new();
        private          Camera        _view;

        private const float             WarLordMarkerRange = 50f;
        private       WarLord.WarLord[] _warLords;
        private       VisualElement     _warLordMarker;
        private       Label             _warLordDistance;
        private       int               _lastDistance = -1;

        private          VisualElement              _interactionHint;
        private          Label                      _interactionAction;
        private readonly Dictionary<string, string> _prompts = new();

        protected override async UniTask TranslateUIAsync()
        {
            foreach(string key in new[] { "BuildTower", "SummonSpecialMinion", "Upgrade" })
                _prompts[key] = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.InGame, key);
        }

        private void UpdateWarLordMarker()
        {
            if(_connectedCore != null && _view != null && _warLords != null &&
               !_connectedCore.HealthController.IsDead && UnityEngine.Cursor.lockState == CursorLockMode.Locked)
            {
                foreach(var lord in _warLords)
                {
                    if(lord == null || !lord.isActiveAndEnabled || !lord.CanInteract(_connectedCore.PlayerTeam)) continue;
                    float distance = Vector3.Distance(_connectedCore.transform.position, lord.transform.position);
                    if(distance > WarLordMarkerRange) continue;
                    PositionWarLordMarker(lord, Mathf.RoundToInt(distance));
                    return;
                }
            }
            _warLordMarker.style.display = DisplayStyle.None;
        }

        private void PositionWarLordMarker(WarLord.WarLord lord, int distance)
        {
            var position = lord.transform.position;
            if(distance != _lastDistance)
            {
                _warLordDistance.text = distance + " m";
                _lastDistance         = distance;
            }

            var  area        = _pageRoot.worldBound;
            var  interaction = _connectedCore.Interaction;
            bool selected    = interaction != null && interaction.PromptKey == lord.PromptKey;
            var  screen      = _view.WorldToScreenPoint(selected ? interaction.PromptPosition : position + Vector3.up * 2.6f);
            bool offscreen   = screen.z <= 0 || screen.x < 0 || screen.x > Screen.width;
            bool left        = Vector3.Dot(position - _view.transform.position, _view.transform.right) < 0;
            _warLordMarker.EnableInClassList("off-left", offscreen && left);
            _warLordMarker.EnableInClassList("off-right", offscreen && !left);
            _warLordMarker.style.display = DisplayStyle.Flex;

            if(offscreen)
            {
                _warLordMarker.style.left = left ? 100f : area.width - 100f;
                _warLordMarker.style.top  = area.height * 0.5f;
                return;
            }

            var   point = RuntimePanelUtils.ScreenToPanel(_pageRoot.panel, new Vector2(screen.x, Screen.height - screen.y));
            float inset = selected ? 118f : 100f;
            _warLordMarker.style.left = Mathf.Clamp(point.x - area.x, inset, area.width - inset);
            _warLordMarker.style.top  = Mathf.Clamp(point.y - area.y - (selected ? 46f : 0f), 48f, area.height - 94f);
        }

        private void UpdateInteractionHint()
        {
            var interaction = _connectedCore != null ? _connectedCore.Interaction : null;
            var key         = interaction != null && interaction.isActiveAndEnabled ? interaction.PromptKey : null;
            if(key == null || !_prompts.TryGetValue(key, out var action) || _view == null)
            {
                _interactionHint.style.display = DisplayStyle.None;
                return;
            }

            var screen = _view.WorldToScreenPoint(interaction.PromptPosition);
            var point  = RuntimePanelUtils.ScreenToPanel(_pageRoot.panel, new Vector2(screen.x, Screen.height - screen.y));
            var area   = _pageRoot.worldBound;
            _interactionAction.text        = action;
            _interactionHint.style.display = DisplayStyle.Flex;
            _interactionHint.style.left    = Mathf.Clamp(point.x - area.x, 118f, area.width - 118f);
            _interactionHint.style.top     = Mathf.Clamp(point.y - area.y, key == "SummonSpecialMinion" ? 94f : 60f, area.height - 48f);
        }

        private void UpdateSwapMarker(RiftwalkerCombat rift)
        {
            if(!rift || !_view)
            {
                _swapTarget               = null;
                _swapMarker.style.display = DisplayStyle.None;
                return;
            }
            if(Time.unscaledTime >= _nextSwapCheck)
            {
                _nextSwapCheck = Time.unscaledTime + .08f;
                _swapTarget    = rift.SwapPreview();
            }
            if(!_swapTarget || _swapTarget.HealthController.IsDead || rift.SelectingGate ||
               _swapTarget.CombatSystem is AssassinCombat { Hidden: true })
            {
                _swapMarker.style.display = DisplayStyle.None;
                return;
            }
            var screen = _view.WorldToScreenPoint(_swapTarget.transform.position + Vector3.up * 1.95f);
            if(screen.z <= 0 || screen.x < 0 || screen.x > Screen.width || screen.y < 0 || screen.y > Screen.height)
            {
                _swapMarker.style.display = DisplayStyle.None;
                return;
            }
            var point = RuntimePanelUtils.ScreenToPanel(_pageRoot.panel, new Vector2(screen.x, Screen.height - screen.y));
            _swapMarker.text          = SkillReadout.Turkish ? "SAĞ TIK   TAKAS" : "RMB   SWAP";
            _swapMarker.style.left    = point.x;
            _swapMarker.style.top     = point.y;
            _swapMarker.style.display = DisplayStyle.Flex;
        }

        private void LateUpdate()
        {
            if(_pageRoot?.panel == null) return;
            UpdatePing();
            _perkPanel?.Tick();
            _battleMap?.Tick();
            if(_view == null || !_view.isActiveAndEnabled) _view = Camera.main;
            UpdateWarLordMarker();
            UpdateInteractionHint();
            var combat = _connectedCore != null && !_connectedCore.HealthController.IsDead
                ? _connectedCore.CombatSystem : null;
            UpdateSwapMarker(combat as RiftwalkerCombat);
            int seconds = combat is EngineerCombat engineer ? engineer.SentrySeconds : 0;
            if(seconds != _shownSeconds)
            {
                _shownSeconds              = seconds;
                _sentryTimer.style.display = seconds > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                if(seconds > 0) _sentryTimer.text = (SkillReadout.Turkish ? "Taret " : "Sentry ") + seconds + "s";
            }
            _faithMeter.style.display = combat is PaladinCombat ? DisplayStyle.Flex : DisplayStyle.None;
            if(combat is PaladinCombat paladin)
            {
                _faithFill.style.width = Length.Percent(100f * paladin.FaithProgress);
                _faithFill.EnableInClassList("full", paladin.FaithProgress >= 1f);
            }
            float charge = combat switch
                           {
                               DragonKnightCombat knight => knight.RageProgress,
                               ArcherCombat archer       => archer.ChargeProgress,
                               _                         => -1f
                           };
            _drawMeter.style.display = charge >= 0f ? DisplayStyle.Flex : DisplayStyle.None;
            if(charge >= 0f) _drawFill.style.width = Length.Percent(100f * charge);

            if(combat is DragonKnightCombat && _view != null)
            {
                // Project a stable point just above the horns, independent of head bob.
                var screen = _view.WorldToScreenPoint(_connectedCore.transform.position + Vector3.up * 1.34f);
                var anchor = RuntimePanelUtils.ScreenToPanel(_pageRoot.panel, new Vector2(screen.x, Screen.height - screen.y));
                var area   = _pageRoot.worldBound;
                _drawMeter.style.marginTop = Mathf.Clamp(anchor.y - area.center.y - 16f, 46f, Mathf.Max(46f, area.height * 0.36f));
            }

            int used = 0;
            if(combat is MageCombat mage)
            {
                if(_view != null)
                {
                    foreach(var pair in mage.Marks)
                    {
                        var target = EntityRegistry.GetTransform(pair.Key);
                        if(target == null) continue;
                        var screen = _view.WorldToScreenPoint(target.position + Vector3.up * 2.65f);
                        if(screen.z <= 0 || screen.x < 0 || screen.x > Screen.width ||
                           screen.y < 0 || screen.y > Screen.height) continue;

                        var point = RuntimePanelUtils.ScreenToPanel(_pageRoot.panel,
                            new Vector2(screen.x, Screen.height - screen.y));
                        var label = MarkLabel(used++);
                        label.style.display = DisplayStyle.Flex;
                        label.style.translate = new Translate(point.x - _pageRoot.worldBound.x - 15f,
                            point.y - _pageRoot.worldBound.y - 12f);
                        if(label.userData is not int stacks || stacks != pair.Value.Stacks)
                        {
                            label.text     = pair.Value.Stacks.ToString();
                            label.userData = pair.Value.Stacks;
                        }
                        float remaining = Mathf.Clamp01((pair.Value.ExpireTime - Time.time) / mage.MarkDuration);
                        label[0].style.width = Length.Percent(100f * remaining);
                    }
                }
            }
            for(int i = used; i < _markLabels.Count; i++)
                _markLabels[i].style.display = DisplayStyle.None;
        }

        private Label MarkLabel(int index)
        {
            if(index < _markLabels.Count) return _markLabels[index];
            var label = new Label { pickingMode = PickingMode.Ignore };
            label.style.position               = Position.Absolute;
            label.style.left                   = label.style.top = 0;
            label.style.width                  = 30;
            label.style.height                 = 24;
            label.style.backgroundColor        = new Color(0.08f, 0.05f, 0.19f, 0.9f);
            label.style.color                  = Color.white;
            label.style.fontSize               = 15;
            label.style.unityTextAlign         = TextAnchor.MiddleCenter;
            label.style.borderTopLeftRadius    = label.style.borderTopRightRadius    = 7;
            label.style.borderBottomLeftRadius = label.style.borderBottomRightRadius = 7;
            var timer                                                                = new VisualElement { pickingMode = PickingMode.Ignore };
            timer.style.position        = Position.Absolute;
            timer.style.bottom          = timer.style.left = 0;
            timer.style.height          = 3;
            timer.style.backgroundColor = new Color(0.77f, 0.57f, 1f);
            label.Add(timer);
            _pageRoot.Add(label);
            _markLabels.Add(label);
            return label;
        }

        private void Awake()
        {
            var root = uiDocument.rootVisualElement;

            _pageRoot          = root.Q<VisualElement>("Root");
            _swapMarker        = _pageRoot.Q<Label>("SwapTarget");
            _warLordMarker     = root.Q("WarLordMarker");
            _warLordDistance   = root.Q<Label>("WarLordDistance");
            _interactionHint   = root.Q("InteractionHint");
            _interactionAction = root.Q<Label>("InteractionAction");
            _pageRoot.RegisterCallback<GeometryChangedEvent>(evt =>
                _pageRoot.EnableInClassList("compact", evt.newRect.width < 1200 || evt.newRect.height < 680));
            _drawMeter                       = new VisualElement { pickingMode = PickingMode.Ignore };
            _drawMeter.style.position        = Position.Absolute;
            _drawMeter.style.left            = Length.Percent(50);
            _drawMeter.style.top             = Length.Percent(50);
            _drawMeter.style.marginLeft      = -48;
            _drawMeter.style.marginTop       = 36;
            _drawMeter.style.width           = 96;
            _drawMeter.style.height          = 5;
            _drawMeter.style.backgroundColor = new Color(0.03f, 0.08f, 0.13f, 0.8f);
            _drawMeter.style.display         = DisplayStyle.None;
            _drawFill                        = new VisualElement { pickingMode = PickingMode.Ignore };
            _drawFill.style.height           = Length.Percent(100);
            _drawFill.style.backgroundColor  = new Color(0.3f, 0.94f, 1f);
            _drawMeter.Add(_drawFill);
            _pageRoot.Add(_drawMeter);
            _healthFillBar = root.Q<VisualElement>("Img_HealthFill");
            _healthText    = root.Q<Label>("Lbl_Health");
            _teamGoldText  = root.Q<Label>("Lbl_TeamGold");
            _countdownText = root.Q<Label>("Lbl_Countdown");

            _damageOverlay = root.Q<VisualElement>("Img_DamageOverlay");
            _healthTrail   = root.Q("Img_HealthTrail");
            _damageAmount  = root.Q<Label>("Lbl_Damage");
            if(_damageOverlay != null) _damageOverlay.style.opacity = 0f;

            _basicAttackSlot    = new SkillSlotUI(root, "Slot_BasicAttack");
            _secondarySkillSlot = new SkillSlotUI(root, "Slot_SecondarySkill");
            _ultimateSkillSlot  = new SkillSlotUI(root, "Slot_UltimateSkill");
            _sentryTimer        = root.Q<Label>("SentryTimer");
            _shownSeconds       = -1;
            _faithMeter         = root.Q("FaithMeter");
            _faithFill          = _faithMeter.Q("FaithFill");
            _mobilitySkillSlot  = new SkillSlotUI(root, "Slot_MobilitySkill");

            if(_countdownText != null) _countdownText.style.display = DisplayStyle.None;

            Hide();
        }

        public void Initialize(CharacterCore characterCore, EconomyManager economyManager)
        {
            Disconnect();
            _connectedCore = characterCore;
            _battleMap     = new BattleMap(_pageRoot, characterCore);
            _warLords      = FindObjectsByType<WarLord.WarLord>();
            _perkPanel     = new PerkPanel(_pageRoot, characterCore, economyManager);
            bool dragon = characterCore.CombatSystem is DragonKnightCombat;
            _drawMeter.style.marginTop  = dragon ? 70 : 36;
            _drawMeter.style.width      = dragon ? 156 : 96;
            _drawMeter.style.marginLeft = dragon ? -78 : -48;
            _drawMeter.style.height     = dragon ? 7 : 5;
            _drawFill.style.backgroundColor = characterCore.CombatSystem switch
                                              {
                                                  DragonKnightCombat => new Color(1f, 0.44f, 0.1f),
                                                  _                  => new Color(0.3f, 0.94f, 1f)
                                              };
            _economyManager = economyManager;

            _connectedCore.HealthController.OnHealthChanged.AddListener(UpdateHealthUI);
            _connectedCore.HealthController.DamageReceived += PlayDamageOverlay;

            UpdateHealthUI(_connectedCore.HealthController.CurrentHealth, _connectedCore.HealthController.MaxHealth);

            _connectedCore.CombatSystem.OnSkillUsed += HandleSkillUsed;

            SubscribeToEconomy();
            InitializeSkills();
        }

        private void InitializeSkills()
        {
            _basicAttackSlot.Initialize(_connectedCore.CombatSystem.GetSkillIcon(SkillType.Basic), "LMB");
            _secondarySkillSlot.Initialize(_connectedCore.CombatSystem.GetSkillIcon(SkillType.Secondary), "RMB");
            _ultimateSkillSlot.Initialize(_connectedCore.CombatSystem.GetSkillIcon(SkillType.Ultimate), "R");
            _mobilitySkillSlot.Initialize(_connectedCore.CombatSystem.GetSkillIcon(SkillType.Mobility), "SHIFT");
        }

        private void SubscribeToEconomy()
        {
            if(_economyManager == null) return;
            UpdateGoldUI(_economyManager.GetTeamGold(_connectedCore.PlayerTeam));

            switch(_connectedCore.PlayerTeam)
            {
                case Team.Blue:
                    _economyManager.OnBlueTeamGoldChanged += UpdateGoldUI;
                    break;
                case Team.Red:
                    _economyManager.OnRedTeamGoldChanged += UpdateGoldUI;
                    break;
            }
        }

        private void UpdateGoldUI(int currentGold)
        {
            if(_teamGoldText != null)
                _teamGoldText.text = currentGold.ToString();
        }

        private void HandleSkillUsed(SkillType type, float cooldownAmount)
        {
            switch(type)
            {
                case SkillType.Basic:
                    _basicAttackSlot.StartCooldown(cooldownAmount);
                    break;
                case SkillType.Secondary:
                    _secondarySkillSlot.StartCooldown(cooldownAmount);
                    break;
                case SkillType.Ultimate:
                    _ultimateSkillSlot.StartCooldown(cooldownAmount);
                    break;
                case SkillType.Mobility:
                    _mobilitySkillSlot.StartCooldown(cooldownAmount);
                    break;
            }
        }

        private void UpdateHealthUI(float currentHealth, float maxHealth)
        {
            if(_healthFillBar != null)
            {
                _healthPercent             = maxHealth > 0 ? Mathf.Clamp01(currentHealth / maxHealth) * 100f : 0;
                _healthFillBar.style.width = Length.Percent(_healthPercent);
                _pageRoot.EnableInClassList("critical", _healthPercent <= 25f);
                if(!_damageTween.isAlive || _healthPercent >= _trailPercent)
                    SetTrail(_healthPercent);
                if(_healthPercent >= 100f) ClearDamage();
            }

            if(_healthText != null)
                _healthText.text = $"{Mathf.CeilToInt(currentHealth)} <size=75%><color=#B8C9DB>/ {Mathf.CeilToInt(maxHealth)}</color></size>";
        }

        private void SetTrail(float percent)
        {
            _trailPercent            = percent;
            _healthTrail.style.width = Length.Percent(percent);
        }

        private void ClearDamage()
        {
            _damageTween.Stop();
            _burstDamage                = 0;
            _damageAmount.style.opacity = _damageOverlay.style.opacity = 0;
        }

        private void PlayDamageOverlay(float lost)
        {
            var health = _connectedCore.HealthController;
            if(health.MaxHealth <= 0) return;
            _damageTween.Stop();
            float now = Time.unscaledTime;
            _burstDamage       = now - _lastHit < 0.35f ? _burstDamage + lost : lost;
            _lastHit           = now;
            _damageAmount.text = $"-{Mathf.CeilToInt(_burstDamage)}";
            float before = Mathf.Max(_trailPercent, 100f * (health.CurrentHealth + lost) / health.MaxHealth);
            SetTrail(before);
            _damageTween = Tween.Custom(0f, 1f, 0.95f, onValueChange: t =>
            {
                _damageOverlay.style.opacity  = Mathf.Clamp01(1.15f - t * 1.6f);
                _damageAmount.style.opacity   = Mathf.Clamp01((1f - t) * 3f);
                _damageAmount.style.translate = new Translate(0, -20f * t);
                SetTrail(Mathf.Lerp(Mathf.Max(before, _healthPercent), _healthPercent, (t - 0.22f) / 0.58f));
            }, ease: Ease.Linear);
        }

        public void ShowCountdown(MatchManager match)
        {
            if(_countdownText == null) return;

            _countdownCts?.Cancel();
            _countdownCts = new CancellationTokenSource();

            CountdownRoutineAsync(match, _countdownCts.Token).Forget();
        }

        private async UniTaskVoid CountdownRoutineAsync(MatchManager match, CancellationToken token)
        {
            _countdownText.style.display = DisplayStyle.Flex;

            while(match.CurrentState == MatchState.Warmup)
            {
                int i = Mathf.Max(1, Mathf.CeilToInt(match.WarmupRemaining));
                _countdownText.text = i.ToString();

                _countdownText.style.scale = new StyleScale(new Scale(new Vector3(1.5f, 1.5f, 1f)));
                Tween.Custom(1.5f, 1f, 0.3f, onValueChange: val =>
                        _countdownText.style.scale = new StyleScale(new Scale(new Vector3(val, val, 1f))),
                    ease: Ease.OutBack);

                await UniTask.WaitUntil(() => match.CurrentState != MatchState.Warmup ||
                                              (i > 1 && match.WarmupRemaining <= i - 1),
                    cancellationToken: token);
            }

            if(match.CurrentState != MatchState.InGame)
            {
                _countdownText.style.display = DisplayStyle.None;
                return;
            }

            _countdownText.text = "Ready!";

            _countdownText.style.scale = new StyleScale(new Scale(new Vector3(2f, 2f, 1f)));
            Tween.Custom(2f, 1f, 0.5f, onValueChange: val =>
                    _countdownText.style.scale = new StyleScale(new Scale(new Vector3(val, val, 1f))),
                ease: Ease.OutElastic);

            await UniTask.Delay(1000, cancellationToken: token);
            _countdownText.style.display = DisplayStyle.None;
        }

        public override void Show() => _pageRoot.style.display = DisplayStyle.Flex;
        public override void Hide() => _pageRoot.style.display = DisplayStyle.None;

        private void Disconnect()
        {
            _battleMap?.Dispose();
            _battleMap = null;
            _perkPanel?.Dispose();
            ClearDamage();
            if(_economyManager != null)
            {
                _economyManager.OnBlueTeamGoldChanged -= UpdateGoldUI;
                _economyManager.OnRedTeamGoldChanged  -= UpdateGoldUI;
            }
            if(_connectedCore == null) return;
            _connectedCore.HealthController.OnHealthChanged.RemoveListener(UpdateHealthUI);
            _connectedCore.HealthController.DamageReceived -= PlayDamageOverlay;
            _connectedCore.CombatSystem.OnSkillUsed        -= HandleSkillUsed;
        }

        protected override void OnDestroy()
        {
            Disconnect();
            base.OnDestroy();
            _countdownCts?.Cancel();
            _countdownCts?.Dispose();
        }
    }
}
