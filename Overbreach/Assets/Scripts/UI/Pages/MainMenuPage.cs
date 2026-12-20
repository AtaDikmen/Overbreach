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

        private MenuStage _stage;
        private HeroPicker _picker;
        private Label _lblUsername;
        private Label _lblVersion;

        private Label       _lblLevel;
        private Label       _lblCoins;
        private ProgressBar _progressBarXp;

        private Button _btnConnect;
        private Button _btnLoadout;
        private Button _btnSettings;
        private Button _btnLogout;
        private Button _btnChangeLanguage;
        private Button _btnSuggestion;
        private Button _btnProfile;

        private Realtime _realtime;
        private string   _playFabDisplayName = "Username";
        public string DisplayName => _playFabDisplayName;
        public event Action<string> DisplayNameChanged;

        public event Action OnConnectButtonClicked;
        public event Action OnLoadoutButtonClicked;
        public event Action OnLobbyJoinRequested;
        public event Action OnSettingsButtonClicked;
        public event Action OnLogoutButtonClicked;
        public event Action OnSuggestionButtonClicked;
        public event Action OnProfileButtonClicked; // YENİ: Profil Eventi

        [Inject]
        public void Construct(Realtime realtime)
        {
            _realtime = realtime;
        }

        private void Awake()
        {
            var root = uiDocument.rootVisualElement;

            var rail = root.Q(className: "rail");
            root.Q("Root").RegisterCallback<GeometryChangedEvent>(evt =>
            {
                var size = evt.newRect.size;
                if(size.x <= 0 || size.y <= 0) return;
                float scale = Mathf.Min(size.x / 1200f, size.y / 700f);
                rail.style.scale = new Scale(new Vector3(scale, scale, 1));
                rail.style.height = size.y / scale;
            });

            _lblUsername = root.Q<Label>("Lbl_Username");
            _lblVersion  = root.Q<Label>("Lbl_Version");

            // YENİ: Referans Atamaları
            _lblLevel      = root.Q<Label>("Lbl_Level");
            _lblCoins      = root.Q<Label>("Lbl_Coins");
            _progressBarXp = root.Q<ProgressBar>("Bar_XP");

            _btnConnect        = root.Q<Button>("Btn_ConnectToRoom");
            _btnLoadout        = root.Q<Button>("Btn_Loadout");
            _btnSettings       = root.Q<Button>("Btn_Settings");
            _btnLogout         = root.Q<Button>("Btn_Logout");
            _btnChangeLanguage = root.Q<Button>("Btn_ChangeLanguage");
            _btnSuggestion     = root.Q<Button>("Btn_Suggestion");
            _btnProfile        = root.Q<Button>("Btn_Profile"); // YENİ

            if(_btnConnect != null) _btnConnect.clicked               += () => OnConnectButtonClicked?.Invoke();
            if(_btnLoadout != null) _btnLoadout.clicked               += () => OnLoadoutButtonClicked?.Invoke();
            if(_btnSettings != null) _btnSettings.clicked             += () => OnSettingsButtonClicked?.Invoke();
            if(_btnLogout != null) _btnLogout.clicked                 += () => OnLogoutButtonClicked?.Invoke();
            if(_btnSuggestion != null) _btnSuggestion.clicked         += () => OnSuggestionButtonClicked?.Invoke();
            if(_btnProfile != null) _btnProfile.clicked               += () => OnProfileButtonClicked?.Invoke(); // YENİ
            if(_btnChangeLanguage != null) _btnChangeLanguage.clicked += ToggleLanguage;

            if(_realtime != null) _realtime.didConnectToRoom += OnConnectedToRoom;

            if(_lblVersion != null) _lblVersion.text = $"v{Application.version}";

            base.Hide();
        }

        protected override void Start()
        {
            _stage = FindAnyObjectByType<MenuStage>();
            if (_stage) _picker = new HeroPicker(uiDocument.rootVisualElement.Q("Root"), _stage);
            base.Start();
        }

        protected override void OnDestroy()
        {
            _picker?.Dispose();
            base.OnDestroy();
            if(_realtime != null) _realtime.didConnectToRoom -= OnConnectedToRoom;
        }

        public override void Show()
        {
            base.Show();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible   = true;

            FetchPlayFabDisplayNameAsync().Forget();
        }

        // --- YENİ: Kullanıcı Verilerini (Level, XP, Coin) UI'a Basma ---
        public void UpdatePlayerHUD(int level, int xp, int coins)
        {
            if(_lblLevel != null) _lblLevel.text = $"Lv. {level}";
            if(_lblCoins != null) _lblCoins.text = $"{coins} NX";

            if(_progressBarXp != null)
            {
                int requiredXp = level * 1000;

                _progressBarXp.highValue = requiredXp;
                _progressBarXp.value = xp;
                _progressBarXp.title     = $"{xp} / {requiredXp}"; // Bar üstündeki yazı
            }
        }

        // --- Lokalization ---
        protected override async UniTask TranslateUIAsync()
        {

            if(_btnLoadout != null)
                _btnLoadout.text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Menu, "Loadout");
            _btnSettings.text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Menu, "Settings");
            _btnProfile.text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Menu, "Profile");
            _btnLogout.text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Menu, "Quit");
            _btnSuggestion.tooltip = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Menu, "Suggestion_Title");
            _btnChangeLanguage.text = LocalizationSettings.SelectedLocale.Identifier.Code.Split('-')[0].ToUpperInvariant();
            _btnConnect.text = _btnChangeLanguage.text == "TR" ? "OYNA" : "PLAY";
            if (_picker != null)
                for (int i = 0; i < _stage.Heroes.Count; i++)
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
                if (!this) return;
                if (!string.IsNullOrWhiteSpace(name)) _playFabDisplayName = name;
            }

            if(_lblUsername != null) _lblUsername.text = _playFabDisplayName;
            DisplayNameChanged?.Invoke(_playFabDisplayName);
        }

        public void ExecuteConnection(string roomID, bool isOffline)
        {
            if(string.IsNullOrEmpty(roomID)) return;

            PlayerPrefs.SetString("PlayerName", _playFabDisplayName);
            PlayerPrefs.Save();

            if(isOffline)
                _realtime.Connect(roomID, new Room.ConnectOptions { offlineMode = true });
            else
                _realtime.Connect(roomID);
        }

        private void OnConnectedToRoom(Realtime realtime) => OnLobbyJoinRequested?.Invoke();
    }
}
