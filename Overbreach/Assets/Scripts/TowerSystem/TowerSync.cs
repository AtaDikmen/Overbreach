using Enums;
using Interfaces;
using Models;
using Normal.Realtime;

namespace TowerSystem
{
    public class TowerSync : RealtimeComponent<TowerModel>, ITeamable
    {
        private TowerController _controller;
        private TowerTurretAim  _aim;

        private void Awake()
        {
            _controller = GetComponent<TowerController>();
            _aim        = GetComponent<TowerTurretAim>();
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
            get { return model?.targetEntityID ?? 0; }
            set { model.targetEntityID = value; }
        }

        public void NotifyShot() => model.shotSequence++;

        private void OnShot(TowerModel source, int sequence) => _aim?.PlayShot();

        protected override void OnRealtimeModelReplaced(TowerModel previousModel, TowerModel currentModel)
        {
            if(previousModel != null)
            {
                previousModel.teamIDDidChange       -= OnStateChanged;
                previousModel.levelDidChange        -= OnLevelChanged;
                previousModel.shotSequenceDidChange -= OnShot;
            }

            if(currentModel != null)
            {
                if(currentModel.isFreshModel)
                    currentModel.level = 1;

                UpdateTowerState();

                currentModel.teamIDDidChange       += OnStateChanged;
                currentModel.levelDidChange        += OnLevelChanged;
                currentModel.shotSequenceDidChange += OnShot;
            }
        }

        private void OnLevelChanged(TowerModel source, int value)
        {
            UpdateTowerState();
            if(value > 1 && realtimeView.isOwnedLocallySelf)
                _controller.PlayUpgradeEffect();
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
