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
            var realtime     = GetPersistentInstance<Realtime>();
            var lobbyManager = GetPersistentInstance<LobbyManager>();
            var matchManager = GetPersistentInstance<MatchManager>();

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

        /// <summary>
        /// Sahnede silinecek olan klonları es geçip, DontDestroyOnLoad içindeki asıl kalıcı objeyi bulur.
        /// </summary>
        private T GetPersistentInstance<T>() where T : MonoBehaviour
        {
            var instances = FindObjectsByType<T>(FindObjectsSortMode.None);

            foreach(var instance in instances)
            {
                // Eğer obje "DontDestroyOnLoad" sahnesindeyse kalıcı (doğru) objedir.
                // (buildIndex -1 kontrolü de aynı işe yarar)
                if(instance.gameObject.scene.name == "DontDestroyOnLoad" || instance.gameObject.scene.buildIndex == -1)
                {
                    return instance;
                }
            }

            // Eğer oyun ilk defa açılıyorsa (henüz Awake çalışıp DontDestroyOnLoad'a geçmemişse), dizideki ilk elemanı al.
            return instances.Length > 0 ? instances[0] : null;
        }
    }
}
