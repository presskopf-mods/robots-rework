// Robots Rework.
using Verse;
using Verse.AI;

namespace AIRobot
{
    /// <summary>
    /// Wraps JobGiver_BoardOrLeaveGravship in the robots' constant tree: a shut-down robot (or one
    /// lying down to shut down) never starts boarding, also not synchronously when the launch ritual ends its job.
    /// Pass-through for any pawn that is not a robot.
    /// </summary>
    public class ThinkNode_ConditionalRobotNotShutDown : ThinkNode_Conditional
    {
        protected override bool Satisfied(Pawn pawn)
        {
            return !(pawn is X2_AIRobot robot) || !robot.IsShutDownOrShuttingDown;
        }
    }
}
