using Normal.Realtime;
using Enums;
using Helpers;
using Interfaces;
using Models;
using UnityEngine;

namespace Character.Network
{
    [RequireComponent(typeof(TeamVisuals))]
    public class PlayerSync : RealtimeComponent<PlayerModel>, ITeamable
    {
        private TeamVisuals _teamVisuals;
        internal PlayerModel State => model;

        public Team Team
        {
            get { return model != null ? (Team)model.teamID : Team.Neutral; }
            set
            {
                if(model != null) model.teamID = (int)value;
            }
        }

        private void Awake()
        {
            _teamVisuals = GetComponent<TeamVisuals>();
        }

        public void SetInitialTeam(Team team)
        {
            if(realtimeView.isOwnedLocallySelf && model != null)
                model.teamID = (int)team;
        }

        protected override void OnRealtimeModelReplaced(PlayerModel previousModel, PlayerModel currentModel)
        {
            if(previousModel != null)
            {
                previousModel.teamIDDidChange -= OnTeamChanged;
            }

            if(currentModel != null)
            {
                currentModel.teamIDDidChange += OnTeamChanged;
                
                _teamVisuals?.UpdateTeamVisuals((Team)currentModel.teamID);
            }
        }

        private void OnTeamChanged(PlayerModel playerModel, int value)
        {
            _teamVisuals?.UpdateTeamVisuals((Team)value);
        }
    }
}
