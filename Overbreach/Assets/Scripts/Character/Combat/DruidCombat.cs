using System.Collections;
using Enums;
using UnityEngine;

namespace Character.Combat
{
    public sealed class DruidCombat : CasterCombat
    {
        private float WildGrove  => Modified(PerkStat.DruidGroveDamage);
        private float Sap        => Modified(PerkStat.DruidHealPerHit);
        private float Regrowth   => Modified(PerkStat.DruidAllyHeal);
        private float ThornPower => Modified(PerkStat.DruidThornPower, 1.2f);
        private float CastRange  => Modified(PerkStat.DruidCastRange, 24f);
        private float Healing    => Modified(PerkStat.DruidGroveHeal, 0.8f);

        protected override IndicatorData GetIndicatorData(SkillType type) =>
            new IndicatorData { Range = CastRange, Radius = type == SkillType.Secondary ? 5f : 8f };

        protected override void SpawnSecondaryAttack()
        {
            Core.Effect(VfxType.Brambles, LastAimedPosition);
            if(Regrowth > 0f)
                foreach(var ally in Core.Nearby(LastAimedPosition, 5f, true))
                    Core.Apply(ally, DamageType.Heal, Regrowth);
            int hits = 0;
            foreach(var enemy in Core.Nearby(LastAimedPosition, 5f, false))
            {
                hits++;
                Core.Apply(enemy, DamageType.Brambles, Damage * ThornPower);
                Core.Effect(VfxType.LeafHit, enemy.transform.position + Vector3.up);
            }
            if(Sap > 0f && hits > 0) Core.HealthController.Heal(Mathf.Min(Modified(PerkStat.DruidHealPerHitCap), Sap * hits));
        }

        protected override void SpawnUltimate(SoundType sound) => StartCoroutine(Grove(LastAimedPosition));

        private IEnumerator Grove(Vector3 point)
        {
            Core.Effect(VfxType.Grove, point);
            var delay = new WaitForSeconds(1f);
            for(int i = 0; i < 6; i++)
            {
                foreach(var ally in Core.Nearby(point, 8f, true))
                    if(ally.CurrentHealth < ally.MaxHealth)
                        Core.Apply(ally, DamageType.Heal, Damage * Healing);
                if(WildGrove > 0f)
                    foreach(var enemy in Core.Nearby(point, 8f, false))
                        Core.Apply(enemy, DamageType.SkillArea, WildGrove);
                yield return delay;
            }
        }
    }
}
