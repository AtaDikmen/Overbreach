using Normal.Realtime;
using Enums;
using Interfaces;
using Models;

namespace Character.Network
{
    public class PlayerNetworkData : RealtimeComponent<PlayerNetworkModel>, ITeamable
    {
        public Team Team
        {
            get { return (Team)model.teamID; }
            set { model.teamID = (int)value; }
        }

        public void SetInitialTeam(Team team)
        {
            if(realtimeView.isOwnedLocallySelf)
                model.teamID = (int)team;
        }
    }
}
