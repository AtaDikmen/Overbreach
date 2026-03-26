using Audio;
using Character;
using Character.Combat;
using Character.Combat.Projectile;
using Core;
using Core.Data;
using Core.Managers;
using Cysharp.Threading.Tasks;
using Enums;
using Interfaces;
using Normal.Realtime;
using Stats;
using UI;
using UI.Modals;
using UnityEngine;
using VContainer;
using VFX;

namespace TowerSystem
{
    [RequireComponent(typeof(RealtimeView))]
    [RequireComponent(typeof(RealtimeTransform))]
    [RequireComponent(typeof(StatsController))]
    [RequireComponent(typeof(HealthController))]
    [RequireComponent(typeof(CombatBroadcaster))]
    [RequireComponent(typeof(CombatListener))]
    [RequireComponent(typeof(NetworkDependencyInjector))]
    public class TowerController : MonoBehaviour, IInteractable
    {
        [Header("Data")]
        [SerializeField] private TowerData towerData;
        [SerializeField] private Transform firePoint;

        [Header("Visuals")]
        [SerializeField] private MeshRenderer bannerRenderer;
        [SerializeField] private Material blueTeamMaterial;
        [SerializeField] private Material redTeamMaterial;

        [Header("Settings")]
        [SerializeField] private LayerMask enemyLayer;

        // --- Dependencies ---
        private StatsController            _stats;
        private HealthController           _health;
        private CombatBroadcaster          _broadcaster;
        private RealtimeView               _realtimeView;
        private NetworkVfxManager          _vfxManager;
        private TowerDB                    _towerDB;
        private UIManager                  _uiManager;
        private TowerSync                  _sync;
        private EconomyManager             _economyManager;
        private NetworkNotificationManager _notificationManager;
        private NetworkAudioManager        _networkAudio;

        // --- State ---
        private Team        _myTeam;
        private Transform   _currentTarget;
        private float       _lastAttackTime;
        private float       _attackRange;
        private TowerSocket _mySocket;

        private          float      _targetScanTimer;
        private const    float      TargetScanInterval = 0.25f;
        private readonly Collider[] _hitResults        = new Collider[20];

        [Inject]
        public void Construct(NetworkVfxManager vfxManager, TowerDB towerDB, UIManager uiManager, EconomyManager economyManager, NetworkNotificationManager notificationManager, NetworkAudioManager audioManager)
        {
            _vfxManager          = vfxManager;
            _towerDB             = towerDB;
            _uiManager           = uiManager;
            _economyManager      = economyManager;
            _notificationManager = notificationManager;
            _networkAudio        = audioManager;
        }

        public void SetSocket(TowerSocket socket)
        {
            _mySocket = socket;
        }

        private void Awake()
        {
            _stats        = GetComponent<StatsController>();
            _health       = GetComponent<HealthController>();
            _broadcaster  = GetComponent<CombatBroadcaster>();
            _realtimeView = GetComponent<RealtimeView>();
            _sync         = GetComponent<TowerSync>();
        }

        private void OnEnable()
        {
            if(_health != null)
                _health.OnDeath.AddListener(HandleTowerDeath);
        }

        private void OnDisable()
        {
            if(_health != null)
                _health.OnDeath.RemoveListener(HandleTowerDeath);
        }

        public void InitializeTower(Team team, int currentLevel = 1)
        {
            _myTeam = team;

            if(towerData != null)
            {
                var currentLevelData = towerData.GetLevelData(currentLevel);

                if(currentLevelData != null)
                {
                    _stats.Initialize(currentLevelData.Stats);
                    _health.Initialize();
                    _attackRange = currentLevelData.AttackRange;
                }
            }

            SetTeamColor(team);
        }

        private void SetTeamColor(Team team)
        {
            if(bannerRenderer == null) return;

            bannerRenderer.material = team switch
                                      {
                                          Team.Blue => blueTeamMaterial,
                                          Team.Red  => redTeamMaterial,
                                          _         => bannerRenderer.material
                                      };
        }

        private void Update()
        {
            if(!_realtimeView.isOwnedLocallySelf) return;

            if(_health.IsDead) return;

            _targetScanTimer -= Time.deltaTime;
            if(_targetScanTimer <= 0f)
            {
                FindTarget();
                _targetScanTimer = TargetScanInterval;
            }

            if(_currentTarget != null)
                TryAttack();
        }

        private void FindTarget()
        {
            if(IsValidTarget(_currentTarget)) return;

            _currentTarget = null;

            int hitCount = Physics.OverlapSphereNonAlloc(transform.position, _attackRange, _hitResults, enemyLayer);

            float     closestDist = Mathf.Infinity;
            Transform bestTarget  = null;

            for(int i = 0; i < hitCount; i++)
            {
                var hitCollider = _hitResults[i];
                if(hitCollider.transform == transform) continue;

                var targetHealth = hitCollider.GetComponentInParent<HealthController>();
                if(targetHealth != null && !targetHealth.IsDead)
                {
                    if(IsEnemy(hitCollider.transform))
                    {
                        float dist = Vector3.Distance(transform.position, hitCollider.transform.position);
                        if(dist < closestDist)
                        {
                            closestDist = dist;
                            bestTarget  = hitCollider.transform;
                        }
                    }
                }
            }

            _currentTarget = bestTarget;
        }

        private bool IsEnemy(Transform target)
        {
            var teamable = target.GetComponentInParent<ITeamable>();
            if(teamable != null)
                return teamable.Team != Team.Neutral && teamable.Team != _myTeam;

            return false;
        }

