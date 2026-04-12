using System;
using Cysharp.Threading.Tasks;
using Enums;
using Normal.Realtime;
using PlayFab;
using PlayFab.ClientModels;
using PrimeTween;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;
using Cursor = UnityEngine.Cursor;

namespace UI.Pages
{
    public class MainMenuPage : UIPage
    {
        public override UIPageType PageType => UIPageType.MainMenu;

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
        private int      _currentLocaleIndex = 0;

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

            if(_lblVersion != null) _lblVersion.text = $"v({Application.version})";

            base.Hide();
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if(_realtime != null) _realtime.didConnectToRoom -= OnConnectedToRoom;
        }

        public override void Show()
        {
            base.Show();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible   = true;

            AnimateButtons();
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
                _progressBarXp.value     = xp;
                _progressBarXp.highValue = requiredXp;
                _progressBarXp.title     = $"{xp} / {requiredXp}"; // Bar üstündeki yazı
            }
        }

        // --- Lokalization ---
        protected override async UniTask TranslateUIAsync()
        {
            if(_btnConnect != null)
                _btnConnect.text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Menu, "ConnectToRoom");
            if(_btnLoadout != null)
                _btnLoadout.text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Menu, "Loadout");
        }

        private void ToggleLanguage()
        {
            _currentLocaleIndex = _currentLocaleIndex == 0 ? 1 : 0;
            LocalizationService.ChangeLanguageAsync(_currentLocaleIndex).Forget();
        }

        // --- PLAYFAB & NETWORK ---
        private async UniTaskVoid FetchPlayFabDisplayNameAsync()
        {
            if(PlayFabClientAPI.IsClientLoggedIn())
            {
                var tcs = new UniTaskCompletionSource<string>();
                PlayFabClientAPI.GetAccountInfo(new GetAccountInfoRequest(),
                    result => tcs.TrySetResult(result.AccountInfo.TitleInfo.DisplayName),
                    error => tcs.TrySetResult("UnknownPlayer"));

                _playFabDisplayName = await tcs.Task;
            }

            if(_lblUsername != null) _lblUsername.text = _playFabDisplayName;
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

        // --- ANİMASYON ---
        private void AnimateButtons()
        {
            if(_btnConnect != null)
            {
                _btnConnect.style.scale = new StyleScale(new Scale(Vector3.zero));
                Tween.Custom(Vector3.zero, Vector3.one, duration: 0.4f,
                    onValueChange: val => _btnConnect.style.scale = new StyleScale(new Scale(val)),
                    ease: Ease.OutBack);
            }
        }
    }
}
