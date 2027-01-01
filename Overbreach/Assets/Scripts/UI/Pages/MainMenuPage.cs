using System;
using Core.Managers;
using Cysharp.Threading.Tasks;
using Enums;
using Normal.Realtime;
using PlayFab;
using PlayFab.ClientModels;
using UnityEngine.Localization.Settings;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;
using Cursor = UnityEngine.Cursor;

namespace UI.Pages
{
    public class MainMenuPage : UIPage
    {
        public override UIPageType PageType => UIPageType.MainMenu;

        private MenuStage  _stage;
        private HeroPicker _picker;
        private Label      _lblUsername;

        private Button _btnConnect, _rejoin;
        private Label  _rejoinNotice;
        private bool   _returnAttempt;
        private Button _btnLoadout;
        private Button _btnSettings;
        private Button _btnLogout;
        private Button _btnChangeLanguage;
        private Button _btnSuggestion;
        private Button _btnProfile;
        private Button _btnGuide;

        private Realtime                   _realtime;
        private bool                       _connecting;
        private Core.Managers.LobbyManager _lobby;
        private float                      _started;

        private void Update()
        {
            if(!_connecting || Time.unscaledTime - _started < 20f) return;
            OnDisconnected(_realtime);
            _realtime.Disconnect();
        }
        public event Action<string> ConnectionFailed;
        private string              _playFabDisplayName = "Username";
        public  string              DisplayName => _playFabDisplayName;
        public event Action<string> DisplayNameChanged;

        public event Action OnConnectButtonClicked;
        public event Action OnLoadoutButtonClicked;
        public event Action OnLobbyJoinRequested;
        public event Action OnSettingsButtonClicked;
        public event Action OnLogoutButtonClicked;
        public event Action OnSuggestionButtonClicked;
        public event Action OnGuideButtonClicked;
        public event Action OnProfileButtonClicked; // YENİ: Profil Eventi

        [Inject]
        public void Construct(Realtime realtime, Core.Managers.LobbyManager lobby)
        {
            _realtime = realtime;
            _lobby    = lobby;
        }

        private void Awake()
        {
            var root = uiDocument.rootVisualElement;

            _lblUsername = root.Q<Label>("Lbl_Username");

            // YENİ: Referans Atamaları

            _rejoin            =  root.Q<Button>("Btn_Rejoin");
            _rejoinNotice      =  root.Q<Label>("RejoinNotice");
            _rejoin.clicked    += () => ExecuteConnection(ReturnTicket.Room, false, true);
            _btnConnect        =  root.Q<Button>("Btn_ConnectToRoom");
            _btnLoadout        =  root.Q<Button>("Btn_Loadout");
            _btnSettings       =  root.Q<Button>("Btn_Settings");
            _btnLogout         =  root.Q<Button>("Btn_Logout");
            _btnChangeLanguage =  root.Q<Button>("Btn_ChangeLanguage");
            _btnSuggestion     =  root.Q<Button>("Btn_Suggestion");
            _btnGuide          =  root.Q<Button>("Btn_Guide");
            _btnGuide.clicked  += () => OnGuideButtonClicked?.Invoke();
            _btnProfile        =  root.Q<Button>("Btn_Profile"); // YENİ

            _btnConnect.clicked += () =>
            {
                if(!_connecting) OnConnectButtonClicked?.Invoke();
                else
                {
                    _returnAttempt = _lobby.ReturnOnly = false;
                    SetConnecting(false);
                    _realtime.Disconnect();
                }
            };
            if(_btnLoadout != null) _btnLoadout.clicked               += () => OnLoadoutButtonClicked?.Invoke();
            if(_btnSettings != null) _btnSettings.clicked             += () => OnSettingsButtonClicked?.Invoke();
            if(_btnLogout != null) _btnLogout.clicked                 += () => OnLogoutButtonClicked?.Invoke();
            if(_btnSuggestion != null) _btnSuggestion.clicked         += () => OnSuggestionButtonClicked?.Invoke();
            if(_btnProfile != null) _btnProfile.clicked               += () => OnProfileButtonClicked?.Invoke(); // YENİ
            if(_btnChangeLanguage != null) _btnChangeLanguage.clicked += ToggleLanguage;

            if(_realtime != null)
            {
                _realtime.didConnectToRoom      += OnConnectedToRoom;
                _realtime.didDisconnectFromRoom += OnDisconnected;
            }

            base.Hide();
        }

        protected override void Start()
        {
            _stage = FindAnyObjectByType<MenuStage>();
            if(_stage) _picker = new HeroPicker(uiDocument.rootVisualElement.Q("Root"), _stage);
            base.Start();
        }

        protected override void OnDestroy()
        {
            _picker?.Dispose();
            base.OnDestroy();
            if(_realtime != null)
            {
                _realtime.didConnectToRoom      -= OnConnectedToRoom;
                _realtime.didDisconnectFromRoom -= OnDisconnected;
            }
        }

        public override void Show()
        {
            base.Show();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible   = true;

            RefreshRejoin();
            FetchPlayFabDisplayNameAsync().Forget();
        }

