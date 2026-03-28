using AI.StateMachine;
using Audio;
using Character;
using Character.Combat;
using Core;
using Core.Data;
using Enums;
using Interfaces;
using Normal.Realtime;
using Stats;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using VContainer;
using VFX;

namespace AI
{
    [RequireComponent(typeof(RealtimeView))]
    [RequireComponent(typeof(RealtimeTransform))]
    [RequireComponent(typeof(MinionSync))]
    [RequireComponent(typeof(HealthController))]
    [RequireComponent(typeof(NetworkDependencyInjector))]
    [RequireComponent(typeof(NavMeshAgent))]
    [RequireComponent(typeof(MinionCombat))]
    [RequireComponent(typeof(CombatBroadcaster))]
    [RequireComponent(typeof(CombatListener))]
    public class MinionAICore : MonoBehaviour
    {
        [Header("AI Settings")]
        public float WaypointThreshold = 3f;
        public LayerMask TargetLayer;

        public RealtimeView          RealtimeView    { get; private set; }
        public MinionSync            MinionSync      { get; private set; }
        public IWaypointService      WaypointService { get; private set; }
        public AudioPoolManager      AudioPool       { get; private set; }
        public NetworkVfxManager     VfxManager      { get; private set; }
        public StatsController       Stats           { get; private set; }
        public MinionCombat          MinionCombat    { get; private set; }
        public MinionVoiceController VoiceController { get; private set; }
        public NavMeshAgent          Agent           { get; private set; }

        // FSM
        private MinionStateFactory _states;
        private MinionState        _currentState;

        public int       CurrentWaypointIndex { get; set; } = 0;
        public Transform CurrentTarget        { get; set; }
        public Vector3   LeashAnchor          { get; set; }
        public bool      IsReturningToLane    { get; set; }

        public float DetectionRadius  { get; private set; } = 8f;
        public float AttackRange      { get; private set; } = 1.5f;
        public float MaxChaseDistance { get; private set; } = 12f;

        // Healer & Flying Data
        public bool  IsFlying     { get; private set; }
        public float HealAmount   { get; private set; }
        public float HealCooldown { get; private set; }
        public float HealRadius   { get; private set; }
        
        public int RewardGold { get; private set; }
        public int RewardXP   { get; private set; }

        private bool _isRouteInitialized = false;

        [Inject]
        public void Construct(IWaypointService waypointService, AudioPoolManager audioPool, NetworkVfxManager vfxManager)
        {
            WaypointService = waypointService;
            AudioPool       = audioPool;
            VfxManager      = vfxManager;
        }

        private void Awake()
        {
            RealtimeView    = GetComponent<RealtimeView>();
            MinionSync      = GetComponent<MinionSync>();
            Agent           = GetComponent<NavMeshAgent>();
            Stats           = GetComponent<StatsController>();
            MinionCombat    = GetComponent<MinionCombat>();
            VoiceController = GetComponentInChildren<MinionVoiceController>();

            Agent.stoppingDistance = 0f;
            Agent.updateRotation   = false;

            _states = new MinionStateFactory(this);
        }

        private void Start()
        {
            // Eğer bu minyon benim değilse (Remote Client isem), NavMeshAgent'ı tamamen kapat!
            if(!RealtimeView.isOwnedLocallySelf)
            {
                if(Agent != null) Agent.enabled = false;
            }
        }

        private void OnEnable()
        {
            CurrentWaypointIndex = 0;
            CurrentTarget        = null;

            if(_states != null && MinionCombat != null)
            {
                _currentState = MinionCombat.MinionType == MinionType.Healer ? _states.Healer() : _states.Move();
                _currentState?.EnterState();
            }

            var health = GetComponent<HealthController>();
            health.OnDeath.AddListener(TriggerDeath);
        }

        private void OnDisable()
        {
            _isRouteInitialized = false;

            var health = GetComponent<HealthController>();
            health.OnDeath.RemoveListener(TriggerDeath);
        }

        public void InitializeStaticData(MinionData data)
        {
            DetectionRadius  = data.DetectionRadius;
            AttackRange      = data.AttackRange;
            MaxChaseDistance = data.MaxChaseDistance;
            IsFlying         = data.IsFlying;
            HealAmount       = data.HealAmount;
            HealCooldown     = data.HealCooldown;
            HealRadius       = data.HealRadius;
            
            RewardGold = data.RewardGold;
            RewardXP   = data.RewardXP;

            VoiceController.Initialize(data);

            _currentState = data.Type == MinionType.Healer ? _states.Healer() : _states.Move();
            _currentState?.EnterState();
        }

        private void Update()
        {
            if(!RealtimeView.isOwnedLocallySelf || !MinionSync.IsActive || !Stats.IsInitialized)
                return;

            if(!_isRouteInitialized && MinionSync.Team != Team.Neutral)
            {
                int wpCount = WaypointService.GetWaypointCount(MinionSync.CurrentLane);
                CurrentWaypointIndex = MinionSync.Team == Team.Red ? wpCount - 2 : 1;

                _isRouteInitialized = true;
                Agent.speed         = Stats.MoveSpeed.Value;
            }

            _currentState?.UpdateState();
        }

        public void SwitchState(MinionState newState)
        {
            _currentState?.ExitState();
            _currentState = newState;
            _currentState?.EnterState();
        }

        public void TriggerDeath()
        {
            if(_currentState != _states.Dead())
                SwitchState(_states.Dead());
        }

        public void ResetBrain()
        {
            _isRouteInitialized = false;
            CurrentTarget       = null;
            IsReturningToLane   = false;
            LeashAnchor         = transform.position;

            var col = GetComponent<Collider>();
            col.enabled = true;

            if(RealtimeView.isOwnedLocallySelf)
                Agent.enabled = true;

            if(Agent.isActiveAndEnabled && Agent.isOnNavMesh)
            {
                Agent.ResetPath();
                Agent.isStopped = false;
            }

            if(Stats.IsInitialized)
                Agent.speed = Stats.MoveSpeed.Value;

            SwitchState(MinionCombat.MinionType == MinionType.Healer ? _states.Healer() : _states.Move());
        }

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            if(_currentState != null)
            {
                // Mevcut State'in ismini alıyoruz (Örn: "MinionMoveState" veya "MinionHealerState")
                string stateName = _currentState.GetType().Name.Replace("Minion", "").Replace("State", "");

                var style = new GUIStyle
                            {
                                normal =
                                {
                                    textColor = MinionCombat != null && MinionCombat.MinionType == MinionType.Healer ? Color.green : Color.white
                                },
                                alignment = TextAnchor.MiddleCenter,
                                fontSize  = 14,
                                fontStyle = FontStyle.Bold
                            };

                // Karakterin kökünden Y ekseninde yukarıya doğru (örneğin 3 birim) kaldırarak yazdırıyoruz
                var labelPosition = transform.position + Vector3.up * 3.0f;

                Handles.Label(labelPosition, $"[{stateName}]", style);
            }
        }
#endif

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0f, 0f, 0.5f);
            float radius = Stats != null && Stats.IsInitialized ? DetectionRadius : 15f;
            Gizmos.DrawSphere(transform.position, radius);
        }
    }
}
