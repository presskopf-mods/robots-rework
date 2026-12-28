// Robots Rework.
using RimWorld;
using Verse;
using Verse.AI;

namespace AIRobot
{
    /// <summary>
    /// Shutdown state of a robot: it lies down where it stands (job AIRobot_SelfShutdown) and gets no other job.
    /// The core starts the job when the battery runs empty; this node is the think-tree side of the same rule, so a
    /// shut-down robot whose job was interrupted or lost (load, error recovery) lies down again.
    /// </summary>
    public class ThinkNode_RobotShutdown : ThinkNode
    {
        public override ThinkResult TryIssueJobPackage(Pawn pawn, JobIssueParams jobParams)
        {
            if (!(pawn is X2_AIRobot robot) || !robot.Spawned || robot.Dead || robot.Downed || !robot.IsShutDown)
            {
                return ThinkResult.NoJob;
            }
            Job current = robot.CurJob;
            IntVec3 cell;
            if (current != null && current.def == AIRobotDefOf.AIRobot_SelfShutdown && current.targetA.IsValid)
            {
                // Already lying: the same target keeps the running job.
                cell = current.targetA.Cell;
            }
            else if (robot.IsOnStationPad)
            {
                cell = robot.Position;
            }
            else if (!RCellFinder.TryFindNearbyMechSelfShutdownSpot(robot.Position, robot, robot.Map, out cell, allowForbidden: true))
            {
                cell = robot.Position;
            }
            Job job = JobMaker.MakeJob(AIRobotDefOf.AIRobot_SelfShutdown, cell);
            ThinkNode source = current != null && current.def == job.def && current.jobGiver != null ? current.jobGiver : this;
            return new ThinkResult(job, source, JobTag.SatisfyingNeeds);
        }
    }
}
