using Audio;
using System.Collections.Generic;
using Character;
using Classes;
using Character.Combat;
using Character.Combat.Projectile;
using Combat.Projectile;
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
        private TowerTurretAim             _aim;
        private PrismBeam                  _beam;
        private WorldHealthBar             _bar;
        private EconomyManager             _economyManager;
        private NetworkNotificationManager _notificationManager;
        private NetworkAudioManager        _networkAudio;

        private Team             _myTeam;
        private HealthController _currentTarget;
        private float            _lastAttackTime;
        private float            _attackRange;
        private TowerSocket      _mySocket;
        private int              _playerLayer;

        private       float      _targetScanTimer;
        private const float      TargetScanInterval = 0.25f;
        private       Collider[] _hitResults;

        private bool           _isAggroLockedOnPlayer;
        private bool           _removed;
        private TowerRangeRing _rangeRing;
        private float          _nextShieldFlash;

        private static readonly List<TowerController>          Towers = new();
        internal static         IReadOnlyList<TowerController> Active    => Towers;
        internal                Team                           OwnerTeam => _myTeam;
        internal                float                          Radius    => _attackRange;

        internal bool Operational => !_removed && _attackRange > 0f && _myTeam != Team.Neutral &&
                                     _health && !_health.IsDead && _health.CurrentHealth > 0f;

        internal bool Targets(HealthController hero) => _currentTarget == hero;

        private readonly HashSet<int> _coverIds = new();
        private          float        _nextCoverScan, _backupHealth;
        private          int          _lastShotTarget;

        // Query on the host, where tower targeting runs. A nearby wave alone does not guarantee cover.
        internal float MinionCoverSeconds(Team team)
        {
            if(!IsValidTarget(_currentTarget) || _lastShotTarget != _currentTarget.EntityID ||
               !_currentTarget.TryGetComponent<AI.MinionSync>(out var minion) ||
               !minion.IsActive || minion.Team != team) return 0f;

            if(Time.time >= _nextCoverScan)
            {
                _nextCoverScan = Time.time + 0.15f;
                _backupHealth  = 0f;
                _coverIds.Clear();
                int count = TowerOverlap.Query(transform.position, _attackRange, enemyLayer, ref _hitResults);
                for(int i = 0; i < count; i++)
                {
                    var hp = _hitResults[i].GetComponentInParent<HealthController>();
                    if(!hp || hp == _currentTarget || !_coverIds.Add(hp.EntityID) ||
                       !hp.TryGetComponent<AI.MinionSync>(out var other) || !other.IsActive || other.Team != team ||
                       !IsValidTarget(hp)) continue;
                    _backupHealth += hp.CurrentHealth;
                }
            }
            // Reserve one incoming shot. Discount the rest of the wave for splash and enemy fire.
            float shot = _stats.Damage.Value * (_beam ? _beam.DamageMultiplier : 1f);
            float rate = _stats.AttackSpeed.Value * (_overclocked ? 1.2f : 1f);
            return EstimateCover(_currentTarget.CurrentHealth, _backupHealth, shot, rate);
        }

        internal static float EstimateCover(float health, float backup, float shot, float rate)
        {
            return Mathf.Max(0f, health + 0.55f * backup - shot) /
                   Mathf.Max(1f, shot * rate);
        }

        internal bool InAttackRange(Vector3 point) =>
            _attackRange > 0 && (point - transform.position).sqrMagnitude <= _attackRange * _attackRange;

        internal void ShowBlockedHit()
        {
            if(_removed || _health.IsDead || Time.time < _nextShieldFlash) return;
            _nextShieldFlash = Time.time + 0.16f;
            HeroPulse.TowerShield(GetComponent<Collider>().bounds);
        }

        public TowerData Data      => towerData;
        public Transform FirePoint => firePoint;
        public bool CanManage(Team team) => !_removed && _realtimeView.isOwnedLocallySelf &&
                                            CanInteract(team) && _health.CurrentHealth > 0 && _mySocket != null &&
                                            _mySocket.SocketID == _sync.SocketID && _mySocket.IsOccupiedBy(team, _sync.TowerType);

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
            // Spread newly built towers across the scan interval.
            _targetScanTimer = Mathf.Repeat(socket.SocketID * 0.618034f, 1f) * TargetScanInterval;
        }

        private void Awake()
        {
            _stats        = GetComponent<StatsController>();
            _health       = GetComponent<HealthController>();
            _broadcaster  = GetComponent<CombatBroadcaster>();
            _realtimeView = GetComponent<RealtimeView>();
            _sync         = GetComponent<TowerSync>();
            _aim          = GetComponent<TowerTurretAim>();
            _beam         = GetComponent<PrismBeam>();
            _bar          = GetComponentInChildren<WorldHealthBar>(true);

            _playerLayer = LayerMask.NameToLayer("Player");
        }

        private void OnEnable()
        {
            Towers.Add(this);
            if(_health != null)
                _health.OnDeath.AddListener(HandleTowerDeath);

            CombatBroadcaster.OnGlobalDamageEvent += HandleGlobalDamage;
        }

        private void OnDisable()
        {
            Towers.Remove(this);
            _rangeRing?.Hide();
            if(_health != null)
                _health.OnDeath.RemoveListener(HandleTowerDeath);

            CombatBroadcaster.OnGlobalDamageEvent -= HandleGlobalDamage;
        }

        private void OnDestroy() => _rangeRing?.Dispose();

        private void LateUpdate()
        {
            var player = PlayerRegistry.LocalPlayer;
            if(!player || player.HealthController.IsDead || _removed || _health.IsDead || _attackRange <= 0 ||
               _myTeam == Team.Neutral || player.PlayerTeam == Team.Neutral || player.PlayerTeam == _myTeam)
            {
                _rangeRing?.Hide();
                return;
            }

            Vector3 position = player.transform.position;
            bool    outside  = !InAttackRange(position);
            float   distance = Vector3.Distance(position, transform.position);
            if(distance >= _attackRange + 10f)
            {
                _rangeRing?.Hide();
                return;
            }
            _rangeRing ??= new TowerRangeRing(transform);
            _rangeRing.Show(_attackRange, distance, outside);
        }

        public void InitializeTower(Team team, int currentLevel = 1)
        {
            _myTeam = team;

            var level = towerData?.GetLevelData(currentLevel);
            if(level == null) return;
            _bar?.SetTower(team, currentLevel);
            _attackRange = level.AttackRange;
            var stats = level.Stats;
            if(!_stats.IsInitialized)
            {
                _stats.Initialize(stats);
                _health.Initialize();
                return;
            }

            // Keep active modifiers and the amount of health already lost.
            float previousMax = _stats.Health.Value;
            _stats.Health.SetBaseValue(stats.MaxHealth);
            _stats.Damage.SetBaseValue(stats.BaseDamage);
            _stats.AttackSpeed.SetBaseValue(stats.BaseAttackSpeed);
            _stats.MoveSpeed.SetBaseValue(stats.BaseMoveSpeed);
            _stats.Armor.SetBaseValue(stats.BaseArmor);
            float gained = _stats.Health.Value - previousMax;
            if(gained > 0 && _realtimeView.isOwnedLocallySelf) _health.Heal(gained);
        }

        private void Update()
        {
            if(!_realtimeView.isOwnedLocallySelf) return;

            if(_removed || _health.IsDead) return;

            if(_isAggroLockedOnPlayer && !IsValidTarget(_currentTarget))
            {
                UpdateTarget(null, false);
                _targetScanTimer = 0f;
            }

            _targetScanTimer -= Time.deltaTime;
            if(_targetScanTimer <= 0f)
            {
                _overclocked = EngineerCombat.IsOverclocked(this);
                FindTarget();
                _targetScanTimer = TargetScanInterval;
            }

            if(_currentTarget != null)
                TryAttack();
        }

        private bool _overclocked;

        private void FindTarget()
        {
            if(IsValidTarget(_currentTarget) &&
               (_isAggroLockedOnPlayer || _currentTarget.gameObject.layer != _playerLayer)) return;

            Vector3          center       = transform.position;
            int              count        = TowerOverlap.Query(center, _attackRange, enemyLayer, ref _hitResults);
            HealthController best         = null;
            bool             bestIsPlayer = false;
            float            bestDistance = float.PositiveInfinity;
            for(int i = 0; i < count; i++)
            {
                var candidate = _hitResults[i].GetComponentInParent<HealthController>();
                if(candidate == null || candidate == best || !candidate.isActiveAndEnabled || candidate.EntityID == 0 ||
                   candidate.IsDead || candidate.CurrentHealth <= 0) continue;

                bool  player   = candidate.gameObject.layer == _playerLayer;
                float distance = (candidate.transform.position - center).sqrMagnitude;
                if(distance > _attackRange * _attackRange) continue;
                // Minions take priority unless a player has drawn aggro.
                if(best != null && (player == bestIsPlayer ? distance >= bestDistance : player)) continue;
                if(!IsEnemy(candidate.transform)) continue;
                best         = candidate;
                bestIsPlayer = player;
                bestDistance = distance;
            }

            UpdateTarget(best, false);
        }

        private void UpdateTarget(HealthController target, bool aggroLocked)
        {
            if(_currentTarget != target)
            {
                _nextCoverScan  = 0f;
                _lastShotTarget = 0;
            }
            _currentTarget         = target;
            _isAggroLockedOnPlayer = aggroLocked;
            int id                                              = target != null ? target.EntityID : 0;
            if(_sync.TargetEntityID != id) _sync.TargetEntityID = id;
            if(_beam != null) _beam.Track(id);
        }

        private bool IsEnemy(Transform target)
        {
            var team = target.GetComponentInParent<ITeamable>()?.Team ?? Team.Neutral;
            return team != Team.Neutral && team != _myTeam;
        }

        private bool IsValidTarget(HealthController target)
        {
            return target != null && target.isActiveAndEnabled && target.EntityID != 0 &&
                   !target.IsDead && target.CurrentHealth > 0 &&
                   InAttackRange(target.transform.position) &&
                   IsEnemy(target.transform);
        }

        private void TryAttack()
        {
            float attackSpeed = _stats.AttackSpeed.Value * (_overclocked ? 1.2f : 1f);
            float cooldown    = attackSpeed > 0 ? 1f / attackSpeed : 1f;

            if(!(Time.time >= _lastAttackTime + cooldown))
                return;

            if(!IsValidTarget(_currentTarget))
            {
                UpdateTarget(null, false);
                _targetScanTimer = 0f;
                return;
            }
            int firedAt = _currentTarget.EntityID;
            if(Fire())
            {
                _lastAttackTime = Time.time;
                _lastShotTarget = firedAt;
            }
        }

        public void PlayUpgradeEffect()
        {
            _vfxManager?.BroadcastVfx(VfxType.LvlUp_Tower, transform.position, Quaternion.identity);
        }

        private bool Fire()
        {
            if(_beam != null)
            {
                _broadcaster.BroadcastHit(new CombatHitData
                                          {
                                              TargetEntityID = _currentTarget.EntityID,
                                              Damage         = _stats.Damage.Value * _beam.DamageMultiplier,
                                              DamageType     = DamageType.Default
                                          });
                return true;
            }

            var currentLvlData = towerData.GetLevelData(_sync.Level);
            if(currentLvlData?.ProjectilePrefab == null || firePoint == null) return false;

            var targetCollider = _currentTarget.GetComponent<Collider>()
                                 ?? _currentTarget.GetComponentInChildren<Collider>();

            var targetCenter = targetCollider != null
                ? targetCollider.bounds.center
                : _currentTarget.transform.position + (Vector3.up * 1.0f);

            var fireDirection = (targetCenter - firePoint.position).normalized;
            if(_aim != null && !_aim.IsAligned(targetCenter)) return false;
            var projectileRotation = Quaternion.LookRotation(fireDirection);

            float absoluteDamage = _stats.Damage.Value;

            var options = new Realtime.InstantiateOptions
                          {
                              ownedByClient = true,
                              useInstance   = _realtimeView.realtime
                          };

            var projectileObj = Realtime.Instantiate("Projectile/" + currentLvlData.ProjectilePrefab.name, firePoint.position, projectileRotation, options);

            if(projectileObj == null) return false;
            if(!projectileObj.TryGetComponent<BaseProjectile>(out var projectile))
            {
                Realtime.Destroy(projectileObj);
                return false;
            }

            if(projectile is HomingProjectile homingProj)
                homingProj.InitializeHoming(_broadcaster, _vfxManager, fireDirection, absoluteDamage, _currentTarget.EntityID);
            else
                projectile.Initialize(_broadcaster, _vfxManager, fireDirection, absoluteDamage);
            if(_aim != null) _sync.NotifyShot();
            return true;
        }

        private void HandleGlobalDamage(int attackerID, int targetID, float damage, bool isCritical, DamageType damageType)
        {
            // Sadece host kule mantığını işletir
            if(_removed || !_realtimeView.isOwnedLocallySelf || _health.IsDead) return;

            var attacker = EntityRegistry.GetTransform(attackerID);
            if(attacker == null || attacker.gameObject.layer != _playerLayer) return;
            var victim = EntityRegistry.GetTransform(targetID);
            if(victim == null || victim.gameObject.layer != _playerLayer) return;
            if(_isAggroLockedOnPlayer && IsValidTarget(_currentTarget)) return;
            if(victim.GetComponentInParent<ITeamable>()?.Team != _myTeam) return;

            var health = attacker.GetComponentInParent<HealthController>();
            if(!IsValidTarget(health)) return;
            UpdateTarget(health, true);
            _lastAttackTime = 0f;
        }

        // Düşman kuleyi yıktığında tetiklenen normal akış
        private void HandleTowerDeath()
        {
            if(_removed || !_realtimeView.isOwnedLocallySelf) return;
            _removed = true;
            if(_towerDB != null && _towerDB.TowerKillReward > 0 && _myTeam != Team.Neutral)
                GameplayEvents.OnTowerDestroyed?.Invoke(_myTeam, transform.position, _towerDB.TowerKillReward);

            _networkAudio?.BroadcastPlaySound(SoundType.Sfx_Tower_Destroy, gameObject.transform.position);

            Debug.Log($"<color=red>[Tower Destroyed]</color> {_myTeam} takımının kulesi yıkıldı!");

            _notificationManager?.BroadcastNotification(NotificationType.TowerDestroyed, _myTeam);

            _mySocket?.MarkAsDestroyed();

            _vfxManager?.BroadcastVfx(VfxType.Destroy_Tower, transform.position, Quaternion.identity);

            Realtime.Destroy(gameObject);
        }

        // Satış yalnızca iade verir, karşı takıma yıkım ödülü vermez.
        public bool TryDemolishTower(Team team)
        {
            if(!CanManage(team)) return false;
            _removed = true;
            _networkAudio?.BroadcastPlaySound(SoundType.Sfx_Tower_Destroy, gameObject.transform.position);

            Debug.Log($"<color=yellow>[Tower Demolished]</color> {_myTeam} takımının kulesi oyuncu tarafından yıkıldı!");

            // Health üzerinden gelen ölümü dinlemeyi bırakıyoruz ki 'MarkAsDestroyed' çalışmasın
            if(_health != null)
                _health.OnDeath.RemoveListener(HandleTowerDeath);

            if(_mySocket != null)
                _mySocket.MarkAsEmpty(); // Soket Empty durumuna geçer (Yeniden inşa edilebilir)

            if(_vfxManager != null)
                _vfxManager.BroadcastVfx(VfxType.Destroy_Tower, transform.position, Quaternion.identity);

            Realtime.Destroy(gameObject);
            return true;
        }

        // --- IInteractable Implementation ---
        public string    PromptKey      => "Upgrade";
        public Transform GetTransform() => transform;

        public bool CanInteract(Team playerTeam)
        {
            return !_removed && _myTeam == playerTeam && !_health.IsDead;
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

                int entityID      = _health.EntityID;
                int expectedLevel = _sync.Level;
                var result        = await modal.ShowAndAwaitSelectionAsync(data, expectedLevel, _health, _economyManager, instigator.PlayerTeam);

                if(this == null || instigator == null || _removed) return;
                var actionBroadcaster = instigator.GetComponent<PlayerActionBroadcaster>();
                if(actionBroadcaster != null)
                {
                    switch(result)
                    {
                        case TowerModalAction.Upgrade:
                            actionBroadcaster.RequestUpgradeTower(entityID, expectedLevel);
                            break;
                        case TowerModalAction.Destroy:
                            actionBroadcaster.RequestDestroyTower(entityID, expectedLevel);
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
