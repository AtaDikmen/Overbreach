using System.Collections.Generic;
using Core.Managers;
using Core.Data;
using Cysharp.Threading.Tasks;
using Enums;
using UnityEngine;
using UnityEngine.UIElements;
using Cursor = UnityEngine.Cursor;

namespace UI.Modals
{
    public class WarLordModal : UIModal
    {
        public override UIModalType ModalType => UIModalType.WarLord;

        private VisualElement       _modalRoot;
        private Button              _btnSpawn;
        private Button              _btnCancel;
        private List<VisualElement> _minionCards = new List<VisualElement>();

        private UniTaskCompletionSource<MinionType?> _tcs;

        private MinionType? _selectedMinionType = null;
        private int         _selectedMinionCost = 0;

        private EconomyManager _economyManager;
        private MinionDB       _minionDB;
        private Team           _playerTeam;

        private void Awake()
        {
            var root = uiDocument.rootVisualElement;

            _modalRoot = root.Q<VisualElement>("Root");
            _btnSpawn  = root.Q<Button>("Btn_Spawn");
            _btnCancel = root.Q<Button>("Btn_Cancel");

            _btnSpawn.clicked  += OnSpawnClicked;
            _btnCancel.clicked += OnCancelClicked;

            _minionCards = root.Query<VisualElement>("Card_Minion").ToList();

            Hide();
        }

        public async UniTask<MinionType?> ShowAndAwaitSelectionAsync(EconomyManager economyManager, Team playerTeam, MinionDB minionDB)
        {
            _economyManager = economyManager;
            _playerTeam     = playerTeam;
            _minionDB       = minionDB;

            PopulateCardsFromDB();

            DeselectAllCards();
            _selectedMinionType = null;
            _selectedMinionCost = 0;

            UpdateSpawnButtonState();
            SubscribeToEconomyEvents();

            Show();

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible   = true;

            _tcs = new UniTaskCompletionSource<MinionType?>();
            return await _tcs.Task;
        }

        private void PopulateCardsFromDB()
        {
            if(_minionDB == null) return;

            // Veritabanından sadece "Special" kategorisindeki minyonları çekiyoruz
            var specialMinions = _minionDB.GetSpecialMinions();

            for(int i = 0; i < _minionCards.Count; i++)
            {
                if(i < specialMinions.Count)
                {
                    _minionCards[i].style.display = DisplayStyle.Flex;
                    SetupMinionCard(_minionCards[i], specialMinions[i]);
                }
                else
                {
                    _minionCards[i].style.display = DisplayStyle.None;
                }
            }
        }

        private void SetupMinionCard(VisualElement card, MinionData data)
        {
            var iconRoot = card.Q<VisualElement>("Img_MinionIcon");
            var nameLbl  = card.Q<Label>("Txt_MinionName");
            var priceLbl = card.Q<Label>("Txt_MinionPrice");
            var descLbl  = card.Q<Label>("Txt_MinionDesc");

            if(data.Icon != null) iconRoot.style.backgroundImage = new StyleBackground(data.Icon);

            nameLbl.text  = !string.IsNullOrEmpty(data.MinionName) ? data.MinionName : data.Type.ToString();
            descLbl.text  = data.Description;
            priceLbl.text = $"{data.Cost} Gold";

            card.UnregisterCallback<ClickEvent>(ev => OnCardClicked(card, data));
            card.RegisterCallback<ClickEvent>(ev => OnCardClicked(card, data));
        }

        private void OnCardClicked(VisualElement clickedCard, MinionData data)
        {
            DeselectAllCards();

            clickedCard.style.borderTopColor    = new StyleColor(Color.yellow);
            clickedCard.style.borderBottomColor = new StyleColor(Color.yellow);
            clickedCard.style.borderLeftColor   = new StyleColor(Color.yellow);
            clickedCard.style.borderRightColor  = new StyleColor(Color.yellow);

            _selectedMinionType = data.Type;
            _selectedMinionCost = data.Cost;

            UpdateSpawnButtonState();
        }

        // ... Diğer ekonomi dinleyicileri ve update buton state kodları bir öncekiyle aynı kalacak ...
        private void DeselectAllCards()
        {
            foreach(var card in _minionCards)
            {
                card.style.borderTopColor    = new StyleColor(Color.gray);
                card.style.borderBottomColor = new StyleColor(Color.gray);
                card.style.borderLeftColor   = new StyleColor(Color.gray);
                card.style.borderRightColor  = new StyleColor(Color.gray);
            }
        }

        private void SubscribeToEconomyEvents()
        {
            if(_economyManager == null) return;
            if(_playerTeam == Team.Blue) _economyManager.OnBlueTeamGoldChanged    += OnGoldChanged;
            else if(_playerTeam == Team.Red) _economyManager.OnRedTeamGoldChanged += OnGoldChanged;
        }

        private void UnsubscribeFromEconomyEvents()
        {
            if(_economyManager == null) return;
            if(_playerTeam == Team.Blue) _economyManager.OnBlueTeamGoldChanged    -= OnGoldChanged;
            else if(_playerTeam == Team.Red) _economyManager.OnRedTeamGoldChanged -= OnGoldChanged;
        }

        private void OnGoldChanged(int newGold) => UpdateSpawnButtonState();

        private void UpdateSpawnButtonState()
        {
            if(_selectedMinionType.HasValue)
            {
                int currentGold = _economyManager != null ? _economyManager.GetTeamGold(_playerTeam) : 0;
                _btnSpawn.text = "Spawn";
                if(currentGold >= _selectedMinionCost)
                {
                    _btnSpawn.SetEnabled(true);
                    _btnSpawn.style.opacity = 1f;
                }
                else
                {
                    _btnSpawn.SetEnabled(false);
                    _btnSpawn.style.opacity = 0.5f;
                }
            }
            else
            {
                _btnSpawn.SetEnabled(false);
                _btnSpawn.style.opacity = 0.5f;
                _btnSpawn.text          = "Select Minion";
            }
        }

        private void OnSpawnClicked()
        {
            if(_selectedMinionType.HasValue)
            {
                _tcs?.TrySetResult(_selectedMinionType.Value);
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
