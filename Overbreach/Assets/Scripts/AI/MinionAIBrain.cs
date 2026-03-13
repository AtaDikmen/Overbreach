using AI.StateMachine;
using Character;
using Core;
using Enums;
using Interfaces;
using Normal.Realtime;
using UnityEngine;
using VContainer;

namespace AI
{
    [RequireComponent(typeof(RealtimeView))]
    [RequireComponent(typeof(RealtimeTransform))]
    [RequireComponent(typeof(MinionSync))]
    [RequireComponent(typeof(HealthController))]
    [RequireComponent(typeof(NetworkDependencyInjector))]
    public class MinionAIBrain : MonoBehaviour
    {
        [Header("AI Settings")]
        public float MaxSpeed = 3.5f;
        public float MaxForce          = 5f;
        public float WaypointThreshold = 1f;

        [Header("Targeting & Separation")]
        public float SeparationRadius = 1.5f;
        public float     SeparationWeight = 1.5f;
        public float     DetectionRadius  = 5f;
        public float     AttackRange      = 2f;
        public LayerMask TargetLayer;
        public LayerMask MinionLayer;

        public RealtimeView     RealtimeView    { get; private set; }
        public MinionSync       SyncComp        { get; private set; }
        public IWaypointService WaypointService { get; private set; }
        public Rigidbody        Rb              { get; private set; }

        // FSM
        private MinionStateFactory _states;
        private MinionState        _currentState;

        // State Verileri
        public int       CurrentWaypointIndex { get; set; } = 0;
        public Vector3   Velocity             { get; set; }
        public Transform CurrentTarget        { get; set; }

        public Collider[] NearbyMinions { get; private set; } = new Collider[10];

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
            Rb           = GetComponent<Rigidbody>();

            _states = new MinionStateFactory(this);
        }

        private void OnEnable()
        {
            CurrentWaypointIndex = 0;
            Velocity             = transform.forward * MaxSpeed;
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

        private void Update()
        {
            if(!RealtimeView.isOwnedLocallySelf || !SyncComp.IsActive)
                return;

            // Havuzdan yeni çıktığında takımına göre başlangıç noktasını ayarla
            if(!_isRouteInitialized && SyncComp.Team != Team.Neutral)
            {
                CurrentWaypointIndex = SyncComp.Team == Team.Red ? WaypointService.GetWaypointCount(SyncComp.CurrentLane) - 1 : 0;
                _isRouteInitialized  = true;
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

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1, 0, 0, 0.3f);
            Gizmos.DrawSphere(transform.position, SeparationRadius);

            Gizmos.color = new Color(0, 1, 0, 0.1f);
            Gizmos.DrawSphere(transform.position, DetectionRadius);
        }
    }
}
