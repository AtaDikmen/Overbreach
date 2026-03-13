using System.Collections.Generic;
using Character;
using Character.Combat;
using Classes;
using Combat;
using Enums;
using Normal.Realtime;
using Stats;
using UnityEngine;

namespace AI
{
    [RequireComponent(typeof(RealtimeView))]
    [RequireComponent(typeof(CombatBroadcaster))]
    [RequireComponent(typeof(CombatListener))]
    [RequireComponent(typeof(StatsController))]
    public class MinionCombat : MonoBehaviour
    {
        [Header("Combat Type Configuration")]
        [SerializeField] private MinionType minionType;

        [Header("Ranged Settings (Only for Ranged)")]
        [SerializeField] private MinionProjectile projectilePrefab;
        [SerializeField] private Transform projectileSpawnPoint;

        public MinionType MinionType => minionType;

        private RealtimeView      _realtimeView;
        private CombatBroadcaster _broadcaster;
        private StatsController   _stats;
        private MinionAIBrain     _brain;

        private void Awake()
        {
            _realtimeView = GetComponent<RealtimeView>();
            _broadcaster  = GetComponent<CombatBroadcaster>();
            _stats        = GetComponent<StatsController>();
            _brain        = GetComponent<MinionAIBrain>();
        }

        /// <summary>
        /// MinionAnimator içindeki Animation Event tarafından çağrılır.
        /// (State ağ üzerinden tüm oyunculara iletildiği için, animasyon ve bu event TÜM oyuncularda çalışır!)
        /// </summary>
        public void ExecuteAttack()
        {
            if(_brain.CurrentTarget == null) return;

            var targetHealth = _brain.CurrentTarget.GetComponentInParent<HealthController>();
            if(targetHealth == null || targetHealth.EntityID == 0 || targetHealth.IsDead) return;

            float damageAmount = _stats.Damage?.Value ?? 10f;
            bool  isHost       = _realtimeView.isOwnedLocallySelf;

            if(minionType == MinionType.Melee)
            {
                // MELEE: Animasyon kılıcı vurduğu an direkt hasar yolla.
                // Sadece Host (Otorite) hasar gönderir.
                if(isHost)
                {
                    var hitData = new CombatHitData
                                  {
                                      TargetEntityID = targetHealth.EntityID,
                                      Damage         = damageAmount,
                                      DamageType     = 0,
                                      IsCritical     = false
                                  };
                    _broadcaster.BroadcastHits(new List<CombatHitData> { hitData });
                }
            }
            else if(minionType == MinionType.Ranged)
            {
                // RANGED: Sahnede lokal bir görsel mermi üret (TÜM İSTEMCİLER ÜRETİR)
                if(projectilePrefab != null && projectileSpawnPoint != null)
                {
                    var proj = Instantiate(projectilePrefab, projectileSpawnPoint.position, projectileSpawnPoint.rotation);

                    // Mermiye otorite bilgisini veriyoruz. 
                    // İstemcilerdeki (Client) mermiler sadece uçup patlayacak, Host'taki mermi çarpınca Broadcast yapacak.
                    proj.Initialize(_brain.CurrentTarget, targetHealth.EntityID, damageAmount, _broadcaster, isHost);
                }
                else
                    Debug.LogWarning("Menzilli minyon için Projectile Prefab veya Spawn Point atanmamış!");
            }
        }
    }
}
