using System.Collections.Generic;
using AI.Navigation;
using Character;
using Character.Combat;
using Core.Managers;
using Enums;
using Interfaces;
using UnityEngine;
using UnityEngine.AI;

namespace AI
{
    internal sealed class MinionTargeting
    {
        private struct Candidate
        {
            public HealthController Health;
            public Collider         Shape;
            public MinionAICore     Unit;
            public bool             Ally;
            public float            Distance;
            public Vector3          Position => Health.transform.position;
            public MinionType       Type     => Unit != null ? Unit.MinionCombat.MinionType : 0;
            public int              Slots    => Type is MinionType.Golem or MinionType.Caraxes || Shape.gameObject.layer == TowerLayer ? 12 : 8;
        }

        private readonly static int             TowerLayer = LayerMask.NameToLayer("Tower");
        private readonly        MinionAICore    _core;
        private readonly        AttackSlots     _slots;
        private readonly        List<Candidate> _nearby     = new(32);
        private readonly        List<Vector3>   _directions = new(32);
        private readonly        HashSet<int>    _seen       = new();
        private                 Collider[]      _hits       = new Collider[64];
        private                 Candidate       _target;
        private                 int             _id,          _ignored,    _focus,     _slot = -1;
        private                 float           _ignoreUntil, _focusUntil, _nextFocus, _nextAim, _nextRetreat, _retreatUntil;
        private                 Vector3         _aim,         _retreat;
        private                 Transform       _frontLine;
        private                 float           _nextSlotCheck;
        private                 bool            _focusChanged;
        private                 Vector3         Position => _core.transform.position;
        private                 MinionType      Role     => _core.MinionCombat.MinionType;
        public                  Transform       Target   => _target.Shape != null ? _target.Shape.transform : null;
        public                  int             TargetId => _id;

        public bool Valid => _id != 0 && _target.Shape != null && _target.Shape.enabled &&
                             _target.Health != null && _target.Health.isActiveAndEnabled &&
                             !_target.Health.IsDead && _target.Health.EntityID == _id && !Concealed(_target.Health);

        private static bool Concealed(HealthController health) =>
            health.TryGetComponent<AssassinCombat>(out var assassin) && assassin.Hidden;

        public float Distance       => SurfaceDistance(_target.Shape);
        public bool  WaitingForSlot => Role == MinionType.Fighter && _id != 0 && _slot < 0;
        public bool  Retreating     => Time.time < _retreatUntil && (_retreat - Position).sqrMagnitude > 0.25f;

        public MinionTargeting(MinionAICore core, AttackSlots slots)
        {
            _core  = core;
            _slots = slots;
        }

        public void Clear()
        {
            _slots.Release(_id, _slot);
            _nextPriorityScan = 0;
            _slot             = -1;
            _target           = default;
            _frontLine        = null;
            _id               = 0;
            _aim              = Vector3.zero;
            _nextAim          = _retreatUntil = 0;
        }

        public void Reset()
        {
            Clear();
            _focus        = _ignored     = 0;
            _nextFocus    = _nextRetreat = _ignoreUntil = _focusUntil = 0;
            _focusChanged = false;
            _nearby.Clear();
        }

        public void IgnoreCurrent()
        {
            _ignored     = _id;
            _ignoreUntil = Time.time + 4f;
            _focus       = 0;
            Clear();
        }

        public void Provoke(int attacker, Vector3 source, Vector3 victim)
        {
            if(Time.time < _nextFocus ||
               !MinionTactics.CanDefend(Role, Vector3.Distance(Position, source), Vector3.Distance(Position, victim))) return;
            _focus        = attacker;
            _focusUntil   = Time.time + MinionTactics.FocusDuration;
            _nextFocus    = Time.time + MinionTactics.AggroCooldown;
            _focusChanged = true;
        }

        // Resolve damage events on the next AI tick, outside the combat broadcast callback.
        public bool RefreshFocus()
        {
            if(_focus == 0) return false;
            if(Time.time >= _focusUntil)
            {
                _focus        = 0;
                _focusChanged = true;
            }
            if(!_focusChanged) return false;
            _focusChanged = false;
            int previous = _id;
            // Defensive aggro must not pull a unit away from an ongoing fight.
            bool engaged = Valid && Distance <= _core.AttackRange + 0.5f;
            Scan(engaged);
            return previous != _id;
        }

        private float SurfaceDistance(Collider shape)
        {
            var delta = shape.ClosestPoint(Position) - Position;
            delta.y = 0;
            return delta.magnitude;
        }

