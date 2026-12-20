using Character;
using Core.Data;
using Core.Managers;
using Cysharp.Threading.Tasks;
using Enums;
using UnityEngine;
using UnityEngine.UIElements;
using Cursor = UnityEngine.Cursor;

namespace UI.Modals
{
    public enum TowerModalAction { None, Upgrade, Destroy }

    public class TowerUpgradeModal : UIModal
    {
        public override UIModalType ModalType => UIModalType.TowerUpgrade;

        private Button _btnUpgrade;
        private Button _btnSell;
        private Button _btnCancel;

        private VisualElement _towerIcon;
        private Label _txtTowerName;
        private Label _txtLevelInfo;
        private Label _txtUpgradeCost;
        private Label _txtDestroyCost;

        // Stat Satırları
        private VisualElement _rowHealth;
        private Label         _lblHealth;
        private VisualElement _rowDamage;
        private Label         _lblDamage;
        private VisualElement _rowAttackSpeed;
        private Label         _lblAttackSpeed;
        private VisualElement _rowArmor;
        private Label         _lblArmor;
        private VisualElement _rowRange;
        private Label         _lblRange;

        private UniTaskCompletionSource<TowerModalAction> _tcs;

        private EconomyManager   _economyManager;
        private Team             _playerTeam;
        private TowerData        _currentTowerData;
        private int              _currentLevel;
        private HealthController _health;
        private string           _levelLabel = "Lv";

        private void Awake()
        {
            var root = uiDocument.rootVisualElement;

            _btnUpgrade = root.Q<Button>("Btn_Upgrade");
            _btnSell    = root.Q<Button>("Btn_Sell");
            _btnCancel  = root.Q<Button>("Btn_Cancel");

            _towerIcon      = root.Q<VisualElement>("Img_TowerIcon");
            _txtTowerName   = root.Q<Label>("Lbl_TowerName");
            _txtLevelInfo   = root.Q<Label>("Lbl_LevelInfo");
            _txtUpgradeCost = root.Q<Label>("Lbl_UpgradeCost");
            _txtDestroyCost = root.Q<Label>("Lbl_Refund");

            _rowHealth = root.Q<VisualElement>("Row_Health");
            _lblHealth = _rowHealth.Q<Label>("Lbl_Health");

            _rowDamage = root.Q<VisualElement>("Row_Damage");
            _lblDamage = _rowDamage.Q<Label>("Lbl_Damage");

            _rowAttackSpeed = root.Q<VisualElement>("Row_AttackSpeed");
            _lblAttackSpeed = _rowAttackSpeed.Q<Label>("Lbl_AttackSpeed");

            _rowArmor = root.Q<VisualElement>("Row_Armor");
            _lblArmor = _rowArmor.Q<Label>("Lbl_Armor");

            _rowRange = root.Q<VisualElement>("Row_Range");
            _lblRange = _rowRange.Q<Label>("Lbl_Range");

            _btnUpgrade.clicked += () => CloseWithResult(TowerModalAction.Upgrade);
            _btnSell.clicked    += () => CloseWithResult(TowerModalAction.Destroy);
            _btnCancel.clicked  += () => CloseWithResult(TowerModalAction.None);

            base.Hide();
        }

