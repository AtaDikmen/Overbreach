using System.Collections.Generic;
using AI.Navigation;
using Character;
using Character.Combat;
using Core.Managers;
using Enums;
using Interfaces;
using TowerSystem;
using UnityEngine;

namespace AI
{
    // One planner per team per match. Only the host issues orders, never to human players.
    internal sealed class BotTeamPlan
    {
        internal enum Task { Lane, Base, Guard, Assist, Push }

        internal sealed class Member
        {
            internal CharacterCore Hero, Focus;
            internal BotProfile    Profile;
            internal LaneType      Assigned, Lane;
            internal Task          Order,    Previous;
            internal Vector3       Goal,     LastGoal;
            internal Vector3?      Refuge;
            internal float         CommittedUntil;
            internal bool          Opening = true, Busy;
        }

        private readonly List<Member>        _members  = new(5);
        private readonly List<MinionAICore>  _waves    = new(128);
        private readonly List<CharacterCore> _friends  = new(5), _enemies = new(5);
        private readonly int[]               _coverage = new int[3];
        private readonly Vector3[]           _centre   = new Vector3[3], _forward = new Vector3[3];
        private readonly Team                _team;
        private readonly MinionPool          _pool;
        private readonly IWaypointService    _routes;
        private          float               _nextPlan;

        internal BotTeamPlan(Team team, IWaypointService routes, MinionPool pool)
        {
            _team   = team;
            _routes = routes;
            _pool   = pool;
            for(int i = 0; i < 3; ++i)
                LaneRoute.TryMeetingPoint(routes, (LaneType)i, team, out _centre[i], out _forward[i], out _);
        }

        internal void Unregister(Member member) => _members.Remove(member);

        internal Member Register(CharacterCore hero, LaneType lane, BotProfile profile)
        {
            var member = new Member { Hero = hero, Assigned = lane, Lane = lane, Profile = profile };
            _members.Add(member);
            return member;
        }

        internal bool RefugeFree(Member self, Vector3 point)
        {
            const float spacing = 1.8f;
            foreach(var ally in _members)
                if(ally != self && ally.Refuge is Vector3 reserved && Alive(ally.Hero) &&
                   (reserved - point).sqrMagnitude < spacing * spacing)
                    return false;

            foreach(var hero in PlayerRegistry.Players)
                if(hero != self.Hero && Alive(hero) && hero.PlayerTeam == _team &&
                   (hero.transform.position - point).sqrMagnitude < spacing * spacing)
                    return false;
            return true;
        }

        internal bool FocusedByAlly(Member self, CharacterCore enemy)
        {
            foreach(var ally in _members)
                if(ally != self && ally.Focus == enemy && Alive(ally.Hero) &&
                   (ally.Hero.transform.position - enemy.transform.position).sqrMagnitude < 18f * 18f)
                    return true;
            return false;
        }

        private static bool Alive(CharacterCore hero) =>
            hero && hero.IsInitialized && hero.HealthController && !hero.HealthController.IsDead &&
            hero.HealthController.CurrentHealth > 0f;

        internal Team                        Side                  => _team;
        internal IReadOnlyList<Member>       Members               => _members;
        internal IReadOnlyList<MinionAICore> Waves                 => _waves;
        internal LaneType                    LaneAt(Vector3 point) => ClosestLane(point, out _);

        private LaneType ClosestLane(Vector3 point, out float distance)
        {
            distance = float.PositiveInfinity;
            var lane = LaneType.Mid;
            for(int i = 0; i < 3; ++i)
            {
                if(!LaneRoute.TryProject(_routes, (LaneType)i, _team, point, out var projection, out _)) continue;
                float d = Vector3.Distance(point, projection);
                if(d >= distance) continue;
                distance = d;
                lane     = (LaneType)i;
            }
            return lane;
        }

        internal static int BaseDemand(int heroes, int wave, int humans) =>
            Mathf.Max(0, Mathf.Min(5, heroes + (wave > 0 ? 1 : 0) + (wave >= 8 ? 1 : 0)) - humans);

        internal static bool CanRotate(bool emergency, bool sameLane, int coverage, float health, float distance, float limit) =>
            health >= (emergency ? 0.25f : 0.52f) && distance <= limit &&
            (emergency || sameLane || coverage >= 2);

