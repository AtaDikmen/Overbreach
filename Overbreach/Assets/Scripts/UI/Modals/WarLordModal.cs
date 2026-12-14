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

        private          Label                        _title;
        private          Label                        _hint;
        private          LaneType                     _lane;
        private          bool                         _nextWave;
        private          string                       _selectText = "Select minion", _summonText = "Summon", _queueText = "Queue", _gold = "Gold";
        private readonly Dictionary<LaneType, Button> _lanes      = new();
        private          Button                       _now, _next;

        private Button              _btnSpawn;
        private Button              _btnCancel;
        private List<VisualElement> _minionCards = new List<VisualElement>();

        private UniTaskCompletionSource<(MinionType Type, LaneType Lane, bool NextWave)?> _tcs;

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

            foreach(var card in _minionCards)
                card.RegisterCallback<ClickEvent>(_ =>
                {
                    if(card.userData is MinionData data) OnCardClicked(card, data);
                });

            _hint = root.Q<Label>("Txt_OrderHint");
            foreach(var lane in new[] { LaneType.Top, LaneType.Mid, LaneType.Bottom })
            {
                var button = root.Q<Button>("Btn_" + lane);
                _lanes.Add(lane, button);
                button.clicked += () => SetOptions(lane, _nextWave);
            }
            _now          =  root.Q<Button>("Btn_Now");
            _next         =  root.Q<Button>("Btn_NextWave");
            _now.clicked  += () => SetOptions(_lane, false);
            _next.clicked += () => SetOptions(_lane, true);

            base.Hide();
        }

        private void SetOptions(LaneType lane, bool nextWave)
        {
            _lane     = lane;
            _nextWave = nextWave;
            foreach(var option in _lanes)
                option.Value.EnableInClassList("war-selected", option.Key == lane);
            _now.EnableInClassList("war-selected", !nextWave);
            _next.EnableInClassList("war-selected", nextWave);
            _hint.style.visibility = nextWave ? Visibility.Visible : Visibility.Hidden;
            UpdateSpawnButtonState();
        }

        // --- LOKALİZASYON ---
        protected override async UniTask TranslateUIAsync()
        {
            if(LocalizationService == null) return;

            if(_title != null)
                _title.text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.InGame, "SummonSpecialMinion");

            if(_btnCancel != null)
                _btnCancel.text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.General, "Cancel");

            var root = uiDocument.rootVisualElement;
            root.Q<Label>("Txt_Lane").text   = await Translate("WarLane");
            root.Q<Label>("Txt_Timing").text = await Translate("WarTiming");
            foreach(var option in _lanes)
                option.Value.text = await Translate("War" + option.Key);
            _now.text   = await Translate("WarNow");
            _next.text  = await Translate("WarNextWave");
            _hint.text  = await Translate("WarHint");
            _queueText  = await Translate("WarQueue");
            _selectText = await Translate("SelectMinion");
            _summonText = await Translate("Summon");
            _gold       = await Translate("WarGold");
            UpdateSpawnButtonState();

            if(_minionDB != null)
                await PopulateCardsFromDBAsync();
        }

        private async UniTask<string> Translate(string key) =>
            await LocalizationService.GetLocalizedStringAsync(LocalizationTable.InGame, key);

        public async UniTask<(MinionType Type, LaneType Lane, bool NextWave)?> ShowAndAwaitSelectionAsync(EconomyManager economyManager, Team playerTeam, MinionDB minionDB)
        {
            _economyManager = economyManager;
            _playerTeam     = playerTeam;
            _minionDB       = minionDB;

            PopulateCardsFromDBAsync().Forget();

            DeselectAllCards();
            _selectedMinionType = null;
            _selectedMinionCost = 0;

            SetOptions(LaneType.Mid, false);
            SubscribeToEconomyEvents();

            base.Show();

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible   = true;

            _tcs = new UniTaskCompletionSource<(MinionType Type, LaneType Lane, bool NextWave)?>();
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
                    _minionCards[i].userData      = filteredMinions[i];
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
                priceLbl.text = $"{data.Cost} {_gold}";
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

            _btnSpawn.text = !_selectedMinionType.HasValue ? _selectText : _nextWave ? _queueText : _summonText;
        }

        private void OnSpawnClicked()
        {
            if(_selectedMinionType.HasValue)
            {
                _tcs?.TrySetResult((_selectedMinionType.Value, _lane, _nextWave));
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