        // --- Lokalization ---
        protected override async UniTask TranslateUIAsync()
        {

            if(_btnLoadout != null)
                _btnLoadout.text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Menu, "Loadout");
            _btnSettings.text       = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Menu, "Settings");
            _btnGuide.text          = Character.Combat.SkillReadout.Turkish ? "Rehber" : "Field Guide";
            _btnProfile.text        = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Menu, "Profile");
            _btnLogout.text         = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Menu, "Quit");
            _btnSuggestion.tooltip  = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Menu, "Suggestion_Title");
            _btnChangeLanguage.text = LocalizationSettings.SelectedLocale.Identifier.Code.Split('-')[0].ToUpperInvariant();
            bool turkish = _btnChangeLanguage.text == "TR";
            RefreshRejoin();
            if(!_connecting) _btnConnect.Q<Label>("PlayText").text = turkish ? "OYNA" : "PLAY";
            _btnSuggestion.text = turkish ? "Geri bildirim" : "Feedback";
            if(_picker != null)
                for(int i = 0; i < _stage.Heroes.Count; i++)
                    _picker.SetName(i, await LocalizationService.GetLocalizedStringAsync(LocalizationTable.General, _stage.Heroes[i].key));
        }

        private void ToggleLanguage()
        {
            var locales = LocalizationSettings.AvailableLocales.Locales;
            if(locales.Count < 2) return;
            int next = (locales.IndexOf(LocalizationSettings.SelectedLocale) + 1) % locales.Count;
            LocalizationService.ChangeLanguageAsync(next).Forget();
        }

        // --- PLAYFAB & NETWORK ---
        private async UniTaskVoid FetchPlayFabDisplayNameAsync()
        {
            if(PlayFabClientAPI.IsClientLoggedIn())
            {
                var tcs = new UniTaskCompletionSource<string>();
                PlayFabClientAPI.GetAccountInfo(new GetAccountInfoRequest(),
                    result => tcs.TrySetResult(result.AccountInfo?.TitleInfo?.DisplayName),
                    error => tcs.TrySetResult("UnknownPlayer"));

                string name = await tcs.Task;
                if(!this) return;
                if(!string.IsNullOrWhiteSpace(name)) _playFabDisplayName = name;
            }

            if(_lblUsername != null) _lblUsername.text = _playFabDisplayName;
            DisplayNameChanged?.Invoke(_playFabDisplayName);
        }

        private void RefreshRejoin()
        {
            _rejoin.style.display = ReturnTicket.Available ? DisplayStyle.Flex : DisplayStyle.None;
            _rejoin.text          = Character.Combat.SkillReadout.Turkish ? "Maça Geri Dön" : "Return to Match";
            _rejoin.SetEnabled(!_connecting);
        }

        internal void ReturnFailed()
        {
            _returnAttempt = _lobby.ReturnOnly = false;
            bool tr                            = Character.Combat.SkillReadout.Turkish;
            _rejoinNotice.text = ReturnTicket.Available
                ? (tr ? "Bağlanılamadı. Tekrar deneyebilirsin." : "Connection failed. Try again.")
                : (tr ? "Maç artık açık değil." : "This match is no longer available.");
            _rejoinNotice.style.display = DisplayStyle.Flex;
            RefreshRejoin();
        }

        public void ExecuteConnection(string roomID, bool isOffline, bool resumeOnly = false)
        {
            if(_connecting || _realtime.connected || string.IsNullOrWhiteSpace(roomID)) return;
            if(resumeOnly && (!ReturnTicket.Available || roomID != ReturnTicket.Room)) return;
            _returnAttempt              = _lobby.ReturnOnly = resumeOnly;
            _rejoinNotice.style.display = DisplayStyle.None;
            SetConnecting(true);

            PlayerPrefs.SetString("PlayerName", _playFabDisplayName);
            PlayerPrefs.Save();

            try
            {
                if(isOffline) _realtime.Connect(roomID, new Room.ConnectOptions { offlineMode = true });
                else _realtime.Connect(roomID);
            }
            catch(Exception error)
            {
                Debug.LogWarning(error.Message);
                OnDisconnected(_realtime);
            }
        }

        private void SetConnecting(bool connecting)
        {
            _connecting = connecting;
            RefreshRejoin();
            if(connecting) _started = Time.unscaledTime;
            foreach(var button in new[] { _btnGuide, _btnLoadout, _btnLogout, _btnProfile, _btnSettings, _btnChangeLanguage, _btnSuggestion })
                button.SetEnabled(!connecting);
            bool tr = Character.Combat.SkillReadout.Turkish;
            _btnConnect.Q<Label>("PlayText").text = connecting ? (tr ? "Bağlanıyor… ×" : "Connecting… ×") : (tr ? "OYNA" : "PLAY");
        }

        private void OnConnectedToRoom(Realtime realtime)
        {
            SetConnecting(false);
            if(_returnAttempt || _lobby.ActiveMatch)
            {
                RejectLateJoin().Forget();
                return;
            }
            OnLobbyJoinRequested?.Invoke();
        }

        private async UniTaskVoid RejectLateJoin()
        {
            await UniTask.NextFrame(cancellationToken: destroyCancellationToken);
            if(_lobby.Returning) return;
            if(_returnAttempt)
            {
                ReturnFailed();
                if(_realtime.connected) _realtime.Disconnect();
                return;
            }
            if(!_realtime.connected) return;
            _realtime.Disconnect();
            ConnectionFailed?.Invoke(Character.Combat.SkillReadout.Turkish
                ? "Bu maç başlamış. Yalnızca mevcut oyuncular geri dönebilir."
                : "Match in progress. Only returning players can join.");
        }

        private void OnDisconnected(Realtime realtime)
        {
            if(!_connecting) return;
            SetConnecting(false);
            if(_returnAttempt)
            {
                ReturnFailed();
                return;
            }
            ConnectionFailed?.Invoke(Character.Combat.SkillReadout.Turkish
                ? "Bağlantı kurulamadı. Tekrar dene." : "Could not connect. Please try again.");
        }
    }
}
