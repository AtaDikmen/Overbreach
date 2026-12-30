using System.Collections.Generic;
using Character;
using Character.Combat;
using Core.Managers;
using Enums;
using TowerSystem;
using UnityEngine;
using UnityEngine.AI;

namespace AI
{
    // Health, incoming pressure and available support are evaluated per hero. Tower safety
    // is a hard constraint applied to all destinations, including opening moves and dashes.
    internal sealed class BotTactics
    {
        internal enum Action { Advance, Fight, Siege, Withdraw, Recall }
        private          float           _recallDeadline, _retryRecallAt;
        private const    float           Buffer = 3f;
        private readonly CharacterCore   _hero;
        private readonly bool            _ranged;
        private          float           _lastDamage = float.NegativeInfinity;
        private          float           _damage, _avoidUntil, _recoverUntil, _waitForHeal;
        private          TowerController _siege;
        private          CharacterCore   _healer;
        private          Vector3         _danger;
        private          int             _enemies;

        private readonly BotProfile                                                               _profile;
        private readonly List<(TowerController Tower, Vector3 Centre, float Radius, bool Inside)> _threats = new(16);
        private          bool                                                                     _insideTower;

        internal BotTactics(CharacterCore hero, bool ranged, BotProfile profile)
        {
            _profile = profile;
            _hero    = hero;
            _ranged  = ranged;
        }

        internal void Reset()
        {
            _damage         = _avoidUntil    = _recoverUntil = _waitForHeal = 0f;
            _recallDeadline = _retryRecallAt = 0f;
            _lastDamage     = float.NegativeInfinity;
            _siege          = null;
            _healer         = null;
        }

        internal void DamageTaken(float amount)
        {
            _damage     = RecentDamage + amount;
            _lastDamage = Time.time;
        }

        private float RecentDamage => _damage * Mathf.Exp(-0.65f * (Time.time - _lastDamage));

        private bool Hostile(TowerController tower) =>
            tower && tower.Operational && tower.OwnerTeam != _hero.PlayerTeam;

        // Do not spend the last minion's remaining lifetime walking into melee range.
        internal static bool HasTime(float cover, float depth, float speed, bool entering)
        {
            if(speed <= 0f || cover <= 0f) return false;
            float travel = Mathf.Max(0f, depth) / speed;
            return cover > (entering ? 1.1f + 2f * travel : 0.55f + travel);
        }

        internal void EndSiege() => _siege = null;

        internal bool CanSiege(TowerController tower)
        {
            if(!Hostile(tower) || Time.time < _avoidUntil || tower.Targets(_hero.HealthController)) return false;
            float distance = Vector3.Distance(_hero.transform.position, tower.transform.position);
            float depth    = _ranged ? 2f : tower.Radius - 2f;
            bool  entering = distance > tower.Radius || tower != _siege;
            if(!entering) depth =  Mathf.Max(depth, tower.Radius - distance);
            else depth          += Mathf.Max(0f, distance - tower.Radius) * 0.5f;
            return HasTime(tower.MinionCoverSeconds(_hero.PlayerTeam), depth, _hero.StateMachine.MoveSpeed, entering);
        }

        // Clamp the entire path segment, not only the endpoint. Moving away is always allowed.
        internal static float Clearance(Vector3 from, Vector3 to, Vector3 centre, float radius)
        {
            var delta = to - from;
            delta.y = 0f;
            var offset = centre - from;
            offset.y = 0f;
            float length = delta.magnitude;
            if(length < 0.001f) return float.PositiveInfinity;
            float along = Vector3.Dot(offset, delta) / length;
            if(along <= 0f) return float.PositiveInfinity;
            float chord = radius * radius - (offset.sqrMagnitude - along * along);
            if(chord <= 0f) return float.PositiveInfinity;
            float entry = along - Mathf.Sqrt(chord);
            return entry > length ? float.PositiveInfinity : Mathf.Max(0f, entry);
        }

        internal float SafeDistance(Vector3 from, Vector3 to, TowerController exception = null)
        {
            float limit = float.PositiveInfinity;
            foreach(var threat in _threats)
            {
                if(ReferenceEquals(threat.Tower, exception)) continue;
                limit = Mathf.Min(limit, Clearance(from, to, threat.Centre, threat.Radius + Buffer));
                if(limit == 0f) break;
            }
            return limit;
        }

        internal bool SafeToFight(Vector3 position, Vector3 target) =>
            !_insideTower && float.IsPositiveInfinity(SafeDistance(position, target));

        // Called before any movement or target queries in this bot's Update.
        // Collect every overlapping tower even if the first one already forces retreat.
        internal bool RefreshTowerDanger(Vector3 position, bool escaping)
        {
            _threats.Clear();
            _insideTower = false;
            bool mustExit = false;
            var  team     = _hero.PlayerTeam;
            var  towers   = TowerController.Active;
            for(int i = 0; i < towers.Count; i++)
            {
                var tower = towers[i];
                if(!tower || tower.OwnerTeam == team || !tower.Operational) continue;
                var   centre     = tower.transform.position;
                float radius     = tower.Radius;
                float distanceSq = (position - centre).sqrMagnitude;
                bool  inside     = distanceSq <= radius * radius;
                _threats.Add((tower, centre, radius, inside));
                _insideTower |= inside;
                if(escaping && distanceSq < (radius + Buffer) * (radius + Buffer)) mustExit = true;
                if(!mustExit && inside && (tower != _siege || !CanSiege(tower))) mustExit   = true;
            }
            return mustExit;
        }

