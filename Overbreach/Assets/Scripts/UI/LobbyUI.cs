using Core.Managers;
using Enums;
using Normal.Realtime;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace UI
{
    public class LobbyUI : MonoBehaviour
    {
        [Header("Containers")]
        [SerializeField] private Transform blueTeamContainer;
        [SerializeField] private Transform redTeamContainer;
        [SerializeField] private Transform neutralContainer;

        [Header("Prefabs")]
        [SerializeField] private GameObject playerEntryPrefab;

        [Header("Host Controls")]
        [SerializeField] private Button startGameButton;

        private LobbyManager _lobbyManager;
        private MatchManager _matchManager;
        private Realtime     _realtime;

        [Inject]
        public void Construct(LobbyManager lobbyManager, MatchManager matchManager, Realtime realtime)
        {
            _lobbyManager = lobbyManager;
            _matchManager = matchManager;
            _realtime     = realtime;
        }

        private void OnEnable()
        {
            _lobbyManager.OnLobbyUpdated += RefreshUI;
            RefreshUI();
        }

        private void OnDisable()
        {
            if(_lobbyManager != null)
                _lobbyManager.OnLobbyUpdated -= RefreshUI;
        }

        private void RefreshUI()
        {
            // Önce listeyi temizle (Performans için pooling yapılabilir ama lobide Instantiate/Destroy yeterlidir)
            ClearContainer(blueTeamContainer);
            ClearContainer(redTeamContainer);
            ClearContainer(neutralContainer);

            if(_lobbyManager.AllPlayers == null) return;

            // Ağdaki tüm oyuncuları takımlarına göre ilgili Container'a yerleştir
            foreach(var kvp in _lobbyManager.AllPlayers)
            {
                var       playerModel     = kvp.Value;
                Transform targetContainer = GetContainerForTeam((Team)playerModel.teamID);

                GameObject entryObj = Instantiate(playerEntryPrefab, targetContainer);
                var        entryUI  = entryObj.GetComponent<LobbyPlayerEntryUI>();

                entryUI.UpdateData(playerModel.playerName, playerModel.classID, playerModel.isReady);
            }

            // Sadece Host (ilk giren kişi) isek Start Game butonunu yönet
            if(_realtime.clientID == 0)
            {
                startGameButton.gameObject.SetActive(true);
                // Herkes hazırsa butonu aktif et
                startGameButton.interactable = _lobbyManager.AreAllPlayersReady();
            }
            else
            {
                startGameButton.gameObject.SetActive(false); // Host olmayanlarda Start butonu gizli
            }
        }

        private Transform GetContainerForTeam(Team team)
        {
            return team switch
                   {
                       Team.Blue => blueTeamContainer,
                       Team.Red  => redTeamContainer,
                       _         => neutralContainer
                   };
        }

        private void ClearContainer(Transform container)
        {
            foreach(Transform child in container)
                Destroy(child.gameObject);
        }

        // --- BUTTON EVENTLERİ (Inspector'dan butonlara bağlanacak) ---

        public void SelectBlueTeam() => _lobbyManager.SetLocalTeam(Team.Blue);
        public void SelectRedTeam()  => _lobbyManager.SetLocalTeam(Team.Red);
        public void SelectWarrior()  => _lobbyManager.SetLocalClass(0);
        public void SelectArcher()   => _lobbyManager.SetLocalClass(1);
        public void SelectMage()     => _lobbyManager.SetLocalClass(2);
        public void ToggleReady()    => _lobbyManager.ToggleLocalReady();

        public void StartGame()
        {
            // Sadece Host basabilir
            if(_realtime.clientID == 0 && _lobbyManager.AreAllPlayersReady())
            {
                // Maç state'ini Loading'e geçir
                _matchManager.ChangeState(MatchState.Loading);
            }
        }
    }
}
