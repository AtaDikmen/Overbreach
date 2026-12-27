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

        [SerializeField] private Renderer              warning;
        private                  Vector3               _ground;
        private                  float                 _height;
        private                  MaterialPropertyBlock _properties;
        private readonly static  int                   Progress = Shader.PropertyToID("_Radius");

        // Each client follows the replicated rock, including early impact on a character.
        private void Start()
        {
            if(!warning) return;
            if(!Physics.Raycast(transform.position, Vector3.down, out var hit, 100f, LayerMask.GetMask("Ground"),
                   QueryTriggerInteraction.Ignore))
            {
                warning.enabled = false;
                return;
            }
            _ground                      = hit.point + hit.normal * .075f;
            _height                      = Mathf.Max(.01f, transform.position.y - _ground.y);
            _properties                  = new MaterialPropertyBlock();
            warning.transform.rotation   = Quaternion.FromToRotation(Vector3.up, hit.normal);
            warning.transform.localScale = new Vector3(2 * explosionRadius, .004f, 2 * explosionRadius);
            LateUpdate();
        }

        private void LateUpdate()
        {
            if(_properties == null) return;
            warning.transform.position = _ground;
            _properties.SetFloat(Progress, Mathf.Clamp01((transform.position.y - _ground.y) / _height));
            warning.SetPropertyBlock(_properties);
        }

        private Collider[] _hitColliders = new Collider[30];

        private HashSet<int> _damagedEntities = new HashSet<int>();

        protected override void OnTriggerEnter(Collider other)
        {
            if(!RealtimeView.isOwnedLocallySelf || !CheckOwner()) return;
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
            if(warning) warning.enabled = false;

            PlayImpactVfx(transform.position);
            DealAreaDamage(myTeam);
            NetworkDestroy();
        }

        private void DealAreaDamage(Team myTeam)
        {
            if(OwnerBroadcaster == null) return;

            _damagedEntities.Clear();
            var mage    = OwnerBroadcaster.GetComponent<MageCombat>();
            var hitList = new List<CombatHitData>();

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
                if(mage) mage.Resonance(targetHealth.EntityID);

                hitList.Add(new CombatHitData
                            {
                                TargetEntityID = targetHealth.EntityID,
                                Damage         = FinalDamage,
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
