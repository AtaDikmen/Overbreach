using UnityEngine;

namespace Character.Combat.Projectile
{
    public class ArrowProjectile : BaseProjectile
    {
        protected override void Start()
        {
            base.Start();
            damageMultiplier = 1f;
        }

        private void Update()
        {
            if(Rb.linearVelocity.sqrMagnitude > 0.1f)
                transform.rotation = Quaternion.LookRotation(Rb.linearVelocity);
        }
    }
}
