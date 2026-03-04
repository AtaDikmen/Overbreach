using UnityEngine;
using Normal.Realtime;
using UnityEngine.Serialization;

namespace Core.Managers
{
    public class GameManager : MonoBehaviour
    {
        [Header("Normcore References")]
        [SerializeField] private Realtime _realtime;

        [FormerlySerializedAs("_playerPrefabName")]
        [Header("Player Settings")]
        [Tooltip("Resources klasöründe veya Normcore listesinde tanımlı Prefab")]
        [SerializeField] private GameObject _playerPrefab;

        [Header("Spawn Settings")]
        [SerializeField] private Transform _spawnPoint;

        private void Awake()
        {
            if(_realtime == null)
                _realtime = FindAnyObjectByType<Realtime>();
        }

        private void OnEnable()
        {
            _realtime.didConnectToRoom += OnDidConnectToRoom;
        }

        private void OnDisable()
        {
            if(_realtime != null)
                _realtime.didConnectToRoom -= OnDidConnectToRoom;
        }

        private void OnDidConnectToRoom(Realtime realtime)
        {
            SpawnPlayer();
        }

        private void SpawnPlayer()
        {
            var options = new Realtime.InstantiateOptions
                          {
                              ownedByClient = true,
                              useInstance   = _realtime
                          };

            Vector3    position = _spawnPoint != null ? _spawnPoint.position : Vector3.zero;
            Quaternion rotation = _spawnPoint != null ? _spawnPoint.rotation : Quaternion.identity;

            GameObject playerObj = Realtime.Instantiate(
                _playerPrefab.name,
                position,
                rotation,
                options
            );

            Debug.Log($"<color=green>Player Spawned:</color> {playerObj.name}");
        }
    }
}
