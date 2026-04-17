using Audio;
using Classes;
using Enums;
using Normal.Realtime;
using UnityEngine;
using VContainer;

namespace Core.Managers
{
    public class GameplayRewardSystem : MonoBehaviour
    {
        [Header("In-Match Economy")]
        private readonly float _rewardRangeSqr = 30f * 30f;

        [Header("Match End Rewards (PlayFab)")]
        [SerializeField] private int matchXpReward = 250;

        private EconomyManager      _economyManager;
        private NetworkAudioManager _networkAudio;
        private Realtime            _realtime;
        private UserDataManager     _userDataManager;

        private bool IsHost => _realtime != null && _realtime.clientID == 0;

        [Inject]
        public void Construct(EconomyManager economyManager, NetworkAudioManager networkAudio, Realtime realtime, UserDataManager userDataManager)
        {
            _economyManager  = economyManager;
            _networkAudio    = networkAudio;
            _realtime        = realtime;
            _userDataManager = userDataManager; 
        }

        private void OnEnable()
        {
            GameplayEvents.OnMinionDied     += HandleMinionDeathReward;
            GameplayEvents.OnTowerDestroyed += HandleTowerDestroyReward;
            GameplayEvents.OnPlayerDied     += HandlePlayerDeathReward;
        }

        private void OnDisable()
        {
            GameplayEvents.OnMinionDied     -= HandleMinionDeathReward;
            GameplayEvents.OnTowerDestroyed -= HandleTowerDestroyReward;
            GameplayEvents.OnPlayerDied     -= HandlePlayerDeathReward;
        }
        
        public void ProcessMatchEndRewards(Team winningTeam, Team localPlayerTeam)
        {
            if(_userDataManager == null || !_userDataManager.IsDataLoaded) return;
            if(localPlayerTeam == Team.Neutral) return;

            bool isVictory = (winningTeam == localPlayerTeam);
            int  finalXp   = matchXpReward;

            Debug.Log($"<color=cyan>[PlayFab Rewards]</color> Maç Bitti! Zafer: {isVictory} | Kazanılan Profil XP: {finalXp}");

            _userDataManager.AddXP(finalXp);
            _userDataManager.GrantMatchRewardAsync(isVictory).Forget();
        }

        private void HandleMinionDeathReward(Team deadMinionTeam, Vector3 minionDeathPosition, int rewardGold, int rewardXP)
        {
            // İşlemleri sadece yetkili (Host) makinede yapıyoruz!
            if (!IsHost) return;

            Team enemyTeam = deadMinionTeam == Team.Red ? Team.Blue : Team.Red;
            bool isAnyAllyInRewardRange = false;

            for(int i = 0; i < PlayerRegistry.Players.Count; i++)
            {
                var player = PlayerRegistry.Players[i];

                if(player == null || player.PlayerTeam != enemyTeam || player.HealthController.IsDead)
                    continue;

                float sqrDistance = (player.transform.position - minionDeathPosition).sqrMagnitude;

                if(sqrDistance <= _rewardRangeSqr)
                {
                    isAnyAllyInRewardRange = true;
                    
                    // TODO: İleride In-Match Leveling XP dağıtımı burada oyuncu bazlı yapılacak
                    // player.GetComponent<InGameLevelManager>()?.AddXP(rewardXP);

                    break; // Optimizasyon: Takım altını olduğu için 1 kişi bulmamız yeterli, döngüden çık.
                }
            }

            if(isAnyAllyInRewardRange)
            {
                if (_economyManager.TryAddGoldHost(enemyTeam, rewardGold))
                {
                    // Sadece host broadcast ettiği için network spamı engellenmiş oldu!
                    _networkAudio.BroadcastPlaySound(SoundType.Sfx_Minion_Coin, minionDeathPosition);
                }
            }
        }

        private void HandleTowerDestroyReward(Team destroyedTowerTeam, Vector3 towerPosition, int rewardGold)
        {
            if (!IsHost) return;

            Team enemyTeam = destroyedTowerTeam == Team.Red ? Team.Blue : Team.Red;

            // Kule yıkımı globaldir, menzil aranmaz, tüm takıma direkt altın eklenir.
            if (_economyManager.TryAddGoldHost(enemyTeam, rewardGold))
            {
                _networkAudio.BroadcastPlaySound(SoundType.Sfx_Tower_Destroy, towerPosition);
                Debug.Log($"<color=yellow>[Reward System]</color> {enemyTeam} takımı kule yıktığı için {rewardGold} altın kazandı.");
            }
        }

        private void HandlePlayerDeathReward(Team deadPlayerTeam, Vector3 deathPosition, int rewardGold, int rewardXP)
        {
            if (!IsHost) return;

            Team enemyTeam = deadPlayerTeam == Team.Red ? Team.Blue : Team.Red;

            // Oyuncu öldürme altını tüm takıma yansır (Asist sistemi istenirse ileride buraya menzil eklenebilir)
            if (_economyManager.TryAddGoldHost(enemyTeam, rewardGold))
            {
                // Örn: Sfx_Player_Kill_Reward gibi bir ses çalınabilir
                // _networkAudio.BroadcastPlaySound(SoundType.Sfx_Kill_Reward, deathPosition);
                Debug.Log($"<color=yellow>[Reward System]</color> {enemyTeam} takımı oyuncu öldürdüğü için {rewardGold} altın kazandı.");
            }
        }
    }
}