using Enums;
using UI.Modals;
using UI.Pages;
using UnityEngine;
using UnityEngine.SceneManagement;
using VContainer;
using Services.PlayFab;

namespace UI
{
    public class MainMenuManager : MonoBehaviour
    {
        private UIManager          _uiManager;
        private MainMenuPage       _mainMenuPage;
        private PlayFabAuthService _authService;

        [Inject]
        public void Construct(UIManager uiManager, MainMenuPage mainMenuPage, PlayFabAuthService authService)
        {
            _uiManager    = uiManager;
            _mainMenuPage = mainMenuPage;
            _authService  = authService;
        }

        private void Start()
        {
            _uiManager.OpenPage(UIPageType.MainMenu);

            _mainMenuPage.OnConnectButtonClicked  += OpenConnectModal;
            _mainMenuPage.OnLobbyJoinRequested    += GoToLobby;
            _mainMenuPage.OnSettingsButtonClicked += GoToSettings;
            _mainMenuPage.OnLogoutButtonClicked   += HandleLogoutSequence;
        }

        private void OnDestroy()
        {
            if(_mainMenuPage != null)
            {
                _mainMenuPage.OnConnectButtonClicked  -= OpenConnectModal;
                _mainMenuPage.OnLobbyJoinRequested    -= GoToLobby;
                _mainMenuPage.OnSettingsButtonClicked -= GoToSettings;
                _mainMenuPage.OnLogoutButtonClicked   -= HandleLogoutSequence;
            }
        }

        private async void OpenConnectModal()
        {
            var connectModal = _uiManager.GetModal<ConnectModal>(UIModalType.ConnectRoom);

            if(connectModal != null)
            {
                var result = await connectModal.ShowAsync();

                if(result.isConfirmed && !string.IsNullOrEmpty(result.roomId))
                    _mainMenuPage.ExecuteConnection(result.roomId, result.isOffline);
            }
        }

        private void GoToLobby()
        {
            _uiManager.OpenPage(UIPageType.Lobby);
        }

        private void GoToSettings()
        {
            _uiManager.OpenPage(UIPageType.Settings);
        }

        private async void HandleLogoutSequence()
        {
            var quitModal = _uiManager.GetModal<QuitModal>(UIModalType.Quit);

            if(quitModal != null)
            {
                QuitAction selectedAction = await quitModal.ShowAsync();

                switch(selectedAction)
                {
                    case QuitAction.QuitGame:
                        Debug.Log("<color=red>[MainMenuManager]</color> Oyundan çıkılıyor...");
#if UNITY_EDITOR
                        UnityEditor.EditorApplication.isPlaying = false;
#else
                        Application.Quit();
#endif
                        break;

                    case QuitAction.QuitAccount:
                        Debug.Log("<color=yellow>[MainMenuManager]</color> Hesaptan çıkılıyor...");
                        _authService.Logout();
                        SceneManager.LoadSceneAsync("Login");
                        break;

                    case QuitAction.Cancel:
                        break;
                }
            }
        }
    }
}
