using Character;
using Core.Data;
using Enums;
using TowerSystem;
using UnityEngine;

namespace AI
{
    // Scores are per team. Only GameplayActionManager can commit a purchase.
    internal sealed class BotEconomy
    {
        internal struct Lane
        {
            internal int  Allies, Enemies, Wounded,   FriendlyWave, EnemyWave, Towers;
            internal bool Tank,   Healer,  Commander, Siege;
            internal int  Pressure => Mathf.Max(0, EnemyWave - FriendlyWave) + 3 * Mathf.Max(0, Enemies - Allies);

            internal TowerType TowerChoice(int nearbyMinions) =>
                nearbyMinions >= 4        ? TowerType.Tesla :
                Enemies > 0 && Allies > 0 ? TowerType.Cryo : TowerType.Scorch;

            internal int Reinforcement(MinionType type)
            {
                switch(type)
                {
                    case MinionType.Golem when !Tank:
                        return 38 + Mathf.Min(24, Pressure * 3) + (Siege && FriendlyWave < 4 ? 24 : 0) + (Towers == 0 && !Siege ? 7 : 0);
                    case MinionType.Healer when !Healer && Wounded > 0:
                        return 45 + Wounded * 10 + Mathf.Min(8, FriendlyWave);
                    case MinionType.Commander when !Commander && FriendlyWave >= 4:
                        return 40 + Mathf.Min(15, FriendlyWave) + (Siege ? 16 : 0);
                    default:
                        return 0;
                }
            }
        }

        internal struct Order
        {
            internal int             Score, Cost, Level;
            internal LaneType        Lane;
            internal TowerType       Type;
            internal MinionType      Unit;
            internal TowerSocket     Site;
            internal TowerController Upgrade;
            internal CharacterCore   Builder;
            internal Vector3         Goal;
        }

        private readonly BotTeamPlan _plan;
        private readonly Lane[]      _lanes  = new Lane[3];
        private readonly float[]     _recent = new float[3];
        private          Vector3     _blockedGoal;
        private          float       _retryAt;
        internal         Order       Pending;
        internal         float       Deadline;
        internal         float       NextPurchase;

        internal BotEconomy(BotTeamPlan plan) => _plan = plan;

        internal void CancelConstruction(float now)
        {
            _blockedGoal = Pending.Goal;
            _retryAt     = now + 18f;
            Pending      = default;
        }

        internal static bool OpeningAllowed(int gold, int cost, bool botsOnly) =>
            cost > 0 && gold >= cost && (botsOnly || cost <= gold / 5);

        internal static bool Affordable(int gold, int cost, int reserve, bool emergency) =>
            cost > 0 && gold >= cost && (emergency || gold - cost >= reserve);

        internal static int BuildScore(int towers, int pressure, float distance) =>
            (towers == 0 ? 82 : 47) + Mathf.Min(24, pressure * 3) - towers * 7 - (int)(distance * 0.6f);

        internal static int UpgradeScore(int level, int pressure, float health, float distance) =>
            health < 0.4f ? 0 : 57 + Mathf.Min(30, pressure * 4) - (level - 1) * 10 - (int)(distance * 0.5f);

        internal void Record(LaneType lane, float now)
        {
            _recent[(int)lane] = now + 26f;
            NextPurchase       = now + 10f;
        }

