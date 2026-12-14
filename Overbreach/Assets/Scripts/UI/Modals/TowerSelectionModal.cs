using System.Collections.Generic;
using Audio;
using Core.Data;
using Core.Managers;
using Cysharp.Threading.Tasks;
using Enums;
using Normal.Realtime;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;
using Cursor = UnityEngine.Cursor;

namespace UI.Modals
{
    public class TowerSelectionModal : UIModal
    {
        public override UIModalType ModalType => UIModalType.TowerSelection;

        private Label               _title;
        private Button              _btnBuild;
        private Button              _btnCancel;
        private List<VisualElement> _towerCards = new List<VisualElement>();

        private UniTaskCompletionSource<TowerType?> _tcs;

        private TowerType? _selectedTowerType = null;

        private EconomyManager  _economyManager;
        private NarratorManager _narrator;
        private TowerDB         _towerDB;
        private LobbyManager    _lobbyManager;
        private Realtime        _realtime;
        private Team            _playerTeam;

        private List<(TowerData data, TowerType type)> _dynamicTowers = new List<(TowerData, TowerType)>();

        [Inject]
        public void Construct(EconomyManager economyManager, NarratorManager narrator, TowerDB towerDB, LobbyManager lobbyManager, Realtime realtime)
        {
            _economyManager = economyManager;
            _narrator       = narrator;
            _towerDB        = towerDB;
            _lobbyManager   = lobbyManager;
            _realtime       = realtime;
        }

        private void Awake()
        {
            var root = uiDocument.rootVisualElement;

            _title     = root.Q<Label>("Lbl_Title");
            _btnBuild  = root.Q<Button>("Btn_TowerBuild");
            _btnCancel = root.Q<Button>("Btn_TowerCancel");

            _btnBuild.clicked  += OnBuildClicked;
            _btnCancel.clicked += OnCancelClicked;

            _towerCards = root.Query<VisualElement>("Card_Tower").ToList();

            foreach(var card in _towerCards)
                card.RegisterCallback<ClickEvent>(OnCardClick);

            base.Hide();
        }

        private void OnCardClick(ClickEvent evt)
        {
            var card = (VisualElement)evt.currentTarget;
            if(card.userData is TowerType type) OnCardClicked(card, type);
        }

        protected override void OnDestroy()
        {
            foreach(var card in _towerCards) card.UnregisterCallback<ClickEvent>(OnCardClick);
            UnsubscribeFromEconomyEvents();
            base.OnDestroy();
        }

        // --- Lokalization ---
        protected override async UniTask TranslateUIAsync()
        {
            _title.text     = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.InGame, "BuildTower");
            _btnCancel.text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.General, "Cancel");

            await UpdateBuildButtonTextAsync();

