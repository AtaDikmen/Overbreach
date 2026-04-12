using Audio;
using Core.Data;
using Core.Managers;
using Normal.Realtime;
using Services.Localization;
using Services.PlayFab;
using UI;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Core
{
    public class MainMenuLifetimeScope : LifetimeScope
    {
        [Header("System References")]
        [SerializeField] private UIManager uiManager;
        [SerializeField] private MainMenuManager mainMenuManager;
        
        [Header("Data References")]
        [SerializeField] private GameContentRegistry gameContentRegistry;

        protected override void Configure(IContainerBuilder builder)
        {
            // --- Services ---
            builder.Register<PlayFabAuthService>(Lifetime.Singleton);
            builder.Register<PlayFabTitleDataService>(Lifetime.Singleton);
            builder.Register<UnityLocalizationService>(Lifetime.Singleton).As<ILocalizationService>();
            builder.Register<PlayFabFeedbackService>(Lifetime.Singleton);
            builder.Register<PlayFabUserDataService>(Lifetime.Singleton);
            
            builder.RegisterInstance(gameContentRegistry);

            var realtime        = GetPersistentInstance<Realtime>();
            var lobbyManager    = GetPersistentInstance<LobbyManager>();
            var matchManager    = GetPersistentInstance<MatchManager>();
            var audioPool       = GetPersistentInstance<AudioPoolManager>();
            var userDataManager = GetPersistentInstance<UserDataManager>();

            // --- Component ---
            builder.RegisterComponent(realtime);
            builder.RegisterComponent(lobbyManager);
            builder.RegisterComponent(matchManager);
            builder.RegisterComponent(audioPool);
            builder.RegisterComponent(userDataManager);

            // Sahne Yöneticisi
            builder.RegisterComponent(mainMenuManager);

            // AUTO-INJECTION
            builder.RegisterComponent(uiManager);

            builder.RegisterBuildCallback(resolver =>
            {
                foreach(var page in uiManager.RegisteredPages)
                    if(page != null)
                        resolver.Inject(page);

                foreach(var modal in uiManager.RegisteredModals)
                    if(modal != null)
                        resolver.Inject(modal);

                foreach(var popUp in uiManager.RegisteredPopUps)
                    if(popUp != null)
                        resolver.Inject(popUp);
            });
        }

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
