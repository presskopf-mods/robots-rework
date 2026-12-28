// Robots Rework. Derived from Misc. Robots (Haplo), CC BY-SA 4.0; see CREDITS.md.
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace AIRobot
{
    /// <summary>Shared rules of the robot think tree and drivers: station checks and the recharge thresholds.</summary>
    public static class RobotJobUtility
    {
        /// <summary>Below this level the robot always goes to recharge (outranks work).</summary>
        public const float RecallLevelNear = 0.25f;

        /// <summary>Recall level for a far station (about 40 cells at reference speed).</summary>
        public const float RecallLevelFar = 0.40f;

        /// <summary>Path distance (cells, at the reference speed) up to which the near level applies.</summary>
        public const float NearCells = 13f;

        /// <summary>Path distance (cells, at the reference speed) from which the far level applies.</summary>
        public const float FarCells = 40f;

        /// <summary>MoveSpeed (cells/s) the cell thresholds are given for; faster robots count the way as shorter.</summary>
        public const float ReferenceSpeed = 4f;

        /// <summary>Charging is left early (for emergency work) only above this level; below it the robot stays.</summary>
        public const float InterruptibleLevel = 0.5f;

        /// <summary>Ticks between the "is there something more important" checks of waiting/charging toils.</summary>
        public const int OverrideCheckInterval = 200;

        /// <summary>Longest interval between the checks of a robot standing by at its station: every check that finds
        /// nothing to do doubles the interval up to this cap (200, 400, 600 ticks), because each check runs the whole
        /// vanilla work search. Measured on a large colony: standby re-checks every 200 ticks made the robots'
        /// job searches 2.4x as costly as the old mod's (which polled every ~1400 ticks).</summary>
        public const int MaxStandbyCheckInterval = 600;

        /// <summary>The station is flagged forbidden by the player (Forbidden flag only; the allowed area does not
        /// matter: charging may enter the station cell outside the robot's area).</summary>
        public static bool IsStationForbiddenFlag(X2_Building_AIRobotRechargeStation station)
        {
            return station != null && station.IsForbidden(Faction.OfPlayer);
        }

        /// <summary>The robot can use its station right now: spawned together on one map, not forbidden and, with
        /// <paramref name="needPower"/>, powered.</summary>
        public static bool CanUseStationForCharging(X2_AIRobot robot, bool needPower)
        {
            if (robot == null || !robot.StationAvailable)
            {
                return false;
            }
            X2_Building_AIRobotRechargeStation station = robot.Station;
            if (IsStationForbiddenFlag(station))
            {
                return false;
            }
            return !needPower || station.PowerOn;
        }

        /// <summary>Battery level below which a robot at path distance <paramref name="cells"/> from its station must
        /// recharge (0.25 up to 13 cells, rising to 0.4 at 40 cells; the cells are scaled by the robot's speed).</summary>
        public static float RecallLevel(float cells, float moveSpeed)
        {
            float effective = cells * (ReferenceSpeed / Mathf.Max(1f, moveSpeed));
            float t = Mathf.Clamp01((effective - NearCells) / (FarCells - NearCells));
            return Mathf.Lerp(RecallLevelNear, RecallLevelFar, t);
        }

        /// <summary>Path length in cells from the robot to its station (the pathfinder's own count), or -1 when there
        /// is no path. Runs one path search; only call it when the answer matters.</summary>
        public static int PathCellsToStation(X2_AIRobot robot, X2_Building_AIRobotRechargeStation station)
        {
            if (robot.IsOnStationPad)
            {
                return 0;
            }
            using (PawnPath path = robot.Map.pathFinder.FindPathNow(robot.Position, station, robot, null, PathEndMode.OnCell))
            {
                return path.Found ? path.NodesLeftCount : -1;
            }
        }

        /// <summary>The robot's station is reachable (walk onto it); keeps the alert state of the robot current.</summary>
        public static bool CheckStationReachable(X2_AIRobot robot, X2_Building_AIRobotRechargeStation station)
        {
            if (robot.IsOnStationPad || robot.CanReach(station, PathEndMode.OnCell, Danger.Deadly))
            {
                if (robot.StationUnreachable)
                {
                    robot.Notify_StationReached();
                }
                return true;
            }
            robot.Notify_StationUnreachable();
            return false;
        }

        /// <summary>True for colonists and other non-mech workers of the player (the repair and recovery work
        /// givers are for them; robots never repair or carry robots).</summary>
        public static bool IsHumanWorker(Pawn pawn)
        {
            return pawn != null && !pawn.RaceProps.IsMechanoid && pawn.skills != null;
        }
    }
}
