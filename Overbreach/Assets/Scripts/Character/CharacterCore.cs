using System.Threading;
using Audio;
using Character.Combat;
using Character.Network;
using Character.StateMachine;
using Core.Data;
using Core.Managers;
using Cysharp.Threading.Tasks;
using Enums;
using Interfaces;
using Normal.Realtime;
using Stats;
using UI;
using UnityEngine;
using VContainer;
using VFX;

namespace Character
{
    [RequireComponent(typeof(RealtimeView))]
    [RequireComponent(typeof(RealtimeTransform))]
    [RequireComponent(typeof(StatsController))]
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(CombatBroadcaster))]
    [RequireComponent(typeof(CombatListener))]
    [RequireComponent(typeof(PlayerActionBroadcaster))]
    public class CharacterCore : MonoBehaviour
    {
        [SerializeField] private GameObject         cameraRoot;
        [SerializeField] private CharacterClassData embeddedData;

        // --- INJECTED SERVICES ---
        public  IInputService       InputService { get; private set; }
        public  NetworkVfxManager   VfxManager   { get; private set; }
        public  NetworkAudioManager NetworkAudio { get; private set; }
        public  AudioPoolManager    AudioPool    { get; private set; }
        public  NarratorManager     Narrator     { get; private set; }
        private GameManager         _gameManager;

        // --- COMPONENTS (Public Read-Only) ---
        public RealtimeView        RealtimeView        { get; private set; }
        public RealtimeTransform   RealtimeTransform   { get; private set; }
        public Animator            Animator            { get; private set; }
        public CharacterController CharacterController { get; private set; }
        public PlayerSync          Sync                { get; private set; }
        public PlayerInteraction   Interaction         { get; private set; }

        // --- SUB-SYSTEMS ---
        public CharacterStateMachine StateMachine      { get; private set; }
        public HealthController      HealthController  { get; private set; }
        public StatsController       StatsController   { get; private set; }
        public CharacterCombat       CombatSystem      { get; private set; }
        public CombatBroadcaster     CombatBroadcaster { get; private set; }

        // Normcore ownership controls simulation. Each bot has a separate match identity.
        public bool IsBot => Sync != null && Sync.State != null && (Sync.State.botId != 0 || Sync.State.standIn);

        public int ParticipantId => Sync?.State is { humanPlusOne: > 0 } state
            ? state.humanPlusOne - 1
            : IsBot
                ? Sync.State.botId
                : RealtimeView.ownerIDSelf;

        public   bool    IsLocalHuman     => !IsBot && RealtimeView.isOwnedLocallySelf;
        internal Vector3 BotAimVelocity   { get; set; }
        internal Vector3 BotAimPoint      { get; set; }
        internal bool    BotRecall        { get; set; }
        internal bool    RecoveringAtBase => _recall?.Healing == true;

        // --- STATE ---
        public bool               IsInitialized       { get; private set; } = false;
        public CharacterClassData ClassData           { get; private set; }
        public MatchPerks         Perks               { get; private set; }
        public Transform          MainCameraTransform { get; private set; }

        public Team PlayerTeam => Sync != null ? Sync.Team : Team.Neutral;

        private bool       _isRespawning = false;
        private BaseRecall _recall;

        [Inject]
        public void Construct(IInputService inputService, GameManager gameManager, NetworkVfxManager vfxManager, NetworkAudioManager networkAudio, AudioPoolManager audioPool, NarratorManager narrator)
        {
            InputService = inputService;
            _gameManager = gameManager;
            VfxManager   = vfxManager;
            NetworkAudio = networkAudio;
            AudioPool    = audioPool;
            Narrator     = narrator;
        }

        private void Awake()
        {
            RealtimeView        = GetComponent<RealtimeView>();
            RealtimeTransform   = GetComponent<RealtimeTransform>();
            CharacterController = GetComponent<CharacterController>();
            Animator            = GetComponentInChildren<Animator>();

            StateMachine      = GetComponent<CharacterStateMachine>();
            HealthController  = GetComponent<HealthController>();
            StatsController   = GetComponent<StatsController>();
            CombatSystem      = GetComponent<CharacterCombat>();
            CombatBroadcaster = GetComponent<CombatBroadcaster>();
            Sync              = GetComponent<PlayerSync>();
            Interaction       = GetComponent<PlayerInteraction>();

            if(cameraRoot != null) cameraRoot.SetActive(false);
        }

        private void Start()
        {
            if(IsInitialized)
                return;

            if(embeddedData != null)
                Initialize(embeddedData);
            else
                Debug.LogError($"[CharacterCore] Data eksik! {gameObject.name}");
        }

        private void OnEnable()
        {
            PlayerRegistry.Register(this);

            if(HealthController != null)
            {
                HealthController.OnDeath.AddListener(OnPlayerDiedGlobal);
                HealthController.OnRevive.AddListener(OnPlayerRevivedGlobal);
                HealthController.DamageReceived += OnDamageReceived;
            }
        }

        private void OnDisable()
        {
            PlayerRegistry.Unregister(this);
            _recall?.Stop();

            if(HealthController != null)
            {
                HealthController.OnDeath.RemoveListener(OnPlayerDiedGlobal);
                HealthController.OnRevive.RemoveListener(OnPlayerRevivedGlobal);
                HealthController.DamageReceived -= OnDamageReceived;
            }
        }

        public void Initialize(CharacterClassData data)
        {
            if(IsInitialized) return;

            ClassData = data;

            if(StatsController != null)
                StatsController.Initialize(data.Stats);

            if(HealthController != null)
                HealthController.Initialize();

            if(IsBot && RealtimeView.isOwnedLocallySelf)
            {
                Perks = new MatchPerks(data.PerkTiers);
                RealtimeView.RequestOwnershipOfSelfAndChildren();
                StateMachine.TriggerRespawn();
            }
            else if(IsLocalHuman)
                HandleLocalPlayerSetup(data);
            else
                HandleRemotePlayerSetup(data);

            _recall       = new BaseRecall(this, _gameManager);
            IsInitialized = true;
        }

        private void LateUpdate()
        {
            _recall?.Tick();
            if(Perks != null && RealtimeView.isOwnedLocallySelf && Sync.State != null)
                Sync.State.perkChoices = Perks.Choices;
        }

        internal void RestorePerks(int xp)
        {
            Perks ??= new MatchPerks(ClassData.PerkTiers);
            Perks.Restore(xp, Sync.State.perkChoices);
        }

        internal void ResumeHuman()
        {
            HandleLocalPlayerSetup(ClassData);
            Interaction?.BindLocal();
            if(HealthController.IsDead)
            {
                StateMachine.DisableInput();
                SetPhysicsState(false);
                if(!_isRespawning) RespawnRoutine(destroyCancellationToken).Forget();
            }
            else SetPhysicsState(true);
        }

        private void OnDamageReceived(float amount) => _recall?.Stop();

        internal void ResumeBot()
        {
            if(!IsBot || !RealtimeView.isOwnedLocallySelf) return;
            Perks ??= new MatchPerks(ClassData.PerkTiers);
            if(HealthController.IsDead)
            {
                if(!_isRespawning) RespawnRoutine(destroyCancellationToken).Forget();
                return;
            }
            SetPhysicsState(true);
            StateMachine.TriggerRespawn();
        }

        private void HandleLocalPlayerSetup(CharacterClassData data)
        {
            Perks ??= new MatchPerks(data.PerkTiers);
            //Spawn sırasında bazı durumlarda ownership tam olarak alınamayabiliyor, bu yüzden burada tekrar talep ediyoruz.
            RealtimeView.RequestOwnershipOfSelfAndChildren();
            gameObject.name = $"{data.NameKey} (Local)";

            var overheadBar = GetComponentInChildren<WorldHealthBar>(true);
            if(overheadBar != null)
                overheadBar.gameObject.SetActive(false);

            if(Camera.main != null) MainCameraTransform = Camera.main.transform;
            if(cameraRoot != null) cameraRoot.SetActive(true);

            if(StateMachine != null) StateMachine.EnableInput();

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible   = false;
        }

        private void HandleRemotePlayerSetup(CharacterClassData data)
        {
            gameObject.name = $"{data.NameKey} (Remote - {RealtimeView.ownerIDSelf})";

            if(StateMachine != null) StateMachine.DisableInput();
            if(cameraRoot != null) cameraRoot.SetActive(false);
        }

        private void OnPlayerDiedGlobal()
        {
            _recall?.Stop();
            Debug.Log($"<color=red>[Global]</color> {gameObject.name} öldü.");

            if(StateMachine != null) StateMachine.TriggerDeath();

            SetPhysicsState(false);

            if(RealtimeView.isOwnedLocallySelf && !_isRespawning)
            {
                StateMachine.DisableInput();
                RespawnRoutine(this.GetCancellationTokenOnDestroy()).Forget();
            }
        }

        private void OnPlayerRevivedGlobal()
        {
            Debug.Log($"<color=green>[Global]</color> {gameObject.name} dirildi.");

            SetPhysicsState(true);

            if(StateMachine != null) StateMachine.TriggerRespawn();

            if(IsLocalHuman)
                StateMachine.EnableInput();
        }

        private async UniTaskVoid RespawnRoutine(CancellationToken token)
        {
            _isRespawning = true;

            var    state                           = Sync.State;
            double now                             = RealtimeView.realtime.room.time;
            if(state.reviveAt <= 0) state.reviveAt = now + 3;
            int delay                              = Mathf.Clamp((int)((state.reviveAt - now) * 1000), 0, 3000);
            if(await UniTask.Delay(delay, cancellationToken: token).SuppressCancellationThrow()) return;
            if(!RealtimeView.isOwnedLocallySelf || Sync.State != state)
            {
                _isRespawning = false;
                return;
            }
            state.reviveAt = 0;

            uint myClientId = (uint)ParticipantId;

            var spawnPos = _gameManager != null ? _gameManager.GetSpawnPointPosition(Sync.Team, myClientId) : Vector3.zero;
            var spawnRot = _gameManager != null ? _gameManager.GetSpawnRotation(Sync.Team, myClientId) : Quaternion.identity;

            transform.position = spawnPos;
            transform.rotation = spawnRot;
            Physics.SyncTransforms();

            await UniTask.Yield(PlayerLoopTiming.FixedUpdate, cancellationToken: token);

            if(HealthController != null && RealtimeView.isOwnedLocallySelf)
                HealthController.Resurrect();

            _isRespawning = false;
        }

        private void SetPhysicsState(bool isEnabled)
        {
            if(CharacterController == null) CharacterController = GetComponent<CharacterController>();

            if(CharacterController != null)
            {
                CharacterController.detectCollisions = isEnabled;
                CharacterController.enabled          = isEnabled;
            }
        }
    }
}
