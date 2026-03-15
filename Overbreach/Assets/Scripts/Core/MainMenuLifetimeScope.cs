using Core.Managers;
using Normal.Realtime;
using UI;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Core
{
    public class MainMenuLifetimeScope : LifetimeScope
    {
        [Header("Network References")]
        [SerializeField] private Realtime realtime;
        [SerializeField] private LobbyManager lobbyManager;
        [SerializeField] private MatchManager matchManager;

        [Header("UI References")]
        [SerializeField] private MainMenuUI mainMenuUI;
        [SerializeField] private LobbyUI lobbyUI;

        protected override void Configure(IContainerBuilder builder)
        {
            // --- Network Component'leri ---
            builder.RegisterComponent(realtime);
            builder.RegisterComponent(lobbyManager);
            builder.RegisterComponent(matchManager);

            // --- UI Component'leri ---
            // Sahnede hazır bulunan UI scriptlerini Inject edebilmek için kaydediyoruz.
            builder.RegisterComponent(mainMenuUI);
            builder.RegisterComponent(lobbyUI);
        }
    }
}
