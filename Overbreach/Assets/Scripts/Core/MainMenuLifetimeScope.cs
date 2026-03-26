using Audio;
using Core.Managers;
using Normal.Realtime;
using Services.Localization;
using Services.PlayFab;
using UI;
using UI.Modals;
using UI.Pages;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Core
{
    public class MainMenuLifetimeScope : LifetimeScope
    {
        [Header("UI Component References")]
        [SerializeField] private UIManager uiManager;
        [SerializeField] private MainMenuManager mainMenuManager;
        [SerializeField] private MainMenuPage    mainMenuPage;
        [SerializeField] private LobbyPage       lobbyPage;
        [SerializeField] private SettingsPage    settingsPage;

        [Header("Modal References")]
        [SerializeField] private ConfirmModal confirmModal;
        [SerializeField] private ConnectModal      connectModal;
        [SerializeField] private QuitModal         quitModal;
        [SerializeField] private VersionCheckModal versionCheckModal;

        protected override void Configure(IContainerBuilder builder)
        {
            // --- Services ---
            builder.Register<PlayFabAuthService>(Lifetime.Singleton);
            builder.Register<PlayFabTitleDataService>(Lifetime.Singleton);
            builder.Register<UnityLocalizationService>(Lifetime.Singleton).As<ILocalizationService>();

            var realtime     = GetPersistentInstance<Realtime>();
            var lobbyManager = GetPersistentInstance<LobbyManager>();
            var matchManager = GetPersistentInstance<MatchManager>();
            var audioPool    = GetPersistentInstance<AudioPoolManager>();

            // --- Network Component'leri ---
            builder.RegisterComponent(realtime);
            builder.RegisterComponent(lobbyManager);
            builder.RegisterComponent(matchManager);
            builder.RegisterComponent(audioPool);

            // --- UI Component'leri ---
            builder.RegisterComponent(uiManager);
            builder.RegisterComponent(mainMenuManager);
            builder.RegisterComponent(mainMenuPage);
            builder.RegisterComponent(lobbyPage);
            builder.RegisterComponent(settingsPage);

            // --- Modal Component'leri ---
            builder.RegisterComponent(confirmModal);
            builder.RegisterComponent(connectModal);
            builder.RegisterComponent(quitModal);
            builder.RegisterComponent(versionCheckModal);
        }

        /// <summary>
        /// Sahnede silinecek olan klonları es geçip, DontDestroyOnLoad içindeki asıl kalıcı objeyi bulur.
        /// </summary>
        private T GetPersistentInstance<T>() where T : MonoBehaviour
        {
            var instances = FindObjectsByType<T>(FindObjectsSortMode.None);

            foreach(var instance in instances)
            {
                if(instance.gameObject.scene.name == "DontDestroyOnLoad" || instance.gameObject.scene.buildIndex == -1)
                    return instance;
            }

            return instances.Length > 0 ? instances[0] : null;
        }
    }
}
