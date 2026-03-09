using Core.Managers;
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
        [SerializeField] private Realtime          realtime;
        [SerializeField] private VfxPoolManager    vfxPoolManager;
        [SerializeField] private NetworkVfxManager networkVfxManager;

        [Header("UI References")]
        [SerializeField] private UIManager uiManager;
        [SerializeField] private ClassSelectionUI classSelectionUI;

        protected override void Configure(IContainerBuilder builder)
        {
            // --- Core Services ---
            builder.Register<InputManager>(Lifetime.Singleton).As<IInputService>();

            // --- Component Registrations ---
            builder.RegisterComponent(realtime);
            builder.RegisterComponent(gameManager);
            builder.RegisterComponent(vfxPoolManager);
            builder.RegisterComponent(networkVfxManager);

            // --- UI ---
            builder.RegisterComponent(uiManager).As<IUIService>().AsSelf();
            builder.RegisterBuildCallback(container => { container.Inject(classSelectionUI); });
        }
    }
}
