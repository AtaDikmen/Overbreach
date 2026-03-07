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
        [SerializeField] private Realtime _realtime;

        [Header("Class Configuration")]
        [Tooltip("Tüm karakter sınıflarını buraya sürükle")]
        [SerializeField] private List<CharacterClassData> _availableClasses;

        [Header("Spawn Settings")]
        [SerializeField] private Transform _spawnPoint;

        [Header("UI References")]
        [SerializeField] private GameObject _classSelectionPanel;

        private bool _isConnected = false;

        private void Awake()
        {
            if(_realtime == null)
                _realtime = FindAnyObjectByType<Realtime>();

            if(_classSelectionPanel != null)
                _classSelectionPanel.SetActive(false);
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
            _isConnected = true;
            Debug.Log("<color=green>Connected to Room.</color> Waiting for class selection...");

            if(_classSelectionPanel != null)
                _classSelectionPanel.SetActive(true);
        }

        public void SpawnPlayer(int classIndex)
        {
            if(!_isConnected)
            {
                Debug.LogError("Cannot spawn player: Not connected to room yet!");
                return;
            }

            if(classIndex < 0 || classIndex >= _availableClasses.Count)
            {
                Debug.LogError("Invalid class index selected!");
                return;
            }

            CharacterClassData selectedClass = _availableClasses[classIndex];
            InstantiateCharacter(selectedClass);

            if(_classSelectionPanel != null)
                _classSelectionPanel.SetActive(false);
        }

        private void InstantiateCharacter(CharacterClassData classData)
        {
            var options = new Realtime.InstantiateOptions
                          {
                              ownedByClient = true,
                              useInstance   = _realtime
                          };

            GameObject playerObj = Realtime.Instantiate(
                classData.Prefab.name, 
                _spawnPoint.position, 
                _spawnPoint.rotation, 
                options
            );
            
            var core = playerObj.GetComponent<CharacterCore>();
            if (core != null)
                core.Initialize(classData);
            else
                Debug.LogError("Spawn edilen prefabda CharacterCore scripti yok!");
            
            Cursor.lockState = CursorLockMode.Locked;
            Debug.Log($"<color=cyan>Class Spawned:</color> {classData.ClassName} ({playerObj.name})");
        }
    }
}
