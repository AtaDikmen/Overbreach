using Enums;
using UnityEngine;

namespace Character.Combat
{
    // Shared hand sockets and animation events from the humanoid caster controller.
    public abstract class CasterCombat : CharacterCombat
    {
        [SerializeField] protected GameObject magicOrbPrefab;
        [SerializeField] private   Transform  leftHandFirePoint, rightHandFirePoint;
        private                    bool       _right;
        protected virtual          float      Damage => Core.StatsController.Damage.Value;

        protected override SkillTargetType GetSkillTargetType(SkillType type) =>
            type is SkillType.Ultimate or SkillType.Secondary ? SkillTargetType.AoE : SkillTargetType.Instant;

        protected override void StartAttackAnimation()
        {
            _right = !_right;
            Core.Animator.SetBool("IsRightHand", _right);
            Core.Animator.SetTrigger("Attack");
        }

        protected override void       StartSecondaryAnimation() => Core.Animator.SetTrigger("SecondaryAttack");
        protected override void       StartUltimateAnimation()  => Core.Animator.SetTrigger("Ultimate");
        protected override void       StartMobilityAnimation()  => Core.Animator.SetTrigger("Mobility");
        protected virtual  GameObject BasicOrb                  => magicOrbPrefab;
        protected override void SpawnBasicAttack(int side) =>
            Aim.Queue(BasicOrb, side == 1 ? rightHandFirePoint : leftHandFirePoint, Damage);

        public override void CancelAllActions()
        {
            base.CancelAllActions();
            Core.Animator.ResetTrigger("Ultimate");
        }

        protected override void OnDisable()
        {
            StopAllCoroutines();
            base.OnDisable();
        }
    }
}
