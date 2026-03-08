using Core.Managers;
using Inputs;
using Interfaces;
using Normal.Realtime;
using UI;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Core
{
    public class GameLifetimeScope : LifetimeScope
    {
        [SerializeField] private GameManager gameManager;
        [SerializeField] private Realtime    realtime;

        [SerializeField] private UIManager        uiManager;
        [SerializeField] private ClassSelectionUI classSelectionUI;

        protected override void Configure(IContainerBuilder builder)
        {
            builder.Register<InputManager>(Lifetime.Singleton).As<IInputService>();

            if(realtime != null)
                builder.RegisterComponent(realtime);

            builder.RegisterComponent(gameManager);

            if(uiManager != null)
                builder.RegisterComponent(uiManager).As<IUIService>().AsSelf();

            if(classSelectionUI != null)
                builder.RegisterBuildCallback(container => { container.Inject(classSelectionUI); });

        }
    }
}
