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
        private          CharacterCore                                     _hero;
        private          BotTeamPlan                                       _plan;
        private          BotTeamPlan.Member                                _member;
        private          bool                                              _rotating;
        private          GuardianMech                                      _mechIntent, _engagedMech;
        private          BotTactics                                        _tactics;
        private          BotProfile                                        _profile;
        private          BotDuel                                           _duel;
        private readonly System.Collections.Generic.List<HealthController> _visible = new(32);
        private          float                                             AttackRange => _ranged ? 15f : 2.2f;
        private          TowerController                                   _towerTarget;
        private          bool                                              _escaping;
        private          float                                             _nextEscape;

        private Vector3 Home => _home ? _home.position :
            _routes.GetWaypoint(_assignedLane, _hero.PlayerTeam == Team.Blue ? 1 :
                _routes.GetWaypointCount(_assignedLane) - 2) ?? transform.position;

        private          MatchManager                       _match;
        private          IWaypointService                   _routes;
        private          LaneType                           _lane, _assignedLane;
        private          EconomyManager                     _economy;
        private          Transform                          _home;
        private const    float                              ReactionInterval = 0.15f;
        private const    float                              TurnSpeed        = 540f;
        private          float                              _nextStrategy, _nextSkill, _nextDodge;
        private          bool                               _retreating,   _kiting,    _defending;
        private          Vector3                            _threat;
        private          int                                _nearbyEnemies;
        private          bool                               _ranged;
        private          float                              _nextThink;
        private          Vector3                            _destination, _velocity;
        private          Core.Systems.GameplayActionManager _actions;
        private          Vector3                            _centre, _advance;
        private          CharacterCore                      _watch;
        private          float                              _sideOffset,  _yawVelocity,  _openingLimit;
        private          float                              _engageUntil, _observeUntil, _nextShift, _shift;
        private          bool                               _opening,     _holdingRange;
        private          Collider                           _target;
        private          Collider[]                         _hits = new Collider[64];
        private          NavMeshPath                        _path;
        private readonly PathProgress                       _progress = new();
        private          float                              _detourUntil, _ignoreUntil;
        private          Collider                           _ignored;
        private readonly Vector3[]                          _corners = new Vector3[32];

        internal void Initialize(CharacterCore hero,    IWaypointService routes, LaneType                           lane, MatchManager match,
            EconomyManager                     economy, Transform        home,   Core.Systems.GameplayActionManager actions,
            BotTeamPlan                        plan)
        {
            // NavMeshPath allocates native state and cannot run in a MonoBehaviour constructor.
            _path = new NavMeshPath();
            _plan = plan;
            int seat = LobbyManager.IsBot((uint)hero.ParticipantId)
                ? hero.ParticipantId - (int)LobbyManager.FirstBotId
                : hero.ParticipantId % LobbyManager.TeamCapacity;
            _profile = new BotProfile(seat, hero.ClassData.ClassID);
            _duel    = new BotDuel(_profile);
            _member  = plan.Register(hero, lane, _profile);
            _routes  = routes;
            _lane    = _assignedLane = lane;
            _home    = home;
            _economy = economy;
            _match   = match;
            _ranged  = hero.CombatSystem is ArcherCombat or CasterCombat or MageCombat;
            int slot = seat % LobbyManager.TeamCapacity;
            _sideOffset   = (slot % 2 == 0 ? 1f : -1f) * (2.1f + slot * 0.17f);
            _actions      = actions;
            _opening      = LaneRoute.TryMeetingPoint(routes, lane, hero.PlayerTeam, out _centre, out _advance, out float travel);
            _openingLimit = travel / 5f + 6f; // Fallback if the first wave is intercepted.
            _destination  = transform.position;
            _progress.Reset(transform.position, Time.time, 0);
            _tactics                             =  new BotTactics(hero, _ranged, _profile);
            hero.HealthController.DamageReceived += _tactics.DamageTaken;
            _hero                                =  hero;
        }

        private void OnDestroy()
        {
            _plan?.Unregister(_member);
            if(_hero && _hero.HealthController) _hero.HealthController.DamageReceived -= _tactics.DamageTaken;
        }

        private void Update()
        {
            if(!_hero || !_hero.IsBot || !_hero.RealtimeView.isOwnedLocallySelf) return;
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
                _duel.Reset();
                _mechIntent          = _engagedMech = null;
                _member.Refuge       = null;
                _member.Focus        = null;
                _hero.BotAimVelocity = Vector3.zero;
                if(_hero.HealthController.IsDead) _opening = false;
                _watch        = null;
                _holdingRange = false;
                _velocity     = Vector3.zero;
                _yawVelocity  = 0f;
                _retreating   = _hero.BotRecall = _kiting = false;
                _progress.Reset(transform.position, Time.time, 0);
                _nextThink = Time.time + (_hero.ParticipantId % 10) * 0.02f;
                return;
            }

            Vector3 position = transform.position;
            Vector3 chest    = position + Vector3.up * (_hero.CharacterController.height * 0.7f);
            if(_engagedMech && (_engagedMech.State == GuardianMech.Phase.Dead || !_engagedMech.InArena(position)))
            {
                _engagedMech = _mechIntent = null;
                _target      = null;
                _nextThink   = 0f;
            }
            bool towerDanger = _tactics.RefreshTowerDanger(position, _escaping);
            bool leaveArena  = _engagedMech && !HasMechPartner(_engagedMech, false);
            if(towerDanger || leaveArena)
            {
                if(!_escaping)
                {
                    _escaping     = true;
                    _member.Focus = null;
                    _member.Busy  = true;
                    _duel.EndFocus();
                    _velocity   = Vector3.zero;
                    _nextEscape = 0f;
                    Attack(false);
                    _hero.CombatSystem.CancelAllActions();
                }
                _member.Refuge  = null;
                _mechIntent     = null;
                _target         = null;
                _towerTarget    = null;
                _watch          = null;
                _hero.BotRecall = _holdingRange = _kiting = false;
                _retreating     = true;
                _detourUntil    = 0f;
                if(Time.time >= _nextEscape)
                {
                    _destination = towerDanger ? _tactics.Escape(position, Home) : NextCorner(position, Home);
                    _nextEscape  = Time.time + 0.2f;
                }
                _nextThink = Time.time + 0.25f;
            }
            else _escaping = false;
            if(!_escaping && _towerTarget && !_tactics.CanSiege(_towerTarget)) _nextThink = 0f;
            if(Time.time >= _nextThink)
            {
                _nextThink = Time.time + ReactionInterval;
                if(Time.time >= _detourUntil)
                {
                    Think(position, chest);
                    if(_mechIntent && _target) _engagedMech = _mechIntent;
                    else if(_engagedMech && !_engagedMech.IsAttacker(_hero.HealthController.EntityID))
                        _engagedMech = null;
                    _member.Focus = _target ? _target.GetComponentInParent<CharacterCore>() : null;
                    if(!_target)
                    {
                        _towerTarget = null;
                        _tactics.EndSiege();
                        _duel.EndFocus();
                    }
                }
            }

            Vector3 move           = Vector3.ProjectOnPlane(_destination - position, Vector3.up);
            float   targetDistance = float.PositiveInfinity;
            bool    inRange        = false;
            _hero.BotAimVelocity = _target ? _duel.Velocity : Vector3.zero;
            if(_target && _target.enabled && _target.gameObject.activeInHierarchy)
            {
                var point = _target.ClosestPoint(chest);
                _hero.BotAimPoint = Vector3.Lerp(point, _target.bounds.center, 0.65f);
                float range = AttackRange;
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

            if(!_hero.BotRecall && (!_holdingRange || _kiting) && move.sqrMagnitude > 0.25f)
                move = AvoidAllies(position, move);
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
            if(_mechIntent && _target && !MayHitMech(_mechIntent))
            {
                Attack(false);
                return;
            }
            bool aligned = inRange && Vector3.Angle(transform.forward, facing) < 18f;
            if(_target && !_towerTarget && Time.time >= _nextSkill &&
               (aligned || (!inRange && _hero.CombatSystem is AssassinCombat && move.sqrMagnitude > 0.1f &&
                            Vector3.Angle(transform.forward, move) < 18f)))
            {
                _nextSkill = Time.time + ReactionInterval;
                var hp = _target.GetComponentInParent<HealthController>();
                if(hp && !hp.IsDead && targetDistance < float.PositiveInfinity)
                    _duel.TrySkill(_hero, hp, hp.GetComponent<CharacterCore>(), hp.GetComponent<GuardianMech>(),
                        _nearbyEnemies, aligned, targetDistance);
            }
            Attack(aligned);
        }

        private void Think(Vector3 position, Vector3 chest)
        {
            if(Time.time >= _nextStrategy)
            {
                _nextStrategy = Time.time + 2f;
                ChoosePerks();
            }
            _member.Opening = _opening;
            _member.Busy    = _retreating || _escaping || _hero.BotRecall;
            _plan.Refresh(Home);
            _lane      = _member.Lane;
            _threat    = _member.Goal;
            _defending = _member.Order is BotTeamPlan.Task.Base or BotTeamPlan.Task.Guard or BotTeamPlan.Task.Assist;
            _rotating  = _member.Order != BotTeamPlan.Task.Lane;
            var previous = _target;
            _target = FindEnemy(position, chest);
            // Advertise interest for one decision interval so two bots can agree before either hits.
            _mechIntent = _target ? _target.GetComponentInParent<GuardianMech>() : null;
            bool waitingForPartner        = _mechIntent && !HasMechPartner(_mechIntent, false);
            if(waitingForPartner) _target = null;
            if(previous && _target && previous != _target &&
               previous.GetComponentInParent<HealthController>() != _target.GetComponentInParent<HealthController>())
                _duel.EndFocus();
            var opponent = _target ? _target.GetComponentInParent<CharacterCore>() : null;
            if(!_duel.Track(opponent, position, opponent &&
                                                Vector3.Distance(chest, _target.ClosestPoint(chest)) <= AttackRange, _defending))
                _target = null;
            if(previous != _target) _holdingRange = _kiting = false;
            bool wasKiting                        = _kiting;
            _kiting = false;
            _watch  = null;
            bool recallToDefend = _member.Order == BotTeamPlan.Task.Base && _home && (_home.position - _threat).sqrMagnitude <= 35f * 35f &&
                                  (position - _threat).sqrMagnitude > 80f * 80f;
            var action = _tactics.Decide(position, _target, _defending, recallToDefend);
            _towerTarget = action == BotTactics.Action.Siege ? _target.GetComponentInParent<TowerController>() : null;
            _retreating  = action == BotTactics.Action.Withdraw;
            if(!_retreating) _member.Refuge = null;
            _hero.BotRecall = action == BotTactics.Action.Recall;
            if(action is not (BotTactics.Action.Fight or BotTactics.Action.Siege))
            {
                _target       = null;
                _holdingRange = false;
            }
            if(!_target && !waitingForPartner) _mechIntent = null;
            if(_hero.BotRecall)
            {
                _progress.Reset(position, Time.time, 0);
                if(recallToDefend && _hero.CombatSystem is RiftwalkerCombat rift)
                    rift.TryDefenseGate(_threat);
                _destination = position;
                return;
            }
            if(!_retreating && !_towerTarget) Support(position);
            if(_opening && !_retreating && !_rotating && OpeningMove(position))
            {
                _target       = null;
                _holdingRange = false;
                _progress.Reset(position, Time.time, 0);
                return;
            }
            var goal = _target ? _target.ClosestPoint(chest) : _rotating ? _threat : LaneGoal(position);
            if(!_opening && !_target && !_retreating && !_rotating && _actions &&
               _actions.TryBotConstruction(_hero, out var site)) goal = site;
            if(_retreating)
            {
                _target = null;
                goal    = _tactics.Refuge(position, Home, _plan, _member, _path);
            }
            else if(_target && !_towerTarget && _ranged && Vector3.Distance(goal, chest) < _profile.KiteDistance + (wasKiting ? 3f : 0f))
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
                !_hero.CombatSystem.MainAttackPressed && !_hero.CombatSystem.IsCasting && distance > 1f, distance);
            if(step == RecoveryStep.Abandon && _target)
            {
                _ignored     = _target;
                _ignoreUntil = Time.time + 3f;
                _target      = null;
                goal         = _retreating ? Home : _rotating ? _threat : LaneGoal(position);
            }
            if(step == RecoveryStep.Repath && _tactics.MovementLimit(position, _destination) < 1f)
                step = _progress.BeginSidestep(distance);
            if((step == RecoveryStep.Sidestep || step == RecoveryStep.Abandon) &&
               TryDetour(position, goal, step == RecoveryStep.Abandon)) return;
            // Refuge has already calculated the complete path for its reserved point.
            _destination = _member.Refuge.HasValue ? PathCorner(position, goal) : NextCorner(position, goal);
        }

        private bool TryDetour(Vector3 position, Vector3 goal, bool regroup)
        {
            if(!NavMesh.SamplePosition(position, out var start, 1f, NavMesh.AllAreas)) return false;
            var forward                             = Vector3.ProjectOnPlane(goal - position, Vector3.up).normalized;
            var side                                = Vector3.Cross(Vector3.up, forward);
            if((_hero.ParticipantId & 1) != 0) side = -side;
            // Back off from a blocked lane even when there is no combat target to abandon.
            var back = regroup ? Vector3.ProjectOnPlane(Home - position, Vector3.up).normalized : -forward;
            for(int i = 0; i < 4; i++)
            {
                var offset = i switch
                             {
                                 0 => regroup ? back * 5f : side * 2f,
                                 1 => regroup ? back * 3f + side * 2f : -side * 2f,
                                 2 => back * 3f - side * 2f,
                                 _ => -forward * 3f
                             };
                if(!NavMesh.SamplePosition(position + offset, out var hit, 1f, NavMesh.AllAreas) ||
                   (hit.position - position).sqrMagnitude < 1f ||
                   !float.IsPositiveInfinity(_tactics.SafeDistance(position, hit.position)) ||
                   NavMesh.Raycast(start.position, hit.position, out _, NavMesh.AllAreas)) continue;
                _target       = null;
                _holdingRange = _kiting = false;
                _destination  = hit.position;
                _detourUntil  = Time.time + (regroup ? 0.95f : 0.6f);
                return true;
            }
            return false;
        }

        private void Support(Vector3 position)
        {
            var combat = _hero.CombatSystem;
            if(combat is not (DruidCombat or PaladinCombat or EngineerCombat)) return;
            bool             repair = combat is EngineerCombat;
            float            range  = combat is PaladinCombat ? 8f : 16f;
            int              count  = Physics.OverlapSphereNonAlloc(position, range, _hits, ~0, QueryTriggerInteraction.Ignore);
            HealthController ally   = null;
            float            lowest = repair ? 0.9f : _profile.HealThreshold;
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

        private void ChoosePerks()
        {
            var perks = _hero.Perks;
            if(!perks.AtCap) perks.SetTotalXp(_economy.GetMatchXp(_hero));
            while(perks.Pending)
            {
                int fallback = (_hero.ParticipantId + perks.PendingLevel) % 2;
                int slot     = _profile.Choose(perks.Option(0), perks.Option(1), fallback);
                if(!perks.TryChoose(perks.PendingLevel, slot)) break;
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
            var           players  = PlayerRegistry.Players;
            for(int i = 0; i < players.Count; i++)
            {
                var player = players[i];
                if(!player || player == _hero || !player.IsInitialized || player.HealthController.IsDead ||
                   player.PlayerTeam == Team.Neutral) continue;
                var   delta = player.transform.position - position;
                float d     = delta.magnitude;
                if(player.PlayerTeam == _hero.PlayerTeam)
                {
                    if(d < 22f) allies++;
                    continue;
                }
                if(d > 32f || _duel.Avoid(player, d, AttackRange) || player.CombatSystem is AssassinCombat { Hidden: true } ||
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
                    bool trade = !outmatched &&
                                 Random.value < _profile.TradeChance(_ranged, hp - theirHp, allies + 1 > enemies);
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
                float spacing = outmatched ? 20f : (_ranged ? 17f : 12f) + _profile.Spacing;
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

        // For head-on encounters both heroes pass on their own right.
        internal static int PassingSide(float forward, float lateral, float clearance, float travel)
        {
            if(forward <= 0f || forward > travel + clearance || forward > clearance + 1.4f ||
               Mathf.Abs(lateral) >= clearance) return 0;
            return lateral > 0.05f ? -1 : 1;
        }

        private Vector3 AvoidAllies(Vector3 position, Vector3 move)
        {
            var   forward = move.normalized;
            var   right   = Vector3.Cross(Vector3.up, forward);
            float travel  = move.magnitude;
            float nearest = float.PositiveInfinity;
            int   side    = 0;
            var   players = PlayerRegistry.Players;
            var   team    = _hero.PlayerTeam;
            for(int i = 0; i < players.Count; i++)
            {
                var other = players[i];
                if(!other || other == _hero || !other.IsInitialized || other.PlayerTeam != team) continue;
                var delta = other.transform.position - position;
                if(Mathf.Abs(delta.y) > 1.5f || delta.sqrMagnitude > 12f ||
                   other.HealthController.IsDead || !other.CharacterController.enabled) continue;
                float along = Vector3.Dot(delta, forward);
                if(along >= nearest) continue;
                float radius = _hero.CharacterController.radius + other.CharacterController.radius + 0.25f;
                int   pass   = PassingSide(along, Vector3.Dot(delta, right), radius, travel);
                if(pass == 0) continue;
                nearest = along;
                side    = pass;
            }
            if(side == 0 || !NavMesh.SamplePosition(position, out var start, 1f, NavMesh.AllAreas)) return move;
            for(int i = 0; i < 2; i++)
            {
                var direction = (forward * Mathf.Max(0f, nearest - 1f) + right * (i == 0 ? side : -side) * 1.5f).normalized;
                var end       = position + direction * 1.6f;
                if(!float.IsPositiveInfinity(_tactics.MovementLimit(position, end)) ||
                   NavMesh.Raycast(start.position, end, out _, NavMesh.AllAreas)) continue;
                return direction * travel;
            }
            return move;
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
            speed = Mathf.Min(speed, clearance * 3f);
            if((_holdingRange && !_kiting) || _hero.BotRecall || _hero.CombatSystem.IsCasting) speed = 0f;
            if(dt > 0f && facing.sqrMagnitude > 0.001f && (aiming || (speed > 0.5f && distance > 0.45f)))
            {
                float yaw = Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg;
                float next = Mathf.SmoothDampAngle(transform.eulerAngles.y, yaw, ref _yawVelocity,
                    aiming ? 0.10f : 0.16f, TurnSpeed, dt);
                transform.rotation = Quaternion.Euler(0f, next, 0f);
            }
            else _yawVelocity = 0f;

            // Slow into a turn and accelerate out of it. Combat still permits strafing.
            if(!aiming && !_escaping) speed *= Mathf.Clamp01(Vector3.Dot(transform.forward, move.normalized) + 0.12f);
            float acceleration              = speed < _velocity.magnitude ? 45f : 30f;
            _velocity = Vector3.MoveTowards(_velocity, move.normalized * speed, acceleration * dt);
            if(!_escaping && _velocity.sqrMagnitude > 0f &&
               _tactics.MovementLimit(position, position + _velocity * dt) < float.PositiveInfinity)
                _velocity = Vector3.zero;
            if(_hero.BotRecall || _hero.CombatSystem.IsCasting || maxSpeed <= 0.01f) _velocity = Vector3.zero;
            var input                                                                          = transform.InverseTransformDirection(_velocity) / Mathf.Max(0.01f, maxSpeed);
            _hero.StateMachine.SetBotMovement(Vector2.ClampMagnitude(new Vector2(input.x, input.z), 1f));
        }

        private void Attack(bool pressed)
        {
            if(_hero.CombatSystem.MainAttackPressed == pressed) return;
            _hero.CombatSystem.SetMainAttackInput(pressed);
        }

        private static bool MechReady(float elapsed, float health, float maxHealth, bool busy) =>
            elapsed >= 90f && !busy && maxHealth > 0f && health >= maxHealth * 0.65f;

        private bool CanConsiderMech(GuardianMech mech) =>
            mech && mech.State != GuardianMech.Phase.Dead && mech.InArena(transform.position) &&
            MechReady(_match.StateElapsed, _hero.HealthController.CurrentHealth, _hero.HealthController.MaxHealth,
                _opening || _member.Order != BotTeamPlan.Task.Lane || _escaping || _retreating || _hero.BotRecall);

        private static bool MechSupport(float distanceSquared, bool fighting, bool planning, bool requireTarget) =>
            distanceSquared <= 18f * 18f && (fighting || (planning && !requireTarget));

        private bool HasMechPartner(GuardianMech mech, bool requireTarget)
        {
            if(_mechIntent != mech || !CanConsiderMech(mech)) return false;
            var players = PlayerRegistry.Players;
            for(int i = 0; i < players.Count; i++)
            {
                var ally = players[i];
                if(!ally || ally == _hero || !ally.isActiveAndEnabled || !ally.IsInitialized ||
                   ally.PlayerTeam != _hero.PlayerTeam || !ally.HealthController || ally.HealthController.IsDead ||
                   ally.HealthController.CurrentHealth <= 0f || ally.Sync.State?.recallEnd > 0 ||
                   !mech.InArena(ally.transform.position)) continue;
                float distanceSquared = (ally.transform.position - transform.position).sqrMagnitude;
                if(!ally.IsBot)
                {
                    if(MechSupport(distanceSquared, mech.RecentlyAttacked(ally.HealthController.EntityID), false, requireTarget))
                        return true;
                    continue;
                }
                if(ally.TryGetComponent<HeroBot>(out var partner) && partner.isActiveAndEnabled &&
                   partner._mechIntent == mech && partner.CanConsiderMech(mech) &&
                   MechSupport(distanceSquared, partner._target, true, requireTarget)) return true;
            }
            return false;
        }

        internal bool MayHitMech(GuardianMech mech) =>
            _target && _engagedMech == mech && HasMechPartner(mech, true);

        private Collider FindEnemy(Vector3 position, Vector3 chest)
        {
            float range      = _ranged ? 18f : 11f;
            var   ownTeam    = _hero.PlayerTeam;
            bool  travelling = _rotating && (position - _threat).sqrMagnitude > 20f * 20f;
            int   count;
            while((count = Physics.OverlapSphereNonAlloc(chest, 24f, _hits, ~0, QueryTriggerInteraction.Ignore)) == _hits.Length)
                System.Array.Resize(ref _hits, _hits.Length * 2);

            Collider best    = null;
            float    nearest = float.MaxValue;
            _visible.Clear();
            _nearbyEnemies = 0;
            for(int i = 0; i < count; i++)
            {
                var shape = _hits[i];
                if(shape == _ignored && Time.time < _ignoreUntil) continue;
                var team = shape.GetComponentInParent<ITeamable>()?.Team ?? Team.Neutral;
                if(team == ownTeam) continue;
                if(team == Team.Neutral && !CanConsiderMech(shape.GetComponentInParent<GuardianMech>())) continue;
                var health = shape.GetComponentInParent<HealthController>();
                if(!health || !health.isActiveAndEnabled || health.IsDead || health.EntityID == 0) continue;
                var   delta    = shape.ClosestPoint(chest) - chest;
                float distance = delta.magnitude;
                health.TryGetComponent<TowerController>(out var tower);
                if(!tower && distance > range) continue;
                if(travelling && (tower || distance > Mathf.Min(AttackRange, 6f))) continue;
                if(health.TryGetComponent<MinionAICore>(out var unit) &&
                   (!unit.MinionSync.IsActive || (!_ranged && unit.IsFlying))) continue;
                var  victim        = unit ? unit.CurrentTarget : null;
                bool attackingSelf = victim && victim.IsChildOf(transform);
                if(travelling && unit && !attackingSelf) continue;
                if(health.TryGetComponent<AssassinCombat>(out var assassin) && assassin.Hidden) continue;
                health.TryGetComponent<CharacterCore>(out var enemy);
                if(enemy && (enemy.CombatSystem.IsInvulnerable || _duel.Avoid(enemy, distance, AttackRange))) continue;
                if(tower)
                {
                    if(!_tactics.CanSiege(tower) || !float.IsPositiveInfinity(
                           _tactics.SafeDistance(position, tower.transform.position, tower))) continue;
                }
                else if(!_tactics.SafeToFight(position, health.transform.position)) continue;
                if(ProjectileAim.WorldHit(new Ray(chest, delta), distance, 0f,
                       transform, ownTeam, out _)) continue;
                if(!tower && !_visible.Contains(health)) _visible.Add(health);
                float score = distance;
                if(enemy)
                    score = BotDuel.Priority(distance, health.CurrentHealth / Mathf.Max(1f, health.MaxHealth),
                        shape == _target, enemy.CombatSystem.IsCasting,
                        health.CurrentHealth <= _hero.StatsController.Damage.Value, _ranged);
                else if(unit)
                    score = BotDuel.MinionPriority(distance, AttackRange, unit.MinionCombat.MinionType == MinionType.Fighter,
                        attackingSelf, shape == _target, health.CurrentHealth <= _hero.StatsController.Damage.Value,
                        health.CurrentHealth < health.MaxHealth * 0.3f);
                else
                {
                    if(tower && health.CurrentHealth <= _hero.StatsController.Damage.Value * 0.7f) score -= 12f;
                    if(health.CurrentHealth < health.MaxHealth * 0.3f) score                             -= 2f;
                    if(shape == _target) score                                                           -= 2.5f;
                    if(team == Team.Neutral) score                                                       += 8f;
                }
                if(_defending && unit && (unit.transform.position - _threat).sqrMagnitude < 18f * 18f)
                    score -= BotTeamPlan.WaveWeight(unit.MinionCombat.MinionType);
                if(enemy)
                {
                    bool protecting = _member.Order == BotTeamPlan.Task.Assist &&
                                      (enemy.transform.position - _threat).sqrMagnitude < 10f * 10f;
                    score -= _profile.TargetBonus(health.CurrentHealth / Mathf.Max(1f, health.MaxHealth),
                        enemy.CombatSystem.IsCasting, _plan.FocusedByAlly(_member, enemy), protecting);
                }
                if(score >= nearest) continue;
                nearest = score;
                best    = shape;
            }
            if(best)
            {
                var centre = best.GetComponentInParent<HealthController>().transform.position;
                foreach(var unit in _visible)
                    if((unit.transform.position - centre).sqrMagnitude <= 16f)
                        _nearbyEnemies++;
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
            return PathCorner(position, goal);
        }

        private Vector3 PathCorner(Vector3 position, Vector3 goal)
        {
            int count = _path.GetCornersNonAlloc(_corners);
            for(int i = 1; i < count; i++)
                if(Vector3.ProjectOnPlane(_corners[i] - position, Vector3.up).sqrMagnitude > 0.36f)
                    return _corners[i];
            return goal;
        }
    }
}