        private void Gather()
        {
            _nearby.Clear();
            _seen.Clear();
            int count;
            while((count = Physics.OverlapSphereNonAlloc(Position, _core.DetectionRadius, _hits,
                      _core.TargetLayer, QueryTriggerInteraction.Ignore)) == _hits.Length)
                System.Array.Resize(ref _hits, _hits.Length * 2);

            for(int i = 0; i < count; i++)
            {
                var  shape = _hits[i];
                var  team  = shape.GetComponentInParent<ITeamable>()?.Team ?? Team.Neutral;
                bool ally  = team == _core.MinionSync.Team;
                if(team == Team.Neutral || shape.transform.IsChildOf(_core.transform)) continue;
                if(ally && Role is not (MinionType.Healer or MinionType.Mage)) continue;
                var health = shape.GetComponentInParent<HealthController>();
                if(health == null || !health.isActiveAndEnabled || health.IsDead || health.EntityID == 0 ||
                   Concealed(health) || (health.EntityID == _ignored && Time.time < _ignoreUntil) || !_seen.Add(health.EntityID)) continue;
                var unit = health.GetComponent<MinionAICore>();
                if(unit != null && (!unit.MinionSync.IsActive ||
                                    (unit.IsFlying && _core.MinionCombat.AttackType == MinionAttackType.Melee))) continue;
                _nearby.Add(new Candidate
                            {
                                Shape    = shape, Health = health, Ally = ally, Unit = unit,
                                Distance = SurfaceDistance(shape)
                            });
            }
        }

        private float SupportScore(Candidate ally)
        {
            int wounded = 0;
            foreach(var other in _nearby)
            {
                if(other.Health == ally.Health ||
                   (other.Position - ally.Position).sqrMagnitude > _core.HealRadius * _core.HealRadius) continue;
                if(other.Ally && other.Health.CurrentHealth < other.Health.MaxHealth) wounded++;
            }
            float ratio = ally.Health.CurrentHealth / Mathf.Max(1f, ally.Health.MaxHealth);
            return MinionTactics.AllyScore(ally.Type, ratio, wounded, ally.Distance, ally.Health.EntityID == _id);
        }

        private float AttackScore(Candidate enemy)
        {
            if(enemy.Health.EntityID == _focus && Time.time < _focusUntil) return 10000f;
            float score = MinionTactics.EnemyScore(Role, enemy.Unit != null && enemy.Unit.IsFlying, enemy.Distance);
            if(enemy.Unit != null)
                score += MinionTactics.Priority(Role, enemy.Unit.MinionCombat.AttackType, enemy.Unit.IsFlying,
                    enemy.Unit.MinionCombat.Data.Category == MinionCategory.Special);
            if(Role == MinionType.Caraxes)
            {
                foreach(var other in _nearby)
                    if((other.Position - enemy.Position).sqrMagnitude <= 16f)
                        score += 4f;
                if(enemy.Distance <= _core.AttackRange) score += 5f;
            }
            return score;
        }

        // Check the small player registry between regular scans, even while pursuing a distant target.
        public bool TryEngagePlayer()
        {
            if(Role != MinionType.Fighter || (Valid && Distance <= _core.AttackRange)) return false;
            var       players  = PlayerRegistry.Players;
            var       position = Position;
            float     nearest  = _core.AttackRange;
            Candidate chosen   = default;
            for(int i = 0; i < players.Count; i++)
            {
                var player = players[i];
                if(!player || player.CombatSystem is AssassinCombat { Hidden: true } || player.PlayerTeam == Team.Neutral || player.PlayerTeam == _core.MinionSync.Team) continue;
                var shape = player.CharacterController;
                if(!shape || !shape.enabled || (_core.TargetLayer.value & (1 << shape.gameObject.layer)) == 0 ||
                   shape.bounds.SqrDistance(position) > nearest * nearest) continue;
                var health = player.HealthController;
                if(!health || !health.isActiveAndEnabled || health.IsDead || health.EntityID == 0) continue;
                float distance = SurfaceDistance(shape);
                if(distance > nearest) continue;
                nearest = distance;
                chosen  = new Candidate { Shape = shape, Health = health, Distance = distance };
            }
            if(chosen.Health == null) return false;
            Select(chosen);
            return true;
        }

        public bool Scan(bool inRangeOnly = false)
        {
            Gather();
            float     best   = float.NegativeInfinity;
            Candidate chosen = default;
            foreach(var candidate in _nearby)
            {
                if(candidate.Ally != (Role == MinionType.Healer)) continue;
                if(inRangeOnly && candidate.Distance > _core.AttackRange) continue;
                float score = candidate.Ally ? SupportScore(candidate) : AttackScore(candidate);
                if(score <= best) continue;
                best   = score;
                chosen = candidate;
            }

            if(chosen.Health == null)
            {
                if(inRangeOnly && Valid) return true;
                Clear();
                return false;
            }
            Select(chosen);
            return true;
        }

