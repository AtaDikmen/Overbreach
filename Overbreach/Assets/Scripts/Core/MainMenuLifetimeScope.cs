using Core.Managers;
using Normal.Realtime;
using UI;
using UI.Modals;
using UI.Pages;
using UnityEngine;
using UnityEngine.Serialization;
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

        [Header("UI Component References")]
        [SerializeField] private UIManager uiManager;
        [SerializeField] private MainMenuManager mainMenuManager;
        [SerializeField] private MainMenuPage    mainMenuPage;
        [SerializeField] private LobbyPage       lobbyPage;
        [SerializeField] private ConfirmModal    confirmModal;

        protected override void Configure(IContainerBuilder builder)
        {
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
