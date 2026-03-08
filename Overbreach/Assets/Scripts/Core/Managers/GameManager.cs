using System;
using System.Collections.Generic;
using Character;
using Core.Data;
using UnityEngine;
using Normal.Realtime;

namespace Core.Managers
{
    public class GameManager : MonoBehaviour
    {
        [Header("Normcore References")]
        [SerializeField] private Realtime realtime;

        [Header("Class Configuration")]
        [SerializeField] private List<CharacterClassData> availableClasses;

        [Header("Spawn Settings")]
        [SerializeField] private Transform spawnPoint;

        public event Action                   OnConnectionSuccess;
        public event Action<HealthController> OnLocalPlayerSpawned;

        public bool IsConnected { get; private set; } = false;

        private void Awake()
        {
            if(realtime == null)
                realtime = FindAnyObjectByType<Realtime>();
        }

        private void OnEnable()
        {
            realtime.didConnectToRoom += OnDidConnectToRoom;
        }

        private void OnDisable()
        {
            if(realtime != null)
                realtime.didConnectToRoom -= OnDidConnectToRoom;
        }

        private void OnDidConnectToRoom(Realtime realtime)
        {
            IsConnected = true;
            Debug.Log("<color=green>Connected to Room.</color> Waiting for class selection...");
            OnConnectionSuccess?.Invoke();
        }

        public void SpawnPlayer(int classIndex)
        {
            if(!IsConnected)
            {
                Debug.LogError("Cannot spawn player: Not connected to room yet!");
                return;
            }

            if(classIndex < 0 || classIndex >= availableClasses.Count)
            {
                Debug.LogError("Invalid class index selected!");
                return;
            }

            CharacterClassData selectedClass = availableClasses[classIndex];
            InstantiateCharacter(selectedClass);
        }

        private void InstantiateCharacter(CharacterClassData classData)
        {
            var options = new Realtime.InstantiateOptions
                          {
                              ownedByClient = true,
                              useInstance   = realtime
                          };

            Vector3 spawnPos = GetSpawnPointPosition();

            GameObject playerObj = Realtime.Instantiate(
                classData.Prefab.name,
                spawnPos,
                spawnPoint.rotation,
                options
            );

            var core = playerObj.GetComponent<CharacterCore>();
            if(core != null)
            {
                core.Initialize(classData);
                OnLocalPlayerSpawned?.Invoke(core.HealthController);
            }
            else
                Debug.LogError("Spawn edilen prefabda CharacterCore scripti yok!");

            Cursor.lockState = CursorLockMode.Locked;
            Debug.Log($"<color=cyan>Class Spawned:</color> {classData.ClassName} ({playerObj.name})");
        }

        public Vector3 GetSpawnPointPosition() => spawnPoint != null ? spawnPoint.position : Vector3.zero;

        public Quaternion GetSpawnRotation() => spawnPoint != null ? spawnPoint.rotation : Quaternion.identity;
    }
}
