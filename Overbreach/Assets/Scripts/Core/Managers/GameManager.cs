using System;
using System.Collections.Generic;
using Character;
using Character.Network;
using Core.Data;
using Enums;
using Normal.Realtime;
using UnityEngine;
using VContainer;
using Cysharp.Threading.Tasks;
using Nexus;

namespace Core.Managers
{
    public class GameManager : MonoBehaviour
    {
        [Header("Class Configuration")]
        [SerializeField] private List<CharacterClassData> availableClasses;

        [Header("Spawn Settings")]
        [SerializeField] private Transform spawnPointBlue;
        [SerializeField] private Transform spawnPointRed;

        [Header("Base (Nexus) Settings")]
        [SerializeField] private GameObject blueNexusPrefab;
        [SerializeField] private GameObject redNexusPrefab;
        [SerializeField] private Transform  blueNexusSpawnPoint;
        [SerializeField] private Transform  redNexusSpawnPoint;

        public event Action<CharacterCore> OnLocalPlayerSpawned;

        private Realtime     _realtime;
        private LobbyManager _lobbyManager;
        private MatchManager _matchManager;
        private bool         _isCharacterSpawned = false;

        [Inject]
        public void Construct(LobbyManager lobbyManager, MatchManager matchManager, Realtime realtimeInstance)
        {
            _lobbyManager = lobbyManager;
            _matchManager = matchManager;
            _realtime     = realtimeInstance;
        }

        private void OnEnable()
        {
            if(_matchManager != null)
                _matchManager.OnMatchStateChanged += HandleMatchStateChanged;
        }

        private void OnDisable()
        {
            if(_matchManager != null)
                _matchManager.OnMatchStateChanged -= HandleMatchStateChanged;
        }

        private void Start()
        {
            // Eğer oyuncu odaya sonradan bağlanıyorsa veya sahneyi geç yüklediyse
            if(_matchManager != null && _matchManager.CurrentState is MatchState.Syncing or MatchState.Warmup or MatchState.InGame)
                SpawnLocalPlayerAsync().Forget();
        }

        private void HandleMatchStateChanged(MatchState newState)
        {
            if(newState == MatchState.Syncing || newState == MatchState.Warmup || newState == MatchState.InGame)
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
        }

        private async UniTaskVoid SpawnLocalPlayerAsync()
        {
            if(_isCharacterSpawned) return;

            // 1. KORUMA: Realtime'ın odaya tam bağlanmasını bekle
            await UniTask.WaitUntil(() => _realtime != null && _realtime.connected && _realtime.room != null);

            // 2. KORUMA: Lobi verilerinin sunucudan gelmesini bekle
            await UniTask.WaitUntil(() => _lobbyManager != null && _lobbyManager.AllPlayers != null);

            uint localId = (uint)_realtime.clientID;

            foreach(var kvp in _lobbyManager.AllPlayers)
            {
                if(kvp.Key == localId)
                {
                    var  myData    = kvp.Value;
                    Team myTeam    = (Team)myData.teamID;
                    int  myClassId = myData.classID;

                    Debug.Log($"<color=cyan>[GameManager]</color> Lobi verisi bulundu. Team: {myTeam}, Class: {myClassId}");
                    SpawnPlayer(myClassId, myTeam);
                    return;
                }
            }

            Debug.LogWarning("[GameManager] Lobi verisi bulunamadı! Varsayılan ayarlarla (Tarafsız) spawn ediliyor.");
            SpawnPlayer(0, Team.Neutral);
        }

        private void SpawnPlayer(int classIndex, Team teamToAssign)
        {
            if(classIndex < 0 || classIndex >= availableClasses.Count)
            {
                Debug.LogError("Geçersiz sınıf indexi!");
                return;
            }

            CharacterClassData selectedClass = availableClasses[classIndex];

            var options = new Realtime.InstantiateOptions
                          {
                              ownedByClient = true,
                              useInstance   = _realtime
                          };

            Vector3    spawnPos = GetSpawnPointPosition(teamToAssign);
            Quaternion spawnRot = GetSpawnRotation(teamToAssign);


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
                {
                    core.StateMachine?.DisableInput();
                }

                OnLocalPlayerSpawned?.Invoke(core);
            }

            Cursor.lockState    = CursorLockMode.Locked;
            _isCharacterSpawned = true;
            Debug.Log($"<color=green>[Spawn Success]</color> {selectedClass.ClassName} ({playerObj.name}) takımı için ({teamToAssign}) oluşturuldu.");

            // Host ise ve Syncing bittiyse oyun state'ini Warmup'a geçir
            if(_realtime.clientID == 0 && _matchManager.CurrentState == MatchState.Syncing)
            {
                _matchManager.ChangeState(MatchState.Warmup);
            }
        }

        private async UniTaskVoid SpawnBasesNetworkedAsync()
        {
            await UniTask.WaitUntil(() => _realtime != null && _realtime.connected && _realtime.room != null);

            var options = new Realtime.InstantiateOptions
                          {
                              ownedByClient = true,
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

        public Vector3 GetSpawnPointPosition(Team team)
        {
            Transform targetSpawn = null;

            if(team == Team.Blue) targetSpawn     = spawnPointBlue;
            else if(team == Team.Red) targetSpawn = spawnPointRed;
            else
            {
                Debug.LogWarning($"<color=orange>[GameManager]</color> Takım seçilmemiş (Neutral)! Varsayılan olarak Mavi Takım noktası kullanılıyor.");
                targetSpawn = spawnPointBlue;
            }

            if(targetSpawn == null)
            {
                Debug.LogError($"<color=red>[HATA]</color> {team} takımının Spawn Point referansı NULL! Lütfen Scene içindeki GameManager'ı kontrol et.");
                return Vector3.zero;
            }

            return targetSpawn.position;
        }

        public Quaternion GetSpawnRotation(Team team)
        {
            Transform targetSpawn = team == Team.Blue ? spawnPointBlue : spawnPointRed;
            return targetSpawn != null ? targetSpawn.rotation : Quaternion.identity;
        }
    }
}
