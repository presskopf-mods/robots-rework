// Robots Rework. Derived from Misc. Robots (Haplo), CC BY-SA 4.0; see CREDITS.md.
using RimWorld;
using Verse;
using Verse.AI;

namespace AIRobot
{
    /// <summary>
    /// With no work to do, a robot waits at its recharge station (job AIRobot_GoAndWait; charges there when the station
    /// is powered). Only when the station is usable: spawned on the robot's map, not forbidden, reachable and inside the
    /// robot's allowed area (otherwise the robot idles in the colony instead of walking back and forth). An unreachable
    /// station raises the robot's alert state instead of a job loop.
    /// </summary>
    public class ThinkNode_RobotIdleAtStation : ThinkNode
    {
        public override ThinkResult TryIssueJobPackage(Pawn pawn, JobIssueParams jobParams)
        {
            if (!(pawn is X2_AIRobot robot) || !robot.Spawned || robot.Dead || robot.Downed || robot.IsShutDown || robot.Faction != Faction.OfPlayer)
            {
                return ThinkResult.NoJob;
            }
            if (!RobotJobUtility.CanUseStationForCharging(robot, needPower: false))
            {
                return ThinkResult.NoJob;
            }
            X2_Building_AIRobotRechargeStation station = robot.Station;
            if (station.Position.IsForbidden(robot))
            {
                // The station lies outside the robot's allowed area: no standing around there.
                return ThinkResult.NoJob;
            }
            if (!RobotJobUtility.CheckStationReachable(robot, station))
            {
                return ThinkResult.NoJob;
            }
            Job job = JobMaker.MakeJob(AIRobotDefOf.AIRobot_GoAndWait, station);
            job.locomotionUrgency = LocomotionUrgency.Amble;
            return new ThinkResult(job, this, JobTag.Idle);
        }
    }
}
