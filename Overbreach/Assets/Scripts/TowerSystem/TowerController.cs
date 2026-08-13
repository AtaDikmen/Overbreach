using Audio;
using Character;
using Character.Combat;
using Character.Combat.Projectile;
using Combat.Projectile;
using Core;
using Core.Data;
using Core.Managers;
using Cysharp.Threading.Tasks;
using Enums;
using Helpers;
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
        private TeamVisuals                _teamVisuals;

        private Team        _myTeam;
        private Transform   _currentTarget;
        private float       _lastAttackTime;
        private float       _attackRange;
        private TowerSocket _mySocket;
        private int         _playerLayer;

        private          float      _targetScanTimer;
        private const    float      TargetScanInterval = 0.25f;
        private readonly Collider[] _hitResults        = new Collider[20];

        private bool _isAggroLockedOnPlayer;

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
            _teamVisuals  = GetComponent<TeamVisuals>();

            _playerLayer = LayerMask.NameToLayer("Player");
        }

        private void OnEnable()
        {
            if(_health != null)
                _health.OnDeath.AddListener(HandleTowerDeath);

            CombatBroadcaster.OnGlobalDamageEvent += HandleGlobalDamage;
        }

        private void OnDisable()
        {
            if(_health != null)
                _health.OnDeath.RemoveListener(HandleTowerDeath);

            CombatBroadcaster.OnGlobalDamageEvent -= HandleGlobalDamage;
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

            _teamVisuals?.UpdateTeamVisuals(team);
        }

        private void Update()
        {
            if(!_realtimeView.isOwnedLocallySelf) return;

            if(_health.IsDead) return;

            // Eğer oyuncuya kilitlendiysek hedefin hala geçerli (hayatta ve menzilde) olup olmadığını kontrol et
            if(_isAggroLockedOnPlayer && !IsValidTarget(_currentTarget))
                UpdateTarget(null, false);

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
            // 1. KURAL: Eğer dostumuzu korumak için bir oyuncuya kilitlendiysek ve adam hala menzildeyse hedef arama!
            if(_isAggroLockedOnPlayer && IsValidTarget(_currentTarget)) return;

            // 2. KURAL: Mevcut hedefimiz geçerliyse ve bu bir MİNYONSA, vurmaya devam et (hedef sapmasın).
            bool hasValidTarget        = IsValidTarget(_currentTarget);
            bool isCurrentTargetPlayer = hasValidTarget && _currentTarget.gameObject.layer == _playerLayer;

            if(hasValidTarget && !isCurrentTargetPlayer) return;

            _currentTarget         = null;
            _isAggroLockedOnPlayer = false;

            int hitCount = Physics.OverlapSphereNonAlloc(transform.position, _attackRange, _hitResults, enemyLayer);

            Transform bestMinion = null;
            float     minionDist = Mathf.Infinity;
            Transform bestPlayer = null;
            float     playerDist = Mathf.Infinity;

            for(int i = 0; i < hitCount; i++)
            {
                var hitCollider = _hitResults[i];
                if(hitCollider.transform == transform) continue;

                var targetHealth = hitCollider.GetComponentInParent<HealthController>();
                if(targetHealth != null && !targetHealth.IsDead)
                {
                    if(IsEnemy(hitCollider.transform))
                    {
                        float dist     = Vector3.Distance(transform.position, hitCollider.transform.position);
                        bool  isPlayer = hitCollider.gameObject.layer == _playerLayer;

                        if(isPlayer)
                        {
                            if(dist < playerDist)
                            {
                                playerDist = dist;
                                bestPlayer = hitCollider.transform;
                            }
                        }
                        else
                        {
                            if(dist < minionDist)
                            {
                                minionDist = dist;
                                bestMinion = hitCollider.transform;
                            }
                        }
                    }
                }
            }

            // 3. KURAL: Odakta kilitli bir oyuncu yoksa ÖNCELİK MİNYONUN, yoksa Oyuncunun.
            UpdateTarget(bestMinion != null ? bestMinion : bestPlayer, false);
        }
        
        private void UpdateTarget(Transform newTarget, bool isAggroLocked)
        {
            _currentTarget         = newTarget;
            _isAggroLockedOnPlayer = isAggroLocked;

            int targetEntityId = 0;
            if (newTarget != null)
            {
                var targetHealth = newTarget.GetComponentInParent<HealthController>();
                if (targetHealth != null)
                    targetEntityId = targetHealth.EntityID;
            }

            if (_sync.TargetEntityID != targetEntityId)
                _sync.TargetEntityID = targetEntityId;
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
            if(currentLvlData?.ProjectilePrefab == null || _currentTarget == null) return;

            var targetCollider = _currentTarget.GetComponent<Collider>()
                                 ?? _currentTarget.GetComponentInChildren<Collider>()
                                 ?? _currentTarget.GetComponentInParent<Collider>();

            var targetCenter = targetCollider != null
                ? targetCollider.bounds.center
                : _currentTarget.position + (Vector3.up * 1.0f);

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

            // HomingProjectile kontrolü yapıp EntityID gönderiyoruz
            var targetHealth = _currentTarget.GetComponentInParent<HealthController>();
            int targetId     = targetHealth?.EntityID ?? 0;

            if(projectile is HomingProjectile homingProj && targetId != 0)
                homingProj.InitializeHoming(_broadcaster, _vfxManager, fireDirection, absoluteDamage, targetId);
            else
                projectile.Initialize(_broadcaster, _vfxManager, fireDirection, absoluteDamage);
        }

        private void HandleGlobalDamage(int attackerID, int targetID, float damage, bool isCritical, DamageType damageType)
        {
            // Sadece host kule mantığını işletir
            if(!_realtimeView.isOwnedLocallySelf || _health.IsDead) return;

            if(_isAggroLockedOnPlayer && IsValidTarget(_currentTarget)) return;

            var attacker = EntityRegistry.GetTransform(attackerID);
            var victim   = EntityRegistry.GetTransform(targetID);

            if(attacker == null || victim == null) return;

            bool isVictimAlly    = !IsEnemy(victim) && victim.GetComponentInParent<ITeamable>()?.Team == _myTeam;
            bool isAttackerEnemy = IsEnemy(attacker);

            if(isVictimAlly && isAttackerEnemy)
            {
                // Hasar alan ve saldıran nesneler OYUNCU mu? (Minyon minyona vurunca kule tepki vermesin)
                bool isVictimPlayer   = victim.gameObject.layer == _playerLayer;
                bool isAttackerPlayer = attacker.gameObject.layer == _playerLayer;

                if(isVictimPlayer && isAttackerPlayer)
                {
                    // Rakip oyuncu bizim kule menzilimizde mi?
                    float dist = Vector3.Distance(transform.position, attacker.position);
                    if(dist <= _attackRange)
                    {
                        UpdateTarget(attacker, true);
                        _lastAttackTime = 0f;
                    }
                }
            }
        }

        // Düşman kuleyi yıktığında tetiklenen normal akış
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

            var modal = _uiManager.GetModal<TowerUpgradeModal>(UIModalType.TowerUpgrade);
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