        private bool IsValidTarget(Transform target)
        {
            if(target == null)
                return false;

            if(target.TryGetComponent(out HealthController health) && health.IsDead)
                return false;

            if(Vector3.Distance(transform.position, target.position) > _attackRange)
                return false;

            return true;
        }

        private void TryAttack()
        {
            float attackSpeed = _stats.AttackSpeed.Value;
            float cooldown    = attackSpeed > 0 ? 1f / attackSpeed : 1f;

            if(!(Time.time >= _lastAttackTime + cooldown))
                return;

            Fire();
            _lastAttackTime = Time.time;
        }

        private void Fire()
        {
            var currentLvlData = towerData.GetLevelData(_sync.Level);
            if(currentLvlData == null || currentLvlData.ProjectilePrefab == null || _currentTarget == null) return;

            var targetCenter = _currentTarget.position;

            var targetCollider = _currentTarget.GetComponent<Collider>()
                                 ?? _currentTarget.GetComponentInChildren<Collider>()
                                 ?? _currentTarget.GetComponentInParent<Collider>();

            if(targetCollider != null)
                targetCenter = targetCollider.bounds.center;
            else
                targetCenter += Vector3.up * 1.0f;

            var fireDirection      = (targetCenter - firePoint.position).normalized;
            var projectileRotation = Quaternion.LookRotation(fireDirection);

            float absoluteDamage = _stats.Damage.Value;

            var options = new Realtime.InstantiateOptions
                          {
                              ownedByClient = true,
                              useInstance   = _realtimeView.realtime
                          };

            var projectileObj = Realtime.Instantiate("Projectile/" + currentLvlData.ProjectilePrefab.name, firePoint.position, projectileRotation, options);

            var projectile = projectileObj.GetComponent<BaseProjectile>();
            projectile.Initialize(_broadcaster, _vfxManager, fireDirection, absoluteDamage);
        }

        // Düşman kuleyi öldürdüğünde tetiklenen normal akış
        private void HandleTowerDeath()
        {
            if(!_realtimeView.isOwnedLocallySelf) return;
            _networkAudio.BroadcastPlaySound(SoundType.Sfx_Tower_Destroy, gameObject.transform.position);

            Debug.Log($"<color=red>[Tower Destroyed]</color> {_myTeam} takımının kulesi yıkıldı!");

            _notificationManager.BroadcastNotification(NotificationType.TowerDestroyed, _myTeam);

            _mySocket?.MarkAsDestroyed();

            _vfxManager?.BroadcastVfx(VfxType.Destroy_Tower, transform.position, Quaternion.identity);

            Realtime.Destroy(gameObject);
        }

        // Oyuncu UI üzerinden bedelini ödeyerek kuleyi yıktığında çağrılır (Host Only)
        public void DemolishTower()
        {
            if(!_realtimeView.isOwnedLocallySelf) return;
            _networkAudio.BroadcastPlaySound(SoundType.Sfx_Tower_Destroy, gameObject.transform.position);

            Debug.Log($"<color=yellow>[Tower Demolished]</color> {_myTeam} takımının kulesi oyuncu tarafından yıkıldı!");

            // Health üzerinden gelen ölümü dinlemeyi bırakıyoruz ki 'MarkAsDestroyed' çalışmasın
            if(_health != null)
                _health.OnDeath.RemoveListener(HandleTowerDeath);

            if(_mySocket != null)
                _mySocket.MarkAsEmpty(); // Soket Empty durumuna geçer (Yeniden inşa edilebilir)

            if(_vfxManager != null)
                _vfxManager.BroadcastVfx(VfxType.Destroy_Tower, transform.position, Quaternion.identity);

            Realtime.Destroy(gameObject);
        }

        // --- IInteractable Implementation ---
        public string    GetInteractionPrompt() => "Manage Tower (E)";
        public Transform GetTransform()         => transform;

        public bool CanInteract(Team playerTeam)
        {
            return _myTeam == playerTeam && !_health.IsDead;
        }

        public void Interact(CharacterCore instigator)
        {
            if(!CanInteract(instigator.PlayerTeam)) return;

            OpenTowerUpgradeModalAsync(instigator).Forget();
        }

        private async UniTaskVoid OpenTowerUpgradeModalAsync(CharacterCore instigator)
        {
            if(_uiManager == null || _towerDB == null || _economyManager == null) return;

            var modal = _uiManager.GetModal<TowerUpgradeModal>(UIModalType.TowerUpgrade); // Enum'a TowerUpgrade eklemelisin
            if(modal != null)
            {
                var data = _towerDB.GetTowerData(_sync.TowerType);

                int   totalInvested    = data.GetTotalCost(_sync.Level);
                float healthPercentage = _health.CurrentHealth / _health.MaxHealth;
                int   refundAmount     = Mathf.FloorToInt((totalInvested * 0.5f) * healthPercentage);

                var result = await modal.ShowAndAwaitSelectionAsync(data, _sync.Level, refundAmount, _economyManager, instigator.PlayerTeam);

                var actionBroadcaster = instigator.GetComponent<PlayerActionBroadcaster>();
                if(actionBroadcaster != null)
                {
                    switch(result)
                    {
                        case TowerModalAction.Upgrade:
                            actionBroadcaster.RequestUpgradeTower(_sync.SocketID);
                            break;
                        case TowerModalAction.Destroy:
                            actionBroadcaster.RequestDestroyTower(_sync.SocketID);
                            break;
                    }
                }
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, towerData != null ? towerData.GetLevelData(1)?.AttackRange ?? 10f : 10f);
        }
    }
}
