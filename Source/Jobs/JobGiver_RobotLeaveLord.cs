// Robots Rework. Derived from Misc. Robots (Haplo), CC BY-SA 4.0; see CREDITS.md.
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace AIRobot
{
    /// <summary>Robots do not take part in lord duties (gatherings, rituals ...): they leave the lord and carry on
    /// with their work. Gives no job.</summary>
    public class JobGiver_RobotLeaveLord : ThinkNode_JobGiver
    {
        protected override Job TryGiveJob(Pawn pawn)
        {
            if (pawn is X2_AIRobot && pawn.Spawned)
            {
                pawn.GetLord()?.Notify_PawnLost(pawn, PawnLostCondition.LeftVoluntarily);
            }
            return null;
        }
    }
}
