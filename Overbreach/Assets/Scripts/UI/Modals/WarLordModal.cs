using System.Collections.Generic;
using Core.Managers;
using Core.Data;
using Cysharp.Threading.Tasks;
using Enums;
using Normal.Realtime;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;
using Cursor = UnityEngine.Cursor;

namespace UI.Modals
{
    public class WarLordModal : UIModal
    {
        public override UIModalType ModalType => UIModalType.WarLord;

        private Label _title;

        private Button              _btnSpawn;
        private Button              _btnCancel;
        private List<VisualElement> _minionCards = new List<VisualElement>();

        private UniTaskCompletionSource<MinionType?> _tcs;

        private MinionType? _selectedMinionType = null;
        private int         _selectedMinionCost = 0;

        private EconomyManager _economyManager;
        private MinionDB       _minionDB;
        private Team           _playerTeam;

        private LobbyManager _lobbyManager;
        private Realtime     _realtime;

        [Inject]
        public void Construct(LobbyManager lobbyManager, Realtime realtime)
        {
            _lobbyManager = lobbyManager;
            _realtime     = realtime;
        }

        private void Awake()
        {
            var root = uiDocument.rootVisualElement;

            _title = root.Q<Label>("Txt_ModalTitle");

            _btnSpawn  = root.Q<Button>("Btn_Spawn");
            _btnCancel = root.Q<Button>("Btn_Cancel");

            if(_btnSpawn != null) _btnSpawn.clicked   += OnSpawnClicked;
            if(_btnCancel != null) _btnCancel.clicked += OnCancelClicked;

            _minionCards = root.Query<VisualElement>("Card_Minion").ToList();

            base.Hide();
        }

        // --- LOKALİZASYON ---
        protected override async UniTask TranslateUIAsync()
        {
            if(LocalizationService == null) return;

            if(_title != null)
                _title.text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.InGame, "SummonSpecialMinion");

            if(_btnCancel != null)
                _btnCancel.text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.General, "Cancel");

            UpdateSpawnButtonTextAsync().Forget();

            if(_minionDB != null)
                await PopulateCardsFromDBAsync();
        }

        public async UniTask<MinionType?> ShowAndAwaitSelectionAsync(EconomyManager economyManager, Team playerTeam, MinionDB minionDB)
        {
            _economyManager = economyManager;
            _playerTeam     = playerTeam;
            _minionDB       = minionDB;

            PopulateCardsFromDBAsync().Forget();

            DeselectAllCards();
            _selectedMinionType = null;
            _selectedMinionCost = 0;

            UpdateSpawnButtonState();
            SubscribeToEconomyEvents();

            base.Show();

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible   = true;

            _tcs = new UniTaskCompletionSource<MinionType?>();
            return await _tcs.Task;
        }

        //Oyuncunun dizilimine göre minionları filtreler
        private async UniTask PopulateCardsFromDBAsync()
        {
            if(_minionDB == null) return;

            string   loadout = GetLocalPlayerLoadout();
            string[] items   = loadout.Split(',');

            var allSpecialMinions = _minionDB.GetSpecialMinions();
            var filteredMinions   = new List<MinionData>();

            foreach(var itemID in items)
            {
                if(!itemID.StartsWith("unit_")) continue;

                var minion = allSpecialMinions.Find(m => m.MinionID == itemID);
                if(minion != null)
                    filteredMinions.Add(minion);
            }

            for(int i = 0; i < _minionCards.Count; i++)
            {
                if(i < filteredMinions.Count)
                {
                    _minionCards[i].style.display = DisplayStyle.Flex;
                    await SetupMinionCardAsync(_minionCards[i], filteredMinions[i]);
                }
                else
                {
                    _minionCards[i].style.display = DisplayStyle.None;
                }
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

        private async UniTask SetupMinionCardAsync(VisualElement card, MinionData data)
        {
            var iconRoot = card.Q<VisualElement>("Img_MinionIcon");
            var nameLbl  = card.Q<Label>("Txt_MinionName");
            var priceLbl = card.Q<Label>("Txt_MinionPrice");
            var descLbl  = card.Q<Label>("Txt_MinionDesc");

            if(data.Icon != null && iconRoot != null)
                iconRoot.style.backgroundImage = new StyleBackground(data.Icon);

            if(LocalizationService != null)
            {
                if(nameLbl != null)
                    nameLbl.text = string.IsNullOrEmpty(data.NameKey) ? data.Type.ToString() :
                        await LocalizationService.GetLocalizedStringAsync(LocalizationTable.InGame, data.NameKey);

                if(descLbl != null)
                    descLbl.text = string.IsNullOrEmpty(data.DescriptionKey) ? "No Description" :
                        await LocalizationService.GetLocalizedStringAsync(LocalizationTable.InGame, data.DescriptionKey);
            }

            if(priceLbl != null)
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

                if(_btnSpawn != null)
                {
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
            }
            else
            {
                if(_btnSpawn != null)
                {
                    _btnSpawn.SetEnabled(false);
                    _btnSpawn.style.opacity = 0.5f;
                }
            }

            UpdateSpawnButtonTextAsync().Forget();
        }

        private async UniTaskVoid UpdateSpawnButtonTextAsync()
        {
            if(LocalizationService == null || _btnSpawn == null) return;

            if(_selectedMinionType.HasValue)
                _btnSpawn.text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.InGame, "Summon");
            else
                _btnSpawn.text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.InGame, "SelectMinion");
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
            base.Hide();
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible   = false;
        }
    }
}
