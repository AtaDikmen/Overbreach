using Enums;
using Interfaces;
using Models;
using Normal.Realtime;

namespace TowerSystem
{
    public class TowerSync : RealtimeComponent<TowerModel>, ITeamable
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

        public int Level
        {
            get { return model.level; }
            set { model.level = value; }
        }

        public int SocketID
        {
            get { return model.socketID; }
            set { model.socketID = value; }
        }

        public TowerType TowerType
        {
            get { return (TowerType)model.towerTypeID; }
            set { model.towerTypeID = (int)value; }
        }
        
        public int TargetEntityID
        {
            get { return model.targetEntityID; }
            set { model.targetEntityID = value; }
        }

        protected override void OnRealtimeModelReplaced(TowerModel previousModel, TowerModel currentModel)
        {
            if(previousModel != null)
            {
                previousModel.teamIDDidChange -= OnStateChanged;
                previousModel.levelDidChange  -= OnStateChanged;
            }

            if(currentModel != null)
            {
                if(currentModel.isFreshModel)
                    currentModel.level = 1;

                UpdateTowerState();

                currentModel.teamIDDidChange += OnStateChanged;
                currentModel.levelDidChange  += OnStateChanged;
            }
        }

        private void OnStateChanged(TowerModel model, int value)
        {
            UpdateTowerState();
        }

        private void UpdateTowerState()
        {
            if(_controller != null)
            {
                int currentLevel = model.level <= 0 ? 1 : model.level;
                _controller.InitializeTower((Team)model.teamID, currentLevel);
            }
        }
    }
}
