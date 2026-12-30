using Character;
using Character.Combat;
using Enums;
using UnityEngine;

namespace AI
{
    // Memory belongs to one host-controlled hero and is discarded on target changes.
    internal sealed class BotDuel
    {
        private readonly BotProfile _profile;

        internal BotDuel(BotProfile profile) => _profile = profile;

        private  CharacterCore _opponent,   _abandoned;
        private  Vector3       _sample,     _anchor;
        private  float         _sampleTime, _chasingSince, _retryAt;
        private  int           _comboTarget;
        private  float         _comboUntil;
        private  SkillType     _followUp;
        internal Vector3       Velocity { get; private set; }

        internal void EndFocus()
        {
            _opponent    = null;
            _comboTarget = 0;
            Velocity     = Vector3.zero;
        }

        internal void Reset()
        {
            EndFocus();
            _abandoned = null;
        }

        internal static float Priority(float distance,  float health, bool current, bool casting,
            bool                             finishing, bool  ranged)
        {
            // Lower wins. A melee hero should not pass an immediate threat for a distant kill.
            return distance - 4f - (1f - health) * 5f - (current ? 2.5f : 0f)
                   - (casting ? 2f : 0f) - (finishing ? 4f : 0f)
                   + (!ranged && distance > 6f ? (distance - 6f) * 1.4f : 0f);
        }

        internal static float MinionPriority(float distance, float range,     bool fighter, bool attackingSelf,
            bool                                   current,  bool  finishing, bool wounded)
        {
            // Prioritize clearing a reachable wave without chasing distant minions for a last hit.
            bool  reachable                                 = distance <= range;
            bool  close                                     = distance <= 3f;
            float score                                     = distance - (reachable ? 5f : 1f);
            if(close && fighter) score                      -= 3f;
            if(attackingSelf && (close || reachable)) score -= 3f;
            if(reachable && finishing) score -= 4f;
            else if(wounded) score           -= 1.5f;
            if(current) score -= 2f;
            return score;
        }

        internal static bool Overextended(float elapsed, float travel, bool finishing, bool defending) =>
            elapsed > (defending ? 1.5f : finishing ? 4f : 2.6f) ||
            travel > (defending  ? 9f : finishing   ? 22f : 15f);

        internal bool Avoid(CharacterCore enemy, float distance, float range) =>
            enemy == _abandoned && Time.time < _retryAt && distance > range;

        internal static Vector3 Estimate(Vector3 displacement, float dt)
        {
            displacement.y = 0f;
            if(dt < 0.01f || dt > 0.8f || displacement.magnitude > 14f * dt) return Vector3.zero;
            return Vector3.ClampMagnitude(displacement / dt, 9f);
        }

        internal static Vector3 Lead(Vector3 velocity, float distance, float speed) =>
            speed <= 0f ? Vector3.zero : Vector3.ClampMagnitude(velocity * Mathf.Min(distance / speed, 0.45f), 3f);

        internal bool Track(CharacterCore enemy, Vector3 position, bool reachable, bool defending)
        {
            float now = Time.time;
            if(!enemy || enemy != _opponent)
            {
                _opponent     = enemy;
                Velocity      = Vector3.zero;
                _anchor       = position;
                _chasingSince = now;
            }
            else
                Velocity = Estimate(enemy.transform.position - _sample, now - _sampleTime);
            if(!enemy) return true;
            _sample     = enemy.transform.position;
            _sampleTime = now;
            if(reachable)
            {
                _anchor       = position;
                _chasingSince = now;
                return true;
            }
            var   hp        = enemy.HealthController;
            bool  finishing = hp.CurrentHealth <= hp.MaxHealth * 0.25f;
            float pursuit   = _profile.Pursuit(finishing);
            if(!Overextended((now - _chasingSince) / pursuit, Vector3.Distance(position, _anchor) / pursuit,
                   finishing, defending)) return true;
            _abandoned = enemy;
            _retryAt   = now + 4f;
            _opponent  = null;
            Velocity   = Vector3.zero;
            return false;
        }

        internal static bool CanFollow(int queued, int current, float remaining, bool aligned) =>
            queued != 0 && queued == current && remaining > 0f && aligned;

        internal void TrySkill(CharacterCore hero,  HealthController hp,      CharacterCore enemy, bool boss,
            int                              group, bool             aligned, float         distance)
        {
            var  combat = hero.CombatSystem;
            bool player = enemy;
            bool melee  = combat is WarriorCombat;
            if(!aligned && (!player || combat is not AssassinCombat || distance > 12f)) return;
            bool wounded = hp.CurrentHealth <= hp.MaxHealth * 0.55f;
            bool cluster = group >= 3;
            bool urgent  = player && (wounded || group >= 2 || enemy.CombatSystem.IsCasting);
            // Area spells have a short windup. Projectiles use their own speed at release.
            var point = hero.BotAimPoint + Vector3.ClampMagnitude(Velocity * 0.35f, 3f);
            bool Cast(SkillType skill) => combat.TryBotSkill(skill, point);

            if(CanFollow(_comboTarget, hp.EntityID, _comboUntil - Time.time, aligned))
            {
                if(Cast(_followUp)) _comboTarget = 0;
                return;
            }
            // Support ultimates, tower repairs and the gate are handled by HeroBot.
            switch(combat)
            {
                case EngineerCombat:
                    if(player || cluster || boss) Cast(SkillType.Ultimate);
                    return;
                case DruidCombat:
                    if(player || group >= 2 || boss) Cast(SkillType.Secondary);
                    return;
                case PaladinCombat:
                    if(player || cluster || boss) Cast(SkillType.Secondary);
                    return;
                case RiftwalkerCombat:
                    if(player && wounded && distance > 6f && group == 1 &&
                       hero.HealthController.CurrentHealth > hero.HealthController.MaxHealth * 0.65f)
                        Cast(SkillType.Secondary);
                    return;
                case MageCombat mage:
                    if(mage.Marks.HasMark(hp.EntityID) && (wounded || cluster) && Cast(SkillType.Secondary)) return;
                    if(urgent || cluster || boss) Cast(SkillType.Ultimate);
                    return;
                case AssassinCombat:
                    if(!player) return;
                    if(aligned)
                    {
                        Cast(SkillType.Ultimate);
                        return;
                    }
                    if(group > 1 || !Cast(SkillType.Secondary)) return;
                    break;
                case DragonKnightCombat:
                    if((player || cluster || boss) && Cast(SkillType.Ultimate))
                    {
                        Queue(hp.EntityID, SkillType.Secondary);
                        return;
                    }
                    if(player || group >= 2 || boss) Cast(SkillType.Secondary);
                    return;
                default:
                    bool spend                                                                      = urgent || cluster || boss || (melee && player);
                    if(combat is NecromancerCombat necro && necro.SoulCount == 0 && !wounded) spend = false;
                    if((player || group >= 2 || boss) && Cast(SkillType.Secondary))
                    {
                        if(!spend) return;
                        break;
                    }
                    if(spend) Cast(SkillType.Ultimate);
                    return;
            }
            Queue(hp.EntityID, SkillType.Ultimate);
        }

        private void Queue(int id, SkillType next)
        {
            _comboTarget = id;
            _followUp    = next;
            _comboUntil  = Time.time + 2f;
        }
    }
}
