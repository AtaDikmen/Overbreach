using Core.Managers;
using Normal.Realtime;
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
        [SerializeField] private ConfirmModal    confirmModal;

        protected override void Configure(IContainerBuilder builder)
        {
            //TODO: Persistent objeleri RootLifetimeScope üzerinden yönet
            var realtime     = FindAnyObjectByType<Realtime>();
            var lobbyManager = FindAnyObjectByType<LobbyManager>();
            var matchManager = FindAnyObjectByType<MatchManager>();

            // --- Network Component'leri ---
            builder.RegisterComponent(realtime);
            builder.RegisterComponent(lobbyManager);
            builder.RegisterComponent(matchManager);

            // --- UI Component'leri ---
            builder.RegisterComponent(uiManager);
            builder.RegisterComponent(mainMenuManager);
            builder.RegisterComponent(mainMenuPage);
            builder.RegisterComponent(confirmModal);
            builder.RegisterComponent(lobbyPage);
        }
    }
}
