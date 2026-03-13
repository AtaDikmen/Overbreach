using Enums;
using Interfaces;
using Models;
using Normal.Realtime;

namespace TowerSystem
{
    public class TowerNetworkData : RealtimeComponent<TowerModel>, ITeamable
    {
        private TowerController _controller;

        private void Awake()
        {
            _controller = GetComponent<TowerController>();
        }

        public Team Team
        {
            get { return (Team)model.teamID; }
            set { model.teamID = (int)value; }
        }

        protected override void OnRealtimeModelReplaced(TowerModel previousModel, TowerModel currentModel)
        {
            if (previousModel != null)
                previousModel.teamIDDidChange -= OnTeamChanged;

            if (currentModel != null)
            {
                UpdateTeamColor();
                currentModel.teamIDDidChange += OnTeamChanged;
            }
        }

        private void OnTeamChanged(TowerModel model, int value)
        {
            UpdateTeamColor();
        }

        private void UpdateTeamColor()
        {
            if (_controller != null)
                _controller.InitializeTower((Team)model.teamID);
        }
    }
}
