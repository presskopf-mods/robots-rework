// Robots Rework.
using Verse;
using Verse.AI;

namespace AIRobot
{
    /// <summary>
    /// Guard in front of the vanilla work givers: the robot is spawned, awake in the sense of "not shut down or downed",
    /// has work settings and at least one active work type, and is not sheltering from a threat (a
    /// robot that cannot dock still never takes ordinary work during a threat; Doctor robots get their medical work from
    /// ThinkNode_RobotShelter). Also keeps JobGiver_Work from ever running on an unspawned (docked, carried) robot.
    /// </summary>
    public class ThinkNode_ConditionalRobotCanWork : ThinkNode_Conditional
    {
        protected override bool Satisfied(Pawn pawn)
        {
            return pawn is X2_AIRobot robot && robot.Spawned && !robot.Dead && !robot.Downed && !robot.IsShutDown
                && robot.workSettings != null && robot.workSettings.EverWork && !RobotShelter.BlocksAutonomousWork(robot);
        }
    }
}
