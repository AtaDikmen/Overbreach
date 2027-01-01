using System;
using Character;
using Enums;
using Models;
using Normal.Realtime;
using UnityEngine;
using VContainer;

namespace Core.Managers
{
    [RequireComponent(typeof(RealtimeView))]
    public class EconomyManager : RealtimeComponent<EconomyModel>
    {
        [Header("Economy Settings")]
        [SerializeField] private int startingGold = 500;
        [SerializeField] private int passiveGoldPerSecond = 2;

        public event Action<int> OnBlueTeamGoldChanged;
        public event Action<int> OnRedTeamGoldChanged;

        // --- Brüt (Toplam) Kazanç Takibi ---
        public int TotalEarnedBlueGold { get; private set; }
        public int TotalEarnedRedGold  { get; private set; }

        private int _previousBlueGold = 0;
        private int _previousRedGold  = 0;

        private  MatchManager _matchManager;
        internal bool         CanProcessOrders => IsPlaying && _matchManager.CanSimulate && model != null && model.funded;

        private bool IsHost => MatchAuthorityManager.IsHost(realtime);

        internal float MatchSeconds => IsPlaying ? _matchManager.StateElapsed : 0f;
        public   bool  IsPlaying    => _matchManager != null && _matchManager.CurrentState == MatchState.InGame;

        // One XP per match second comes from the room clock. Only the host writes bonus XP.
        public int GetMatchXp(CharacterCore player)
        {
            if(!player || !player.IsInitialized) return 0;
            int entityId = player.HealthController.EntityID;
            if(!IsPlaying || model == null || entityId == 0) return 0;
            int bonus = model.bonusXp.TryGetValue((uint)entityId, out var entry) ? entry.total : 0;
            return Mathf.Min(player.ClassData.MaxMatchXp, Mathf.FloorToInt(_matchManager.StateElapsed) + bonus);
        }

        public void AwardBonusXp(CharacterCore player, int amount)
        {
            if(!player || !player.IsInitialized) return;
            int entityId = player.HealthController.EntityID;
            if(model == null || !IsHost || !IsPlaying || entityId == 0 || amount <= 0) return;
            if(GetMatchXp(player) >= player.ClassData.MaxMatchXp) return;
            uint key = (uint)entityId;
            if(!model.bonusXp.TryGetValue(key, out var entry))
            {
                entry = new MatchXpModel();
                model.bonusXp.Add(key, entry);
            }
            entry.total = Mathf.Min(player.ClassData.MaxMatchXp, entry.total + amount);
        }

        [Inject]
        public void Construct(MatchManager matchManager)
        {
            _matchManager = matchManager;
        }

        private void Update()
        {
            if(model == null || !IsHost) return;
            if(!model.funded)
            {
                model.blueTeamGold = startingGold;
                model.redTeamGold  = startingGold;
                model.funded       = true;
            }
            if(!IsPlaying || !_matchManager.CanSimulate) return;
            int elapsed = Mathf.FloorToInt(MatchSeconds);
            if(elapsed <= model.paidSeconds) return;
            int income = (elapsed - model.paidSeconds) * passiveGoldPerSecond;
            model.paidSeconds  =  elapsed;
            model.blueTeamGold += income;
            model.redTeamGold  += income;
        }

        protected override void OnRealtimeModelReplaced(EconomyModel previousModel, EconomyModel currentModel)
        {
            if(previousModel != null)
            {
                previousModel.blueTeamGoldDidChange -= BlueGoldChanged;
                previousModel.redTeamGoldDidChange  -= RedGoldChanged;
            }

            if(currentModel != null)
            {
                // Delta takibi için değerleri sıfırlıyoruz ki startingGold (+500) eklendiğinde Toplam'a yansısın!
                _previousBlueGold   = 0;
                _previousRedGold    = 0;
                TotalEarnedBlueGold = 0;
                TotalEarnedRedGold  = 0;

                currentModel.blueTeamGoldDidChange += BlueGoldChanged;
                currentModel.redTeamGoldDidChange  += RedGoldChanged;

                BlueGoldChanged(currentModel, currentModel.blueTeamGold);
                RedGoldChanged(currentModel, currentModel.redTeamGold);
            }
        }

        private void BlueGoldChanged(EconomyModel model, int value)
        {
            int delta                         = value - _previousBlueGold;
            if(delta > 0) TotalEarnedBlueGold += delta; // Sadece artışları (Gelirleri) say
            _previousBlueGold = value;

            OnBlueTeamGoldChanged?.Invoke(value);
        }
        private void RedGoldChanged(EconomyModel model, int value)
        {
            int delta                        = value - _previousRedGold;
            if(delta > 0) TotalEarnedRedGold += delta; // Sadece artışları (Gelirleri) say
            _previousRedGold = value;

            OnRedTeamGoldChanged?.Invoke(value);
        }

        // Host'un (GameplayActionManager'ın) çağırdığı Kasa fonksiyonu
        public bool TrySpendGoldHost(Team team, int amount)
        {
            if(!IsHost) return false;

            if(team == Team.Blue && model.blueTeamGold >= amount)
            {
                model.blueTeamGold -= amount;
                return true;
            }
            if(team == Team.Red && model.redTeamGold >= amount)
            {
                model.redTeamGold -= amount;
                return true;
            }

            return false;
        }

        /// <summary>
        /// Takıma altın ekler (Kule iadeleri, Minyon ölümleri vb. için).
        /// Sadece Host tarafından çağrılabilir.
        /// </summary>
        public bool TryAddGoldHost(Team team, int amount)
        {
            if(!IsHost) return false;

            switch(team)
            {
                case Team.Blue:
                    model.blueTeamGold += amount;
                    return true;
                case Team.Red:
                    model.redTeamGold += amount;
                    return true;
                default:
                    return false;
            }
        }

        //Helpers

        public int GetTeamGold(Team team)
        {
            if(model == null) return 0;
            return team == Team.Blue ? model.blueTeamGold : model.redTeamGold;
        }
    }
}
