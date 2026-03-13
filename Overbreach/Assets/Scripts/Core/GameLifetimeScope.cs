using AI;
using AI.Navigation;
using Core.Managers;
using Inputs;
using Interfaces;
using Normal.Realtime;
using UI;
using UnityEngine;
using UnityEngine.Serialization;
using VContainer;
using VContainer.Unity;
using VFX;

namespace Core
{
    public class GameLifetimeScope : LifetimeScope
    {
        [Header("System References")]
        [SerializeField] private GameManager gameManager;
        [SerializeField] private Realtime          realtime;
        [SerializeField] private VfxPoolManager    vfxPoolManager;
        [SerializeField] private NetworkVfxManager networkVfxManager;

        [Header("AI & Navigation")]
        [SerializeField] private WaypointManager waypointManager;
        [SerializeField] private MinionPool  minionPool;
        [SerializeField] private WaveManager waveManager;

        [Header("UI References")]
        [SerializeField] private UIManager uiManager;
        [SerializeField] private ClassSelectionUI classSelectionUI;

        protected override void Configure(IContainerBuilder builder)
        {
            // --- Core Services ---
            builder.Register<InputManager>(Lifetime.Singleton).As<IInputService>();

            // --- AI & Navigation ---
            builder.RegisterComponent(waypointManager).As<IWaypointService>();

            // --- Component Registrations ---
            builder.RegisterComponent(realtime);
            builder.RegisterComponent(gameManager);
            builder.RegisterComponent(vfxPoolManager);
            builder.RegisterComponent(networkVfxManager);
            builder.RegisterComponent(minionPool);
            builder.RegisterComponent(waveManager);

            // --- UI ---
            builder.RegisterComponent(uiManager).As<IUIService>().AsSelf();
            builder.RegisterBuildCallback(container => { container.Inject(classSelectionUI); });
        }
    }
}
