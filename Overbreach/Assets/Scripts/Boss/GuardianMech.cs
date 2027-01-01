using System.Collections.Generic;
using Character;
using Character.Combat;
using Character.Network;
using Classes;
using Core.Data;
using Core.Managers;
using Enums;
using Interfaces;
using Normal.Realtime;
using Stats;
using UnityEngine;

namespace Boss
{
    [RequireComponent(typeof(HealthController), typeof(CombatBroadcaster), typeof(GuardianVisuals))]
    public sealed class GuardianMech : RealtimeComponent<GuardianModel>, ITeamable
    {
        public enum Phase { Idle, Charging, Recovery, Dead }
        public enum Attack { Pulse, Slam, Overcharge }

        [SerializeField] private BaseStats stats = new()
                                                   {
                                                       MaxHealth = 6500, BaseArmor = 25, BaseDamage = 105, BaseAttackSpeed = 1
                                                   };
        [SerializeField, Min(1)]      private float arenaRadius     = 22.5f;
        [SerializeField, Min(0)]      private float heightTolerance = 6;
        [SerializeField, Min(1)]      private float respawnSeconds  = 90;
        [SerializeField, Range(0, 1)] private float enrageThreshold = 0.3f;
        [SerializeField, Min(1)]      private float slamRadius      = 10;
        [SerializeField, Min(1)]      private float overloadRadius  = 3.5f;

        private readonly List<int>              _attackers = new();
        private readonly Dictionary<int, float> _lastHit   = new();
        private          HealthController       _health;
        private          CombatBroadcaster      _combat;
        private          GuardianVisuals        _visuals;
        private          Collider               _body;
        private          bool                   _ready;

        public Team  Team            => Team.Neutral;
        public Phase State           => (Phase)(model?.phase ?? 0);
        public int   Target          => model?.target ?? 0;
        public float EnrageThreshold => enrageThreshold;

        public bool Enraged => _health && !_health.IsDead && _health.MaxHealth > 0 &&
                               _health.CurrentHealth <= _health.MaxHealth * enrageThreshold;

        // Spawn once from the match host. The root stays at the arena centre.
        public static GuardianMech Spawn(Realtime room, Vector3 centre, Quaternion facing)
        {
            if(!room || !room.connected || !MatchAuthorityManager.IsHost(room)) return null;
            var root = Realtime.Instantiate("Boss/GuardianMech", centre, facing,
                new Realtime.InstantiateOptions { ownedByClient = true, destroyWhenOwnerLeaves = false, preventOwnershipTakeover = true, useInstance = room });
            return root ? root.GetComponent<GuardianMech>() : null;
        }

        private void Awake()
        {
            _health  = GetComponent<HealthController>();
            _combat  = GetComponent<CombatBroadcaster>();
            _visuals = GetComponent<GuardianVisuals>();
            _body    = GetComponent<Collider>();
        }

        private void OnEnable()  => CombatBroadcaster.OnGlobalDamageEvent += ReceiveHit;
        private void OnDisable() => CombatBroadcaster.OnGlobalDamageEvent -= ReceiveHit;

        protected override void OnRealtimeModelReplaced(GuardianModel previousModel, GuardianModel currentModel)
        {
            _ready = false;
            _attackers.Clear();
            _lastHit.Clear();
        }

        internal bool IsAttacker(int id) => _attackers.Contains(id);

        internal bool RecentlyAttacked(int id) =>
            _lastHit.TryGetValue(id, out float time) && Time.time - time <= 5f;

        internal bool InArena(Vector3 point)
        {
            var delta = point - transform.position;
            return Mathf.Abs(delta.y) <= heightTolerance &&
                   delta.x * delta.x + delta.z * delta.z <= arenaRadius * arenaRadius;
        }

        private Transform Player(int id)
        {
            var player = EntityRegistry.GetTransform(id);
            return player && player.gameObject.activeInHierarchy && InArena(player.position) &&
                   player.TryGetComponent(out PlayerSync sync) && sync.Team != Team.Neutral &&
                   player.TryGetComponent(out HealthController hp) && !hp.IsDead && hp.CurrentHealth > 0
                ? player : null;
        }

