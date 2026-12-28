// Robots Rework.
using RimWorld;
using Verse;
using Verse.AI;

namespace AIRobot
{
    /// <summary>
    /// Main-tree shelter response, after the burning response and before queued jobs:
    /// 0. not <see cref="RobotShelter.ShouldShelter"/> → no job (one cached bool on a peaceful map);
    /// 0b. a player order waits at the head of the queue (vanilla TryTakeOrderedJob queues the order first, ends the
    ///    current job and asks the tree again) → no job, so ThinkNode_QueuedJob starts it; once it runs, the robot's
    ///    tick grants the exemption unless the order is shelter-compatible (recall, recharge, stand-by);
    /// 1. a player-forced job, a rescue, a medical job of a Doctor robot, a dock/recall or carrying a pawn → keep the
    ///    current job;
    /// 2. Doctor-active robots: medical work only (throttled search, battery ≥ 0.25), else stand by on the pad if the
    ///    station is usable and not compromised, else wait in place;
    /// 3. everyone else: dock in the own station (job AIRobot_ShelterDock) if it is usable, free, reachable and not
    ///    compromised and no retry cooldown runs;
    /// 4. otherwise wait in place for 250 ticks; never ordinary work.
    /// Robots whose station cannot be used stay exposed except for the constant-tree imminent flee.
    /// </summary>
    public class ThinkNode_RobotShelter : ThinkNode
    {
        public override ThinkResult TryIssueJobPackage(Pawn pawn, JobIssueParams jobParams)
        {
            X2_AIRobot robot = pawn as X2_AIRobot;
            if (robot == null || !RobotShelter.ShouldShelter(robot))
            {
                return ThinkResult.NoJob;
            }
            if (!jobParams.ignoreQueue && PlayerOrderQueued(robot))
            {
                return ThinkResult.NoJob;
            }
            bool doctor = RobotShelter.IsDoctorActive(robot);
            Job current = robot.CurJob;
            if (RobotShelter.KeepsCurrentJob(robot, current, doctor))
            {
                // The same job object: the job tracker never restarts it (a damage re-think cannot drop a patient).
                return new ThinkResult(current, current.jobGiver ?? this);
            }
            int now = Find.TickManager.TicksGame;
            if (doctor)
            {
                if (now >= robot.nextMedicalSearchTick && RobotShelter.CanDoMedicalWork(robot))
                {
                    robot.nextMedicalSearchTick = now + RobotThreatTuning.MedicalSearchIntervalTicks;
                    Job medical = RobotShelter.TryFindMedicalJob(robot, out WorkGiverDef giverDef);
                    if (medical != null)
                    {
                        return new ThinkResult(medical, this, giverDef.tagToGive);
                    }
                }
                if (RobotShelter.CanStandByAtStation(robot, out X2_Building_AIRobotRechargeStation pad))
                {
                    Job standBy = JobMaker.MakeJob(AIRobotDefOf.AIRobot_GoAndWait, pad);
                    standBy.locomotionUrgency = LocomotionUrgency.Jog;
                    // Look for patients again at the medical search interval (the stand-by driver's own override
                    // checks back off to 600 ticks).
                    standBy.expiryInterval = RobotThreatTuning.MedicalSearchIntervalTicks;
                    standBy.checkOverrideOnExpire = true;
                    return new ThinkResult(standBy, this, JobTag.Idle);
                }
                return WaitInPlace(robot, doctor: true);
            }
            if (now >= robot.shelterDockRetryTick && RobotShelter.CanShelterAtStation(robot, out X2_Building_AIRobotRechargeStation station))
            {
                Job dock = JobMaker.MakeJob(RobotShelterDefOf.AIRobot_ShelterDock, station);
                dock.locomotionUrgency = LocomotionUrgency.Sprint;
                return new ThinkResult(dock, this, JobTag.Misc);
            }
            return WaitInPlace(robot, doctor: false);
        }

        /// <summary>The head of the job queue is a player order that can begin now (what ThinkNode_QueuedJob would
        /// start next).</summary>
        private static bool PlayerOrderQueued(X2_AIRobot robot)
        {
            JobQueue queue = robot.jobs?.jobQueue;
            if (queue == null || queue.Count == 0)
            {
                return false;
            }
            Job head = queue.Peek().job;
            return head != null && head.playerForced && head.CanBeginNow(robot);
        }

        private ThinkResult WaitInPlace(X2_AIRobot robot, bool doctor)
        {
            Job wait = JobMaker.MakeJob(JobDefOf.Wait_MaintainPosture);
            if (doctor)
            {
                // A Doctor robot without a usable pad looks for patients at the medical search interval, like the
                // stand-by job (it counts as an available doctor meanwhile).
                wait.expiryInterval = RobotThreatTuning.MedicalSearchIntervalTicks;
                wait.checkOverrideOnExpire = true;
            }
            else
            {
                wait.expiryInterval = RobotThreatTuning.WaitFallbackTicks;
            }
            return new ThinkResult(wait, this, JobTag.Idle);
        }
    }
}
