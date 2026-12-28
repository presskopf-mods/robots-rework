// Robots Rework.
using Verse;
using Verse.AI;

namespace AIRobot
{
    /// <summary>
    /// Wraps JobGiver_ReactToCloseMeleeThreat in the robots' main tree: a robot that may not flee
    /// (shelter toggle off, or exempt for the current threat) fights back in melee; a robot with the
    /// toggle on flees instead (constant tree, JobGiver_RobotImminentFlee). Pass-through for any pawn that is not a robot.
    /// O(1).
    /// </summary>
    public class ThinkNode_ConditionalRobotFightsBack : ThinkNode_Conditional
    {
        protected override bool Satisfied(Pawn pawn)
        {
            return !(pawn is X2_AIRobot robot) || !RobotShelter.MayFlee(robot);
        }
    }
}
