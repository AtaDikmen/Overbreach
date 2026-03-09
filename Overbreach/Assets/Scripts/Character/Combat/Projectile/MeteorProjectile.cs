using System.Collections.Generic;
using Classes;
using Stats;
using UnityEngine;

namespace Character.Combat.Projectile
{
    public class MeteorProjectile : BaseProjectile
    {
        [Header("Meteor Settings")]
        [SerializeField] private float explosionRadius = 4.0f; // Patlama yarıçapı

        protected override void OnTriggerEnter(Collider other)
        {
            if (!RealtimeView.isOwnedLocallySelf) return;
            if (HasHit) return;

            if (OwnerBroadcaster != null && other.gameObject == OwnerBroadcaster.gameObject) return;

            if (other.isTrigger && other.GetComponent<HealthController>() == null) return;

            Explode();
        }

        private void Explode()
        {
            HasHit = true;

            // 1. Görsel Efekti Oynat (NetworkVfxManager üzerinden)
            PlayHitVfx();

            // 2. Alan Hasarı Hesapla
            DealAreaDamage();

            // 3. Yok Et
            NetworkDestroy();
        }

        private void DealAreaDamage()
        {
            if (OwnerBroadcaster == null) return;

            // Patlama merkezindeki tüm objeleri bul
            Collider[] hitColliders = Physics.OverlapSphere(transform.position, explosionRadius);
            List<CombatHitData> hitList = new List<CombatHitData>();

            float baseDmg = 10f;
            var stats = OwnerBroadcaster.GetComponent<StatsController>();
            if (stats != null) baseDmg = stats.Damage.Value;

            float finalDmg = baseDmg * damageMultiplier; // Ulti çarpanı (örn: %150)

            foreach (var hitCol in hitColliders)
            {
                // Kendimize hasar vermeyelim
                if (hitCol.gameObject == OwnerBroadcaster.gameObject) continue;

                HealthController targetHealth = hitCol.GetComponent<HealthController>();

                // Canı olan bir varlık mı?
                if (targetHealth != null && targetHealth.EntityID != 0)
                {
                    hitList.Add(new CombatHitData
                    {
                        TargetEntityID = targetHealth.EntityID,
                        Damage = finalDmg,
                        DamageType = 0, // Büyü hasarı tipi eklenebilir
                        IsCritical = false 
                    });
                }
            }

            // Eğer birilerine hasar verdiysek listeyi gönder
            if (hitList.Count > 0)
            {
                OwnerBroadcaster.BroadcastHits(hitList);
            }
        }

        // Editörde yarıçapı görmek için
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, explosionRadius);
        }
    }
}