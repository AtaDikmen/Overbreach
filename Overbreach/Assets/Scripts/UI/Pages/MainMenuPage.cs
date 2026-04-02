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

        private Button _btnConnect;
        private Button _btnSettings;
        private Button _btnLogout;
        private Button _btnChangeLanguage;
        private Button _btnSuggestion; 

        private Realtime _realtime;
        private string   _playFabDisplayName = "Username";
        private int      _currentLocaleIndex = 0;

        public event Action OnConnectButtonClicked;
        public event Action OnLobbyJoinRequested;
        public event Action OnSettingsButtonClicked;
        public event Action OnLogoutButtonClicked;
        public event Action OnSuggestionButtonClicked; 

        [Inject]
        public void Construct(Realtime realtime)
        {
            _realtime = realtime;
        }

        private void Awake()
        {
            var root = uiDocument.rootVisualElement;

            _lblUsername = root.Q<Label>("Txt_Username");
            _lblVersion  = root.Q<Label>("Lbl_Version");

            _btnConnect        = root.Q<Button>("Btn_ConnectToRoom");
            _btnSettings       = root.Q<Button>("Btn_Settings");
            _btnLogout         = root.Q<Button>("Btn_Logout");
            _btnChangeLanguage = root.Q<Button>("Btn_ChangeLanguage");
            _btnSuggestion     = root.Q<Button>("Btn_Suggestion"); 

            if(_btnConnect != null) _btnConnect.clicked               += () => OnConnectButtonClicked?.Invoke();
            if(_btnSettings != null) _btnSettings.clicked             += () => OnSettingsButtonClicked?.Invoke();
            if(_btnLogout != null) _btnLogout.clicked                 += () => OnLogoutButtonClicked?.Invoke();
            if(_btnSuggestion != null) _btnSuggestion.clicked         += () => OnSuggestionButtonClicked?.Invoke();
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

        // --- Lokalization ---
        protected override async UniTask TranslateUIAsync()
        {
            if(_btnConnect != null)
                _btnConnect.text = await LocalizationService.GetLocalizedStringAsync(LocalizationTable.Menu, "ConnectToRoom");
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
