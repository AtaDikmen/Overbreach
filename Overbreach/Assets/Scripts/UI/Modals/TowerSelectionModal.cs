using System.Collections.Generic;
using Audio;
using Core.Data;
using Core.Managers;
using Cysharp.Threading.Tasks;
using Enums;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;
using Cursor = UnityEngine.Cursor;

namespace UI.Modals
{
    public class TowerSelectionModal : UIModal
    {
        public override UIModalType ModalType => UIModalType.TowerSelection;

        [Header("Tower Database")]
        [SerializeField] private List<TowerData> availableTowers;

        private VisualElement       _modalRoot;
        private Button              _btnBuild;
        private Button              _btnCancel;
        private List<VisualElement> _towerCards = new List<VisualElement>();

        private UniTaskCompletionSource<TowerType?> _tcs;

        private TowerType? _selectedTowerType = null;

        private EconomyManager      _economyManager;
        private NetworkAudioManager _networkAudio;
        private AudioPoolManager    _audioPool;
        private Team                _playerTeam;

        [Inject]
        public void Construct(EconomyManager economyManager, NetworkAudioManager networkAudio, AudioPoolManager audioPool)
        {
            _economyManager = economyManager;
            _networkAudio   = networkAudio;
            _audioPool      = audioPool;
        }

        private void Awake()
        {
            var root = uiDocument.rootVisualElement;

            _modalRoot = root.Q<VisualElement>("Root");
            _btnBuild  = root.Q<Button>("Btn_TowerBuild");
            _btnCancel = root.Q<Button>("Btn_TowerCancel");

            _btnBuild.clicked  += OnBuildClicked;
            _btnCancel.clicked += OnCancelClicked;

            _towerCards = root.Query<VisualElement>("Card_Tower").ToList();
            for(int i = 0; i < _towerCards.Count; i++)
            {
                if(i < availableTowers.Count)
                {
                    SetupTowerCard(_towerCards[i], availableTowers[i], (TowerType)(i + 1));
                }
            }

            Hide();
        }

        private void SetupTowerCard(VisualElement card, TowerData data, TowerType type)
        {
            var iconRoot = card.Q<VisualElement>("Img_TowerIcon");
            var nameLbl  = card.Q<Label>("Txt_TowerName");
            var priceLbl = card.Q<Label>("Txt_TowerPrice");
            var descLbl  = card.Q<Label>("Txt_TowerDesc");

            if(data.Icon != null) iconRoot.style.backgroundImage = new StyleBackground(data.Icon);
            nameLbl.text = data.TowerName;
            descLbl.text = data.Description;

            var lvl1Data                       = data.GetLevelData(1);
            if(lvl1Data != null) priceLbl.text = $"{lvl1Data.Cost} Gold";

            card.RegisterCallback<ClickEvent>(ev => OnCardClicked(card, type));
        }

        public async UniTask<TowerType?> ShowAndAwaitSelectionAsync(Team playerTeam)
        {
            _playerTeam = playerTeam;

            DeselectAllCards();
            _selectedTowerType = null;
            UpdateBuildButtonState();

            SubscribeToEconomyEvents();

            Show();

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible   = true;

            _tcs = new UniTaskCompletionSource<TowerType?>();
            return await _tcs.Task;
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

        private void OnGoldChanged(int newGold)
        {
            UpdateBuildButtonState();
        }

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

            int index = (int)_selectedTowerType.Value - 1;
            if(index >= 0 && index < availableTowers.Count)
            {
                var lvl1Data = availableTowers[index].GetLevelData(1);
                return lvl1Data?.Cost ?? 0;
            }
            return 0;
        }

        private void UpdateBuildButtonState()
        {
            if(_selectedTowerType.HasValue)
            {
                int cost        = GetSelectedTowerCost();
                int currentGold = _economyManager != null ? _economyManager.GetTeamGold(_playerTeam) : 0;

                _btnBuild.text = "Build Tower";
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
                _btnBuild.text          = "Select a Tower";
            }
        }

        private void OnBuildClicked()
        {
            if(_selectedTowerType.HasValue)
            {
                _tcs?.TrySetResult(_selectedTowerType.Value);
                _audioPool.PlayLocalSound(SoundType.Narrator_OnTowerBuild, transform.position);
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

        public override void Show() => _modalRoot.style.display = DisplayStyle.Flex;
        public override void Hide() => _modalRoot.style.display = DisplayStyle.None;
    }
}