        internal static int WaveWeight(MinionType type) => type switch
                                                           {
                                                               MinionType.Golem                           => 5,
                                                               MinionType.Commander or MinionType.Caraxes => 3,
                                                               _                                          => 1
                                                           };

        private int Wave(Vector3 point, bool friendly, float radius)
        {
            int power = 0;
            foreach(var unit in _waves)
                if((unit.MinionSync.Team == _team) == friendly &&
                   (unit.transform.position - point).sqrMagnitude <= radius * radius)
                    power += WaveWeight(unit.MinionCombat.MinionType);
            return power;
        }

        private static int Nearby(List<CharacterCore> heroes, Vector3 point, float radius, bool humansOnly = false)
        {
            int count = 0;
            foreach(var hero in heroes)
                if((!humansOnly || !hero.IsBot) && (hero.transform.position - point).sqrMagnitude <= radius * radius)
                    count++;
            return count;
        }

        internal static bool ContinueSupport(int allies, int enemies, bool wounded, bool supporting) =>
            enemies > 0 && (enemies > allies || (enemies == allies && wounded) ||
                            (supporting && allies <= enemies + 1));

        internal static bool CanPush(int allies, int foes, int friendlyWave, int enemyWave, bool joined) =>
            allies == (joined ? 2 : 1) && foes <= allies && friendlyWave >= enemyWave + 4;

        private bool Supporting(Task task, Vector3 point, CharacterCore exclude = null, float range = 18f)
        {
            foreach(var member in _members)
                if(member.Previous == task && Alive(member.Hero) && member.Hero != exclude && !member.Busy &&
                   (member.LastGoal - point).sqrMagnitude < 25f * 25f &&
                   (member.Hero.transform.position - point).sqrMagnitude <= range * range)
                    return true;
            return false;
        }

        internal void Refresh(Vector3 home)
        {
            if(Time.time < _nextPlan) return;
            _nextPlan = Time.time + 1f;
            _friends.Clear();
            _enemies.Clear();
            System.Array.Clear(_coverage, 0, _coverage.Length);
            foreach(var hero in PlayerRegistry.Players)
            {
                if(!Alive(hero) || hero.PlayerTeam == Team.Neutral) continue;
                if(hero.PlayerTeam != _team)
                {
                    if(hero.CombatSystem is not AssassinCombat { Hidden: true }) _enemies.Add(hero);
                    continue;
                }
                _friends.Add(hero);
                if(hero.IsBot || (hero.transform.position - home).sqrMagnitude < 35f * 35f || hero.Sync.State?.recallEnd > 0) continue;
                var lane = ClosestLane(hero.transform.position, out float d);
                if(d <= 16f) _coverage[(int)lane]++;
            }
            foreach(var member in _members)
            {
                member.Previous = member.Order;
                member.LastGoal = member.Goal;
                member.Order    = Task.Lane;
                member.Lane     = member.Assigned;
                if(Alive(member.Hero) && !member.Busy) _coverage[(int)member.Assigned]++;
            }
            _waves.Clear();
            if(_pool) _pool.CollectLiving(_waves);

            int demand = BaseDemand(Nearby(_enemies, home, 35f), Wave(home, false, 35f), Nearby(_friends, home, 30f, true));
            if(demand > 0)
            {
                Vector3 danger  = home;
                float   nearest = 35f * 35f + 1f;

                void Threat(Vector3 p)
                {
                    float d = (p - home).sqrMagnitude;
                    if(d >= nearest) return;
                    nearest = d;
                    danger  = p;
                }

                foreach(var enemy in _enemies) Threat(enemy.transform.position);
                foreach(var unit in _waves)
                    if(unit.MinionSync.Team != _team)
                        Threat(unit.transform.position);
                Assign(Task.Base, danger, ClosestLane(danger, out _), demand, float.PositiveInfinity);
            }

            foreach(var tower in TowerController.Active)
            {
                if(!tower || !tower.Operational || tower.OwnerTeam != _team) continue;
                var site      = tower.transform.position;
                int attackers = Nearby(_enemies, site, 22f);
                int wave      = Wave(site, false, 22f);
                if(attackers == 0 && wave < 2) continue;
                int needed = Mathf.Min(2, attackers + (wave >= 2 ? 1 : 0)) - Nearby(_friends, site, 20f, true);
                Assign(Task.Guard, site + (home - site).normalized * 3f, ClosestLane(site, out _), needed, 105f);
            }

            foreach(var ally in _friends)
            {
                var point = ally.transform.position;
                if((point - home).sqrMagnitude <= 35f * 35f) continue;
                int attackers = Nearby(_enemies, point, 16f);
                if(attackers == 0) continue;
                int  allies     = Nearby(_friends, point, 18f);
                bool wounded    = ally.HealthController.CurrentHealth < ally.HealthController.MaxHealth * 0.45f;
                bool supporting = allies > 1 && Supporting(Task.Assist, point, ally);
                if(!ContinueSupport(allies, attackers, wounded, supporting)) continue;
                Assign(Task.Assist, point, ClosestLane(point, out _), 1, 65f, ally);
            }

            // Intercept a wave which has crossed midfield in an otherwise empty lane.
            for(int i = 0; i < 3; i++)
            {
                if(_coverage[i] > 0) continue;
                float   depth = 0f;
                Vector3 front = default;
                foreach(var unit in _waves)
                {
                    if(unit.MinionSync.Team == _team || (int)unit.MinionSync.CurrentLane != i) continue;
                    float advance = Vector3.Dot(_centre[i] - unit.transform.position, _forward[i]);
                    if(advance <= depth) continue;
                    depth = advance;
                    front = unit.transform.position;
                }
                if(depth > 0f && Wave(front, false, 18f) > Wave(front, true, 18f))
                    Assign(Task.Guard, front, (LaneType)i, 1, 130f);
            }

            foreach(var tower in TowerController.Active)
            {
                if(!tower || !tower.Operational || tower.OwnerTeam == _team) continue;
                var site   = tower.transform.position;
                int allies = Nearby(_friends, site, 32f);
                if(allies < 1 || allies > 2 || !CanPush(allies, Nearby(_enemies, site, 28f),
                       Wave(site, true, 26f), Wave(site, false, 26f), Supporting(Task.Push, site, range: 32f))) continue;
                var lane = ClosestLane(site, out _);
                // Stage outside the radius. Only BotTactics may authorize the actual siege.
                var stage = site - _forward[(int)lane] * (tower.Radius + 5f);
                Assign(Task.Push, stage, lane, 1, 78f, siegeSite: site);
            }
        }

