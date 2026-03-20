using AI.StateMachine;
using Character;
using Character.Combat;
using Core;
using Core.Data;
using Enums;
using Interfaces;
using Normal.Realtime;
using Stats;
using UnityEngine;
using UnityEngine.AI;
using VContainer;

namespace AI
{
    [RequireComponent(typeof(RealtimeView))]
    [RequireComponent(typeof(RealtimeTransform))]
    [RequireComponent(typeof(MinionSync))]
    [RequireComponent(typeof(HealthController))]
    [RequireComponent(typeof(NetworkDependencyInjector))]
    [RequireComponent(typeof(NavMeshAgent))]
    [RequireComponent(typeof(CombatBroadcaster))]
    [RequireComponent(typeof(CombatListener))]
    public class MinionAICore : MonoBehaviour
    {
        [Header("AI Settings")]
        public float WaypointThreshold = 1f;
        public LayerMask TargetLayer;

        public RealtimeView     RealtimeView    { get; private set; }
        public MinionSync       SyncComp        { get; private set; }
        public IWaypointService WaypointService { get; private set; }
        public StatsController  Stats           { get; private set; }
        public NavMeshAgent     Agent           { get; private set; }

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

        private bool _isRouteInitialized = false;

        [Inject]
        public void Construct(IWaypointService waypointService)
        {
            WaypointService = waypointService;
        }

        private void Awake()
        {
            RealtimeView = GetComponent<RealtimeView>();
            SyncComp     = GetComponent<MinionSync>();
            Agent        = GetComponent<NavMeshAgent>();
            Stats        = GetComponent<StatsController>();

            Agent.stoppingDistance = 0f;
            Agent.updateRotation   = false;

            _states = new MinionStateFactory(this);
        }

        private void OnEnable()
        {
            CurrentWaypointIndex = 0;
            CurrentTarget        = null;

            _currentState = _states.Move();
            _currentState?.EnterState();

            var health = GetComponent<HealthController>();
            health.OnDeath.AddListener(TriggerDeath);
        }

        private void OnDisable()
        {
            _isRouteInitialized = false;

            var health = GetComponent<HealthController>();
            health.OnDeath.RemoveListener(TriggerDeath);
        }
        
        // MinionPool içerisinden MinionData gönderildiğinde çağrılır
        public void InitializeStaticData(MinionData data)
        {
            DetectionRadius  = data.DetectionRadius;
            AttackRange      = data.AttackRange;
            MaxChaseDistance = data.MaxChaseDistance;
        }

        private void Update()
        {
            if(!RealtimeView.isOwnedLocallySelf || !SyncComp.IsActive || !Stats.IsInitialized)
                return;

            if(!_isRouteInitialized && SyncComp.Team != Team.Neutral)
            {
                int wpCount = WaypointService.GetWaypointCount(SyncComp.CurrentLane);

                // Mavi takım Index 1'den doğduğu için hedefi zaten 1 olarak ayarlanır (Hemen Index 2'ye geçerler)
                // Kırmızı takım Index N-2'den doğduğu için hedefi N-2 olarak ayarlanır (Hemen Index N-3'e geçerler)
                CurrentWaypointIndex = SyncComp.Team == Team.Red ? wpCount - 2 : 1;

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

            Agent.enabled = true;
            if(Stats.IsInitialized)
                Agent.speed = Stats.MoveSpeed.Value;

            if(Agent.isOnNavMesh)
                Agent.isStopped = false;

            SwitchState(_states.Move());
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0f, 0f, 0.5f);

            float radius = Stats != null && Stats.IsInitialized ? DetectionRadius : 15f;
            Gizmos.DrawSphere(transform.position, radius);
        }
    }
}
