using System;
using System.Collections.Generic;
using Audio;
using Character;
using Character.Network;
using Core.Data;
using Enums;
using Normal.Realtime;
using UnityEngine;
using VContainer;
using Cysharp.Threading.Tasks;
using Nexus;
using UI;
using UI.Pages;

namespace Core.Managers
{
    public class GameManager : MonoBehaviour
    {
        [Header("Class Configuration")]
        [SerializeField] private List<CharacterClassData> availableClasses;

        [Header("Spawn Settings")]
        [SerializeField] private List<Transform> blueTeamSpawnPoints;
        [SerializeField] private List<Transform> redTeamSpawnPoints;

        [Header("Base (Nexus) Settings")]
        [SerializeField] private GameObject blueNexusPrefab;
        [SerializeField] private GameObject redNexusPrefab;
        [SerializeField] private Transform  blueNexusSpawnPoint;
        [SerializeField] private Transform  redNexusSpawnPoint;

        [Header("Gizmos")]
        [Tooltip("Show spawn point gizmos in the Scene view (Editor only)")]
        [SerializeField] private bool showSpawnGizmos = true;
        [Tooltip("Radius of the sphere drawn for each spawn point")]
        [Range(0.01f, 5f)]
        [SerializeField] private float gizmoSphereRadius = 0.5f;
        [Tooltip("Color for blue team spawn gizmos")]
        [SerializeField] private Color blueSpawnColor = new Color(0.2f, 0.6f, 1f, 0.9f);
        [Tooltip("Color for red team spawn gizmos")]
        [SerializeField] private Color redSpawnColor = new Color(1f, 0.2f, 0.2f, 0.9f);
        [Tooltip("Color for nexus spawn gizmos")]
        [SerializeField] private Color nexusSpawnColor = new Color(1f, 0.5f, 0.2f, 0.9f);

        public event Action<CharacterCore> OnLocalPlayerSpawned;

        private Realtime        _realtime;
        private LobbyManager    _lobbyManager;
        private MatchManager    _matchManager;
        private UIManager       _uiManager;
        private EconomyManager  _economyManager;
        private NarratorManager _narrator;

        private bool _isCharacterSpawned = false;
        private bool _isSpawning         = false;
        public  Team LocalPlayerTeam { get; private set; }

        [Inject]
        public void Construct(LobbyManager lobbyManager, MatchManager matchManager, Realtime realtimeInstance, UIManager uiManager, EconomyManager economyManager, NarratorManager narrator)
        {
            _lobbyManager   = lobbyManager;
            _matchManager   = matchManager;
            _realtime       = realtimeInstance;
            _uiManager      = uiManager;
            _economyManager = economyManager;
            _narrator       = narrator;
        }

        private void OnEnable()
        {
            if(_matchManager != null)
            {
                _matchManager.OnMatchStateChanged += HandleMatchStateChanged;
                _matchManager.OnGameEnded         += HandleGameEnded;
            }
        }

        private void OnDisable()
        {
            if(_matchManager != null)
            {
                _matchManager.OnMatchStateChanged -= HandleMatchStateChanged;
                _matchManager.OnGameEnded         -= HandleGameEnded;
            }
        }

        private void Start()
        {
            // Eğer oyuncu odaya sonradan bağlanıyorsa veya sahneyi geç yüklediyse
            if(_matchManager != null && _matchManager.CurrentState is MatchState.Syncing or MatchState.Warmup or MatchState.InGame)
                SpawnLocalPlayerAsync().Forget();
        }

        private void HandleMatchStateChanged(MatchState newState)
        {
            if(newState is MatchState.Syncing or MatchState.Warmup or MatchState.InGame)
            {
                SpawnLocalPlayerAsync().Forget();

                // Sadece Host ise ve oyun Syncing aşamasındaysa Nexus'ları oluştur
                if(newState == MatchState.Syncing && _realtime != null && _realtime.clientID == 0)
                {
                    SpawnBasesNetworkedAsync().Forget();
                }

                // Oyun InGame'e geçtiğinde inputları aç
                if(newState == MatchState.InGame)
                {
                    EnableLocalPlayerInput();
                }
            }

            if(newState == MatchState.Warmup)
            {
                _narrator.QueueAnnouncement(SoundType.Narrator_OnStart);

                var hud = _uiManager.GetPage<PlayerHUDPage>(UIPageType.PlayerHUD);
                hud?.ShowCountdown(_matchManager.WarmupDuration);
            }
        }

        private void HandleGameEnded(Team winningTeam)
        {
            bool isVictory = winningTeam == LocalPlayerTeam;
            _narrator.QueueAnnouncement(isVictory ? SoundType.Narrator_OnVictory : SoundType.Narrator_OnDefeat, true);

            var endPage = _uiManager.GetPage<EndGamePage>(UIPageType.EndGame);
            if(endPage != null)
            {
                endPage.ShowResult(winningTeam, LocalPlayerTeam);
                _uiManager.OpenPage(UIPageType.EndGame);
            }
        }

