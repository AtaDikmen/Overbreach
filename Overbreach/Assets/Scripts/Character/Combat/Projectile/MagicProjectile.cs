using UnityEngine;

namespace Character.Combat.Projectile
{
    public class MagicProjectile : BaseProjectile
    {
        [Header("Magic Settings")]
        [SerializeField] private float explosionRadius = 2.0f;
    }
}
