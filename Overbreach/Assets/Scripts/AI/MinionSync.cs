using System;
using Enums;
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

        [Header("Team Visuals")]
        [SerializeField] private Renderer[] minionRenderers;
        [SerializeField] private Material blueTeamMaterial;
        [SerializeField] private Material redTeamMaterial;

        public event Action<MinionStateEnum> OnStateChanged;

        public bool            IsActive         => model is { isActive: true };
        public MinionStateEnum CurrentStateEnum => model != null ? (MinionStateEnum)model.state : MinionStateEnum.Idle;
        public LaneType        CurrentLane      => model != null ? (LaneType)model.lane : LaneType.Mid;
        public Team            Team             => model != null ? (Team)model.team : Team.Neutral;
        public int TargetEntityID
        {
            get { return model?.targetEntityID ?? 0; }
            set
            {
                if(model != null) model.targetEntityID = value;
            }
        }

        protected override void OnRealtimeModelReplaced(MinionModel previousModel, MinionModel currentModel)
        {
            if(previousModel != null)
            {
                previousModel.isActiveDidChange -= OnActiveStateChanged;
                previousModel.stateDidChange    -= OnModelStateChanged;
                previousModel.teamDidChange     -= OnModelTeamChanged;
            }

            if(currentModel != null)
            {
                if(currentModel.isFreshModel)
                {
                    currentModel.isActive = false;
                }

                UpdateVisibility(currentModel.isActive);

                currentModel.isActiveDidChange += OnActiveStateChanged;
                currentModel.stateDidChange    += OnModelStateChanged;
                currentModel.teamDidChange     += OnModelTeamChanged;

                UpdateTeamColor((Team)currentModel.team);
                OnStateChanged?.Invoke((MinionStateEnum)currentModel.state);
            }
        }

        private void OnActiveStateChanged(MinionModel minionModel, bool value)
        {
            UpdateVisibility(value);
        }

        private void OnModelStateChanged(MinionModel minionModel, uint value)
        {
            OnStateChanged?.Invoke((MinionStateEnum)value);
        }

        private void OnModelTeamChanged(MinionModel minionModel, uint value)
        {
            UpdateTeamColor((Team)value);
        }

        private void UpdateVisibility(bool isVisible)
        {
            if(visualRoot != null) visualRoot.SetActive(isVisible);
            if(minionCollider != null) minionCollider.enabled = isVisible;
        }

        private void UpdateTeamColor(Team team)
        {
            if(minionRenderers == null || minionRenderers.Length == 0) return;

            var teamMaterial = team switch
                               {
                                   Team.Blue => blueTeamMaterial,
                                   Team.Red  => redTeamMaterial,
                                   _         => null
                               };

            foreach(var r in minionRenderers)
            {
                if(r == null)
                    continue;
                r.material = teamMaterial;
            }
        }

        public void SetupSpawnData(Team team, LaneType lane, float health, MinionStateEnum stateEnum)
        {
            if(model == null) return;

            model.team     = (uint)team;
            model.lane     = (uint)lane;
            model.health   = health;
            model.state    = (uint)stateEnum;
            model.isActive = true;
        }

        /// <summary>
        /// Minyonu havuza geri gönderirken (veya ön yüklemede) aktifliğini kapatır.
        /// </summary>
        public void SetActiveStatus(bool status)
        {
            if(model == null) return;
            model.isActive = status;
        }

        public void SetState(MinionStateEnum newStateEnum)
        {
            if(model == null) return;
            model.state = (uint)newStateEnum;
        }
    }
}
