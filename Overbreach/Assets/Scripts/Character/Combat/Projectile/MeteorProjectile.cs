using System.Collections.Generic;
using Classes;
using Enums;
using Stats;
using UnityEngine;

namespace Character.Combat.Projectile
{
    public class MeteorProjectile : BaseProjectile
    {
        [Header("Meteor Settings")]
        [SerializeField] private float explosionRadius = 4.0f;
        [SerializeField] private LayerMask damageLayer;

        private Collider[] _hitColliders = new Collider[30];

        private HashSet<int> _damagedEntities = new HashSet<int>();

        protected override void OnTriggerEnter(Collider other)
        {
            if(!RealtimeView.isOwnedLocallySelf) return;
            if(HasHit) return;

            if(OwnerBroadcaster != null && other.gameObject == OwnerBroadcaster.gameObject) return;

            var myTeam     = GetEntityTeam(OwnerBroadcaster.transform);
            var targetTeam = GetEntityTeam(other.transform);

            if(myTeam != Team.Neutral && targetTeam != Team.Neutral && myTeam == targetTeam)
                return;

            if(other.isTrigger && other.GetComponentInParent<HealthController>() == null) return;

            Explode(myTeam);
        }

        private void Explode(Team myTeam)
        {
            HasHit = true;

            PlayImpactVfx(transform.position);
            DealAreaDamage(myTeam);
            NetworkDestroy();
        }

        private void DealAreaDamage(Team myTeam)
        {
            if(OwnerBroadcaster == null) return;

            _damagedEntities.Clear();
            var hitList = new List<CombatHitData>();

            var   stats    = OwnerBroadcaster.GetComponent<StatsController>();
            float baseDmg  = stats != null ? stats.Damage.Value : 10f;
            float finalDmg = baseDmg * damageMultiplier;

            int hitCount = Physics.OverlapSphereNonAlloc(transform.position, explosionRadius, _hitColliders, damageLayer);

            for(int i = 0; i < hitCount; i++)
            {
                var hitCol = _hitColliders[i];

                if(hitCol.gameObject == OwnerBroadcaster.gameObject) continue;

                var targetHealth = hitCol.GetComponentInParent<HealthController>();

                if(targetHealth == null || targetHealth.EntityID == 0 || targetHealth.IsDead) continue;

                if(_damagedEntities.Contains(targetHealth.EntityID)) continue;

                var targetTeam = GetEntityTeam(hitCol.transform);
                if(myTeam != Team.Neutral && targetTeam != Team.Neutral && myTeam == targetTeam) continue;

                _damagedEntities.Add(targetHealth.EntityID);

                hitList.Add(new CombatHitData
                            {
                                TargetEntityID = targetHealth.EntityID,
                                Damage         = finalDmg,
                                DamageType     = damageType,
                                IsCritical     = false
                            });
            }

            if(hitList.Count > 0)
                OwnerBroadcaster.BroadcastHits(hitList);
        }

        // Editörde yarıçapı görmek için
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, explosionRadius);
        }
    }
}
