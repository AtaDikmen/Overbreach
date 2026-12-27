using System.Collections.Generic;
using Core.Data;
using Core.Managers;
using Cysharp.Threading.Tasks;
using Enums;
using Models;
using Normal.Realtime;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

namespace UI.Pages
{
    public class LobbyPage : UIPage
    {
        public override UIPageType PageType => UIPageType.Lobby;

        [SerializeField] private VisualTreeAsset playerEntryTemplate;

        private          VisualElement               _root;
        private          ScrollView                  _blueTeamList,    _redTeamList;
        private          Button                      _btnReadyOrStart, _btnBack, _copy;
        private          IVisualElementScheduledItem _resetCopy;
        private readonly Dictionary<string, string>  _strings = new();
        private readonly List<int>                   _classes = new();
        private          int                         _classIndex, _deckIndex;
        private          bool                        _visible;

        private LobbyManager        _lobbyManager;
        private MatchManager        _matchManager;
        private Realtime            _realtime;
        private UIManager           _uiManager;
        private UserDataManager     _userDataManager;
        private GameContentRegistry _contentRegistry;

        private int        ClassID          => _classes.Count > 0 ? _classes[_classIndex] : -1;
        private List<Deck> Decks            => _userDataManager.LoadoutData?.Decks;
        private string     Text(string key) => _strings.TryGetValue(key, out var value) ? value : key;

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
            _root = uiDocument.rootVisualElement.Q("Root");
            var board = _root.Q("Board");
            _root.RegisterCallback<GeometryChangedEvent>(evt =>
            {
                var size = evt.newRect.size;
                if(size.x <= 0 || size.y <= 0) return;
                float scale = Mathf.Min(size.x / 1280f, size.y / 720f);
                board.style.scale = new Scale(new Vector3(scale, scale, 1));
            });

            _blueTeamList    = _root.Q<ScrollView>("List_BluePlayers");
            _redTeamList     = _root.Q<ScrollView>("List_RedPlayers");
            _btnReadyOrStart = _root.Q<Button>("Btn_ReadyOrStart");
            _btnBack         = _root.Q<Button>("Btn_Back");
            _copy            = _root.Q<Button>("Copy");
            _copy.clicked += () =>
            {
                GUIUtility.systemCopyBuffer = _root.Q<Label>("RoomName").text;
                _copy.text                  = Text("Copied");
                _resetCopy?.Pause();
                _resetCopy = _copy.schedule.Execute(() => _copy.text = Text("Copy")).StartingIn(1600);
            };
            _root.Q<Button>("Btn_JoinBlue").clicked += () => _lobbyManager.SetLocalTeam(Team.Blue);
            _root.Q<Button>("Btn_JoinRed").clicked  += () => _lobbyManager.SetLocalTeam(Team.Red);
            _btnBack.clicked                        += () => ReturnToMainMenuAsync().Forget();
            _btnReadyOrStart.clicked += () =>
            {
                if(_realtime.clientID != 0) _lobbyManager.ToggleLocalReady();
                else if(_lobbyManager.AreAllPlayersReady()) _matchManager.ChangeState(MatchState.Loading);
            };

            _root.Q<Button>("ClassPrev").clicked   += () => ChangeSelection(true, -1);
            _root.Q<Button>("ClassNext").clicked   += () => ChangeSelection(true, 1);
            _root.Q<Button>("LoadoutPrev").clicked += () => ChangeSelection(false, -1);
            _root.Q<Button>("LoadoutNext").clicked += () => ChangeSelection(false, 1);
            base.Hide();
        }

        protected override void Start()
        {
            base.Start();
            _lobbyManager.OnLobbyUpdated  += RefreshUI;
            _userDataManager.OnDataLoaded += OnDataLoaded;
        }

        protected override async UniTask TranslateUIAsync()
        {
            foreach(string key in new[]
                                  {
                                      "Title", "Leave", "Copy", "Copied", "YourTeam", "Join", "Empty",
                                      "PickTeam", "PickClass", "Review", "WaitLeader", "WaitPlayers", "CanStart",
                                      "CancelReady", "NoDeck", "DeckName", "Connecting", "Leader", "Ready", "Waiting", "StartGame"
                                  })
                _strings[key] = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Lobby, key);