        private async UniTaskVoid SpawnLocalPlayerAsync()
        {
            if(_isCharacterSpawned || _isSpawning) return;
            _isSpawning = true;

            try
            {
                // 1. KORUMA: Realtime'ın odaya tam bağlanmasını bekle
                await UniTask.WaitUntil(() => _realtime != null && _realtime.connected && _realtime.room != null);

                // 2. KORUMA: Lobi verilerinin sunucudan gelmesini bekle
                await UniTask.WaitUntil(() => _lobbyManager != null && _lobbyManager.AllPlayers != null);

                uint localId = (uint)_realtime.clientID;

                foreach(var kvp in _lobbyManager.AllPlayers)
                {
                    if(kvp.Key == localId)
                    {
                        var myData    = kvp.Value;
                        var myTeam    = (Team)myData.teamID;
                        int myClassId = myData.classID;

                        Debug.Log($"<color=cyan>[GameManager]</color> Lobi verisi bulundu. Team: {myTeam}, Class: {myClassId}");
                        SpawnPlayer(myClassId, myTeam, localId);
                        return;
                    }
                }

                Debug.LogWarning("[GameManager] Lobi verisi bulunamadı! Varsayılan ayarlarla (Tarafsız) spawn ediliyor.");
                SpawnPlayer(0, Team.Neutral, localId);
            }
            finally
            {
                _isSpawning = false;
            }
        }

        private void SpawnPlayer(int classIndex, Team teamToAssign, uint clientId)
        {
            if(classIndex < 0 || classIndex >= availableClasses.Count)
            {
                Debug.LogError("Geçersiz sınıf indexi!");
                return;
            }

            var selectedClass = availableClasses[classIndex];

            var options = new Realtime.InstantiateOptions
                          {
                              ownedByClient = true,
                              useInstance   = _realtime
                          };

            var spawnPos = GetSpawnPointPosition(teamToAssign, clientId);
            var spawnRot = GetSpawnRotation(teamToAssign, clientId);

            var playerObj = Realtime.Instantiate("Character/" + selectedClass.Prefab.name, spawnPos, spawnRot, options);

            var cc = playerObj.GetComponent<CharacterController>();
            if(cc != null)
            {
                cc.enabled                   = false;
                playerObj.transform.position = spawnPos;
                playerObj.transform.rotation = spawnRot;
                cc.enabled                   = true;
            }

            var netData = playerObj.GetComponent<PlayerNetworkData>();
            if(netData != null) netData.SetInitialTeam(teamToAssign);

            var core = playerObj.GetComponent<CharacterCore>();
            if(core != null)
            {
                core.Initialize(selectedClass);

                // Oyun henüz başlamadıysa (Warmup/Syncing) hareketleri kitle
                if(_matchManager.CurrentState != MatchState.InGame)
                    core.StateMachine?.DisableInput();

                LocalPlayerTeam = teamToAssign;

                var hud = _uiManager.GetPage<PlayerHUDPage>(UIPageType.PlayerHUD);
                if(hud != null)
                {
                    hud.Initialize(core, _economyManager);
                    _uiManager.OpenPage(UIPageType.PlayerHUD);
                }

                OnLocalPlayerSpawned?.Invoke(core);
            }

            Cursor.lockState    = CursorLockMode.Locked;
            _isCharacterSpawned = true;
            Debug.Log($"<color=green>[Spawn Success]</color> {selectedClass.ClassName} ({playerObj.name}) takımı için ({teamToAssign}) oluşturuldu.");

            // Host ise ve Syncing bittiyse oyun state'ini Warmup'a geçir
            if(_realtime.clientID == 0 && _matchManager.CurrentState == MatchState.Syncing)
                _matchManager.ChangeState(MatchState.Warmup);
        }

        private async UniTaskVoid SpawnBasesNetworkedAsync()
        {
            await UniTask.WaitUntil(() => _realtime != null && _realtime.connected && _realtime.room != null);

            var options = new Realtime.InstantiateOptions
                          {
                              ownedByClient          = true,
                              destroyWhenOwnerLeaves = false,
                              useInstance   = _realtime
                          };

            if(blueNexusPrefab != null && blueNexusSpawnPoint != null)
            {
                var blueNexusObj = Realtime.Instantiate("Nexus/" + blueNexusPrefab.name, blueNexusSpawnPoint.position, blueNexusSpawnPoint.rotation, options);
                var blueNexus    = blueNexusObj.GetComponent<NexusController>();
                blueNexus?.InitializeNexus(Team.Blue);
            }

            if(redNexusPrefab != null && redNexusSpawnPoint != null)
            {
                var redNexusObj = Realtime.Instantiate("Nexus/" + redNexusPrefab.name, redNexusSpawnPoint.position, redNexusSpawnPoint.rotation, options);

                var redNexus = redNexusObj.GetComponent<NexusController>();
                redNexus?.InitializeNexus(Team.Red);
            }

            Debug.Log("<color=magenta>[GameManager]</color> Otoriter (Host) Nexus üslerini haritaya yerleştirdi.");
        }

