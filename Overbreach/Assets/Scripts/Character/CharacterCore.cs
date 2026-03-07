using Character.Combat;
using Character.StateMachine;
using Core.Data;
using Normal.Realtime;
using Stats;
using UI;
using UnityEngine;

namespace Character
{
    [RequireComponent(typeof(RealtimeView))]
    [RequireComponent(typeof(RealtimeTransform))]
    [RequireComponent(typeof(StatsController))]
    public class CharacterCore : MonoBehaviour
    {
        [SerializeField] private GameObject         _cameraRoot;
        [SerializeField] private CharacterClassData _embeddedData;

        // --- COMPONENTS (Public Read-Only) ---
        public RealtimeView        RealtimeView        { get; private set; }
        public RealtimeTransform   RealtimeTransform   { get; private set; }
        public Animator            Animator            { get; private set; }
        public CharacterController CharacterController { get; private set; }

        // --- SUB-SYSTEMS ---
        public CharacterStateMachine StateMachine      { get; private set; }
        public HealthController      HealthController  { get; private set; }
        public StatsController       StatsController   { get; private set; }
        public CharacterCombat       CombatSystem      { get; private set; }
        public CombatBroadcaster     CombatBroadcaster { get; private set; }

        // --- STATE ---
        public bool               IsInitialized       { get; private set; } = false;
        public CharacterClassData ClassData           { get; private set; }
        public Transform          MainCameraTransform { get; private set; }

        private void Awake()
        {
            RealtimeView        = GetComponent<RealtimeView>();
            RealtimeTransform   = GetComponent<RealtimeTransform>();
            CharacterController = GetComponent<CharacterController>();
            Animator            = GetComponentInChildren<Animator>();

            StateMachine     = GetComponent<CharacterStateMachine>();
            HealthController = GetComponent<HealthController>();
            StatsController  = GetComponent<StatsController>();
            CombatSystem     = GetComponent<CharacterCombat>();

            if(_cameraRoot != null) _cameraRoot.SetActive(false);
        }

        private void Start()
        {
            if(!IsInitialized)
            {
                if(_embeddedData != null)
                    Initialize(_embeddedData);
                else
                    Debug.LogError($"[CharacterCore] Remote client için Embedded Data eksik! Prefab: {gameObject.name}");
            }
        }

        /// <summary>
        /// Hem GameManager (Local) hem de Start (Remote) tarafından çağrılabilir.
        /// </summary>
        public void Initialize(CharacterClassData data)
        {
            if(IsInitialized) return;

            ClassData = data;

            // 1. Önce Statları Yükle (En Temel Katman)
            if(StatsController != null)
                StatsController.InitializeFromData(data);

            // 2. Statlar hazır olduğuna göre HealthController'ı başlat
            if(HealthController != null)
                HealthController.Initialize();

            // 3. Yerel Oyuncu Ayarları
            if(RealtimeView.isOwnedLocallySelf)
                HandleLocalPlayerSetup(data);
            else
                HandleRemotePlayerSetup(data);

            IsInitialized = true;
        }

        private void HandleLocalPlayerSetup(CharacterClassData data)
        {
            gameObject.name = $"{data.ClassName} (Local)";
            RealtimeView.RequestOwnershipOfSelfAndChildren();

            if(_cameraRoot != null) _cameraRoot.SetActive(true);
            if(Camera.main != null) MainCameraTransform = Camera.main.transform;

            if(StateMachine != null) StateMachine.EnableInput();

            if(PlayerHUD.Instance != null) PlayerHUD.Instance.RegisterPlayer(HealthController);

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible   = false;
        }

        private void HandleRemotePlayerSetup(CharacterClassData data)
        {
            gameObject.name = $"{data.ClassName} (Remote - {RealtimeView.ownerIDSelf})";

            if(StateMachine != null) StateMachine.DisableInput();
            if(_cameraRoot != null) _cameraRoot.SetActive(false);
        }
    }
}
