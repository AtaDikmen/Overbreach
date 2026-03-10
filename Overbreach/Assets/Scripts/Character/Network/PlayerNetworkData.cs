using Normal.Realtime;
using Enums;
using Models;

namespace Character.Network
{
    public class PlayerNetworkData : RealtimeComponent<PlayerNetworkModel>
    {
        public Team Team
        {
            get { return (Team)model.teamID; }
            set { model.teamID = (int)value; }
        }

        // Spawndan hemen sonra çağrılacak
        public void SetInitialTeam(Team team)
        {
            if(realtimeView.isOwnedLocallySelf)
                model.teamID = (int)team;
        }
    }
}
