using UnityEngine;

namespace Combat.Projectile
{
    public class TowerFireProjectile : HomingProjectile
    {
        [Header("Fire Settings")]
        [SerializeField] private float explosionRadius = 2.0f;

        // BaseProjectile'daki standart OnTriggerEnter çalışır. Eğer ileride patlama (AoE) 
        // hasarı vermek istersen buraya OnTriggerEnter override'ı yazıp OverlapSphere ekleyebilirsin.
    }
}
