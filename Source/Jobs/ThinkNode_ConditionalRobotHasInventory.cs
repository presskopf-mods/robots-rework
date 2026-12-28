// Robots Rework.
using Verse;
using Verse.AI;

namespace AIRobot
{
    /// <summary>The robot has something to unload: Pick Up And Haul is loaded and the inventory is not empty. Without that
    /// mod the step never runs, so a robot never drops food or drugs it carries.</summary>
    public class ThinkNode_ConditionalRobotHasInventory : ThinkNode_Conditional
    {
        protected override bool Satisfied(Pawn pawn)
        {
            return PickUpAndHaulSupport.Active && pawn is X2_AIRobot robot && robot.Spawned && robot.inventory != null && robot.inventory.innerContainer.Count > 0;
        }
    }
}
