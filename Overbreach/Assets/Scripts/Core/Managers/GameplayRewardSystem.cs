using Audio;
using Classes;
using Enums;
using UnityEngine;
using VContainer;

namespace Core.Managers
{
    public class GameplayRewardSystem : MonoBehaviour
    {
        private readonly float          _rewardRangeSqr = 30f * 30f;
        
        private EconomyManager      _economyManager;
        private NetworkAudioManager _networkAudio;

        [Inject]
        public void Construct(EconomyManager economyManager, NetworkAudioManager networkAudio)
        {
            _economyManager = economyManager;
            _networkAudio   = networkAudio;
        }

        private void OnEnable()  => GameplayEvents.OnMinionDied += HandleMinionDeathReward;
        private void OnDisable() => GameplayEvents.OnMinionDied -= HandleMinionDeathReward;

        private void HandleMinionDeathReward(Team deadMinionTeam, Vector3 minionDeathPosition, int rewardGold, int rewardXP)
        {
            Team enemyTeam              = deadMinionTeam == Team.Red ? Team.Blue : Team.Red;
            bool isAnyAllyInRewardRange = false;

            // 1. SADECE OYUNCU LİSTESİNİ TARA (O(N) karmaşıklığı, N = Maksimum 10 Oyuncu)
            for(int i = 0; i < PlayerRegistry.Players.Count; i++)
            {
                var player = PlayerRegistry.Players[i];

                // 2. FİLTRELEME: Oyuncu düşman takımında değilse veya ölüyse atla
                if(player == null || player.PlayerTeam != enemyTeam || player.HealthController.IsDead)
                    continue;

                // 3. MESAFE KONTROLÜ
                float sqrDistance = (player.transform.position - minionDeathPosition).sqrMagnitude;

                if(sqrDistance <= _rewardRangeSqr)
                {
                    isAnyAllyInRewardRange = true;

                    // TODO: İleride XP sistemi eklendiğinde
                    // _xpManager.TryAddXPHost(player.HealthController.EntityID, rewardXP);
                }
            }

            // 4. GLOBAL ALTIN KAZANIMI SART KONTROLÜ
            if(isAnyAllyInRewardRange)
            {
                bool success = _economyManager.TryAddGoldHost(enemyTeam, rewardGold);
                if(success)
                {
                    _networkAudio.BroadcastPlaySound(SoundType.Sfx_Minion_Coin, minionDeathPosition);
                    //Debug.Log($"<color=yellow>[Reward System]</color> {enemyTeam} takımı {rewardGold} altın kazandı.");
                }
                else
                    Debug.Log($"<color=red>[Reward System]</color> {enemyTeam} takımı {rewardGold} altın kazanamadı. Bir şeyler ters gitti.");
            }
        }
    }
}
