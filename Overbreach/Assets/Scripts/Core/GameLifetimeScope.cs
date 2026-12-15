using AI;
using AI.Navigation;
using Audio;
using Core.Data;
using Core.Managers;
using Core.Systems;
using Inputs;
using Interfaces;
using Normal.Realtime;
using Services.Localization;
using Services.PlayFab;
using UI;
using UI.Controllers;
using UnityEngine;
using VContainer;
using VContainer.Unity;
using VFX;

namespace Core
{
    public class GameLifetimeScope : LifetimeScope
    {
        [Header("System References")]
        [SerializeField] private GameManager gameManager;
        [SerializeField] private EconomyManager             economyManager;
        [SerializeField] private GameplayActionManager      gameplayActionManager;
        [SerializeField] private VfxPoolManager             vfxPoolManager;
        [SerializeField] private NetworkVfxManager          networkVfxManager;
        [SerializeField] private NetworkAudioManager        networkAudioManager;
        [SerializeField] private NarratorManager            narratorManager;
        [SerializeField] private NetworkNotificationManager notificationManager;
        [SerializeField] private GameplayRewardSystem       gameplayRewardManager;
        [SerializeField] private MatchStatisticManager      matchStatisticManager;

        [Header("AI & Navigation")]
        [SerializeField] private WaypointManager waypointManager;
        [SerializeField] private MinionPool  minionPool;
        [SerializeField] private WaveManager waveManager;

        [Header("UI Component References")]
        [SerializeField] private UIManager uiManager;

        [Header("Database References")]
        [SerializeField] private GameContentRegistry gameContentRegistry;
        [SerializeField] private TowerDB  towerDB;
        [SerializeField] private MinionDB minionDB;

        protected override void Configure(IContainerBuilder builder)
        {
            // Önceki sahneden gelen (Persistent) Network yöneticilerini bul
            var realtime        = FindAnyObjectByType<Realtime>();
            var lobbyManager    = FindAnyObjectByType<LobbyManager>();
            var matchManager    = FindAnyObjectByType<MatchManager>();
            var audioPool       = FindAnyObjectByType<AudioPoolManager>();
            var userDataManager = FindAnyObjectByType<UserDataManager>();

            // Bulunan bu yöneticileri VContainer'a kaydet ki GameManager bunlara erişebilsin
            builder.RegisterComponent(realtime);
            builder.RegisterComponent(lobbyManager);
            builder.RegisterComponent(matchManager);
            builder.RegisterComponent(audioPool);
            builder.RegisterComponent(userDataManager);

            // --- Services ---
            builder.Register<InputManager>(Lifetime.Singleton).As<IInputService>();
            builder.Register<PlayFabAuthService>(Lifetime.Singleton);
            builder.Register<PlayFabTitleDataService>(Lifetime.Singleton);
            builder.Register<UnityLocalizationService>(Lifetime.Singleton).As<ILocalizationService>();
            builder.Register<PlayFabUserDataService>(Lifetime.Singleton);

            // --- AI & Navigation ---
            builder.RegisterComponent(waypointManager).As<IWaypointService>();

            // --- Component Registrations ---
            builder.RegisterComponent(gameManager);
            builder.RegisterComponent(economyManager);
            builder.RegisterComponent(gameplayActionManager);
            builder.RegisterComponent(vfxPoolManager);
            builder.RegisterComponent(networkVfxManager);
            builder.RegisterComponent(networkAudioManager);
            builder.RegisterComponent(minionPool);
            builder.RegisterComponent(waveManager);
            builder.RegisterComponentInHierarchy<Boss.GuardianArena>();
            builder.RegisterComponent(narratorManager);
            builder.RegisterComponent(notificationManager);
            builder.RegisterComponent(gameplayRewardManager);
            builder.RegisterComponent(matchStatisticManager);

            builder.RegisterEntryPoint<GameSceneSettingsController>();

            // --- Database ---
            builder.RegisterInstance(gameContentRegistry);
            builder.RegisterInstance(towerDB);
            builder.RegisterInstance(minionDB);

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
    }
}
