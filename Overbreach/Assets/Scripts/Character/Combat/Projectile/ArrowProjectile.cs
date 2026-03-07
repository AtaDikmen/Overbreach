using UnityEngine;

namespace Character.Combat.Projectile
{
    public class ArrowProjectile : BaseProjectile
    {
        protected override void Start()
        {
            base.Start();
            _damageMultiplier = 1f;
        }

        private void Update()
        {
            if(_rb.linearVelocity.sqrMagnitude > 0.1f)
                transform.rotation = Quaternion.LookRotation(_rb.linearVelocity);
        }
    }
}
