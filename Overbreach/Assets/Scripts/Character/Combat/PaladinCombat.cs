using Enums;
using UnityEngine;

namespace Character.Combat
{
    public sealed class PaladinCombat : WarriorCombat
    {
        internal const float ShieldAmount  = 180f;
        private const  float FaithCapacity = 500f;
        private const  float FaithRadius   = 10f;
        private        float _faith;
        private const  float InterveneRadius = 7f;
        internal       float FaithProgress => _faith / FaithCapacity;

        protected override void OnEnable()
        {
            base.OnEnable();
            HealthController.HealthLost += GatherFaith;
        }

        protected override void OnDisable()
        {
            HealthController.HealthLost -= GatherFaith;
            _faith                      =  0;
            base.OnDisable();
        }

        private void GatherFaith(HealthController victim, float lost)
        {
            if(!Core.IsInitialized || !Core.RealtimeView.isOwnedLocallySelf || Core.HealthController.IsDead ||
               victim == Core.HealthController || Core.PlayerTeam == Team.Neutral ||
               (victim.transform.position - transform.position).sqrMagnitude > FaithRadius * FaithRadius ||
               !victim.TryGetComponent<CharacterCore>(out var hero) || hero.PlayerTeam != Core.PlayerTeam) return;
            _faith = Mathf.Min(FaithCapacity, _faith + lost);
        }

        internal void FinishIntervene()
        {
            if(!Core.RealtimeView.isOwnedLocallySelf || Core.HealthController.IsDead) return;

            // The caster is always protected, even when its collider is excluded from the query.
            GrantShield(Core.HealthController);
            foreach(var ally in Core.Nearby(transform.position, InterveneRadius, true))
                if(ally != Core.HealthController)
                    GrantShield(ally);
        }

        private void GrantShield(HealthController ally)
        {
            Core.Apply(ally, DamageType.Intervene, ShieldAmount);
            Core.VfxManager.BroadcastVfx(VfxType.Intervene, Vector3.zero, Quaternion.identity, ally.EntityID);
        }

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
                Core.VfxManager.BroadcastVfx(VfxType.DivineGuard, Vector3.zero, Quaternion.identity, ally.EntityID);
            }
        }

        protected override void SpawnUltimate(SoundType sound)
        {
            Core.Effect(VfxType.Consecration, transform.position);
            float power = Core.StatsController.Damage.Value * (1f + .5f * FaithProgress);
            _faith = Core.Perks?.Has(PerkStat.PaladinSacredDamage) == true ? _faith * .5f : 0f;
            foreach(var ally in Core.Nearby(transform.position, 9f, true))
            {
                if(Core.Perks?.Has(PerkStat.PaladinSacredHeal) == true && ally.CurrentHealth < ally.MaxHealth * .35f)
                    GrantShield(ally);
                Core.Apply(ally, DamageType.Heal, power * Healing);
            }
            foreach(var enemy in Core.Nearby(transform.position, 9f, false))
                Core.Apply(enemy, DamageType.SkillArea, power * Smite);
            Core.StateMachine.PulseCamera(0.6f);
        }
    }
}
