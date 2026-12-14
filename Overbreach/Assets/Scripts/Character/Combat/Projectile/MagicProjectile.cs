using UnityEngine;

namespace Character.Combat.Projectile
{
    public class MagicProjectile : BaseProjectile
    {
        public override float WorldRadius => 0.45f;

        [Header("Magic Settings")]
        [SerializeField] private float explosionRadius = 2.0f;
    }
}