            for(int i = 0; i < _towerCards.Count; i++)
            {
                if(i < _dynamicTowers.Count)
                {
                    _towerCards[i].style.display = DisplayStyle.Flex;
                    SetupTowerCardAsync(_towerCards[i], _dynamicTowers[i].data, _dynamicTowers[i].type).Forget();
                }
                else
                {
                    _towerCards[i].style.display = DisplayStyle.None;
                }
            }
        }

        private async UniTaskVoid SetupTowerCardAsync(VisualElement card, TowerData data, TowerType type)
        {
            card.userData = type;
            var iconRoot = card.Q<VisualElement>("Img_TowerIcon");
            var nameLbl  = card.Q<Label>("Txt_TowerName");
            var priceLbl = card.Q<Label>("Txt_TowerPrice");
            var descLbl  = card.Q<Label>("Txt_TowerDesc");

            if(data.Icon != null) iconRoot.style.backgroundImage = new StyleBackground(data.Icon);

            var name        = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.InGame, data.NameKey);
            var description = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.InGame, data.DescriptionKey);
            if(!Equals(card.userData, type)) return;
            nameLbl.text  = name;
            descLbl.text  = description;
            priceLbl.text = $"{data.GetLevelData(1).Cost} G";
        }

        public async UniTask<TowerType?> ShowAndAwaitSelectionAsync(Team playerTeam)
        {
            _playerTeam = playerTeam;

            PopulateTowersFromLoadout();
            foreach(var card in _towerCards) card.userData = null;
            TranslateUIAsync().Forget();

            DeselectAllCards();
            _selectedTowerType = null;

            UpdateBuildButtonState();
            SubscribeToEconomyEvents();

            base.Show();

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible   = true;

            _tcs = new UniTaskCompletionSource<TowerType?>();
            return await _tcs.Task;
        }

        // Ağdaki Loadout verisine göre veritabanından kuleleri seçer
        private void PopulateTowersFromLoadout()
        {
            _dynamicTowers.Clear();
            string   loadout = GetLocalPlayerLoadout() ?? string.Empty;
            string[] items   = loadout.Split(',');

            foreach(var itemID in items)
            {
                var data = _towerDB.GetTowerData(itemID);
                if(data != null && data.CanBuildLevel(1))
                    _dynamicTowers.Add((data, data.TowerType));
            }
        }

        private string GetLocalPlayerLoadout()
        {
            if(_lobbyManager == null || _realtime == null || _lobbyManager.AllPlayers == null) return "";

            foreach(var kvp in _lobbyManager.AllPlayers)
            {
                if(kvp.Key == _realtime.clientID) return kvp.Value.loadoutData;
            }
            return "";
        }

        private void UpdateBuildButtonState()
        {
            if(_selectedTowerType.HasValue)
            {
                int cost        = GetSelectedTowerCost();
                int currentGold = _economyManager != null ? _economyManager.GetTeamGold(_playerTeam) : 0;

                if(currentGold >= cost)
                {
                    _btnBuild.SetEnabled(true);
                    _btnBuild.style.opacity = 1f;
                }
                else
                {
                    _btnBuild.SetEnabled(false);
                    _btnBuild.style.opacity = 0.5f;
                }
            }
            else
            {
                _btnBuild.SetEnabled(false);
                _btnBuild.style.opacity = 0.5f;
            }

            UpdateBuildButtonTextAsync().Forget();
        }

        private async UniTask UpdateBuildButtonTextAsync()
        {
            if(LocalizationService == null) return;

            if(_selectedTowerType.HasValue)
                _btnBuild.text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.InGame, "BuildTower");
            else
                _btnBuild.text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.InGame, "SelectTower");
        }

        private void SubscribeToEconomyEvents()
        {
            if(_economyManager == null) return;
            switch(_playerTeam)
            {
                case Team.Blue:
                    _economyManager.OnBlueTeamGoldChanged += OnGoldChanged;
                    break;
                case Team.Red:
                    _economyManager.OnRedTeamGoldChanged += OnGoldChanged;
                    break;
            }
        }

        private void UnsubscribeFromEconomyEvents()
        {
            if(_economyManager == null) return;
            switch(_playerTeam)
            {
                case Team.Blue:
                    _economyManager.OnBlueTeamGoldChanged -= OnGoldChanged;
                    break;
                case Team.Red:
                    _economyManager.OnRedTeamGoldChanged -= OnGoldChanged;
                    break;
            }
        }

        private void OnGoldChanged(int newGold) => UpdateBuildButtonState();

        private void OnCardClicked(VisualElement clickedCard, TowerType type)
        {
            DeselectAllCards();

            clickedCard.style.borderTopColor    = new StyleColor(Color.yellow);
            clickedCard.style.borderBottomColor = new StyleColor(Color.yellow);
            clickedCard.style.borderLeftColor   = new StyleColor(Color.yellow);
            clickedCard.style.borderRightColor  = new StyleColor(Color.yellow);

            _selectedTowerType = type;
            UpdateBuildButtonState();
        }

        private void DeselectAllCards()
        {
            foreach(var card in _towerCards)
            {
                card.style.borderTopColor    = new StyleColor(Color.gray);
                card.style.borderBottomColor = new StyleColor(Color.gray);
                card.style.borderLeftColor   = new StyleColor(Color.gray);
                card.style.borderRightColor  = new StyleColor(Color.gray);
            }
        }

        private int GetSelectedTowerCost()
        {
            if(!_selectedTowerType.HasValue) return 0;
            var data = _towerDB.GetTowerData(_selectedTowerType.Value);
            return data?.GetLevelData(1)?.Cost ?? 0;
        }

        private void OnBuildClicked()
        {
            if(_selectedTowerType.HasValue)
            {
                _tcs?.TrySetResult(_selectedTowerType.Value);
                _narrator.QueueAnnouncement(SoundType.Narrator_OnTowerBuild);
                CloseModal();
            }
        }

        private void OnCancelClicked()
        {
            _tcs?.TrySetResult(null);
            CloseModal();
        }

        private void CloseModal()
        {
            UnsubscribeFromEconomyEvents();
            Hide();
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible   = false;
        }
    }
}