        private void Assign(Task task,            Vector3  point, LaneType lane, int needed, float limit,
            CharacterCore        assisted = null, Vector3? siegeSite = null)
        {
            if(needed <= 0) return;
            foreach(var member in _members)
                if(member.Order != Task.Lane && (member.Goal - point).sqrMagnitude < 24f * 24f)
                    needed--;
            while(needed-- > 0)
            {
                Member best = null;
                float  cost = float.PositiveInfinity;
                foreach(var member in _members)
                {
                    var hero = member.Hero;
                    if(!Alive(hero) || member.Order != Task.Lane) continue;
                    bool emergency = task == Task.Base;
                    if(!emergency && (member.Opening || member.Busy)) continue;
                    bool  same       = member.Assigned == lane;
                    float d          = Vector3.Distance(hero.transform.position, point);
                    bool  continuing = task == member.Previous && (member.LastGoal - point).sqrMagnitude < 25f * 25f;
                    if(assisted && (hero == assisted || (d <= 18f && !continuing))) continue;
                    if(siegeSite.HasValue && !continuing &&
                       (hero.transform.position - siegeSite.Value).sqrMagnitude <= 32f * 32f) continue;
                    if(!emergency && !same && !continuing && member.Focus &&
                       (member.Focus.transform.position - hero.transform.position).sqrMagnitude < 12f * 12f) continue;
                    if(!CanRotate(emergency, same, _coverage[(int)member.Assigned],
                           hero.HealthController.CurrentHealth / Mathf.Max(1f, hero.HealthController.MaxHealth), d, limit)) continue;
                    float score = d + (same ? 0f : 12f) - member.Profile.TaskBonus(task)
                                                        - (continuing && Time.time < member.CommittedUntil ? 22f : 0f);
                    if(score >= cost) continue;
                    cost = score;
                    best = member;
                }
                if(best == null) break;
                if(best.Previous != task || (best.LastGoal - point).sqrMagnitude >= 25f * 25f)
                    best.CommittedUntil = Time.time + 5f;
                best.Order = task;
                best.Goal  = point;
                best.Lane  = lane;
                if(!best.Busy && lane != best.Assigned) _coverage[(int)best.Assigned]--;
            }
        }
    }
}
