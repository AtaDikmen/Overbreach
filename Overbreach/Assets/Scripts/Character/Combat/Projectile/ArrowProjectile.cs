using UnityEngine;

namespace Character.Combat.Projectile
{
    public class ArrowProjectile : BaseProjectile
    {
        private void Update()
        {
            if(Rb.linearVelocity.sqrMagnitude > 0.1f)
                transform.rotation = Quaternion.LookRotation(Rb.linearVelocity);
        }
    }
}