        internal void Scan(Team team)
        {
            System.Array.Clear(_lanes, 0, _lanes.Length);
            foreach(var tower in TowerController.Active)
                if(tower && tower.Operational && tower.OwnerTeam == team)
                    _lanes[(int)_plan.LaneAt(tower.transform.position)].Towers++;
            foreach(var unit in _plan.Waves)
            {
                if(!unit || !unit.MinionSync.IsActive || unit.MinionSync.CurrentStateEnum == MinionStateEnum.Dead) continue;
                ref var lane = ref _lanes[(int)unit.MinionSync.CurrentLane];
                var     type = unit.MinionCombat.MinionType;
                if(unit.MinionSync.Team == team)
                {
                    lane.FriendlyWave += BotTeamPlan.WaveWeight(type);
                    lane.Tank         |= type == MinionType.Golem;
                    lane.Healer       |= type == MinionType.Healer;
                    lane.Commander    |= type == MinionType.Commander;
                }
                else lane.EnemyWave += BotTeamPlan.WaveWeight(type);
            }
            foreach(var hero in Core.Managers.PlayerRegistry.Players)
            {
                if(!hero || !hero.IsInitialized || hero.HealthController.IsDead || hero.PlayerTeam == Team.Neutral ||
                   (hero.CombatSystem is Character.Combat.AssassinCombat { Hidden: true } && hero.PlayerTeam != team)) continue;
                ref var lane = ref _lanes[(int)_plan.LaneAt(hero.transform.position)];
                if(hero.PlayerTeam == team)
                {
                    lane.Allies++;
                    if(hero.HealthController.CurrentHealth < hero.HealthController.MaxHealth * 0.65f) lane.Wounded++;
                }
                else lane.Enemies++;
            }
            foreach(var member in _plan.Members)
                if(member.Order == BotTeamPlan.Task.Push)
                    _lanes[(int)member.Lane].Siege = true;
        }

        internal void ConsiderTower(ref Order best, TowerDB db, TowerSocket site, TowerController tower,
            int                               gold, int     reserve)
        {
            var goal = site ? site.transform.position : tower.transform.position;
            if(Time.time < _retryAt && (goal - _blockedGoal).sqrMagnitude < 1f) return;
            var key   = _plan.LaneAt(goal);
            var lane  = _lanes[(int)key];
            int crowd = 0;
            if(site)
            {
                foreach(var unit in _plan.Waves)
                {
                    if(!unit || !unit.MinionSync.IsActive || unit.MinionSync.Team == _plan.Side ||
                       unit.MinionSync.CurrentStateEnum == MinionStateEnum.Dead) continue;
                    if((unit.transform.position - goal).sqrMagnitude <= 26f * 26f && ++crowd >= 4) break;
                }
            }
            var   type   = site ? lane.TowerChoice(crowd) : tower.Data.TowerType;
            var   data   = site ? db.GetTowerData(type) : tower.Data;
            int   level  = 0;
            float health = 1f;
            if(tower)
            {
                if(!tower.TryGetComponent<TowerSync>(out var sync) || !tower.TryGetComponent<HealthController>(out var hp)) return;
                level  = sync.Level;
                health = hp.CurrentHealth / Mathf.Max(1f, hp.MaxHealth);
            }
            if(!data || !data.CanBuildLevel(level + 1)) return;
            int cost = data.GetLevelData(level + 1).Cost;
            if(!Affordable(gold, cost, reserve, lane.Towers == 0 || lane.Pressure >= 5)) return;
            foreach(var member in _plan.Members)
            {
                var hero = member.Hero;
                if(!hero || !hero.IsInitialized || !hero.IsBot || member.Busy || member.Opening || member.Focus ||
                   member.Order != BotTeamPlan.Task.Lane ||
                   hero.HealthController.IsDead || hero.HealthController.CurrentHealth < hero.HealthController.MaxHealth * 0.5f ||
                   !hero.Interaction) continue;
                float distance = Vector3.Distance(hero.transform.position, goal);
                if(distance > 18f || !BotTactics.SafeAbility(hero, goal)) continue;
                int score = site ? BuildScore(lane.Towers, lane.Pressure, distance) :
                    UpgradeScore(level, lane.Pressure, health, distance);
                if(score <= best.Score) continue;
                best = new Order
                       {
                           Site    = site, Upgrade = tower, Type = type, Level = level, Goal = goal,
                           Builder = hero, Lane    = key, Cost   = cost, Score = score
                       };
            }
        }

        internal void ConsiderUnit(ref Order best, MinionType type, int cost, int gold, int reserve, float now)
        {
            if(!Affordable(gold, cost, reserve, false)) return;
            for(int i = 0; i < _lanes.Length; ++i)
            {
                int score = _lanes[i].Reinforcement(type) - (_recent[i] > now ? 18 : 0);
                if(score <= best.Score) continue;
                best = new Order { Score = score, Unit = type, Cost = cost, Lane = (LaneType)i };
            }
        }
    }
}
