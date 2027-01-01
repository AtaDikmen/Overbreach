using Classes;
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
#if UNITY_EDITOR
using UnityEditor;
#endif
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

        public   int             CurrentWaypointIndex { get; set; } = 0;
        internal MinionTargeting Targeting            { get; private set; }
        public   Transform       CurrentTarget        => Targeting?.Target;
        public   Vector3         LeashAnchor          { get; set; }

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
        private StatModifier _frenzy;
        private readonly StatModifier _rage = new(1.25f, StatModType.PercentMult);

        private void UpdateRage(float current, float maximum)
        {
            // Only the host initializes the combat stats. Remote animators read replicated speed.
            if(!Stats.IsInitialized || maximum <= 0) return;
            float ratio = Mathf.Clamp01(current / maximum);
            if(_frenzy != null) Stats.AttackSpeed.RemoveModifier(_frenzy);
            _frenzy = null;
            if(ratio > 0 && ratio < 1)
            {
                _frenzy = new StatModifier(1f - ratio, StatModType.PercentAdd);
                Stats.AttackSpeed.AddModifier(_frenzy);
            }
            bool raging = ratio > 0 && ratio < MinionTactics.RageThreshold;
            if(!raging) Stats.Damage.RemoveModifier(_rage);
            else if(!Stats.Damage.StatModifiers.Contains(_rage)) Stats.Damage.AddModifier(_rage);
        }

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
            VoiceController = GetComponentInChildren<MinionVoiceController>(true);

            Agent.stoppingDistance = 0f;
            Agent.updateRotation   = false;

            _states = new MinionStateFactory(this);
        }

        private void Start()
        {
            // Eğer bu minyon benim değilse (Remote Client isem), NavMeshAgent'ı tamamen kapat
            if(RealtimeView.isOwnedLocallySelf)
                return;
            if(Agent != null) Agent.enabled = false;
        }

        private void OnEnable()
        {
            CurrentWaypointIndex = 0;
            Targeting?.Reset();

            var health = GetComponent<HealthController>();
            health.OnDeath.AddListener(TriggerDeath);
            if(MinionCombat.Data != null && MinionCombat.Data.Type == MinionType.Berserker)
                health.OnHealthChanged.AddListener(UpdateRage);
        }

        private void OnDisable()
        {
            Targeting?.Reset();
            _isRouteInitialized = false;

            var health = GetComponent<HealthController>();
            health.OnDeath.RemoveListener(TriggerDeath);
            health.OnHealthChanged.RemoveListener(UpdateRage);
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
        }

        private void Update()
        {
            if(!RealtimeView.isOwnedLocallySelf || !MinionSync.IsActive || !Stats.IsInitialized || Targeting == null)
                return;

            if(!_isRouteInitialized && MinionSync.Team != Team.Neutral)
            {
                int wpCount = WaypointService.GetWaypointCount(MinionSync.CurrentLane);
                CurrentWaypointIndex = MinionSync.Team == Team.Red ? wpCount - 2 : 1;

                _isRouteInitialized = true;
                Agent.speed         = Stats.MoveSpeed.Value;
            }

            if(_currentState != _states.Dead() && Targeting.RefreshFocus())
                SwitchState(_states.Move());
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
            if(RealtimeView.isOwnedLocallySelf && MinionSync.IsActive && _currentState != _states.Dead())
                SwitchState(_states.Dead());
        }

        internal void ResumeAuthority(AttackSlots slots, HealthController health)
        {
            var data = MinionCombat.Data;
            if(!Stats.IsInitialized) Stats.Initialize(data.Stats);
            MinionCombat.InitializeCombat(data);
            InitializeStaticData(data);
            health.Initialize(preserveHealth: true);
            if(data.Type == MinionType.Berserker) UpdateRage(health.CurrentHealth, health.MaxHealth);
            // Entering the move state computes the nearest waypoint from the replicated position.
            ResetBrain(slots);
            _isRouteInitialized = true;
        }

        public void ResetBrain(AttackSlots slots)
        {
            _isRouteInitialized  =   false;
            CurrentWaypointIndex =   0;
            Targeting            ??= new MinionTargeting(this, slots);
            Targeting.Reset();
            LeashAnchor = transform.position;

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
            if(_currentState == null)
                return;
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
#endif

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0f, 0f, 0.5f);
            float radius = Stats != null && Stats.IsInitialized ? DetectionRadius : 15f;
            Gizmos.DrawSphere(transform.position, radius);
        }
    }
}
