using Core.Managers;
using Cysharp.Threading.Tasks;
using Enums;
using Normal.Realtime;
using PrimeTween;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

namespace UI.Pages
{
    public class LobbyPage : UIPage
    {
        public override UIPageType PageType => UIPageType.Lobby;

        [Header("Prefabs (UXML Templates)")]
        [SerializeField] private VisualTreeAsset playerEntryTemplate;

        private VisualElement _pageContainer;
        private VisualElement _blueTeamList;
        private VisualElement _redTeamList;
        private VisualElement _neutralList;
        private Button        _startGameBtn;
        private Button        _readyBtn;
        private Button        _btnBack;

        private LobbyManager _lobbyManager;
        private MatchManager _matchManager;
        private Realtime     _realtime;
        private UIManager    _uiManager;

        [Inject]
        public void Construct(LobbyManager lobbyManager, MatchManager matchManager, Realtime realtime, UIManager uiManager)
        {
            _lobbyManager = lobbyManager;
            _matchManager = matchManager;
            _realtime     = realtime;
            _uiManager    = uiManager;
        }

        private void Awake()
        {
            var root = uiDocument.rootVisualElement;

            _pageContainer = root.Q<VisualElement>("Root");
            _blueTeamList  = root.Q<VisualElement>("Con_BluePlayerList");
            _redTeamList   = root.Q<VisualElement>("Con_RedPlayerList");
            _neutralList   = root.Q<VisualElement>("Con_NeutralPlayerList");
            _startGameBtn  = root.Q<Button>("Btn_StartGame");
            _readyBtn      = root.Q<Button>("Btn_ToggleReady");
            _btnBack       = root.Q<Button>("Btn_Back");

            root.Q<Button>("Btn_SelectBlue")?.RegisterCallback<ClickEvent>(ev => SelectBlueTeam());
            root.Q<Button>("Btn_SelectRed")?.RegisterCallback<ClickEvent>(ev => SelectRedTeam());
            root.Q<Button>("Btn_SelectWarrior")?.RegisterCallback<ClickEvent>(ev => SelectWarrior());
            root.Q<Button>("Btn_SelectArcher")?.RegisterCallback<ClickEvent>(ev => SelectArcher());
            root.Q<Button>("Btn_SelectMage")?.RegisterCallback<ClickEvent>(ev => SelectMage());

            if(_startGameBtn != null) _startGameBtn.clicked += StartGame;
            if(_readyBtn != null) _readyBtn.clicked         += ToggleReady;
            if(_btnBack != null) _btnBack.clicked           += OnBackClicked;

            base.Hide();
        }

        private void OnEnable()
        {
            if(_lobbyManager != null) _lobbyManager.OnLobbyUpdated += RefreshUI;
        }

        private void OnDisable()
        {
            if(_lobbyManager != null) _lobbyManager.OnLobbyUpdated -= RefreshUI;
            if(_startGameBtn != null) _startGameBtn.clicked        -= StartGame;
            if(_readyBtn != null) _readyBtn.clicked                -= ToggleReady;
        }

        private void RefreshUI()
        {
            if(_blueTeamList == null) return;

            _blueTeamList.Clear();
            _redTeamList.Clear();
            _neutralList.Clear();

            if(_lobbyManager.AllPlayers == null) return;

            foreach(var kvp in _lobbyManager.AllPlayers)
            {
                var           playerModel = kvp.Value;
                VisualElement targetList  = GetListForTeam((Team)playerModel.teamID);

                TemplateContainer templateContainer = playerEntryTemplate.Instantiate();
                VisualElement     entryObj          = templateContainer.Q<VisualElement>("Con_PlayerEntry");

                targetList.Add(entryObj); // Önce listeye ekle, sonra animasyon ver.

                entryObj.style.scale = new StyleScale(new Scale(Vector3.zero));

                Tween.Custom(Vector3.zero, Vector3.one, duration: 0.3f,
                    onValueChange: val => entryObj.style.scale = new StyleScale(new Scale(val)),
                    ease: Ease.OutBack);

                Label         txtName  = entryObj.Q<Label>("Txt_PlayerName");
                Label         txtClass = entryObj.Q<Label>("Txt_Class");
                VisualElement imgReady = entryObj.Q<VisualElement>("Img_ReadyIndicator");

                if(txtName != null) txtName.text   = playerModel.playerName;
                if(txtClass != null) txtClass.text = "Class: " + playerModel.classID;

                if(imgReady != null)
                    imgReady.style.unityBackgroundImageTintColor = playerModel.isReady ? new StyleColor(Color.green) : new StyleColor(Color.red);
            }

            if(_realtime.clientID == 0)
            {
                _startGameBtn.style.display = DisplayStyle.Flex;
                _startGameBtn.SetEnabled(_lobbyManager.AreAllPlayersReady());
                _readyBtn.style.display = DisplayStyle.None;
            }
            else
            {
                _readyBtn.style.display     = DisplayStyle.Flex;
                _startGameBtn.style.display = DisplayStyle.None;
            }
        }

        private VisualElement GetListForTeam(Team team)
        {
            return team switch
                   {
                       Team.Blue => _blueTeamList,
                       Team.Red  => _redTeamList,
                       _         => _neutralList
                   };
        }

        private void SelectBlueTeam() => _lobbyManager.SetLocalTeam(Team.Blue);
        private void SelectRedTeam()  => _lobbyManager.SetLocalTeam(Team.Red);
        private void SelectWarrior()  => _lobbyManager.SetLocalClass(0);
        private void SelectArcher()   => _lobbyManager.SetLocalClass(1);
        private void SelectMage()     => _lobbyManager.SetLocalClass(2);
        private void ToggleReady()    => _lobbyManager.ToggleLocalReady();

        private void StartGame()
        {
            if(_realtime.clientID == 0 && _lobbyManager.AreAllPlayersReady())
            {
                _matchManager.ChangeState(MatchState.Loading);
            }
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

        // --- UIPage OVERRIDE METOTLARI ---
        public override void Show()
        {
            base.Show(); // Parent UI objesini açar
            RefreshUI();
        }
    }
}
