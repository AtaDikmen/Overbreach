using System.Collections.Generic;
using Classes;
using Enums;
using Interfaces;
using UnityEngine;

namespace Character.Combat
{
    internal static class ClassSkills
    {
        // A character may have multiple hurtboxes. Resolve each network entity only once per pulse.
        public static IEnumerable<HealthController> Nearby(this CharacterCore caster, Vector3 center, float radius,
            bool                                                              allies, bool    structures = false)
        {
            var team = caster.PlayerTeam;
            if(team == Team.Neutral) yield break;
            var seen = new HashSet<int>();
            foreach(var collider in Physics.OverlapSphere(center, radius))
            {
                var target = collider.GetComponentInParent<HealthController>();
                if(!target || target.IsDead || target.EntityID == 0 || !seen.Add(target.EntityID)) continue;
                var other = target.GetComponent<ITeamable>()?.Team ?? Team.Neutral;
                if(other == Team.Neutral)
                {
                    if(!allies && target.TryGetComponent<Boss.GuardianMech>(out var mech) &&
                       (!caster.IsBot || caster.TryGetComponent<AI.HeroBot>(out var bot) && bot.MayHitMech(mech)))
                        yield return target;
                    continue;
                }
                if((team == other) != allies) continue;
                if(!structures && !target.TryGetComponent<CharacterCore>(out _) && !target.TryGetComponent<AI.MinionSync>(out _))
                    continue;
                yield return target;
            }
        }

        public static void Apply(this CharacterCore caster, HealthController target, DamageType type, float amount)
        {
            caster.CombatBroadcaster.BroadcastHit(new CombatHitData
                                                  {
                                                      TargetEntityID = target.EntityID, DamageType = type, Damage = amount
                                                  });
        }

        public static void Effect(this CharacterCore caster, VfxType type, Vector3 point) =>
            caster.VfxManager.BroadcastVfx(type, point, Quaternion.identity);

        public static HealthController NearestEnemy(this CharacterCore caster,         Vector3 origin, float range,
            HealthController                                           exclude = null, bool    prioritizeHeroes = false)
        {
            HealthController nearest = null;
            float            best    = float.PositiveInfinity;
            bool             hasHero = false;
            foreach(var enemy in caster.Nearby(origin, range, false))
            {
                if(enemy == exclude) continue;
                bool hero = prioritizeHeroes && enemy.TryGetComponent<CharacterCore>(out _);
                if(hasHero && !hero) continue;
                var delta = enemy.transform.position + Vector3.up - origin;
                if((hero == hasHero && delta.sqrMagnitude >= best) || ProjectileAim.WorldHit(new Ray(origin, delta),
                       delta.magnitude, 0.05f, caster.transform, caster.PlayerTeam, out _)) continue;
                nearest = enemy;
                hasHero = hero;
                best    = delta.sqrMagnitude;
            }
            return nearest;
        }
    }
}
