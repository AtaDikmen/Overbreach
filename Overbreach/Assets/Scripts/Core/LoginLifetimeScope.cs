using Services.Localization;
using Services.PlayFab;
using UI;
using UI.Pages;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Core
{
    public class LoginLifetimeScope : LifetimeScope
    {
        [Header("UI Component References")]
        [SerializeField] private UIManager uiManager;
        [SerializeField] private LoginManager loginManager;
        [SerializeField] private LoginPage    loginPage;

        protected override void Configure(IContainerBuilder builder)
        {
            // Servisimizi Singleton olarak register ediyoruz (saf C# sınıfı)
            builder.Register<PlayFabAuthService>(Lifetime.Singleton);
            
            builder.Register<UnityLocalizationService>(Lifetime.Singleton).As<ILocalizationService>();

            // UI Bileşenleri
            builder.RegisterComponent(uiManager);
            builder.RegisterComponent(loginManager);
            builder.RegisterComponent(loginPage);
        }
    }
}
