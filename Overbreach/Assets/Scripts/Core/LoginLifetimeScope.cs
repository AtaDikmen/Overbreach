using Audio;
using Normal.Realtime;
using Services.Localization;
using Services.PlayFab;
using UI;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Core
{
    public class LoginLifetimeScope : LifetimeScope
    {
        [Header("System References")]
        [SerializeField] private UIManager uiManager;
        [SerializeField] private LoginManager loginManager;

        protected override void Configure(IContainerBuilder builder)
        {
            var realtime  = GetPersistentInstance<Realtime>();
            var audioPool = GetPersistentInstance<AudioPoolManager>();

            if(realtime != null) builder.RegisterComponent(realtime);
            if(audioPool != null) builder.RegisterComponent(audioPool);

            builder.Register<PlayFabAuthService>(Lifetime.Singleton);

            builder.Register<UnityLocalizationService>(Lifetime.Singleton).As<ILocalizationService>();

            // Sahne yöneticisi
            builder.RegisterComponent(loginManager);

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
