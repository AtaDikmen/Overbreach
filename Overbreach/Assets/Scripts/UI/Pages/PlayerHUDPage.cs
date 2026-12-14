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
        private VisualElement _healthFillBar;
        private Label         _healthText;
        private Label         _teamGoldText;
        private Label         _countdownText;
        private VisualElement _damageOverlay;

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
        private readonly List<Label>   _markLabels = new();
        private          Camera        _view;

        private void LateUpdate()
        {
            if(_pageRoot?.panel == null) return;
            _perkPanel?.Tick();
            var combat = _connectedCore != null && !_connectedCore.HealthController.IsDead
                ? _connectedCore.CombatSystem : null;
            float charge = combat switch
                           {
                               ArcherCombat archer           => archer.ChargeProgress,
                               NecromancerCombat necromancer => necromancer.SoulCount / 3f,
                               _                             => -1f
                           };
            _drawMeter.style.display = charge >= 0f ? DisplayStyle.Flex : DisplayStyle.None;
            if(charge >= 0f) _drawFill.style.width = Length.Percent(100f * charge);

            int used = 0;
            if(combat is MageCombat mage)
            {
                if(_view == null || !_view.isActiveAndEnabled) _view = Camera.main;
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

            _pageRoot                        = root.Q<VisualElement>("Root");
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
            if(_damageOverlay != null) _damageOverlay.style.opacity = 0f;

            _basicAttackSlot    = new SkillSlotUI(root, "Slot_BasicAttack");
            _secondarySkillSlot = new SkillSlotUI(root, "Slot_SecondarySkill");
            _ultimateSkillSlot  = new SkillSlotUI(root, "Slot_UltimateSkill");
            _mobilitySkillSlot  = new SkillSlotUI(root, "Slot_MobilitySkill");

            if(_countdownText != null) _countdownText.style.display = DisplayStyle.None;

            Hide();
        }

        public void Initialize(CharacterCore characterCore, EconomyManager economyManager)
        {
            _connectedCore = characterCore;
            _perkPanel?.Dispose();
            _perkPanel = new PerkPanel(_pageRoot, characterCore, economyManager);
            _drawFill.style.backgroundColor = characterCore.CombatSystem is NecromancerCombat
                ? new Color(0.74f, 0.44f, 1f) : new Color(0.3f, 0.94f, 1f);
            _economyManager = economyManager;

            _connectedCore.HealthController.OnHealthChanged.AddListener(UpdateHealthUI);
            _connectedCore.HealthController.OnDamageTaken.AddListener(PlayDamageOverlay);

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
                float fillPercentage = maxHealth > 0 ? Mathf.Clamp01(currentHealth / maxHealth) * 100f : 0;
                _healthFillBar.style.width = Length.Percent(fillPercentage);
            }

            if(_healthText != null)
                _healthText.text = $"{Mathf.CeilToInt(currentHealth)} / {maxHealth}";
        }

        private void PlayDamageOverlay()
        {
            if(_damageOverlay == null) return;
            _damageTween.Stop();
            _damageTween = Tween.Custom(startValue: 1f, endValue: 0f, duration: 0.4f,
                onValueChange: val => _damageOverlay.style.opacity = val,
                ease: Ease.OutQuad);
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

        protected override void OnDestroy()
        {
            _perkPanel?.Dispose();
            base.OnDestroy();
            _damageTween.Stop();

            if(_connectedCore?.HealthController != null)
            {
                _connectedCore.HealthController.OnHealthChanged.RemoveListener(UpdateHealthUI);
                _connectedCore.HealthController.OnDamageTaken.RemoveListener(PlayDamageOverlay);
            }

            _countdownCts?.Cancel();
            _countdownCts?.Dispose();
        }
    }
}
