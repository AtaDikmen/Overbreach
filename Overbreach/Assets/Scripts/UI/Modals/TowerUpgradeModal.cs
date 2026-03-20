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

        private VisualElement _modalRoot;
        private Button        _btnUpgrade;
        private Button        _btnDestroy;
        private Button        _btnCancel;

        private Label _txtTowerName;
        private Label _txtLevelInfo;
        private Label _txtUpgradeCost;
        private Label _txtDestroyCost;

        // Stat Satırları
        private VisualElement _rowHealth;
        private VisualElement _rowDamage;
        private VisualElement _rowAttackSpeed;
        private VisualElement _rowArmor;
        private VisualElement _rowRange;

        private UniTaskCompletionSource<TowerModalAction> _tcs;

        private EconomyManager _economyManager;
        private Team           _playerTeam;
        private TowerData      _currentTowerData;
        private int            _currentLevel;
        private int            _currentDestroyCost;

        private void Awake()
        {
            var root = uiDocument.rootVisualElement;

            _modalRoot  = root.Q<VisualElement>("Root");
            _btnUpgrade = root.Q<Button>("Btn_Upgrade");
            _btnDestroy = root.Q<Button>("Btn_Destroy");
            _btnCancel  = root.Q<Button>("Btn_Cancel");

            _txtTowerName   = root.Q<Label>("Txt_TowerName");
            _txtLevelInfo   = root.Q<Label>("Txt_LevelInfo");
            _txtUpgradeCost = root.Q<Label>("Txt_UpgradeCost");
            _txtDestroyCost = root.Q<Label>("Txt_DestroyCost");

            _rowHealth      = root.Q<VisualElement>("Row_Health");
            _rowDamage      = root.Q<VisualElement>("Row_Damage");
            _rowAttackSpeed = root.Q<VisualElement>("Row_AttackSpeed");
            _rowArmor       = root.Q<VisualElement>("Row_Armor");
            _rowRange       = root.Q<VisualElement>("Row_Range");

            _btnUpgrade.clicked += () => CloseWithResult(TowerModalAction.Upgrade);
            _btnDestroy.clicked += () => CloseWithResult(TowerModalAction.Destroy);
            _btnCancel.clicked  += () => CloseWithResult(TowerModalAction.None);

            Hide();
        }

        public async UniTask<TowerModalAction> ShowAndAwaitSelectionAsync(TowerData towerData, int currentLevel, int destroyCost, EconomyManager economyManager, Team playerTeam)
        {
            _currentTowerData   = towerData;
            _currentLevel       = currentLevel;
            _currentDestroyCost = destroyCost;
            _economyManager     = economyManager;
            _playerTeam         = playerTeam;

            // UI Statlarını ve başlangıç buton durumlarını ayarla
            SetupStaticUI();
            int currentGold = _economyManager.GetTeamGold(_playerTeam);
            UpdateButtonsDynamic(currentGold);

            SubscribeToEconomyEvents();

            Show();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible   = true;

            _tcs = new UniTaskCompletionSource<TowerModalAction>();
            return await _tcs.Task;
        }

        private void SubscribeToEconomyEvents()
        {
            if(_economyManager == null) return;

            if(_playerTeam == Team.Blue)
                _economyManager.OnBlueTeamGoldChanged += UpdateButtonsDynamic;
            else if(_playerTeam == Team.Red)
                _economyManager.OnRedTeamGoldChanged += UpdateButtonsDynamic;
        }

        private void UnsubscribeFromEconomyEvents()
        {
            if(_economyManager == null) return;

            if(_playerTeam == Team.Blue)
                _economyManager.OnBlueTeamGoldChanged -= UpdateButtonsDynamic;
            else if(_playerTeam == Team.Red)
                _economyManager.OnRedTeamGoldChanged -= UpdateButtonsDynamic;
        }

        private void SetupStaticUI()
        {
            bool isMaxLevel = _currentLevel >= _currentTowerData.MaxLevel;

            var currentData = _currentTowerData.GetLevelData(_currentLevel);
            var nextData    = isMaxLevel ? null : _currentTowerData.GetLevelData(_currentLevel + 1);

            _txtTowerName.text   = _currentTowerData.TowerName;
            _txtLevelInfo.text   = $"Level: {_currentLevel} / {_currentTowerData.MaxLevel}";
            _txtDestroyCost.text = $"-{_currentDestroyCost} Gold";

            UpdateStatRow(_rowHealth, currentData.Stats.MaxHealth.ToString("F0"), nextData?.Stats.MaxHealth.ToString("F0"));
            UpdateStatRow(_rowDamage, currentData.Stats.BaseDamage.ToString("F0"), nextData?.Stats.BaseDamage.ToString("F0"));
            UpdateStatRow(_rowAttackSpeed, currentData.Stats.BaseAttackSpeed.ToString("F1"), nextData?.Stats.BaseAttackSpeed.ToString("F1"));
            UpdateStatRow(_rowArmor, currentData.Stats.BaseArmor.ToString("F0"), nextData?.Stats.BaseArmor.ToString("F0"));
            UpdateStatRow(_rowRange, currentData.AttackRange.ToString("F0"), nextData?.AttackRange.ToString("F0"));

            _txtUpgradeCost.text = isMaxLevel ? "MAX LEVEL" : $"{nextData?.Cost} Gold";
        }

        private void UpdateButtonsDynamic(int playerGold)
        {
            bool isMaxLevel = _currentLevel >= _currentTowerData.MaxLevel;

            // 1. Destroy Butonu Kontrolü
            if(playerGold >= _currentDestroyCost)
            {
                _btnDestroy.SetEnabled(true);
                _btnDestroy.style.opacity = 1f;
            }
            else
            {
                _btnDestroy.SetEnabled(false);
                _btnDestroy.style.opacity = 0.5f;
            }

            // 2. Upgrade Butonu Kontrolü
            if(!isMaxLevel)
            {
                var nextData = _currentTowerData.GetLevelData(_currentLevel + 1);
                _btnUpgrade.text = "Upgrade";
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
                _btnUpgrade.text          = "Maxed Out";
            }
        }

        private void UpdateStatRow(VisualElement row, string currentVal, string nextVal)
        {
            if(row == null) return;

            var txtCurrent = row.Q<Label>("Txt_CurrentVal");
            var iconArrow  = row.Q<VisualElement>("Icon_Arrow");
            var txtNext    = row.Q<Label>("Txt_NextVal");

            txtCurrent.text = currentVal;

            // Eğer nextVal null ise (Max level) ok ikonunu ve yeşil yazıyı gizle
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

                // Yeşil renk ataması (UI Builder'dan da yapabilirsin ama koddan garantiye alalım)
                txtNext.style.color = new StyleColor(new Color(0.2f, 0.8f, 0.2f));
            }
        }

        private void CloseWithResult(TowerModalAction result)
        {
            UnsubscribeFromEconomyEvents();

            _tcs?.TrySetResult(result);
            Hide();
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible   = false;
        }

        public override void Show() => _modalRoot.style.display = DisplayStyle.Flex;
        public override void Hide() => _modalRoot.style.display = DisplayStyle.None;
    }
}
