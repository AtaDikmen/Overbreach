using System;
using Cysharp.Threading.Tasks;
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
        private UIManager               _uiManager;
        private MainMenuPage            _mainMenuPage;
        private PlayFabAuthService      _authService;
        private PlayFabTitleDataService _titleDataService;

        [Inject]
        public void Construct(UIManager uiManager, MainMenuPage mainMenuPage, PlayFabAuthService authService, PlayFabTitleDataService titleDataService)
        {
            _uiManager        = uiManager;
            _mainMenuPage     = mainMenuPage;
            _authService      = authService;
            _titleDataService = titleDataService;
        }

        private void Start()
        {
            _uiManager.OpenPage(UIPageType.MainMenu);

            _mainMenuPage.OnConnectButtonClicked  += OpenConnectModal;
            _mainMenuPage.OnLobbyJoinRequested    += GoToLobby;
            _mainMenuPage.OnSettingsButtonClicked += GoToSettings;
            _mainMenuPage.OnLogoutButtonClicked   += HandleLogoutSequence;

            CheckVersionRequirementsAsync().Forget();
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

        private async UniTaskVoid CheckVersionRequirementsAsync()
        {
            var result = await _titleDataService.GetVersionDataAsync();

            if(result.isSuccess && !string.IsNullOrEmpty(result.minRequiredVersion))
            {
                if(Version.TryParse(Application.version, out var currentVersion) && Version.TryParse(result.minRequiredVersion, out var requiredVersion))
                {
                    if(currentVersion < requiredVersion)
                    {
                        Debug.LogWarning($"<color=orange>[VersionCheck]</color> Sürüm Eski! Mevcut: {currentVersion}, İstenen: {requiredVersion}");
                        BlockMainMenuForUpdate(result.updateUrl, requiredVersion.ToString());
                    }
                }
            }
        }

        private async void BlockMainMenuForUpdate(string updateUrl, string requiredVersionStr)
        {
            var versionModal = _uiManager.GetModal<VersionCheckModal>(UIModalType.VersionCheck);

            if(versionModal != null)
            {
                string message = $"Oyunun yeni bir sürümü mevcut!\nLütfen oyunu güncelleyin.\n\nMevcut Sürüm: {Application.version}\nGerekli Sürüm: {requiredVersionStr}";

                // Oyuncu bir aksiyon alana kadar asenkron bekle
                var selectedAction = await versionModal.ShowAsync(message);

                if(selectedAction == VersionCheckAction.Update)
                {
                    // Linki tarayıcıda aç
                    if(!string.IsNullOrEmpty(updateUrl))
                        Application.OpenURL(updateUrl);

                    // Güncelleme linkine tıklandıktan sonra oyun hala açık olduğu için modalı YENİDEN göster ki arka plana geçemesin
                    BlockMainMenuForUpdate(updateUrl, requiredVersionStr);
                }
                else if(selectedAction == VersionCheckAction.Quit)
                {
                    Debug.Log("<color=red>[MainMenuManager]</color> Eski sürüm nedeniyle oyundan çıkılıyor...");
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying = false;
#else
                    Application.Quit();
#endif
                }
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
