using Enums;
using UnityEngine;

namespace Character.Combat
{
    public sealed class PaladinCombat : WarriorCombat
    {
        private float Judgment    => Modified(PerkStat.PaladinGuardDamage);
        private float Blessing    => Modified(PerkStat.PaladinGuardHeal);
        private float GuardRadius => Modified(PerkStat.PaladinGuardRadius, 7f);
        private float Armor       => Modified(PerkStat.PaladinArmor, 65f);
        private float Healing     => Modified(PerkStat.PaladinSacredHeal, 2.5f);
        private float Smite       => Modified(PerkStat.PaladinSacredDamage, 2f);

        protected override SkillTargetType GetSkillTargetType(SkillType type) => SkillTargetType.Instant;
        protected override bool            PreviewFlight(SkillType      type) => false;
        protected override bool            UltimateSoundOnImpact              => false;
        protected override void            StartUltimateAnimation()           => Core.Animator.SetTrigger("Ultimate");

        protected override void SpawnSecondaryAttack()
        {
            if(Judgment > 0f)
                foreach(var enemy in Core.Nearby(transform.position, GuardRadius, false))
                    Core.Apply(enemy, DamageType.SkillArea, Judgment);
            foreach(var ally in Core.Nearby(transform.position, GuardRadius, true))
            {
                Core.Apply(ally, DamageType.Guard, Armor);
                if(Blessing > 0f) Core.Apply(ally, DamageType.Heal, Blessing);
                Core.VfxManager.BroadcastVfx(VfxType.Guard, Vector3.zero, Quaternion.identity, ally.EntityID);
            }
        }

        protected override void SpawnUltimate(SoundType sound)
        {
            Core.Effect(VfxType.Consecration, transform.position);
            float power = Core.StatsController.Damage.Value;
            foreach(var ally in Core.Nearby(transform.position, 9f, true))
                Core.Apply(ally, DamageType.Heal, power * Healing);
            foreach(var enemy in Core.Nearby(transform.position, 9f, false))
                Core.Apply(enemy, DamageType.SkillArea, power * Smite);
            Core.StateMachine.PulseCamera(0.6f);
        }
    }
}