        internal Vector3 Escape(Vector3 position, Vector3 home)
        {
            _siege      = null;
            _avoidUntil = Time.time + 2.5f;
            float   best = float.NegativeInfinity;
            Vector3 exit = position;
            if(!NavMesh.SamplePosition(position, out var start, 3f, NavMesh.AllAreas)) return home;
            // Compare escape directions against every overlapping radius, not just the nearest tower.
            var homeDirection = (home - position).normalized;
            for(int i = 0; i < 16; i++)
            {
                var direction                                                                           = Quaternion.Euler(0f, 22.5f * i, 0f) * Vector3.forward;
                var candidate                                                                           = start.position + direction * 9f;
                if(NavMesh.Raycast(start.position, candidate, out var hit, NavMesh.AllAreas)) candidate = hit.position;
                if((candidate - start.position).sqrMagnitude < 1f) continue;
                float score = Vector3.Dot(direction, homeDirection);
                float worst = 10f;
                foreach(var threat in _threats)
                {
                    float margin = Vector3.Distance(candidate, threat.Centre) - threat.Radius;
                    worst = Mathf.Min(worst, margin);
                    if(!threat.Inside &&
                       Clearance(position, candidate, threat.Centre, threat.Radius) < float.PositiveInfinity) score -= 100f;
                }
                score += worst * 4f;
                if(score <= best) continue;
                best = score;
                exit = candidate;
            }
            return exit;
        }

        internal static Action Score(float hp,    float burst, int  foes,       int  allies, bool inCombat,
            bool                           siege, bool  safe,  bool recovering, bool healer, bool defend, float caution)
        {
            float pressure                                       = Mathf.Clamp(foes - allies, 0, 3);
            float retreat                                        = 105f * (1f - hp) + 90f * burst + 12f * pressure + (recovering ? 22f : 0f);
            if(inCombat && hp >= 0.35f && burst < 0.25f) retreat += caution;
            float advance                                        = defend ? 66f : 52f;
            float fight                                          = inCombat ? 46f + 34f * hp + 5f * Mathf.Min(2, allies) : 0f;
            float push                                           = siege && hp > 0.42f ? 50f + 35f * hp - 10f * pressure : 0f;
            float best                                           = Mathf.Max(advance, Mathf.Max(fight, push));
            if(retreat > best || hp < 0.23f)
                return safe && (!healer || hp < 0.25f) ? Action.Recall : Action.Withdraw;
            if(push >= best) return Action.Siege;
            if(fight >= best) return Action.Fight;
            return Action.Advance;
        }

        internal Action Decide(Vector3 position, Collider target, bool defending, bool recallToDefend)
        {
            _healer  = null;
            _enemies = 0;
            int   allies  = 0;
            float nearest = 26f;
            var   players = PlayerRegistry.Players;
            for(int i = 0; i < players.Count; i++)
            {
                var other = players[i];
                if(!other || other == _hero || !other.IsInitialized || other.HealthController.IsDead ||
                   other.PlayerTeam == Team.Neutral) continue;
                var   delta = other.transform.position - position;
                float d     = delta.magnitude;
                if(d > 26f) continue;
                if(other.PlayerTeam == _hero.PlayerTeam)
                {
                    if(d < 16f) allies++;
                    if(d < 15f && other.CombatSystem is DruidCombat or PaladinCombat) _healer = other;
                    continue;
                }
                if(other.CombatSystem is AssassinCombat { Hidden: true } ||
                   ProjectileAim.WorldHit(new Ray(position, delta), d, 0f, _hero.transform, _hero.PlayerTeam, out _)) continue;
                _enemies++;
                if(d >= nearest) continue;
                nearest = d;
                _danger = other.transform.position;
            }
            var   hp  = _hero.HealthController;
            float max = Mathf.Max(1f, hp.MaxHealth);
            if(!_healer || hp.CurrentHealth > max * 0.75f) _waitForHeal = 0f;
            else if(_waitForHeal == 0f) _waitForHeal                    = Time.time + 3f;
            bool safe  = !target && _enemies == 0 && Time.time - _lastDamage > 2.5f && !NearEnemyTower(position, 7f);
            var  tower = target ? target.GetComponentInParent<TowerController>() : null;
            var choice = Score(hp.CurrentHealth / max, RecentDamage / max, _enemies, allies,
                target && !tower, tower && CanSiege(tower), safe, Time.time < _recoverUntil, _healer && Time.time < _waitForHeal, defending,
                _profile.Caution(_enemies > allies + 1));
            if(_hero.RecoveringAtBase && hp.CurrentHealth < max * 0.95f && safe) choice = Action.Recall;
            else if(safe && recallToDefend) choice                                      = Action.Recall;
            choice = ResolveFallback(choice, tower, _hero.RecoveringAtBase || _hero.Sync.State?.recallEnd > 0,
                Time.time, ref _recallDeadline, ref _retryRecallAt);
            if(choice == Action.Withdraw) _recoverUntil = Time.time + 2f;
            _siege = choice == Action.Siege ? tower : null;
            return choice;
        }

