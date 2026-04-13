using System.Collections.Generic;
using System.Linq;
using Core.Data;
using Core.Managers;
using Cysharp.Threading.Tasks;
using Enums;
using Normal.Realtime;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

namespace UI.Pages
{
    public class LobbyPage : UIPage
    {
        public override UIPageType PageType => UIPageType.Lobby;

        [Header("Prefabs")]
        [SerializeField] private VisualTreeAsset playerEntryTemplate;

        private VisualElement _blueTeamList;
        private VisualElement _redTeamList;

        private Button _btnJoinBlue;
        private Button _btnJoinRed;
        private Button _btnReadyOrStart;
        private Button _btnBack;

        private DropdownField _dropdownClass;
        private DropdownField _dropdownLoadout;

        private LobbyManager        _lobbyManager;
        private MatchManager        _matchManager;
        private Realtime            _realtime;
        private UIManager           _uiManager;
        private UserDataManager     _userDataManager;
        private GameContentRegistry _contentRegistry;

        private List<int> _availableClassIndices = new List<int>();

        // LOKALİZASYON ÖNBELLEĞİ
        private string _strLeaderText  = "<color=#00e6e6>Lider</color>";
        private string _strReadyText   = "<color=green>Hazır</color>";
        private string _strWaitingText = "<color=yellow>Bekliyor...</color>";

        [Inject]
        public void Construct(LobbyManager lobbyManager, MatchManager matchManager, Realtime realtime, UIManager uiManager, UserDataManager userDataManager, GameContentRegistry contentRegistry)
        {
            _lobbyManager    = lobbyManager;
            _matchManager    = matchManager;
            _realtime        = realtime;
            _uiManager       = uiManager;
            _userDataManager = userDataManager;
            _contentRegistry = contentRegistry;
        }

        private void Awake()
        {
            var root = uiDocument.rootVisualElement;

            _blueTeamList = root.Q<VisualElement>("List_BluePlayers");
            _redTeamList  = root.Q<VisualElement>("List_RedPlayers");

            _btnJoinBlue     = root.Q<Button>("Btn_JoinBlue");
            _btnJoinRed      = root.Q<Button>("Btn_JoinRed");
            _btnReadyOrStart = root.Q<Button>("Btn_ReadyOrStart");
            _btnBack         = root.Q<Button>("Btn_Back");

            _dropdownClass   = root.Q<DropdownField>("Dropdown_Class");
            _dropdownLoadout = root.Q<DropdownField>("Dropdown_Loadout");

            RegisterCallbacks();
            base.Hide();
        }

        private void RegisterCallbacks()
        {
            _btnJoinBlue.clicked += () => _lobbyManager.SetLocalTeam(Team.Blue);
            _btnJoinRed.clicked  += () => _lobbyManager.SetLocalTeam(Team.Red);
            _btnBack.clicked     += OnBackClicked;

            _btnReadyOrStart.clicked += () =>
            {
                if(_realtime.clientID == 0 && _lobbyManager.AreAllPlayersReady())
                    _matchManager.ChangeState(MatchState.Loading);
                else
                    _lobbyManager.ToggleLocalReady();
            };

            _dropdownClass.RegisterValueChangedCallback(evt => SyncLocalSelection());
            _dropdownLoadout.RegisterValueChangedCallback(evt => SyncLocalSelection());
        }

        protected override void Start()
        {
            base.Start();
            if(_lobbyManager != null) _lobbyManager.OnLobbyUpdated += RefreshUI;
        }

        protected override async UniTask TranslateUIAsync()
        {
            _btnBack.text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.General, "Back");

