using AI;
using AI.Navigation;
using Core.Managers;
using Core.Systems;
using Inputs;
using Interfaces;
using Normal.Realtime;
using UI;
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
        [SerializeField] private Realtime              realtime;
        [SerializeField] private EconomyManager        economyManager;
        [SerializeField] private GameplayActionManager gameplayActionManager;
        [SerializeField] private VfxPoolManager        vfxPoolManager;
        [SerializeField] private NetworkVfxManager     networkVfxManager;

        [Header("AI & Navigation")]
        [SerializeField] private WaypointManager waypointManager;
        [SerializeField] private MinionPool  minionPool;
        [SerializeField] private WaveManager waveManager;

        [Header("UI References")]
        [SerializeField] private UIManager uiManager;

        protected override void Configure(IContainerBuilder builder)
        {
            // Önceki sahneden gelen (Persistent) Network yöneticilerini bul
            realtime = FindAnyObjectByType<Realtime>();
            var lobbyManager = FindAnyObjectByType<LobbyManager>();
            var matchManager = FindAnyObjectByType<MatchManager>();

            // Bulunan bu yöneticileri VContainer'a kaydet ki GameManager bunlara erişebilsin
            if(realtime != null) builder.RegisterComponent(realtime);
            if(lobbyManager != null) builder.RegisterComponent(lobbyManager);
            if(matchManager != null) builder.RegisterComponent(matchManager);

            // --- Core Services ---
            builder.Register<InputManager>(Lifetime.Singleton).As<IInputService>();

            // --- AI & Navigation ---
            builder.RegisterComponent(waypointManager).As<IWaypointService>();

            // --- Component Registrations ---
            builder.RegisterComponent(gameManager);
            builder.RegisterComponent(economyManager);
            builder.RegisterComponent(gameplayActionManager);
            builder.RegisterComponent(vfxPoolManager);
            builder.RegisterComponent(networkVfxManager);
            builder.RegisterComponent(minionPool);
            builder.RegisterComponent(waveManager);

            // --- UI ---
            builder.RegisterComponent(uiManager).As<IUIService>().AsSelf();
        }
    }
}
