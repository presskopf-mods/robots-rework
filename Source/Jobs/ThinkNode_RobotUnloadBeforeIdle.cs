// Robots Rework.
using Verse;
using Verse.AI;

namespace AIRobot
{
    /// <summary>
    /// Pick Up And Haul: a robot with nothing to do empties its inventory before it waits at its station. The mod also puts
    /// mined, harvested and crafted things into the inventory, and it lets colonists unload when they wander about; a robot
    /// stands still at its station instead and would keep them for good. Asks at most every ten seconds of game time at
    /// normal speed, so an unload that cannot start does not repeat every tick.
    /// </summary>
    public class ThinkNode_RobotUnloadBeforeIdle : ThinkNode
    {
        private const int RetryTicks = 600;

        public override ThinkResult TryIssueJobPackage(Pawn pawn, JobIssueParams jobParams)
        {
            if (!PickUpAndHaulSupport.Active || !(pawn is X2_AIRobot robot) || !robot.Spawned || robot.inventory.innerContainer.Count == 0
                || Find.TickManager.TicksGame < robot.nextIdleUnloadTick)
            {
                return ThinkResult.NoJob;
            }
            robot.nextIdleUnloadTick = Find.TickManager.TicksGame + RetryTicks;
            JobQueue queue = robot.jobs.jobQueue;
            int before = queue.Count;
            PickUpAndHaulSupport.RequestUnload(robot);
            if (queue.Count <= before)
            {
                return ThinkResult.NoJob;
            }
            QueuedJob unload = queue.Dequeue();
            return new ThinkResult(unload.job, this, unload.tag, fromQueue: true);
        }
    }
}