            string blueTeam = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.General, "BlueTeam");
            _btnJoinBlue.text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Lobby, "TransferTo", args: blueTeam);

            string redTeam = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.General, "RedTeam");
            _btnJoinRed.text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Lobby, "TransferTo", args: redTeam);

            _dropdownClass.label   = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.General, "Class");
            _dropdownLoadout.label = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Menu, "Loadout");

            string leaderStr  = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Lobby, "Leader");
            string readyStr   = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Lobby, "Ready");
            string waitingStr = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Lobby, "Waiting");

            _strLeaderText  = $"<color=#00e6e6>{leaderStr}</color>";
            _strReadyText   = $"<color=green>{readyStr}</color>";
            _strWaitingText = $"<color=yellow>{waitingStr}</color>";
        }

        public override void Show()
        {
            base.Show();
            SetupDropdowns();
            SyncLocalSelection();
            RefreshUI();
        }

        private void SetupDropdowns()
        {
            _dropdownClass.choices.Clear();
            _availableClassIndices.Clear();

            if(_contentRegistry != null && _contentRegistry.AllClasses != null)
            {
                for(int i = 0; i < _contentRegistry.AllClasses.Length; i++)
                {
                    var classData = _contentRegistry.AllClasses[i];

                    if(_userDataManager.IsItemUnlocked(classData.ClassID))
                    {
                        _dropdownClass.choices.Add(classData.ClassName);
                        _availableClassIndices.Add(i);
                    }
                }
            }

            if(_dropdownClass.choices.Count > 0)
                _dropdownClass.index = 0;

            if(_userDataManager.IsDataLoaded)
            {
                _dropdownLoadout.choices = _userDataManager.LoadoutData.Decks.Select(d => d.DeckName).ToList();
                _dropdownLoadout.index   = _userDataManager.LoadoutData.ActiveDeckIndex;
            }
        }

        private void SyncLocalSelection()
        {
            if(!_userDataManager.IsDataLoaded) return;

            int selectedDropdownIndex = _dropdownClass.index;
            int realClassIndex        = -1;

            if(selectedDropdownIndex >= 0 && selectedDropdownIndex < _availableClassIndices.Count)
            {
                realClassIndex = _availableClassIndices[selectedDropdownIndex];
            }

            int loadoutIndex = _dropdownLoadout.index;
            if(loadoutIndex < 0 || loadoutIndex >= _userDataManager.LoadoutData.Decks.Count) return;

            var deck     = _userDataManager.LoadoutData.Decks[loadoutIndex];
            var allItems = new List<string>();
            allItems.AddRange(deck.SelectedTowers);
            allItems.AddRange(deck.SelectedUnits);

            string loadoutDataString = string.Join(",", allItems);

            _lobbyManager.UpdateLocalSelection(realClassIndex, loadoutDataString);
        }

        private void RefreshUI()
        {
            _blueTeamList?.Clear();
            _redTeamList?.Clear();

            if(_lobbyManager.AllPlayers == null) return;

            bool isLocalPlayerReady = false;

            foreach(var kvp in _lobbyManager.AllPlayers)
            {
                var clientID    = kvp.Key;
                var playerModel = kvp.Value;

                if((Team)playerModel.teamID == Team.Neutral) continue;

                var targetList = playerModel.teamID == (int)Team.Blue ? _blueTeamList : _redTeamList;

                var entry     = playerEntryTemplate.Instantiate();
                var rootEntry = entry.Q<VisualElement>("Root");

                rootEntry.Q<Label>("Lbl_PlayerName").text = playerModel.playerName;

                var lblStatus = rootEntry.Q<Label>("Lbl_Status");

                if(clientID == 0) // Lider
                {
                    lblStatus.text = _strLeaderText;
                    if(clientID == _realtime.clientID) isLocalPlayerReady = true;
                }
                else // Normal Oyuncu
                {
                    lblStatus.text = playerModel.isReady ? _strReadyText : _strWaitingText;
                    if(clientID == _realtime.clientID) isLocalPlayerReady = playerModel.isReady;
                }

                var classIcon = rootEntry.Q<VisualElement>("Img_ClassIcon");
                if(playerModel.classID >= 0 && playerModel.classID < _contentRegistry.AllClasses.Length)
                {
                    var classData = _contentRegistry.AllClasses[playerModel.classID];
                    if(classData.ClassIcon != null)
                    {
                        classIcon.style.backgroundImage = new StyleBackground(classData.ClassIcon);
                    }
                }

                if(!string.IsNullOrEmpty(playerModel.loadoutData))
                {
                    string[] items      = playerModel.loadoutData.Split(',');
                    int      towerCount = 0;
                    int      unitCount  = 0;

                    foreach(var itemID in items)
                    {
                        Sprite spr = GetSpriteByID(itemID);
                        if(spr == null) continue;

                        if(itemID.StartsWith("tower_") && towerCount < 3)
                        {
                            rootEntry.Q<VisualElement>($"Img_Tower_{towerCount}").style.backgroundImage = new StyleBackground(spr);
                            towerCount++;
                        }
                        else if(itemID.StartsWith("unit_") && unitCount < 3)
                        {
                            rootEntry.Q<VisualElement>($"Img_Unit_{unitCount}").style.backgroundImage = new StyleBackground(spr);
                            unitCount++;
                        }
                    }
                }

                targetList.Add(rootEntry);
            }

            UpdateButtonStates(isLocalPlayerReady);
        }

        private async void UpdateButtonStates(bool isLocalPlayerReady)
        {
            if(_realtime.clientID == 0) // Host
            {
                _btnReadyOrStart.text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Lobby, "StartGame");
                _btnReadyOrStart.SetEnabled(_lobbyManager.AreAllPlayersReady());
            }
            else // Client
            {
                string readyText  = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Lobby, "Ready");
                string cancelText = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.General, "Cancel");

                _btnReadyOrStart.text = isLocalPlayerReady ? cancelText : readyText;

                bool hasTeam = _lobbyManager.AllPlayers.Any(p => p.Key == _realtime.clientID && p.Value.teamID != (int)Team.Neutral);
                _btnReadyOrStart.SetEnabled(hasTeam);
            }
        }

        private Sprite GetSpriteByID(string id)
        {
            var tower = System.Array.Find(_contentRegistry.AllTowers, x => x.TowerID == id);
            if(tower != null) return tower.Icon;

            var unit = System.Array.Find(_contentRegistry.AllUnits, x => x.MinionID == id);
            if(unit != null) return unit.Icon;

            return null;
        }

        private void OnBackClicked() => ReturnToMainMenuAsync().Forget();

        private async UniTaskVoid ReturnToMainMenuAsync()
        {
            if(_realtime != null && _realtime.connected)
            {
                _realtime.Disconnect();
                await UniTask.WaitUntil(() => _realtime.disconnected);
            }
            _uiManager.GoBack();
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if(_lobbyManager != null) _lobbyManager.OnLobbyUpdated -= RefreshUI;
        }
    }
}
