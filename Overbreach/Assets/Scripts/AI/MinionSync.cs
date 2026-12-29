using System;
using Enums;
using Helpers;
using Interfaces;
using Models;
using Normal.Realtime;
using UnityEngine;

namespace AI
{
    public class MinionSync : RealtimeComponent<MinionModel>, ITeamable
    {
        [Header("References")]
        [SerializeField] private GameObject visualRoot;
        [SerializeField] private Collider minionCollider;

        private TeamVisuals _teamVisuals;

        internal MinionFeedback Feedback { get; private set; }
        internal event Action   OnHealPulse;

        public event Action<MinionStateEnum> OnStateChanged;

        public   bool            IsActive         => model is { isActive: true };
        internal float           ActivatedAt      { get; private set; }
        public   MinionStateEnum CurrentStateEnum => model != null ? (MinionStateEnum)model.state : MinionStateEnum.Idle;
        public   LaneType        CurrentLane      => model != null ? (LaneType)model.lane : LaneType.Mid;
        public   Team            Team             => model != null ? (Team)model.team : Team.Neutral;
        public int TargetEntityID
        {
            get { return model?.targetEntityID ?? 0; }
            set
            {
                if(model != null) model.targetEntityID = value;
            }
        }

        private void Awake()
        {
            _teamVisuals = GetComponent<TeamVisuals>();
            if(visualRoot != null) Feedback = visualRoot.AddComponent<MinionFeedback>();
        }

        protected override void OnRealtimeModelReplaced(MinionModel previousModel, MinionModel currentModel)
        {
            if(previousModel != null)
            {
                previousModel.healPulseDidChange -= HandlePulse;
                previousModel.isActiveDidChange  -= OnActiveStateChanged;
                previousModel.stateDidChange     -= OnModelStateChanged;
                previousModel.teamDidChange      -= OnModelTeamChanged;
            }

            if(currentModel != null)
            {
                if(currentModel.isFreshModel)
                {
                    currentModel.isActive = false;
                }

                UpdateVisibility(currentModel.isActive);

                currentModel.healPulseDidChange += HandlePulse;
                currentModel.isActiveDidChange  += OnActiveStateChanged;
                currentModel.stateDidChange     += OnModelStateChanged;
                currentModel.teamDidChange      += OnModelTeamChanged;

                _teamVisuals?.UpdateTeamVisuals((Team)currentModel.team);
                OnStateChanged?.Invoke((MinionStateEnum)currentModel.state);
            }
        }

        internal void SendHealPulse()
        {
            if(IsActive && realtimeView.isOwnedLocallySelf) model.healPulse++;
        }

        private void HandlePulse(MinionModel source, uint value) => OnHealPulse?.Invoke();

        private void OnActiveStateChanged(MinionModel minionModel, bool value)
        {
            UpdateVisibility(value);
        }

        private void OnModelStateChanged(MinionModel minionModel, uint value)
        {
            if(minionCollider != null) minionCollider.enabled = IsActive && (MinionStateEnum)value != MinionStateEnum.Dead;
            OnStateChanged?.Invoke((MinionStateEnum)value);
        }

        private void OnModelTeamChanged(MinionModel minionModel, uint value)
        {
            _teamVisuals?.UpdateTeamVisuals((Team)value);
        }

        private void UpdateVisibility(bool isVisible)
        {
            if(isVisible) ActivatedAt = Time.time;
            if(visualRoot != null) visualRoot.SetActive(isVisible);
            if(minionCollider != null) minionCollider.enabled = isVisible && CurrentStateEnum != MinionStateEnum.Dead;
        }


        public void SetupSpawnData(Team team, LaneType lane, float health, MinionStateEnum stateEnum)
        {
            if(model == null) return;

            model.targetEntityID = 0;
            model.team           = (uint)team;
            model.lane           = (uint)lane;
            model.health         = health;
            model.state          = (uint)stateEnum;
            model.isActive       = true;
        }

        /// <summary>
        /// Minyonu havuza geri gönderirken (veya ön yüklemede) aktifliğini kapatır.
        /// </summary>
        public void SetActiveStatus(bool status)
        {
            if(model == null) return;
            if(!status) model.targetEntityID = 0;
            model.isActive = status;
        }

        public void SetState(MinionStateEnum newStateEnum)
        {
            if(model == null) return;
            model.state = (uint)newStateEnum;
        }
    }
}
