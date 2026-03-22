using System;
using Enums;
using Normal.Realtime;
using PrimeTween;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;
using Cursor = UnityEngine.Cursor;
using Random = UnityEngine.Random;

namespace UI.Pages
{
    public class MainMenuPage : UIPage
    {
        public override UIPageType PageType => UIPageType.MainMenu;

        private VisualElement _pageContainer;
        private TextField     _playerNameInput;
        private TextField     _roomNameInput;
        private Toggle        _offlineModeToggle;
        private Button        _connectButton;
        private Button        _settingsButton;
        private Button        _quitButton;

        private Realtime _realtime;

        public event Action OnLobbyJoinRequested;
        public event Action OnSettingsButtonClicked;
        public event Action OnQuitButtonClicked;

        [Inject]
        public void Construct(Realtime realtime)
        {
            _realtime = realtime;
        }

        private void Awake()
        {
            var root = uiDocument.rootVisualElement;

            _pageContainer     = root.Q<VisualElement>("Root");
            _playerNameInput   = root.Q<TextField>("PlayerNameInput");
            _roomNameInput     = root.Q<TextField>("RoomNameInput");
            _offlineModeToggle = root.Q<Toggle>("OfflineModeToggle");
            _connectButton     = root.Q<Button>("Btn_Connect");
            _settingsButton    = root.Q<Button>("Btn_Settings"); // YENİ
            _quitButton        = root.Q<Button>("Btn_Quit");

            if(_connectButton != null) _connectButton.clicked   += ConnectToRoom;
            if(_settingsButton != null) _settingsButton.clicked += OnSettingsClicked; // YENİ
            if(_quitButton != null) _quitButton.clicked         += OnQuitClicked;

            if(_playerNameInput != null)
                _playerNameInput.value = PlayerPrefs.GetString("PlayerName", "Player_" + Random.Range(100, 999));

            if(_realtime != null)
                _realtime.didConnectToRoom += OnConnectedToRoom;

            base.Hide();
        }

        private void OnDestroy()
        {
            if(_connectButton != null) _connectButton.clicked   -= ConnectToRoom;
            if(_settingsButton != null) _settingsButton.clicked -= OnSettingsClicked; // YENİ
            if(_quitButton != null) _quitButton.clicked         -= OnQuitClicked;

            if(_realtime != null)
                _realtime.didConnectToRoom -= OnConnectedToRoom;
        }

        private void ConnectToRoom()
        {
            if(string.IsNullOrEmpty(_playerNameInput.value) || string.IsNullOrEmpty(_roomNameInput.value)) return;

            PlayerPrefs.SetString("PlayerName", _playerNameInput.value);
            PlayerPrefs.Save();

            if(_offlineModeToggle != null && _offlineModeToggle.value)
                _realtime.Connect(_roomNameInput.value, new Room.ConnectOptions { offlineMode = true });
            else
                _realtime.Connect(_roomNameInput.value);
        }

        private void OnSettingsClicked() => OnSettingsButtonClicked?.Invoke();

        private void OnQuitClicked() => OnQuitButtonClicked?.Invoke();

        private void OnConnectedToRoom(Realtime realtime) => OnLobbyJoinRequested?.Invoke();

        public override void Show()
        {
            base.Show();

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible   = true;

            if(_connectButton == null || _quitButton == null) return;

            _connectButton.style.scale = new StyleScale(new Scale(Vector3.zero));
            if(_settingsButton != null) _settingsButton.style.scale = new StyleScale(new Scale(Vector3.zero));
            _quitButton.style.scale = new StyleScale(new Scale(Vector3.zero));

            Tween.Custom(Vector3.zero, Vector3.one, duration: 0.4f,
                onValueChange: val => _connectButton.style.scale = new StyleScale(new Scale(val)),
                ease: Ease.OutBack);

            if(_settingsButton != null)
            {
                Tween.Custom(Vector3.zero, Vector3.one, duration: 0.4f,
                    onValueChange: val => _settingsButton.style.scale = new StyleScale(new Scale(val)),
                    ease: Ease.OutBack,
                    startDelay: 0.075f); // Arada açılsın diye hafif gecikme eklendi
            }

            Tween.Custom(Vector3.zero, Vector3.one, duration: 0.4f,
                onValueChange: val => _quitButton.style.scale = new StyleScale(new Scale(val)),
                ease: Ease.OutBack,
                startDelay: 0.15f);
        }
    }
}
