using UnityEngine;
using UnityEngine.Serialization;

namespace Character.Combat.Projectile
{
    public class MagicProjectile : BaseProjectile
    {
        [Header("Magic Settings")]
        [SerializeField] private float explosionRadius = 2.0f;

        protected override void OnHitVisuals(Collider other)
        {
            base.OnHitVisuals(other);
            // Ekstra büyü sesi veya alan hasarı mantığı buraya eklenebilir
        }
    }
}