        private void Select(Candidate chosen)
        {
            if(_id != chosen.Health.EntityID)
            {
                bool fresh = _id == 0;
                Clear();
                _id = chosen.Health.EntityID;
                if(fresh && Role != MinionType.Healer &&
                   LaneRoute.TryProject(_core.WaypointService, _core.MinionSync.CurrentLane, _core.MinionSync.Team,
                       Position, out var point, out _) &&
                   NavMesh.SamplePosition(point, out var hit, _core.WaypointThreshold, _core.Agent.areaMask))
                    _core.LeashAnchor = hit.position;
            }
            _target = chosen;
            if(Role == MinionType.Fighter && _slot < 0)
                _slot = _slots.Reserve(_id, chosen.Slots, Position - chosen.Position);
            _nextSlotCheck = Time.time + 0.4f;
        }

        // Re-evaluate backline targets as they enter sight without interrupting a swing.
        private float _nextPriorityScan;

        public void RefreshPriority()
        {
            if(Role is not (MinionType.Sharpshooter or MinionType.Assassin) || !Valid ||
               Time.time < _nextPriorityScan || Distance <= _core.AttackRange) return;
            _nextPriorityScan = Time.time + 0.35f;
            Scan();
        }

        public void RefreshSlots()
        {
            if(WaitingForSlot && Valid && Distance > _core.AttackRange && Time.time >= _nextSlotCheck) Scan();
        }

        public Vector3 Approach(out bool ready)
        {
            ready = Distance <= _core.AttackRange;
            if(Retreating)
            {
                ready = false;
                return _retreat;
            }
            var surface = _target.Shape.ClosestPoint(Position);
            surface.y = Position.y;
            if(Role == MinionType.Mage)
                return MinionTactics.MagePosition(Position, surface,
                    _frontLine != null ? _frontLine.position : (Vector3?)null, _core.AttackRange);
            if(ready) return Position;
            if(Role != MinionType.Fighter || _slot < 0 || _target.Health.TryGetComponent<CharacterCore>(out _)) return surface;

            var dir    = AttackSlots.Direction(_slot, _target.Slots);
            var bounds = _target.Shape.bounds;
            var edge   = _target.Shape.ClosestPoint(bounds.center + dir * (bounds.extents.magnitude + 1f));
            edge.y = Position.y;
            var slot = edge + dir * (_core.AttackRange * 0.65f);
            return MinionTactics.FighterApproach(Position, surface, slot, _core.AttackRange);
        }

        public bool TryRetreat()
        {
            if(Role != MinionType.Mage || Time.time < _nextRetreat || !_core.Agent.isOnNavMesh) return false;
            _nextRetreat = Time.time + 0.3f;
            Gather();
            _frontLine = null;
            float   closestFighter = Distance;
            float   nearest        = float.PositiveInfinity;
            Vector3 away           = Vector3.zero;
            foreach(var unit in _nearby)
            {
                if(unit.Ally && unit.Type == MinionType.Fighter)
                {
                    float toEnemy = Vector3.Distance(unit.Position, _target.Position);
                    if(toEnemy < closestFighter && toEnemy < _core.AttackRange * 0.75f)
                    {
                        closestFighter = toEnemy;
                        _frontLine     = unit.Health.transform;
                    }
                }
                if(unit.Ally || unit.Distance >= nearest || unit.Shape.gameObject.layer == TowerLayer) continue;
                nearest = unit.Distance;
                away    = Position - unit.Position;
            }
            away.y = 0;
            if(!MinionTactics.ShouldRetreat(Role, nearest) || away.sqrMagnitude < 0.001f) return false;
            var goal = Position + away.normalized * 3f;
            if(_frontLine != null)
            {
                var behind = _frontLine.position + away.normalized * 2f - Position;
                behind.y = 0;
                if(Vector3.Dot(behind.normalized, away.normalized) > 0.7f)
                    goal = Position + behind.normalized * 3f;
            }
            if(!NavMesh.SamplePosition(goal, out var hit, 1f, _core.Agent.areaMask) ||
               Vector3.Distance(hit.position, _core.LeashAnchor) >= _core.MaxChaseDistance ||
               _core.Agent.Raycast(hit.position, out _)) return false;
            _retreat      = hit.position;
            _retreatUntil = Time.time + 0.85f;
            _nextRetreat  = Time.time + 4f;
            return true;
        }

        public Vector3 Facing()
        {
            var primary = _target.Position - Position;
            primary.y = 0;
            if(Role != MinionType.Caraxes || _focus != 0) return primary;
            if(Time.time < _nextAim) return _aim;
            _nextAim = Time.time + 0.35f;
            Gather();
            _directions.Clear();
            foreach(var unit in _nearby)
            {
                if(unit.Distance > _core.AttackRange) continue;
                var dir = unit.Position - Position;
                dir.y = 0;
                _directions.Add(dir.normalized);
            }
            _aim = MinionTactics.BestCone(primary.normalized, _directions, _core.MinionCombat.Data.AoeConeAngle);
            return _aim;
        }
    }
}