        // Deliberately replaces CombatListener here so invalid hits cannot reduce health.
        private void ReceiveHit(int attacker, int victim, float amount, bool critical, DamageType type)
        {
            if(!_ready || !realtimeView.isOwnedLocallySelf || victim == 0 || victim != _health.EntityID ||
               _health.IsDead || !float.IsFinite(amount) || amount <= 0) return;
            var source = Player(attacker);
            if(!source || (source.TryGetComponent<AI.HeroBot>(out var bot) && !bot.MayHitMech(this))) return;

            if(!_attackers.Contains(attacker)) _attackers.Add(attacker);
            _lastHit[attacker] = Time.time;
            _health.TakeDamage(amount, critical);
            if(_health.IsDead)
            {
                _attackers.Clear();
                _lastHit.Clear();
                model.target = 0;
                SetPhase(Phase.Dead, realtime.room.time + respawnSeconds);
            }
        }

        private void SetPhase(Phase phase, double until)
        {
            model.until = until;
            model.phase = (int)phase;
        }

        private void Update()
        {
            if(model == null || !realtime || !realtime.connected) return;
            if(!_ready)
            {
                var controller = GetComponent<StatsController>();
                controller.Initialize(stats);
                if(!realtimeView.isOwnedLocallySelf || _health.MaxHealth <= 0) _health.Initialize();
                _ready = true;
            }

            double now = realtime.room.time;
            if(realtimeView.isOwnedLocallySelf) Tick(now);
            _body.enabled = !_health.IsDead;
            var attack = (Attack)model.attack;
            _visuals.Display(State, attack, EntityRegistry.GetTransform(Target), model.impact,
                Radius(attack), (float)(model.until - now), model.windup, Enraged, model.until);
        }

        internal void ResumeAuthority()
        {
            if(model != null && model.target != 0 && Player(model.target) && !_attackers.Contains(model.target))
            {
                _attackers.Add(model.target);
                _lastHit[model.target] = Time.time;
            }
        }

        private void Tick(double now)
        {
            if(State == Phase.Dead)
            {
                if(now >= model.until) ResetEncounter();
                return;
            }

            for(int i = _attackers.Count - 1; i >= 0; --i)
                if(!Player(_attackers[i]))
                {
                    _lastHit.Remove(_attackers[i]);
                    _attackers.RemoveAt(i);
                }

            if(_attackers.Count == 0)
            {
                if(State != Phase.Idle) ResetEncounter();
                return;
            }

            int next = _attackers[0];
            if(model.target != next || State == Phase.Idle || (State == Phase.Recovery && now >= model.until))
            {
                model.target = next;
                BeginAttack(now, Player(next).position);
            }
            else if(State == Phase.Charging && now >= model.until)
            {
                ResolveAttack();
                SetPhase(Phase.Recovery, now + (Enraged ? 0.65 : 1.2));
            }
        }

        private void ResetEncounter()
        {
            model.sequence = 0;
            model.target   = 0;
            _health.Resurrect();
            SetPhase(Phase.Idle, 0);
        }

        private void BeginAttack(double now, Vector3 point)
        {
            point.y = transform.position.y;
            bool close = (point - transform.position).sqrMagnitude <= slamRadius * slamRadius;
            var attack = (model.sequence++ % 3) switch
                         {
                             1 when close => Attack.Slam,
                             2            => Attack.Overcharge,
                             _            => Attack.Pulse
                         };
            model.attack = (int)attack;
            model.impact = attack == Attack.Slam ? transform.position : point;
            model.windup = attack == Attack.Pulse ? 0.75f : 1.35f;
            SetPhase(Phase.Charging, now + model.windup);
        }

        private float Radius(Attack attack) => attack switch
                                               {
                                                   Attack.Slam => slamRadius, Attack.Overcharge => overloadRadius, _ => 1.65f
                                               };

        private void ResolveAttack()
        {
            var   attack = (Attack)model.attack;
            float radius = Radius(attack);
            foreach(int id in _attackers)
            {
                var player = Player(id);
                if(!player) continue;
                var delta = player.position - model.impact;
                delta.y = 0;
                if(delta.sqrMagnitude > radius * radius) continue;
                _combat.BroadcastHit(new CombatHitData
                                     {
                                         TargetEntityID = id,
                                         Damage         = stats.BaseDamage * (attack == Attack.Pulse ? 1f : 1.6f),
                                         DamageType     = DamageType.SkillArea
                                     });
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            var old = Gizmos.matrix;
            Gizmos.matrix = Matrix4x4.TRS(transform.position, Quaternion.identity, new Vector3(1, 0.01f, 1));
            Gizmos.DrawWireSphere(Vector3.zero, arenaRadius);
            Gizmos.matrix = old;
        }
    }
}
