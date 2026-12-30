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
        private          VisualElement               _blueTeamList,    _redTeamList;
        private          Button                      _btnReadyOrStart, _btnBack, _copy;
        private          IVisualElementScheduledItem _resetCopy;
        private readonly Dictionary<string, string>  _strings = new();
        private readonly List<int>                   _classes = new();
        private          int                         _classIndex, _deckIndex;
        private          bool                        _visible,    _leaving, _needsSync;
        private          int                         _hoveredSeat = -1;
        private          VisualElement               _marker;
        private static   bool                        Tr => Character.Combat.SkillReadout.Turkish;
        public event System.Action<string>           Rejected;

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
            MenuLayout.Fit(uiDocument.rootVisualElement, "Board", 1280, 720);
            _root.Q("GoldPlate").generateVisualContent += MenuLayout.DrawPlate;
            _root.Q("Curtain").generateVisualContent   += DrawCurtain;
            _marker                                    =  _root.Q("SeatMarker");
            _blueTeamList                              =  _root.Q("List_BluePlayers");
            _redTeamList                               =  _root.Q("List_RedPlayers");
            var info = _root.Q("ClassInfo");
            _root.Q<Button>("Info").clicked += () =>
            {
                bool show = !info.ClassListContains("open");
                info.EnableInClassList("open", show);
                _root.Q<Button>("Info").text = show ? "×" : "i";
            };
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

        private static void DrawCurtain(MeshGenerationContext ctx)
        {
            var   rect = ctx.visualElement.contentRect;
            float w    = rect.width, h = rect.height, scale = Mathf.Min(w / 1280, h / 720);
            float x    = w / 2,      y = h / 2;
            Color32 Ink(byte a) => new Color32(5, 13, 25, a);
            MenuLayout.Strip(ctx, 0, 0, w, y - 290 * scale, Ink(255), Ink(248), true);
            MenuLayout.Strip(ctx, 0, y - 290 * scale, w, y - 150 * scale, Ink(248), Ink(0), true);
            MenuLayout.Strip(ctx, 0, 0, x - 350 * scale, h, Ink(251), Ink(222), false);
            MenuLayout.Strip(ctx, x - 350 * scale, 0, x - 245 * scale, h, Ink(222), Ink(0), false);
            MenuLayout.Strip(ctx, x + 245 * scale, 0, x + 350 * scale, h, Ink(0), Ink(222), false);
            MenuLayout.Strip(ctx, x + 350 * scale, 0, w, h, Ink(222), Ink(251), false);
            MenuLayout.Strip(ctx, 0, y + 86 * scale, w, y + 200 * scale, Ink(0), Ink(248), true);
            MenuLayout.Strip(ctx, 0, y + 200 * scale, w, h, Ink(248), Ink(255), true);
        }

        protected override void Start()
        {
            base.Start();
            _lobbyManager.OnLobbyUpdated  += RefreshUI;
            _lobbyManager.RoomFull        += OnRoomFull;
            _lobbyManager.LeaderLeft      += OnLeaderLeft;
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
            _root.Q("Info").tooltip = Tr ? "Sınıf bilgisi" : "Class details";
            _btnBack.text           = Text("Leave");
            _copy.text              = Text("Copy");
        }

        public override void Show()
        {
            base.Show();
            _visible = true;
            _btnBack.SetEnabled(true);
            _root.Q<Label>("RoomName").text = _realtime.room?.name ?? "";
            _leaving                        = false;
            _needsSync                      = false;
            _root.Q("ClassInfo").RemoveFromClassList("open");
            _root.Q<Button>("Info").text = "i";
            _root.Q("Board").SetEnabled(true);
            _root.Q<Label>("RoomName").tooltip = _root.Q<Label>("RoomName").text;
            ApplyLabels();
            SetupSelection();
            RefreshUI();
        }

        public override void Hide()
        {
            _visible = false;
            _resetCopy?.Pause();
            base.Hide();
        }

        private void OnDataLoaded(PlayerProgress progress)
        {
            if(_visible) SetupSelection();
        }

        private void SetupSelection()
        {
            _classes.Clear();
            var portraits = _root.Q("Heroes");
            portraits.Clear();
            _classIndex = 0;
            _deckIndex  = 0;
            if(_userDataManager.IsDataLoaded)
            {
                var stage = _uiManager.Stage;
                for(int i = 0; i < _contentRegistry.AllClasses.Length; i++)
                {
                    int index = i;
                    var hero  = _contentRegistry.AllClasses[i];
                    _classes.Add(i);
                    if(stage && stage.Heroes[stage.Index].key == hero.NameKey) _classIndex = i;
                    var pick                                                               = new Button(() => ChangeSelection(true, index - _classIndex));
                    pick.AddToClassList("pick");
                    pick.style.backgroundImage = new StyleBackground(hero.Icon);
                    portraits.Add(pick);
                }
                if(Decks?.Count > 0)
                    _deckIndex = Mathf.Clamp(_userDataManager.LoadoutData.ActiveDeckIndex, 0, Decks.Count - 1);
            }
            if(!_lobbyManager.CanPick(ClassID))
                _classIndex = Mathf.Max(0, _classes.FindIndex(_lobbyManager.CanPick));
            DrawSelection();
            SyncLocalSelection();
        }

        private void ChangeSelection(bool changeClass, int direction)
        {
            int count = changeClass ? _classes.Count : Decks?.Count ?? 0;
            if(count < 2) return;
            if(changeClass)
            {
                int next = (_classIndex + direction + count) % count;
                for(int i = 0; i < count && !_lobbyManager.CanPick(_classes[next]); i++)
                    next = (next + (direction < 0 ? -1 : 1) + count) % count;
                if(!_lobbyManager.CanPick(_classes[next])) return;
                _classIndex = next;
            }
            else _deckIndex = (_deckIndex + direction + count) % count;
            DrawSelection();
            SyncLocalSelection();
        }

        private void DrawSelection()
        {
            var hero      = ClassID >= 0 ? _contentRegistry.AllClasses[ClassID] : null;
            var portraits = _root.Q("Heroes");
            for(int i = 0; i < portraits.childCount; i++)
            {
                portraits[i].EnableInClassList("chosen", i == _classIndex);
                bool available = _lobbyManager.CanPick(_classes[i]);
                portraits[i].SetEnabled(available);
                portraits[i].tooltip = available ? Text(_contentRegistry.AllClasses[_classes[i]].NameKey)
                    : Tr                         ? "Takımında seçildi" : "Taken by teammate";
            }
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
            var items = _root.Q("Items");
            items.Clear();
            var deck = count > 0 ? Decks[_deckIndex] : null;
            for(int i = 0; i < 6; i++)
            {
                bool towers = i < 3;
                var  ids    = towers ? deck?.SelectedTowers : deck?.SelectedUnits;
                var  slot   = new VisualElement();
                slot.AddToClassList("deck-item");
                slot.EnableInClassList("unit", !towers);
                if(ids != null && ids.Count > i % 3)
                {
                    var id = ids[i % 3];
                    var icon = towers ? System.Array.Find(_contentRegistry.AllTowers, t => t.TowerID == id)?.Icon
                        : System.Array.Find(_contentRegistry.AllUnits, u => u.MinionID == id)?.Icon;
                    slot.style.backgroundImage = new StyleBackground(icon);
                }
                items.Add(slot);
            }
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
            _needsSync = !_lobbyManager.UpdateLocalSelection(ClassID, string.Join(",", items));
        }

        private void RefreshUI()
        {
            if(!_visible || _leaving) return;
            if(_classes.Count > 0 && !_lobbyManager.CanPick(ClassID))
                _classIndex = Mathf.Max(0, _classes.FindIndex(_lobbyManager.CanPick));
            if(_needsSync)
            {
                _needsSync = false;
                SyncLocalSelection();
            }
            DrawRoster(_lobbyManager.AllPlayers, _realtime.clientID, _lobbyManager.AreAllPlayersReady());
        }

        private void DrawRoster(IEnumerable<KeyValuePair<uint, LobbyPlayerModel>> players, int localID, bool canStart)
        {
            _hoveredSeat          = -1;
            _marker.style.display = DisplayStyle.None;
            _blueTeamList.Clear();
            _redTeamList.Clear();
            var              blue   = new List<string>();
            var              red    = new List<string>();
            LobbyPlayerModel local  = null;
            var              roster = new Dictionary<uint, LobbyPlayerModel>();
            if(players != null)
                foreach(var pair in players)
                    roster[pair.Key] = pair.Value;
            var seats = LobbyManager.Seats(roster);
            for(int i = 0; i < seats.Length; i++)
            {
                int  seat  = i;
                bool left  = seat < LobbyManager.TeamCapacity;
                var  list  = left ? _blueTeamList : _redTeamList;
                var  group = left ? blue : red;
                if(!seats[i].HasValue)
                {
                    if(localID == 0)
                    {
                        var add = new Button(() => _lobbyManager.SetBot(seat, true))
                                  { text = Tr ? "+ Bot ekle" : "+ Add bot" };
                        add.AddToClassList("vacant");
                        list.Add(add);
                    }
                    else
                    {
                        var empty = new Label(Text("Empty"));
                        empty.AddToClassList("vacant");
                        list.Add(empty);
                    }
                    continue;
                }
                uint key       = seats[i].Value;
                var  player    = roster[key];
                bool mine      = key == localID;
                if(mine) local = player;
                var row = LobbyManager.IsBot(key)
                    ? CreateBotRow(player, key, seat, localID == 0)
                    : CreateRow(player, mine, key == 0);
                int previewSeat = group.Count + (left ? 0 : LobbyManager.TeamCapacity);
                row.RegisterCallback<PointerEnterEvent>(_ =>
                {
                    _hoveredSeat                      = previewSeat;
                    _marker.Q<Label>("SeatName").text = player.playerName;
                });
                row.RegisterCallback<PointerLeaveEvent>(_ =>
                {
                    if(_hoveredSeat != previewSeat) return;
                    _hoveredSeat          = -1;
                    _marker.style.display = DisplayStyle.None;
                });
                list.Add(row);
                int id = player.classID;
                group.Add(id >= 0 && id < _contentRegistry.AllClasses.Length ? _contentRegistry.AllClasses[id].NameKey : null);
            }
            Team myTeam = local != null ? (Team)local.teamID : Team.Neutral;
            if(local != null && _classes.Count > 0)
            {
                int selected                  = _classes.IndexOf(local.classID);
                if(selected >= 0) _classIndex = selected;
                DrawSelection();
            }
            _uiManager.Stage?.SetParty(blue, red);
            DrawTeam("Blue", blue.Count, myTeam == Team.Blue, local != null);
            DrawTeam("Red", red.Count, myTeam == Team.Red, local != null);

            bool host     = localID == 0;
            bool ready    = !host && local != null && local.isReady;
            bool hasTeam  = myTeam != Team.Neutral;
            bool hasClass = local != null && _lobbyManager.CanPick(local.classID);
            _root.Q<Label>("ReadyText").text = Text(host ? "StartGame" : ready ? "CancelReady" : "Ready");
            _btnReadyOrStart.EnableInClassList("cancel", ready);
            _btnReadyOrStart.SetEnabled(hasTeam && hasClass && (!host || canStart));
            string hint = local == null ? "Connecting" :
                !hasTeam                ? "PickTeam" :
                !hasClass               ? "PickClass" :
                host                    ? (canStart ? "CanStart" : "WaitPlayers") :
                ready                   ? "WaitLeader" : "Review";
            _root.Q<Label>("Hint").text = Text(hint);
        }

        private void LateUpdate()
        {
            if(!_visible || _hoveredSeat < 0) return;
            var stage = _uiManager.Stage;
            if(!stage || !stage.TryGetSeatPosition(_hoveredSeat, out var point) || _root.Q("ClassInfo").ClassListContains("open"))
            {
                _marker.style.display = DisplayStyle.None;
                return;
            }
            var screen = _root.worldBound;
            var pos    = _marker.parent.WorldToLocal(new Vector2(screen.x + screen.width * point.x, screen.y + screen.height * (1 - point.y)));
            _marker.style.left    = pos.x;
            _marker.style.top     = pos.y;
            _marker.style.display = DisplayStyle.Flex;
        }

        private void DrawTeam(string key, int count, bool current, bool connected)
        {
            bool full = count >= LobbyManager.TeamCapacity;
            _root.Q<Label>(key + "Count").text    = $"{count} / {LobbyManager.TeamCapacity}";
            _root.Q<Label>(key + "Strength").text = count.ToString();
            var join = _root.Q<Button>("Btn_Join" + key);
            join.text = current ? Text("YourTeam") : full ? (Tr ? "Takım dolu" : "Team full") : Text("Join");
            join.EnableInClassList("current", current);
            join.SetEnabled(!current && connected && !full);
        }

        private VisualElement CreateBotRow(LobbyPlayerModel player, uint key, int seat, bool host)
        {
            var row = new VisualElement();
            row.AddToClassList("seat");
            var hero = _contentRegistry.AllClasses[player.classID];
            string personality = AI.BotProfile.ForSeat((int)(key - LobbyManager.FirstBotId)) switch
                                 {
                                     AI.BotProfile.Style.Aggressive => Tr ? "Agresif" : "Aggressive",
                                     AI.BotProfile.Style.Cautious   => Tr ? "Temkinli" : "Cautious",
                                     AI.BotProfile.Style.Supportive => Tr ? "Destekleyici" : "Supportive",
                                     _                              => Tr ? "Fırsatçı" : "Opportunist"
                                 };
            var icon = new VisualElement { tooltip = player.playerName + " · " + personality };
            icon.AddToClassList("face");
            icon.style.backgroundImage = new StyleBackground(hero.Icon);
            row.Add(icon);
            var info = new VisualElement();
            info.AddToClassList("identity");
            row.Add(info);
            string difficulty = player.botDifficulty switch
                                {
                                    0 => Tr ? "Kolay" : "Easy",
                                    2 => Tr ? "Zor" : "Hard",
                                    _ => "Normal"
                                };
            if(!host)
            {
                info.Add(new Label(player.playerName + " · " + Text(hero.NameKey)));
                info.Add(new Label(difficulty + " · " + personality));
                return row;
            }
            var role = new Button(() => _lobbyManager.CycleBot(key, true))
                       { text = Text(hero.NameKey), tooltip = Tr ? "Sınıf değiştir" : "Change class" };
            var level = new Button(() => _lobbyManager.CycleBot(key, false))
                        { text = difficulty, tooltip = Tr ? "Zorluk değiştir" : "Change difficulty" };
            role.AddToClassList("bot-choice");
            level.AddToClassList("bot-choice");
            info.Add(role);
            info.Add(level);
            var remove = new Button(() => _lobbyManager.SetBot(seat, false))
                         { text = Tr ? "Botu kaldır" : "Remove bot" };
            remove.AddToClassList("remove-bot");
            var controls   = new VisualElement();
            var styleLabel = new Label(personality);
            styleLabel.AddToClassList("bot-style");
            controls.Add(styleLabel);
            controls.Add(remove);
            row.Add(controls);
            return row;
        }

        private VisualElement CreateRow(LobbyPlayerModel player, bool mine, bool leader)
        {
            var row = playerEntryTemplate.Instantiate().Q("PlayerRow");
            row.EnableInClassList("local", mine);
            var nickname = row.Q<Label>("Lbl_PlayerName");
            nickname.text                   = player.playerName;
            nickname.tooltip                = player.playerName;
            row.Q<Label>("Lbl_Status").text = Text(leader ? "Leader" : player.isReady ? "Ready" : "Waiting");
            var status = row.Q("Lbl_Status");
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

        private void OnRoomFull() => ReturnToMainMenuAsync(Tr ? "Oda dolu. Başka bir oda kimliği dene." : "Room full. Try another room ID.").Forget();

        private void OnLeaderLeft()
        {
            if(_visible) ReturnToMainMenuAsync(Tr ? "Lider lobiden ayrıldı." : "The leader left the lobby.").Forget();
        }

        private async UniTaskVoid ReturnToMainMenuAsync(string notice = null)
        {
            // Defer room events until all connection listeners have run and the roster update has finished.
            if(notice != null) await UniTask.NextFrame();
            if(!this || !_visible || _leaving) return;
            _leaving = true;
            _root.Q("Board").SetEnabled(false);
            if(_realtime != null && _realtime.connected)
            {
                _realtime.Disconnect();
                await UniTask.WaitUntil(() => _realtime.disconnected);
            }
            if(!this) return;
            _uiManager.GoBack();
            if(notice != null) Rejected?.Invoke(notice);
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if(_lobbyManager != null) _lobbyManager.RoomFull           -= OnRoomFull;
            if(_lobbyManager != null) _lobbyManager.LeaderLeft         -= OnLeaderLeft;
            if(_lobbyManager != null) _lobbyManager.OnLobbyUpdated     -= RefreshUI;
            if(_userDataManager != null) _userDataManager.OnDataLoaded -= OnDataLoaded;
        }
    }
}
