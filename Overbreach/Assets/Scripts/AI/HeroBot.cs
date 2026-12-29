using Boss;
using TowerSystem;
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
    // Only the host attaches this component. Replicas use normal hero transform and combat sync.
    public sealed class HeroBot : MonoBehaviour
    {
        private CharacterCore   _hero;
        private BotTactics      _tactics;
        private TowerController _towerTarget;
        private bool            _escaping;
        private float           _nextEscape;

        private Vector3 Home => _home ? _home.position :
            _routes.GetWaypoint(_assignedLane, _hero.PlayerTeam == Team.Blue ? 1 :
                _routes.GetWaypointCount(_assignedLane) - 2) ?? transform.position;

        private          MatchManager                       _match;
        private          IWaypointService                   _routes;
        private          LaneType                           _lane, _assignedLane;
        private          EconomyManager                     _economy;
        private          Transform                          _home;
        private          float                              _nextStrategy, _nextSkill, _nextDodge, _reaction, _turnSpeed, _aimError;
        private          bool                               _retreating,   _kiting,    _defending;
        private          Vector3                            _threat;
        private          int                                _nearbyEnemies;
        private          bool                               _ranged, _attacking;
        private          float                              _nextThink;
        private          Vector3                            _destination, _velocity;
        private          Core.Systems.GameplayActionManager _actions;
        private          Vector3                            _centre, _advance;
        private          CharacterCore                      _watch;
        private          float                              _sideOffset,  _yawVelocity,  _desiredError, _openingLimit;
        private          float                              _engageUntil, _observeUntil, _nextShift,    _shift;
        private          bool                               _opening,     _holdingRange;
        private          Collider                           _target;
        private          Collider[]                         _hits = new Collider[64];
        private          NavMeshPath                        _path;
        private readonly PathProgress                       _progress = new();
        private          float                              _detourUntil, _ignoreUntil;
        private          Collider                           _ignored;
        private readonly Vector3[]                          _corners = new Vector3[32];

        internal void Initialize(CharacterCore hero,    IWaypointService routes, LaneType lane,       MatchManager                       match,
            EconomyManager                     economy, Transform        home,   int      difficulty, Core.Systems.GameplayActionManager actions)
        {
            // NavMeshPath allocates native state and cannot run in a MonoBehaviour constructor.
            _path      = new NavMeshPath();
            _routes    = routes;
            _lane      = _assignedLane = lane;
            _home      = home;
            _reaction  = difficulty switch { 0 => 0.55f, 2 => 0.15f, _ => 0.3f };
            _turnSpeed = difficulty switch { 0 => 180f, 2  => 540f, _  => 320f };
            _economy   = economy;
            _match     = match;
            _ranged    = hero.CombatSystem is ArcherCombat or CasterCombat or MageCombat;
            int slot = (hero.ParticipantId - (int)LobbyManager.FirstBotId) % LobbyManager.TeamCapacity;
            _sideOffset   = (slot % 2 == 0 ? 1f : -1f) * (2.1f + slot * 0.17f);
            _actions      = actions;
            _opening      = LaneRoute.TryMeetingPoint(routes, lane, hero.PlayerTeam, out _centre, out _advance, out float travel);
            _openingLimit = travel / 5f + 6f; // Fallback if the first wave is intercepted.
            _destination  = transform.position;
            _progress.Reset(transform.position, Time.time, 0);
            _tactics                             =  new BotTactics(hero, _ranged);
            hero.HealthController.DamageReceived += _tactics.DamageTaken;
            _hero                                =  hero;
        }

        private void OnDestroy()
        {
            if(_hero && _hero.HealthController) _hero.HealthController.DamageReceived -= _tactics.DamageTaken;
        }

        private void Update()
        {
            if(!_hero || !_hero.RealtimeView.isOwnedLocallySelf) return;
            if(!_match || _match.CurrentState != MatchState.InGame || _hero.HealthController.IsDead)
            {
                _hero.StateMachine.SetBotMovement(Vector2.zero);
                Attack(false);
                _destination = transform.position;
                _target      = null;
                _detourUntil = 0f;
                _escaping    = false;
                _towerTarget = null;
                _tactics.Reset();
                if(_hero.HealthController.IsDead) _opening = false;
                _watch        = null;
                _holdingRange = false;
                _velocity     = Vector3.zero;
                _yawVelocity  = _aimError       = _desiredError = 0f;
                _retreating   = _hero.BotRecall = _kiting       = false;
                _progress.Reset(transform.position, Time.time, 0);
                _nextThink = Time.time + (_hero.ParticipantId % 10) * 0.02f;
                return;
            }

            Vector3 position = transform.position;
            Vector3 chest    = position + Vector3.up * (_hero.CharacterController.height * 0.7f);
            if(_tactics.MustExit(position, _escaping))
            {
                if(!_escaping)
                {
                    _escaping   = true;
                    _velocity   = Vector3.zero;
                    _nextEscape = 0f;
                    Attack(false);
                    _hero.CombatSystem.CancelAllActions();
                }
                _target         = null;
                _towerTarget    = null;
                _watch          = null;
                _hero.BotRecall = _holdingRange = _kiting = false;
                _retreating     = true;
                _detourUntil    = 0f;
                if(Time.time >= _nextEscape)
                {
                    _destination = _tactics.Escape(position, Home);
                    _nextEscape  = Time.time + 0.2f;
                }
                _nextThink = Time.time + 0.25f;
            }
            else _escaping = false;
            if(!_escaping && _towerTarget && !_tactics.CanSiege(_towerTarget)) _nextThink = 0f;
            if(Time.time >= _nextThink)
            {
                _nextThink    = Time.time + _reaction;
                _desiredError = Random.Range(-1f, 1f) * Mathf.Max(0f, _reaction - 0.15f) * 3f;
                if(Time.time >= _detourUntil)
                {
                    Think(position, chest);
                    if(!_target)
                    {
                        _towerTarget = null;
                        _tactics.EndSiege();
                    }
                }
            }

            _aimError = Mathf.Lerp(_aimError, _desiredError, 1f - Mathf.Exp(-6f * Time.deltaTime));
            Vector3 move           = Vector3.ProjectOnPlane(_destination - position, Vector3.up);
            float   targetDistance = float.PositiveInfinity;
            bool    inRange        = false;
            if(_target && _target.enabled && _target.gameObject.activeInHierarchy)
            {
                var point = _target.ClosestPoint(chest);
                _hero.BotAimPoint = Vector3.Lerp(point, _target.bounds.center, 0.65f) + transform.right * _aimError;
                float range = _ranged ? 15f : 2.2f;
                targetDistance = Vector3.Distance(point, chest);
                if(_towerTarget && _ranged)
                {
                    targetDistance = Vector3.Distance(position, _towerTarget.transform.position);
                    range          = _towerTarget.Radius - 0.25f;
                }
                inRange       = targetDistance <= range && (!_towerTarget || _towerTarget.InAttackRange(position));
                _holdingRange = inRange && targetDistance <= range - (_holdingRange ? 0f : _ranged ? 1.5f : 0.3f);
            }
            else _holdingRange = false;

            Vector3 facing    = inRange ? Vector3.ProjectOnPlane(_hero.BotAimPoint - position, Vector3.up) : move;
            if(_watch) facing = Vector3.ProjectOnPlane(_watch.transform.position - position, Vector3.up);
            Steer(position, move, facing, inRange || _watch, targetDistance);
            if((_retreating || _kiting) && !_hero.BotRecall && move.sqrMagnitude > 1f && Time.time >= _nextDodge)
            {
                _nextDodge = Time.time + 1f;
                var     combat  = _hero.CombatSystem;
                var     dash    = combat is DragonKnightCombat ? transform.forward : _velocity.normalized;
                float   reach   = Mathf.Max(9f, combat.DashDuration * combat.DashSpeed);
                Vector3 landing = position + dash * reach;
                if(float.IsPositiveInfinity(_tactics.SafeDistance(position, landing)) &&
                   Vector3.Dot(dash, move.normalized) > 0.95f && _hero.CharacterController.isGrounded &&
                   NavMesh.SamplePosition(position, out var start, 1.5f, NavMesh.AllAreas) &&
                   NavMesh.SamplePosition(landing, out var end, 1.5f, NavMesh.AllAreas) &&
                   !NavMesh.Raycast(start.position, end.position, out _, NavMesh.AllAreas))
                    combat.OnMobilityInput();
            }
            bool aligned = inRange && Vector3.Angle(transform.forward, facing) < 18f;
            if(!inRange && _target && _hero.CombatSystem is AssassinCombat assassin &&
               Time.time >= _nextSkill && _target.GetComponentInParent<CharacterCore>())
            {
                _nextSkill = Time.time + _reaction;
                assassin.TryBotSkill(SkillType.Secondary);
            }
            if(aligned && !_towerTarget && Time.time >= _nextSkill)
            {
                _nextSkill = Time.time + _reaction;
                bool priority = _nearbyEnemies >= 3 || _target.GetComponentInParent<CharacterCore>() ||
                                _target.GetComponentInParent<GuardianMech>();
                var combat                                             = _hero.CombatSystem;
                if(combat is DruidCombat or RiftwalkerCombat) priority = false;
                if(!priority || !combat.TryBotSkill(SkillType.Ultimate))
                    combat.TryBotSkill(SkillType.Secondary);
            }
            Attack(aligned);
        }

        private void Think(Vector3 position, Vector3 chest)
        {
            if(Time.time >= _nextStrategy)
            {
                _nextStrategy = Time.time + 2f;
                Strategy();
            }
            var previous = _target;
            _target = FindEnemy(chest);
            if(previous != _target) _holdingRange = _kiting = false;
            bool wasKiting                        = _kiting;
            _kiting = false;
            _watch  = null;
            bool recallToDefend = _defending && _home && (_home.position - _threat).sqrMagnitude <= 35f * 35f &&
                                  (position - _threat).sqrMagnitude > 80f * 80f;
            var action = _tactics.Decide(position, _target, _defending, recallToDefend);
            _towerTarget    = action == BotTactics.Action.Siege ? _target.GetComponentInParent<TowerController>() : null;
            _retreating     = action == BotTactics.Action.Withdraw;
            _hero.BotRecall = action == BotTactics.Action.Recall;
            if(action is not (BotTactics.Action.Fight or BotTactics.Action.Siege))
            {
                _target       = null;
                _holdingRange = false;
            }
            if(_hero.BotRecall || action == BotTactics.Action.Wait)
            {
                if(_hero.BotRecall && recallToDefend && _hero.CombatSystem is RiftwalkerCombat rift)
                    rift.TryDefenseGate(_threat);
                _destination = position;
                return;
            }
            if(!_retreating && !_towerTarget) Support(position);
            if(_opening && !_retreating && !_defending && OpeningMove(position))
            {
                _target       = null;
                _holdingRange = false;
                _progress.Reset(position, Time.time, 0);
                return;
            }
            var goal = _target ? _target.ClosestPoint(chest) : _defending ? _threat : LaneGoal(position);
            if(_retreating)
            {
                _target = null;
                goal    = _tactics.Refuge(position, Home);
            }
            else if(_target && !_towerTarget && _ranged && (goal - chest).sqrMagnitude < (wasKiting ? 64f : 25f))
            {
                var back = Vector3.ProjectOnPlane(chest - goal, Vector3.up).normalized;
                if(NavMesh.SamplePosition(position + back * 4f, out var retreat, 1.5f, NavMesh.AllAreas))
                {
                    goal    = retreat.position;
                    _kiting = true;
                }
            }
            float distance = Vector3.Distance(position, goal);
            var step = _progress.Check(position, Time.time, _target ? _target.GetComponentInParent<HealthController>().EntityID : 0,
                !_attacking && distance > 1f, distance);
            if(step == RecoveryStep.Abandon && _target)
            {
                _ignored     = _target;
                _ignoreUntil = Time.time + 3f;
                _target      = null;
                goal         = LaneGoal(position);
            }
            if(step == RecoveryStep.Sidestep)
            {
                var side                                = Vector3.Cross(Vector3.up, goal - position).normalized * 2f;
                if((_hero.ParticipantId & 1) != 0) side = -side;
                if(NavMesh.SamplePosition(position + side, out var hit, 1f, NavMesh.AllAreas) ||
                   NavMesh.SamplePosition(position - side, out hit, 1f, NavMesh.AllAreas))
                {
                    _target      = null;
                    _destination = hit.position;
                    _detourUntil = Time.time + 0.6f;
                    return;
                }
            }
            _destination = NextCorner(position, goal);
        }

        private void Support(Vector3 position)
        {
            var combat = _hero.CombatSystem;
            if(combat is not (DruidCombat or PaladinCombat or EngineerCombat)) return;
            bool             repair = combat is EngineerCombat;
            float            range  = combat is PaladinCombat ? 8f : 16f;
            int              count  = Physics.OverlapSphereNonAlloc(position, range, _hits, ~0, QueryTriggerInteraction.Ignore);
            HealthController ally   = null;
            float            lowest = repair ? 0.9f : 0.65f;
            for(int i = 0; i < count; i++)
            {
                var shape = _hits[i];
                if(shape.GetComponentInParent<ITeamable>()?.Team != _hero.PlayerTeam) continue;
                var hp = shape.GetComponentInParent<HealthController>();
                if(!hp || hp.IsDead || hp.MaxHealth <= 0 ||
                   (repair ? !hp.GetComponent<TowerSync>() : !hp.GetComponent<CharacterCore>())) continue;
                float fraction = hp.CurrentHealth / hp.MaxHealth;
                if(fraction >= lowest) continue;
                lowest = fraction;
                ally   = hp;
            }
            if(ally) combat.TryBotSkill(repair ? SkillType.Secondary : SkillType.Ultimate, ally.transform.position);
        }

        private void Strategy()
        {
            var perks = _hero.Perks;
            if(!perks.AtCap) perks.SetTotalXp(_economy.GetMatchXp(_hero));
            while(perks.Pending)
                if(!perks.TryChoose(perks.PendingLevel, (_hero.ParticipantId + perks.PendingLevel) % 2))
                    break;

            _defending = false;
            _lane      = _assignedLane;
            // Side-lane bots rotate to help a nearby teammate facing multiple heroes.
            if(!_opening && _assignedLane != LaneType.Mid)
            {
                foreach(var ally in PlayerRegistry.Players)
                {
                    if(!ally || ally == _hero || ally.PlayerTeam != _hero.PlayerTeam || ally.HealthController.IsDead ||
                       (ally.transform.position - transform.position).sqrMagnitude > 65f * 65f) continue;
                    int attackers = 0;
                    foreach(var enemy in PlayerRegistry.Players)
                    {
                        if(!enemy || enemy.PlayerTeam == Team.Neutral || enemy.PlayerTeam == _hero.PlayerTeam ||
                           enemy.HealthController.IsDead || enemy.CombatSystem is AssassinCombat { Hidden: true }) continue;
                        if((ally.transform.position - enemy.transform.position).sqrMagnitude < 16f * 16f) attackers++;
                    }
                    if(attackers < 2) continue;
                    _defending = true;
                    _threat    = ally.transform.position;
                    break;
                }
            }
            if(!_home) return;
            int   n    = Physics.OverlapSphereNonAlloc(_home.position, 35f, _hits, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for(int i = 0; i < n; i++)
            {
                var shape = _hits[i];
                var team  = shape.GetComponentInParent<ITeamable>()?.Team ?? Team.Neutral;
                if(team == Team.Neutral || team == _hero.PlayerTeam) continue;
                var health = shape.GetComponentInParent<HealthController>();
                if(!health || health.IsDead || health.TryGetComponent<AssassinCombat>(out var stealth) && stealth.Hidden) continue;
                var minion = health.GetComponent<MinionSync>();
                if(minion ? !minion.IsActive : !health.GetComponent<CharacterCore>()) continue;
                float d = (shape.transform.position - _home.position).sqrMagnitude;
                if(d >= best) continue;
                best       = d;
                _defending = true;
                _threat    = shape.transform.position;
                _lane      = minion ? minion.CurrentLane : _assignedLane;
            }
        }

        // During the opening, commit to a short trade or hold distance instead of chasing every sighting.
        private bool OpeningMove(Vector3 position)
        {
            if(_match.StateElapsed >= _openingLimit || WaveReachedCentre())
            {
                _opening = false;
                return false;
            }

            float distance = Vector3.Distance(position, _centre);
            if(_target && !_target.GetComponentInParent<CharacterCore>()) return false;
            if(distance > 55f) return false;

            CharacterCore opponent = null;
            float         nearest  = 32f;
            int           allies   = 0, enemies = 0;
            foreach(var player in PlayerRegistry.Players)
            {
                if(!player || player == _hero || !player.IsInitialized || player.HealthController.IsDead ||
                   player.PlayerTeam == Team.Neutral) continue;
                var   delta = player.transform.position - position;
                float d     = delta.magnitude;
                if(player.PlayerTeam == _hero.PlayerTeam)
                {
                    if(d < 22f) allies++;
                    continue;
                }
                if(d > 32f || player.CombatSystem is AssassinCombat { Hidden: true } ||
                   ProjectileAim.WorldHit(new Ray(position, delta), d, 0f, transform, _hero.PlayerTeam, out _)) continue;
                enemies++;
                if(d >= nearest) continue;
                nearest  = d;
                opponent = player;
            }

            if(!opponent && _actions && _actions.TryOpeningTower(_hero, _centre, out var site))
            {
                _destination = NextCorner(position, site);
                return true;
            }
            if(!opponent && distance > 18f) return false;

            var side    = Vector3.Cross(Vector3.up, _advance);
            var station = _centre - _advance * (_ranged ? 8f : 4f) + side * _sideOffset;
            if(opponent)
            {
                float hp         = _hero.HealthController.CurrentHealth / Mathf.Max(1f, _hero.HealthController.MaxHealth);
                float theirHp    = opponent.HealthController.CurrentHealth / Mathf.Max(1f, opponent.HealthController.MaxHealth);
                bool  outmatched = enemies > allies + 1 || hp < 0.50f;
                if(Time.time >= _observeUntil && Time.time >= _engageUntil)
                {
                    bool trade = !outmatched && (allies + 1 > enemies || hp > theirHp + 0.15f ||
                                                 Random.value < (_ranged ? 0.65f : 0.48f));
                    _engageUntil  = Time.time + (trade ? Random.Range(2.4f, 4.2f) : 0f);
                    _observeUntil = _engageUntil + Random.Range(2.5f, 5f);
                }
                bool threatened = nearest < (_ranged ? 6f : 3.5f);
                bool engage = !outmatched && Time.time < _engageUntil &&
                              Vector3.Distance(opponent.transform.position, _centre) < 20f;
                if(threatened || engage)
                {
                    if(_target) return false;
                    _destination = NextCorner(position, opponent.transform.position);
                    return true;
                }
                _watch = opponent;
                float spacing = outmatched ? 20f : _ranged ? 17f : 12f;
                var   toward  = Vector3.ProjectOnPlane(opponent.transform.position - position, Vector3.up).normalized;
                if(nearest < spacing - 1.5f)
                    station                              = position - toward * Mathf.Min(5f, (spacing - nearest) * 0.6f);
                else if(nearest <= spacing + 2f) station = position;
                else if(Vector3.Dot(station - position, toward) > 0f)
                    station  = Vector3.MoveTowards(position, station, (nearest - spacing) * 0.5f);
                else station = position;
            }
            if(Time.time >= _nextShift)
            {
                _shift     = Random.Range(-1.7f, 1.7f);
                _nextShift = Time.time + Random.Range(2f, 4f);
            }
            var goal = station == position ? position : station + side * _shift;
            _destination = Vector3.ProjectOnPlane(goal - position, Vector3.up).sqrMagnitude < 0.6f
                ? position : NextCorner(position, goal);
            return true;
        }

        private bool WaveReachedCentre()
        {
            int count = Physics.OverlapSphereNonAlloc(_centre, 12f, _hits, ~0, QueryTriggerInteraction.Ignore);
            for(int i = 0; i < count; i++)
            {
                var unit = _hits[i].GetComponentInParent<MinionSync>();
                if(unit && unit.IsActive && unit.CurrentLane == _assignedLane) return true;
            }
            return false;
        }

        private void Steer(Vector3 position, Vector3 move, Vector3 facing, bool aiming, float targetDistance)
        {
            float dt         = Time.deltaTime;
            float maxSpeed   = _hero.StateMachine.MoveSpeed;
            float distance   = move.magnitude;
            float speed      = Mathf.Min(maxSpeed, Mathf.Max(0f, distance - 0.15f) * 3.5f);
            if(_watch) speed = Mathf.Min(speed, maxSpeed * 0.58f);
            if(!_kiting && _target)
            {
                float remaining = targetDistance - (_ranged ? (_towerTarget ? _towerTarget.Radius - 2.3f : 13f) : 1.45f);
                speed = Mathf.Min(speed, Mathf.Max(0f, remaining) * 4f);
            }
            float clearance = _escaping ? float.PositiveInfinity : _tactics.MovementLimit(position, _destination);
            if(clearance < 1f) _progress.Reset(position, Time.time, 0);
            speed = Mathf.Min(speed, clearance * 3f);
            if((_holdingRange && !_kiting) || _hero.BotRecall || _hero.CombatSystem.IsCasting) speed = 0f;
            if(dt > 0f && facing.sqrMagnitude > 0.001f && (aiming || (speed > 0.5f && distance > 0.45f)))
            {
                float yaw = Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg;
                float next = Mathf.SmoothDampAngle(transform.eulerAngles.y, yaw, ref _yawVelocity,
                    aiming ? 0.10f : 0.16f, _turnSpeed, dt);
                transform.rotation = Quaternion.Euler(0f, next, 0f);
            }
            else _yawVelocity = 0f;

            // Slow into a turn and accelerate out of it. Combat still permits strafing.
            if(!aiming && !_escaping) speed *= Mathf.Clamp01(Vector3.Dot(transform.forward, move.normalized) + 0.12f);
            float acceleration              = speed < _velocity.magnitude ? 45f : 30f;
            _velocity = Vector3.MoveTowards(_velocity, move.normalized * speed, acceleration * dt);
            if(!_escaping && _tactics.MovementLimit(position, position + _velocity * dt) < float.PositiveInfinity)
                _velocity = Vector3.zero;
            if(_hero.BotRecall || _hero.CombatSystem.IsCasting || maxSpeed <= 0.01f) _velocity = Vector3.zero;
            var input                                                                          = transform.InverseTransformDirection(_velocity) / Mathf.Max(0.01f, maxSpeed);
            _hero.StateMachine.SetBotMovement(Vector2.ClampMagnitude(new Vector2(input.x, input.z), 1f));
        }

        private void Attack(bool pressed)
        {
            if(_attacking == pressed) return;
            _attacking = pressed;
            _hero.CombatSystem.SetMainAttackInput(pressed);
        }

        private Collider FindEnemy(Vector3 chest)
        {
            float range = _ranged ? 18f : 11f;
            int   count;
            while((count = Physics.OverlapSphereNonAlloc(chest, 24f, _hits, ~0, QueryTriggerInteraction.Ignore)) == _hits.Length)
                System.Array.Resize(ref _hits, _hits.Length * 2);

            Collider best    = null;
            float    nearest = float.MaxValue;
            _nearbyEnemies = 0;
            for(int i = 0; i < count; i++)
            {
                var shape = _hits[i];
                if(shape == _ignored && Time.time < _ignoreUntil) continue;
                var team = shape.GetComponentInParent<ITeamable>()?.Team ?? Team.Neutral;
                if(team == _hero.PlayerTeam) continue;
                if(team == Team.Neutral && (!shape.GetComponentInParent<GuardianMech>() ||
                                            _defending || _hero.HealthController.CurrentHealth < _hero.HealthController.MaxHealth * 0.65f)) continue;
                var health = shape.GetComponentInParent<HealthController>();
                if(!health || !health.isActiveAndEnabled || health.IsDead || health.EntityID == 0) continue;
                if(health.TryGetComponent<AssassinCombat>(out var assassin) && assassin.Hidden) continue;
                if(health.TryGetComponent<MinionAICore>(out var unit) &&
                   (!unit.MinionSync.IsActive || (!_ranged && unit.IsFlying))) continue;
                var   delta    = shape.ClosestPoint(chest) - chest;
                float distance = delta.magnitude;
                var   tower    = health.GetComponent<TowerController>();
                if(tower)
                {
                    if(!_tactics.CanSiege(tower) || !float.IsPositiveInfinity(
                           _tactics.SafeDistance(transform.position, tower.transform.position, tower))) continue;
                }
                else if(distance > range || !_tactics.SafeToFight(transform.position, health.transform.position)) continue;
                if(ProjectileAim.WorldHit(new Ray(chest, delta), distance, 0f,
                       transform, _hero.PlayerTeam, out _)) continue;
                _nearbyEnemies++;
                float score                                                                          = distance;
                if(tower && health.CurrentHealth <= _hero.StatsController.Damage.Value * 0.7f) score -= 12f;
                if(health.GetComponent<CharacterCore>()) score                                       -= 3f;
                if(health.CurrentHealth < health.MaxHealth * 0.3f) score                             -= 2f;
                if(shape == _target) score                                                           -= 2.5f;
                if(team == Team.Neutral) score                                                       += 8f;
                if(score >= nearest) continue;
                nearest = score;
                best    = shape;
            }
            return best;
        }

        private Vector3 LaneGoal(Vector3 position)
        {
            if(!LaneRoute.TryProject(_routes, _lane, _hero.PlayerTeam, position, out var closest, out int index))
                return position;
            // The first node is inside the friendly base. Head for the wave spawn instead.
            int first = _hero.PlayerTeam == Team.Red ? _routes.GetWaypointCount(_lane) - 2 : 1;
            if(index != first && (position - closest).sqrMagnitude > 36f) return closest;
            var goal = _routes.GetWaypoint(_lane, index) ?? closest;
            if((goal - position).sqrMagnitude > 9f) return goal;
            return _routes.GetWaypoint(_lane, index + (_hero.PlayerTeam == Team.Red ? -1 : 1)) ?? goal;
        }

        private Vector3 NextCorner(Vector3 position, Vector3 goal)
        {
            if(!NavMesh.SamplePosition(position, out var start, 3f, NavMesh.AllAreas) ||
               !NavMesh.SamplePosition(goal, out var end, 5f, NavMesh.AllAreas) ||
               !NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, _path)) return goal;
            int count = _path.GetCornersNonAlloc(_corners);
            for(int i = 1; i < count; i++)
                if(Vector3.ProjectOnPlane(_corners[i] - position, Vector3.up).sqrMagnitude > 0.36f)
                    return _corners[i];
            return goal;
        }
    }
}
