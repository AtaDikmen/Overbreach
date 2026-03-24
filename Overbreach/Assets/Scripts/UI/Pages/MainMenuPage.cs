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

        private VisualElement _pageContainer;

        // --- Profil Alanı ---
        private Label         _lblUsername;
        private VisualElement _imgClassIcon;

        // --- Ana Butonlar ---
        private Button _btnConnect;
        private Button _btnSettings;
        private Button _btnLogout;

        private Realtime _realtime;
        private string   _playFabDisplayName = "Username";

        public event Action OnConnectButtonClicked;
        public event Action OnLobbyJoinRequested;
        public event Action OnSettingsButtonClicked;
        public event Action OnLogoutButtonClicked;

        [Inject]
        public void Construct(Realtime realtime)
        {
            _realtime = realtime;
        }

        private void Awake()
        {
            var root = uiDocument.rootVisualElement;
            _pageContainer = root.Q<VisualElement>("Root");

            // Profil Elemanları
            _lblUsername  = root.Q<Label>("Txt_Username");
            _imgClassIcon = root.Q<VisualElement>("Img_ClassIcon");

            // Ana Butonlar
            _btnConnect  = root.Q<Button>("Btn_ConnectToRoom");
            _btnSettings = root.Q<Button>("Btn_Settings");
            _btnLogout   = root.Q<Button>("Btn_Logout");

            // Event Atamaları
            if(_btnConnect != null) _btnConnect.clicked   += () => OnConnectButtonClicked?.Invoke();
            if(_btnSettings != null) _btnSettings.clicked += () => OnSettingsButtonClicked?.Invoke();
            if(_btnLogout != null) _btnLogout.clicked     += () => OnLogoutButtonClicked?.Invoke();

            if(_realtime != null) _realtime.didConnectToRoom += OnConnectedToRoom;

            base.Hide();
        }

        private void OnDestroy()
        {
            if(_realtime != null) _realtime.didConnectToRoom -= OnConnectedToRoom;
        }

        public override void Show()
        {
            base.Show();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible   = true;

            AnimateButtons();
            FetchPlayFabDisplayNameAsync().Forget(); // PlayFab'den ismi çek
        }

        // --- PLAYFAB & NETWORK ---
        private async UniTaskVoid FetchPlayFabDisplayNameAsync()
        {
            if(PlayFabClientAPI.IsClientLoggedIn())
            {
                var tcs = new UniTaskCompletionSource<string>();
                PlayFabClientAPI.GetAccountInfo(new GetAccountInfoRequest(),
                    result => tcs.TrySetResult(result.AccountInfo.TitleInfo.DisplayName),
                    error => tcs.TrySetResult("Bilinmeyen_Oyuncu"));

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
