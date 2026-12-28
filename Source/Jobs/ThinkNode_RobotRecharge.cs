// Robots Rework. Derived from Misc. Robots (Haplo), CC BY-SA 4.0; see CREDITS.md.
using RimWorld;
using Verse;
using Verse.AI;

namespace AIRobot
{
    /// <summary>
    /// Recharge decision of a robot. Two instances sit in the think tree:
    /// <see cref="RechargeMode.Mandatory"/> before the work givers: start charging below the recall level (0.25..0.4 by
    /// path distance and speed) and stay while below 50 %; <see cref="RechargeMode.Continue"/> after the emergency work
    /// giver: keep charging until the battery is full. So recharge outranks work below the recall level, emergency work
    /// may interrupt a charge above 50 %, normal work waits for 100 %. Charging may enter the station cell outside the
    /// robot's allowed area; a forbidden-flagged or unpowered station is not used.
    /// </summary>
    public class ThinkNode_RobotRecharge : ThinkNode
    {
        public enum RechargeMode
        {
            Mandatory,
            Continue
        }

        public RechargeMode mode;

        public override ThinkNode DeepCopy(bool resolve = true)
        {
            ThinkNode_RobotRecharge copy = (ThinkNode_RobotRecharge)base.DeepCopy(resolve);
            copy.mode = mode;
            return copy;
        }

        public override ThinkResult TryIssueJobPackage(Pawn pawn, JobIssueParams jobParams)
        {
            if (!(pawn is X2_AIRobot robot) || !robot.Spawned || robot.Dead || robot.Downed || robot.IsShutDown || robot.Faction != Faction.OfPlayer)
            {
                return ThinkResult.NoJob;
            }
            Need_RobotBattery battery = robot.Battery;
            if (battery == null || !RobotJobUtility.CanUseStationForCharging(robot, needPower: true))
            {
                return ThinkResult.NoJob;
            }
            X2_Building_AIRobotRechargeStation station = robot.Station;
            Job current = robot.CurJob;
            bool charging = current != null && current.def == AIRobotDefOf.AIRobot_GoRecharge && current.targetA.Thing == station;
            float level = battery.CurLevel;
            if (!WantsCharge(robot, station, level, charging))
            {
                return ThinkResult.NoJob;
            }
            if (!RobotJobUtility.CheckStationReachable(robot, station))
            {
                return ThinkResult.NoJob;
            }
            Job job = JobMaker.MakeJob(AIRobotDefOf.AIRobot_GoRecharge, station);
            job.locomotionUrgency = LocomotionUrgency.Jog;
            // Keep the running charge job (same source node = same job to the job tracker, no restart).
            ThinkNode source = charging && current.jobGiver != null ? current.jobGiver : this;
            return new ThinkResult(job, source, JobTag.SatisfyingNeeds);
        }

        private bool WantsCharge(X2_AIRobot robot, X2_Building_AIRobotRechargeStation station, float level, bool charging)
        {
            if (mode == RechargeMode.Continue)
            {
                return charging && level < X2_AIRobot.FullThreshold;
            }
            if (charging)
            {
                return level < RobotJobUtility.InterruptibleLevel;
            }
            if (level >= RobotJobUtility.RecallLevelFar)
            {
                return false;
            }
            if (level < RobotJobUtility.RecallLevelNear)
            {
                return true;
            }
            int cells = RobotJobUtility.PathCellsToStation(robot, station);
            if (cells < 0)
            {
                // No path: the reachability check that follows raises the alert.
                return true;
            }
            return level < RobotJobUtility.RecallLevel(cells, robot.GetStatValue(StatDefOf.MoveSpeed));
        }
    }
}
