using System.Collections.Generic;
using Character;
using Character.Combat;
using Classes;
using Combat;
using Core.Data;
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
        [Header("Ranged Settings (If Applicable)")]
        [SerializeField] private MinionProjectile projectilePrefab;
        [SerializeField] private Transform projectileSpawnPoint;

        private RealtimeView      _realtimeView;
        private CombatBroadcaster _broadcaster;
        private StatsController   _stats;
        private MinionAICore      _core;

        private MinionAttackType _attackType;
        public  MinionType       MinionType { get; private set; }
        public  MinionAttackType AttackType => _attackType;

        private void Awake()
        {
            _realtimeView = GetComponent<RealtimeView>();
            _broadcaster  = GetComponent<CombatBroadcaster>();
            _stats        = GetComponent<StatsController>();
            _core         = GetComponent<MinionAICore>();
        }
        public void InitializeCombat(MinionData data)
        {
            MinionType  = data.Type;
            _attackType = data.AttackType;
        }

        public void ExecuteAttack()
        {
            if(_core.CurrentTarget == null) return;

            var targetHealth = _core.CurrentTarget.GetComponentInParent<HealthController>();
            if(targetHealth == null || targetHealth.EntityID == 0 || targetHealth.IsDead) return;

            float damageAmount = _stats.Damage?.Value ?? 10f;
            bool  isHost       = _realtimeView.isOwnedLocallySelf;

            if(_attackType == MinionAttackType.Melee)
            {
                // MELEE: Animasyon kılıcı vurduğu an direkt hasar yolla.
                if(isHost)
                {
                    var hitData = new CombatHitData
                                  {
                                      TargetEntityID = targetHealth.EntityID,
                                      Damage         = damageAmount,
                                      DamageType     = DamageType.Default,
                                      IsCritical     = false
                                  };
                    _broadcaster.BroadcastHits(new List<CombatHitData> { hitData });
                }
            }
            else if(_attackType == MinionAttackType.Ranged)
            {
                // RANGED: Sahnede lokal bir görsel mermi üret (TÜM İSTEMCİLER ÜRETİR)
                if(projectilePrefab != null && projectileSpawnPoint != null)
                {
                    var proj = Instantiate(projectilePrefab, projectileSpawnPoint.position, projectileSpawnPoint.rotation);

                    // Mermiye otorite bilgisini veriyoruz. 
                    // İstemcilerdeki (Client) mermiler sadece uçup patlayacak, Host'taki mermi çarpınca Broadcast yapacak.
                    proj.Initialize(_core.CurrentTarget, targetHealth.EntityID, damageAmount, _broadcaster, isHost);
                }
                else
                    Debug.LogWarning("Menzilli minyon için Projectile Prefab veya Spawn Point atanmamış!");
            }
        }
    }
}
