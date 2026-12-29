using System;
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
        private Label      _lblVersion;


        private Button _btnConnect;
        private Button _btnLoadout;
        private Button _btnSettings;
        private Button _btnLogout;
        private Button _btnChangeLanguage;
        private Button _btnSuggestion;
        private Button _btnProfile;
        private Button _btnGuide;

        private Realtime            _realtime;
        private bool                _connecting;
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
        public void Construct(Realtime realtime)
        {
            _realtime = realtime;
        }

        private void Awake()
        {
            var root = uiDocument.rootVisualElement;

            var rail = root.Q(className: "sunset-nav");
            root.Q("SunsetShade").generateVisualContent += DrawShade;
            root.Q("GoldPlate").generateVisualContent   += MenuLayout.DrawPlate;
            root.Q("Root").RegisterCallback<GeometryChangedEvent>(evt =>
            {
                var size = evt.newRect.size;
                if(size.x <= 0 || size.y <= 0) return;
                float scale = Mathf.Min(size.x / 1280f, size.y / 720f);
                rail.style.scale  = new Scale(new Vector3(scale, scale, 1));
                rail.style.height = size.y / scale;
            });

            _lblUsername = root.Q<Label>("Lbl_Username");
            _lblVersion  = root.Q<Label>("Lbl_Version");

            // YENİ: Referans Atamaları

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

            if(_lblVersion != null) _lblVersion.text = $"v{Application.version}";

            base.Hide();
        }

        // Vertex tints keep the live camera visible without a full-screen texture.
        private static void DrawShade(MeshGenerationContext context)
        {
            var   rect = context.visualElement.contentRect;
            float w    = rect.width, h = rect.height;
            Color32 Ink(byte alpha) => new Color32(7, 14, 26, alpha);
            MenuLayout.Strip(context, 0, 0, w * .20f, h, Ink(254), Ink(232), false);
            MenuLayout.Strip(context, w * .20f, 0, w * .51f, h, Ink(232), Ink(0), false);
            MenuLayout.Strip(context, w * .86f, 0, w, h, Ink(0), Ink(132), false);
            MenuLayout.Strip(context, 0, h * .57f, w, h * .86f, Ink(0), Ink(179), true);
            MenuLayout.Strip(context, 0, h * .86f, w, h, Ink(179), Ink(252), true);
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
            _btnConnect.Q<Label>("PlayText").text = turkish ? "OYNA" : "PLAY";
            _btnSuggestion.text                   = turkish ? "Geri bildirim" : "Feedback";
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

        public void ExecuteConnection(string roomID, bool isOffline)
        {
            if(_connecting || string.IsNullOrWhiteSpace(roomID)) return;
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
            foreach(var button in new[] { _btnGuide, _btnLoadout, _btnLogout, _btnProfile, _btnSettings, _btnChangeLanguage, _btnSuggestion })
                button.SetEnabled(!connecting);
            bool tr = Character.Combat.SkillReadout.Turkish;
            _btnConnect.Q<Label>("PlayText").text = connecting ? (tr ? "Bağlanıyor… ×" : "Connecting… ×") : (tr ? "OYNA" : "PLAY");
        }

        private void OnConnectedToRoom(Realtime realtime)
        {
            SetConnecting(false);
            OnLobbyJoinRequested?.Invoke();
        }

        private void OnDisconnected(Realtime realtime)
        {
            if(!_connecting) return;
            SetConnecting(false);
            ConnectionFailed?.Invoke(Character.Combat.SkillReadout.Turkish
                ? "Bağlantı kurulamadı. Tekrar dene." : "Could not connect. Please try again.");
        }
    }
}