        internal static Action ResolveFallback(Action choice,   bool      tower, bool recallingOrHealing, float now,
            ref float                                 deadline, ref float retryAt)
        {
            // Never time out a real channel or base healing. Only bound the wait for a channel to start.
            if(choice != Action.Recall || recallingOrHealing)
            {
                deadline = 0f;
                return tower && choice == Action.Advance ? Action.Withdraw : choice;
            }
            if(now < retryAt) return Action.Withdraw;
            if(deadline == 0f) deadline = now + 2f;
            if(now < deadline) return Action.Recall;
            deadline = 0f;
            retryAt  = now + 3f;
            return Action.Withdraw;
        }

        private bool NearEnemyTower(Vector3 point, float extra)
        {
            foreach(var threat in _threats)
                if((point - threat.Centre).sqrMagnitude < (threat.Radius + extra) * (threat.Radius + extra))
                    return true;
            return false;
        }

        internal static Vector3 RefugePoint(Vector3 anchor, Vector3 back, int index)
        {
            // Centre, left, right, then two more rows further behind cover.
            float lateral = (index % 3) switch { 1 => -2f, 2 => 2f, _ => 0f };
            return anchor + Vector3.Cross(Vector3.up, back) * lateral + back * (2f * (index / 3));
        }

        internal Vector3 Refuge(Vector3 position, Vector3 home, BotTeamPlan plan, BotTeamPlan.Member member, NavMeshPath path)
        {
            Vector3 best  = home;
            float   score = float.PositiveInfinity;

            void Consider(Vector3 point, float bonus)
            {
                if(_enemies > 0 && Vector3.Distance(point, _danger) < Vector3.Distance(position, _danger)) return;
                if(!float.IsPositiveInfinity(SafeDistance(position, point))) return;
                float cost = Vector3.Distance(position, point) - bonus;
                if(cost >= score) return;
                score = cost;
                best  = point;
            }

            var towers = TowerController.Active;
            for(int i = 0; i < towers.Count; i++)
            {
                var tower = towers[i];
                if(!tower || !tower.Operational || tower.OwnerTeam != _hero.PlayerTeam) continue;
                var point = tower.transform.position;
                Consider(point + (home - point).normalized * 4f, 0f);
            }
            if(_healer && Time.time < _waitForHeal) Consider(_healer.transform.position, 6f);
            // Reserve only reachable ground. Keep the same spot while other bots arrive or leave.
            var previous = member.Refuge;
            member.Refuge = null;
            if(!NavMesh.SamplePosition(position, out var start, 3f, NavMesh.AllAreas)) return home;

            bool Reserve(Vector3 candidate)
            {
                if(!NavMesh.SamplePosition(candidate, out var hit, 1.5f, NavMesh.AllAreas)) return false;
                var point = hit.position;
                if(!plan.RefugeFree(member, point) ||
                   (_enemies > 0 && (point - _danger).sqrMagnitude < (position - _danger).sqrMagnitude) ||
                   !float.IsPositiveInfinity(SafeDistance(position, point)) ||
                   !NavMesh.CalculatePath(start.position, point, NavMesh.AllAreas, path) ||
                   path.status != NavMeshPathStatus.PathComplete) return false;
                member.Refuge = point;
                return true;
            }

            if(previous is Vector3 spot && (spot - best).sqrMagnitude <= 16f && Reserve(spot))
                return member.Refuge.Value;
            var back                           = Vector3.ProjectOnPlane(home - best, Vector3.up).normalized;
            if(back.sqrMagnitude < 0.01f) back = Vector3.forward;
            for(int i = 0; i < 9; i++)
                if(Reserve(RefugePoint(best, back, i)))
                    return member.Refuge.Value;
            if(best != home)
                for(int i = 0; i < 9; i++)
                    if(Reserve(RefugePoint(home, back, i)))
                        return member.Refuge.Value;
            return home;
        }

        internal float MovementLimit(Vector3 position, Vector3 goal)
        {
            if(_siege && !CanSiege(_siege)) _siege = null;
            return SafeDistance(position, goal, _siege);
        }

        internal static bool SafeAbility(CharacterCore hero, Vector3 goal)
        {
            if(!hero.IsBot) return true;
            var towers = TowerController.Active;
            for(int i = 0; i < towers.Count; i++)
            {
                var tower = towers[i];
                if(!tower || !tower.Operational || tower.OwnerTeam == hero.PlayerTeam) continue;
                if(Clearance(hero.transform.position, goal, tower.transform.position, tower.Radius + Buffer)
                   < float.PositiveInfinity) return false;
            }
            return true;
        }
    }
}