        // --- Lokalization ---
        protected override async UniTask TranslateUIAsync()
        {
            _levelLabel          = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.InGame, "Twr_Level");
            _lblHealth.text      = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.General, "MaxHealth");
            _lblDamage.text      = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.General, "Damage");
            _lblAttackSpeed.text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.General, "AttackSpeed");
            _lblArmor.text       = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.General, "Armor");
            _lblRange.text       = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.General, "Range");

            _btnSell.text   = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.InGame, "Sell");
            _btnCancel.text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.General, "Cancel");

            if(_currentTowerData != null)
            {
                SetupStaticUI();
                _txtTowerName.text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.InGame, _currentTowerData.NameKey);
                UpdateButtonsDynamicAsync(_economyManager.GetTeamGold(_playerTeam)).Forget();
            }
        }

        public async UniTask<TowerModalAction> ShowAndAwaitSelectionAsync(TowerData towerData, int currentLevel, HealthController health, EconomyManager economyManager, Team playerTeam)
        {
            _currentTowerData = towerData;
            _towerIcon.style.backgroundImage = new StyleBackground(towerData.Icon);
            _currentLevel     = currentLevel;
            _health           = health;
            _health.OnHealthChanged.AddListener(UpdateRefund);
            _economyManager = economyManager;
            _playerTeam     = playerTeam;

            TranslateDynamicTextsAsync().Forget();

            SetupStaticUI();
            int currentGold = _economyManager.GetTeamGold(_playerTeam);

            UpdateButtonsDynamicAsync(currentGold).Forget();

            SubscribeToEconomyEvents();

            base.Show();

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible   = true;

            _tcs = new UniTaskCompletionSource<TowerModalAction>();
            return await _tcs.Task;
        }

        private async UniTaskVoid TranslateDynamicTextsAsync()
        {
            if(_currentTowerData != null && LocalizationService != null)
                _txtTowerName.text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.InGame, _currentTowerData.NameKey);
        }

        private void SubscribeToEconomyEvents()
        {
            if(_economyManager == null) return;

            if(_playerTeam == Team.Blue)
                _economyManager.OnBlueTeamGoldChanged += OnGoldChanged;
            else if(_playerTeam == Team.Red)
                _economyManager.OnRedTeamGoldChanged += OnGoldChanged;
        }

        private void UnsubscribeFromEconomyEvents()
        {
            if(_economyManager == null) return;

            if(_playerTeam == Team.Blue)
                _economyManager.OnBlueTeamGoldChanged -= OnGoldChanged;
            else if(_playerTeam == Team.Red)
                _economyManager.OnRedTeamGoldChanged -= OnGoldChanged;
        }

        private void OnGoldChanged(int newGold) => UpdateButtonsDynamicAsync(newGold).Forget();

        private void SetupStaticUI()
        {
            bool isMaxLevel = _currentLevel >= _currentTowerData.MaxLevel;

            var currentData = _currentTowerData.GetLevelData(_currentLevel);
            var nextData    = isMaxLevel ? null : _currentTowerData.GetLevelData(_currentLevel + 1);

            _txtLevelInfo.text = $"{_levelLabel} {_currentLevel} / {_currentTowerData.MaxLevel}";
            if(_health != null) UpdateRefund(_health.CurrentHealth, _health.MaxHealth);

            UpdateStatRow(_rowHealth, currentData.Stats.MaxHealth.ToString("F0"), nextData?.Stats.MaxHealth.ToString("F0"));
            UpdateStatRow(_rowDamage, currentData.Stats.BaseDamage.ToString("F0"), nextData?.Stats.BaseDamage.ToString("F0"));
            UpdateStatRow(_rowAttackSpeed, currentData.Stats.BaseAttackSpeed.ToString("F1"), nextData?.Stats.BaseAttackSpeed.ToString("F1"));
            UpdateStatRow(_rowArmor, currentData.Stats.BaseArmor.ToString("F0"), nextData?.Stats.BaseArmor.ToString("F0"));
            UpdateStatRow(_rowRange, currentData.AttackRange.ToString("F0"), nextData?.AttackRange.ToString("F0"));

            _txtUpgradeCost.text = isMaxLevel ? "—" : $"{nextData?.Cost} G";
        }

        private async UniTaskVoid UpdateButtonsDynamicAsync(int playerGold)
        {
            if(_currentTowerData == null || LocalizationService == null) return;

            bool isMaxLevel = _currentLevel >= _currentTowerData.MaxLevel;

            _btnSell.SetEnabled(true);
            _btnSell.style.opacity = 1f;

            if(!isMaxLevel)
            {
                var nextData = _currentTowerData.GetLevelData(_currentLevel + 1);

                _btnUpgrade.text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.InGame, "Upgrade");

                if(playerGold >= nextData.Cost)
                {
                    _btnUpgrade.SetEnabled(true);
                    _btnUpgrade.style.opacity = 1f;
                }
                else
                {
                    _btnUpgrade.SetEnabled(false);
                    _btnUpgrade.style.opacity = 0.5f;
                }
            }
            else
            {
                _btnUpgrade.SetEnabled(false);
                _btnUpgrade.style.opacity = 0.5f;

                _btnUpgrade.text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.InGame, "MaxedOut");
            }
        }

        private void UpdateStatRow(VisualElement row, string currentVal, string nextVal)
        {
            if(row == null) return;

            var txtCurrent = row.Q<Label>("Txt_CurrentVal");
            var iconArrow  = row.Q<VisualElement>("Icon_Arrow");
            var txtNext    = row.Q<Label>("Txt_NextVal");

            txtCurrent.text = currentVal;
            row.EnableInClassList("unchanged", currentVal == nextVal);

            if(string.IsNullOrEmpty(nextVal))
            {
                iconArrow.style.display = DisplayStyle.None;
                txtNext.style.display   = DisplayStyle.None;
            }
            else
            {
                iconArrow.style.display = DisplayStyle.Flex;
                txtNext.style.display   = DisplayStyle.Flex;
                txtNext.text            = nextVal;
            }
        }

        private void UpdateRefund(float current, float max)
        {
            _txtDestroyCost.text        = $"+{_currentTowerData.GetRefund(_currentLevel, current, max)} G";
        }

        private void Update()
        {
            if(_tcs != null && (_health == null || _health.IsDead)) CloseWithResult(TowerModalAction.None);
        }

        private void Unbind()
        {
            if(_health != null) _health.OnHealthChanged.RemoveListener(UpdateRefund);
            _health = null;
            UnsubscribeFromEconomyEvents();
        }

        protected override void OnDestroy()
        {
            Unbind();
            base.OnDestroy();
        }

        public override bool TryCancel()
        {
            if(_tcs == null) return false;
            CloseWithResult(TowerModalAction.None);
            return true;
        }

        private void CloseWithResult(TowerModalAction result)
        {
            Unbind();

            var completion = _tcs;
            _tcs = null;
            completion?.TrySetResult(result);
            base.Hide();
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible   = false;
        }
    }
}
