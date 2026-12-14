using System.Collections;
using Enums;
using TowerSystem;
using UnityEngine;

namespace Character.Combat
{
    public sealed class EngineerCombat : CasterCombat
    {
        private float Arc       => Modified(PerkStat.EngineerArcFraction);
        private float Service   => Modified(PerkStat.EngineerMinionHeal);
        private float Repair    => Modified(PerkStat.EngineerRepairPower, 2f);
        private float Pulse     => Modified(PerkStat.EngineerPulsePower, 1.45f);
        private float CastRange => Modified(PerkStat.EngineerCastRange, 22f);
        private int   Shots     => Mathf.Max(1, Mathf.RoundToInt(Modified(PerkStat.EngineerShots, 12)));

        protected override IndicatorData GetIndicatorData(SkillType type) =>
            new IndicatorData { Range = CastRange, Radius = type == SkillType.Secondary ? 5f : 12f };

        protected override void SpawnSecondaryAttack()
        {
            Core.Effect(VfxType.Repair, LastAimedPosition);
            foreach(var ally in Core.Nearby(LastAimedPosition, 5f, true, true))
                if(ally.TryGetComponent<TowerSync>(out _))
                    Core.Apply(ally, DamageType.Heal, Damage * Repair);
                else if(Service > 0f && ally.TryGetComponent<AI.MinionSync>(out _))
                    Core.Apply(ally, DamageType.Heal, Service);
            foreach(var enemy in Core.Nearby(LastAimedPosition, 5f, false))
                Core.Apply(enemy, DamageType.SkillArea, Damage * Pulse);
        }

        protected override void SpawnUltimate(SoundType sound) => StartCoroutine(Sentry(LastAimedPosition));

        private IEnumerator Sentry(Vector3 point)
        {
            Core.Effect(VfxType.Sentry, point);
            var origin = point + Vector3.up * 1.8f;
            int shots  = Shots;
            var delay  = new WaitForSeconds(9f / shots);
            for(int i = 0; i < shots; i++)
            {
                var enemy = Core.NearestEnemy(origin, 12f);
                if(enemy)
                {
                    Core.VfxManager.BroadcastTeslaArc(origin, enemy.transform.position + Vector3.up, 0);
                    Core.Apply(enemy, DamageType.SkillTargeted, Damage * 0.68f);
                    if(Arc > 0f)
                    {
                        var second = Core.NearestEnemy(origin, 12f, enemy);
                        if(second)
                        {
                            Core.VfxManager.BroadcastTeslaArc(origin, second.transform.position + Vector3.up, 1);
                            Core.Apply(second, DamageType.SkillTargeted, Damage * 0.68f * Arc);
                        }
                    }
                }
                yield return delay;
            }
        }
    }
}
