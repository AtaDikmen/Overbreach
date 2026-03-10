using System;
using System.Collections.Generic;
using Character;
using Character.Network;
using Core.Data;
using Enums;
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
        [SerializeField] private Transform spawnPointBlue;
        [SerializeField] private Transform spawnPointRed;

        public event Action                OnConnectionSuccess;
        public event Action<CharacterCore> OnLocalPlayerSpawned;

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

        public void SpawnPlayer(int classIndex, Team teamToAssign)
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

            if(teamToAssign == Team.Neutral)
            {
                Debug.LogWarning("Cannot spawn: No team selected!");
                return;
            }

            CharacterClassData selectedClass = availableClasses[classIndex];
            InstantiateCharacter(selectedClass, teamToAssign);
        }

        private void InstantiateCharacter(CharacterClassData classData, Team team)
        {
            var options = new Realtime.InstantiateOptions
                          {
                              ownedByClient = true,
                              useInstance   = realtime
                          };

            Vector3    spawnPos = GetSpawnPointPosition(team);
            Quaternion spawnRot = GetSpawnRotation(team);

            GameObject playerObj = Realtime.Instantiate(
                classData.Prefab.name,
                spawnPos,
                spawnRot,
                options
            );

            var netData = playerObj.GetComponent<PlayerNetworkData>();
            netData.SetInitialTeam(team);

            var core = playerObj.GetComponent<CharacterCore>();
            core.Initialize(classData);
            OnLocalPlayerSpawned?.Invoke(core);

            Cursor.lockState = CursorLockMode.Locked;
            Debug.Log($"<color=cyan>Class Spawned:</color> {classData.ClassName} ({playerObj.name})");
        }

        public Vector3 GetSpawnPointPosition(Team team)
        {
            Transform targetSpawn = team == Team.Blue ? spawnPointBlue : spawnPointRed;
            return targetSpawn != null ? targetSpawn.position : Vector3.zero;
        }

        public Quaternion GetSpawnRotation(Team team)
        {
            Transform targetSpawn = team == Team.Blue ? spawnPointBlue : spawnPointRed;
            return targetSpawn != null ? targetSpawn.rotation : Quaternion.identity;
        }
    }
}
