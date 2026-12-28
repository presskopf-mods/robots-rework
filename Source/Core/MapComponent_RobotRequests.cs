// Robots Rework.
using System.Collections.Generic;
using Verse;

namespace AIRobot
{
    /// <summary>
    /// Open repair/rebuild requests on this map: the spawned stations with an active repair transaction. Derived
    /// state (rebuilt from the stations on spawn), so the repair work givers need no building scan:
    /// PotentialWorkThingsGlobal = <see cref="OpenRequests"/>, ShouldSkip = !<see cref="AnyOpen"/>.
    /// </summary>
    public class MapComponent_RobotRequests : MapComponent
    {
        private readonly List<X2_Building_AIRobotRechargeStation> openRequests = new List<X2_Building_AIRobotRechargeStation>();

        public MapComponent_RobotRequests(Map map)
            : base(map)
        {
        }

        /// <summary>Stations with an open request (read only; do not modify).</summary>
        public List<X2_Building_AIRobotRechargeStation> OpenRequests => openRequests;

        public bool AnyOpen => openRequests.Count > 0;

        public static MapComponent_RobotRequests For(Map map)
        {
            if (map == null)
            {
                return null;
            }
            MapComponent_RobotRequests comp = map.GetComponent<MapComponent_RobotRequests>();
            if (comp == null)
            {
                comp = new MapComponent_RobotRequests(map);
                map.components.Add(comp);
            }
            return comp;
        }

        public void Register(X2_Building_AIRobotRechargeStation station)
        {
            if (station != null && !openRequests.Contains(station))
            {
                openRequests.Add(station);
            }
        }

        public void Deregister(X2_Building_AIRobotRechargeStation station)
        {
            openRequests.Remove(station);
        }
    }
}