            foreach(string key in new[] { "BlueTeam", "RedTeam", "Class" })
                _strings[key] = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.General, key);
            foreach(var hero in _contentRegistry.AllClasses)
                _strings[hero.NameKey] = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.General, hero.NameKey);
            foreach(string key in new[] { "RoomID", "Loadout" })
                _strings[key] = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Menu, key);

            ApplyLabels();
            if(_visible)
            {
                DrawSelection();
                RefreshUI();
            }
        }

        private void ApplyLabels()
        {
            foreach(string key in new[] { "Title", "RoomID", "BlueTeam", "RedTeam", "Class", "Loadout" })
                _root.Q<Label>(key).text = Text(key);
            _root.Q<Label>("BlueMessage").text = _root.Q<Label>("RedMessage").text = Text("Empty");
            _btnBack.text                      = Text("Leave");
            _copy.text                         = Text("Copy");
        }

        public override void Show()
        {
            base.Show();
            _visible = true;
            _btnBack.SetEnabled(true);
            _root.Q<Label>("RoomName").text = _realtime.room?.name ?? "";
            _blueTeamList.scrollOffset      = _redTeamList.scrollOffset = Vector2.zero;
            SetupSelection();
            RefreshUI();
        }

        public override void Hide()
        {
            _visible = false;
            base.Hide();
        }

        private void OnDataLoaded(PlayerProgress progress)
        {
            if(_visible) SetupSelection();
        }

        private void SetupSelection()
        {
            _classes.Clear();
            _classIndex = 0;
            _deckIndex  = 0;
            if(_userDataManager.IsDataLoaded)
            {
                for(int i = 0; i < _contentRegistry.AllClasses.Length; i++)
                    if(_userDataManager.IsItemUnlocked(_contentRegistry.AllClasses[i].ClassID))
                        _classes.Add(i);
                if(Decks?.Count > 0)
                    _deckIndex = Mathf.Clamp(_userDataManager.LoadoutData.ActiveDeckIndex, 0, Decks.Count - 1);
            }
            DrawSelection();
            SyncLocalSelection();
        }

        private void ChangeSelection(bool changeClass, int direction)
        {
            int count = changeClass ? _classes.Count : Decks?.Count ?? 0;
            if(count < 2) return;
            if(changeClass) _classIndex = (_classIndex + direction + count) % count;
            else _deckIndex             = (_deckIndex + direction + count) % count;
            DrawSelection();
            SyncLocalSelection();
        }

        private void DrawSelection()
        {
            var hero = ClassID >= 0 ? _contentRegistry.AllClasses[ClassID] : null;
            _root.Q("Portrait").style.backgroundImage = new StyleBackground(hero?.Icon);
            bool   tr           = Character.Combat.SkillReadout.Turkish;
            string passive      = hero ? (tr ? hero.Passive : hero.EnglishPassive) : null;
            var    passiveLabel = _root.Q<Label>("HeroPassive");
            passiveLabel.visible = !string.IsNullOrWhiteSpace(passive);
            passiveLabel.text    = (tr ? "<b>PASİF</b>   " : "<b>PASSIVE</b>   ") + passive;
            var  description = _root.Q<Label>("HeroDescription");
            bool bilingual   = hero && !string.IsNullOrWhiteSpace(hero.EnglishDescription);
            description.EnableInClassList("has-description", bilingual);
            description.text = bilingual
                ? (Character.Combat.SkillReadout.Turkish ? hero.Description : hero.EnglishDescription)
                : string.Empty;
            SetChoice("Class", hero != null ? Text(hero.NameKey) : "—", _classes.Count);
            int    count                             = Decks?.Count ?? 0;
            string name                              = count > 0 ? Decks[_deckIndex].DeckName : Text("NoDeck");
            if(string.IsNullOrWhiteSpace(name)) name = $"{Text("DeckName")} {_deckIndex + 1}";
            SetChoice("Loadout", name, count);
        }

        private void SetChoice(string key, string value, int count)
        {
            _root.Q<Label>(key + "Value").text = value;
            var visibility                                                                  = count > 1 ? Visibility.Visible : Visibility.Hidden;
            _root.Q(key + "Prev").style.visibility = _root.Q(key + "Next").style.visibility = visibility;
        }

        private void SyncLocalSelection()
        {
            if(!_userDataManager.IsDataLoaded || Decks == null || Decks.Count == 0) return;
            var deck  = Decks[_deckIndex];
            var items = new List<string>(deck.SelectedTowers);
            items.AddRange(deck.SelectedUnits);
            _lobbyManager.UpdateLocalSelection(ClassID, string.Join(",", items));
        }

        private void RefreshUI()
        {
            if(!_visible) return;
            DrawRoster(_lobbyManager.AllPlayers, _realtime.clientID, _lobbyManager.AreAllPlayersReady());
        }

        private void DrawRoster(IEnumerable<KeyValuePair<uint, LobbyPlayerModel>> players, int localID, bool canStart)
        {
            var blueOffset = _blueTeamList.scrollOffset;
            var redOffset  = _redTeamList.scrollOffset;
            _blueTeamList.Clear();
            _redTeamList.Clear();
            LobbyPlayerModel local = null;
            if(players != null)
            {
                foreach(var pair in players)
                {
                    var  player    = pair.Value;
                    bool mine      = pair.Key == localID;
                    if(mine) local = player;
                    var team       = (Team)player.teamID;
                    if(team == Team.Neutral) continue;
                    var list = team == Team.Blue ? _blueTeamList : _redTeamList;
                    list.Add(CreateRow(player, mine, pair.Key == 0));
                }
            }

            _blueTeamList.scrollOffset = blueOffset;
            _redTeamList.scrollOffset  = redOffset;
            Team myTeam = local != null ? (Team)local.teamID : Team.Neutral;
            if(_uiManager.Stage && players != null)
            {
                var party = new List<string>();
                foreach(var pair in players)
                {
                    int id = pair.Value.classID;
                    if(pair.Key != localID && (myTeam == Team.Neutral || (Team)pair.Value.teamID != myTeam)) continue;
                    if(id >= 0 && id < _contentRegistry.AllClasses.Length)
                        party.Add(_contentRegistry.AllClasses[id].NameKey);
                }
                if(party.Count == 0 && ClassID >= 0) party.Add(_contentRegistry.AllClasses[ClassID].NameKey);
                _uiManager.Stage.SetParty(party);
            }
            DrawTeam("Blue", _blueTeamList, myTeam == Team.Blue, local != null);
            DrawTeam("Red", _redTeamList, myTeam == Team.Red, local != null);

            bool host     = localID == 0;
            bool ready    = !host && local != null && local.isReady;
            bool hasTeam  = myTeam != Team.Neutral;
            bool hasClass = local != null && local.classID >= 0;
            _btnReadyOrStart.text = Text(host ? "StartGame" : ready ? "CancelReady" : "Ready");
            _btnReadyOrStart.EnableInClassList("cancel", ready);
            _btnReadyOrStart.SetEnabled(hasTeam && (host ? canStart : hasClass || ready));
            string hint = local == null ? "Connecting" :
                !hasTeam                ? "PickTeam" :
                !hasClass               ? "PickClass" :
                host                    ? (canStart ? "CanStart" : "WaitPlayers") :
                ready                   ? "WaitLeader" : "Review";
            _root.Q<Label>("Hint").text = Text(hint);
        }

        private void DrawTeam(string key, ScrollView list, bool current, bool connected)
        {
            int count = list.contentContainer.childCount;
            _root.Q<Label>(key + "Count").text   = count.ToString();
            list.style.display                   = count == 0 ? DisplayStyle.None : DisplayStyle.Flex;
            _root.Q(key + "Empty").style.display = count == 0 ? DisplayStyle.Flex : DisplayStyle.None;
            var join = _root.Q<Button>("Btn_Join" + key);
            join.text = Text(current ? "YourTeam" : "Join");
            join.EnableInClassList("current", current);
            join.SetEnabled(!current && connected);
        }

        private VisualElement CreateRow(LobbyPlayerModel player, bool mine, bool leader)
        {
            var row = playerEntryTemplate.Instantiate().Q("PlayerRow");
            row.EnableInClassList("local", mine);
            var nickname = row.Q<Label>("Lbl_PlayerName");
            nickname.text                   = player.playerName;
            nickname.tooltip                = player.playerName;
            row.Q<Label>("Lbl_Status").text = Text(leader ? "Leader" : player.isReady ? "Ready" : "Waiting");
            var status = row.Q(className: "status");
            status.EnableInClassList("leader", leader);
            status.EnableInClassList("ready", !leader && player.isReady);

            if(player.classID >= 0 && player.classID < _contentRegistry.AllClasses.Length)
            {
                var hero = _contentRegistry.AllClasses[player.classID];
                row.Q("Img_ClassIcon").style.backgroundImage = new StyleBackground(hero.Icon);
                row.Q<Label>("Role").text                    = Text(hero.NameKey);
            }
            if(!string.IsNullOrEmpty(player.loadoutData))
            {
                int towers = 0, units = 0;
                foreach(string id in player.loadoutData.Split(','))
                {
                    var tower = System.Array.Find(_contentRegistry.AllTowers, t => t.TowerID == id);
                    if(tower != null && towers < 3)
                        row.Q($"Img_Tower_{towers++}").style.backgroundImage = new StyleBackground(tower.Icon);
                    var unit = System.Array.Find(_contentRegistry.AllUnits, u => u.MinionID == id);
                    if(unit != null && units < 3)
                        row.Q($"Img_Unit_{units++}").style.backgroundImage = new StyleBackground(unit.Icon);
                }
            }
            return row;
        }

        private async UniTaskVoid ReturnToMainMenuAsync()
        {
            _btnBack.SetEnabled(false);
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
            if(_lobbyManager != null) _lobbyManager.OnLobbyUpdated     -= RefreshUI;
            if(_userDataManager != null) _userDataManager.OnDataLoaded -= OnDataLoaded;
        }
    }
}