        private void EnableLocalPlayerInput()
        {
            var myPlayer = FindObjectsByType<CharacterCore>(FindObjectsSortMode.None);
            foreach(var player in myPlayer)
            {
                if(player.RealtimeView.isOwnedLocallySelf)
                {
                    player.StateMachine?.EnableInput();
                    Debug.Log("<color=green>[Oyun Başladı!]</color> Inputlar açıldı.");
                }
            }
        }

        private int GetPlayerTeamIndex(Team team, uint clientId)
        {
            if(_lobbyManager == null || _lobbyManager.AllPlayers == null) return 0;

            int index = 0;
            // Tüm oyuncuları tarayıp, aynı takımdakileri sayıyoruz
            foreach(var kvp in _lobbyManager.AllPlayers)
            {
                if(kvp.Value.teamID == (int)team)
                {
                    if(kvp.Key == clientId) return index; // Kendi sıramızı bulduk
                    index++;
                }
            }
            return 0;
        }

        public Vector3 GetSpawnPointPosition(Team team, uint clientId)
        {
            var targetSpawns = team == Team.Blue ? blueTeamSpawnPoints : redTeamSpawnPoints;

            if(targetSpawns == null || targetSpawns.Count == 0)
            {
                Debug.LogError($"<color=red>[HATA]</color> {team} takımının Spawn Point listesi boş!");
                return Vector3.zero;
            }

            // Ham clientId yerine, takım içi indexi kullanıyoruz. Çakışma imkansız hale gelir.
            int teamIndex  = GetPlayerTeamIndex(team, clientId);
            int spawnIndex = teamIndex % targetSpawns.Count;

            return targetSpawns[spawnIndex].position;
        }

        public Quaternion GetSpawnRotation(Team team, uint clientId)
        {
            var targetSpawns = team == Team.Blue ? blueTeamSpawnPoints : redTeamSpawnPoints;
            if(targetSpawns == null || targetSpawns.Count == 0) return Quaternion.identity;

            int teamIndex  = GetPlayerTeamIndex(team, clientId);
            int spawnIndex = teamIndex % targetSpawns.Count;

            return targetSpawns[spawnIndex].rotation;
        }

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            if(!showSpawnGizmos) return;

            // Draw blue team spawn points
            if(blueTeamSpawnPoints != null)
            {
                Gizmos.color = blueSpawnColor;
                for(int i = 0; i < blueTeamSpawnPoints.Count; i++)
                {
                    var t = blueTeamSpawnPoints[i];
                    if(t == null) continue;
                    Gizmos.DrawSphere(t.position, gizmoSphereRadius);
                    Gizmos.DrawLine(t.position, t.position + t.forward * (gizmoSphereRadius * 2f));
                    UnityEditor.Handles.Label(t.position + Vector3.up * (gizmoSphereRadius * 1.5f), $"Blue #{i}");
                }
            }

            // Draw red team spawn points
            if(redTeamSpawnPoints != null)
            {
                Gizmos.color = redSpawnColor;
                for(int i = 0; i < redTeamSpawnPoints.Count; i++)
                {
                    var t = redTeamSpawnPoints[i];
                    if(t == null) continue;
                    Gizmos.DrawSphere(t.position, gizmoSphereRadius);
                    Gizmos.DrawLine(t.position, t.position + t.forward * (gizmoSphereRadius * 2f));
                    UnityEditor.Handles.Label(t.position + Vector3.up * (gizmoSphereRadius * 1.5f), $"Red #{i}");
                }
            }

            // Draw nexus spawn points
            Gizmos.color = nexusSpawnColor;
            if(blueNexusSpawnPoint != null)
            {
                Gizmos.DrawWireSphere(blueNexusSpawnPoint.position, gizmoSphereRadius * 1.2f);
                UnityEditor.Handles.Label(blueNexusSpawnPoint.position + Vector3.up * (gizmoSphereRadius * 1.5f), "Blue Nexus");
            }

            if(redNexusSpawnPoint != null)
            {
                Gizmos.DrawWireSphere(redNexusSpawnPoint.position, gizmoSphereRadius * 1.2f);
                UnityEditor.Handles.Label(redNexusSpawnPoint.position + Vector3.up * (gizmoSphereRadius * 1.5f), "Red Nexus");
            }

            Gizmos.color = Color.white;
        }
#endif
    }
}
