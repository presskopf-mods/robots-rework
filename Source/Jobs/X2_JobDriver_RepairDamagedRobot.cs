// Robots Rework.
using System.Collections.Generic;
using Verse.AI;

namespace AIRobot
{
    /// <summary>Legacy driver of the kept JobDef AIRobot_RepairDamagedRobot (Misc. Robots repaired a robot by
    /// destroying it). Kept so saves that mention it load; it ends at once and changes nothing.</summary>
    public class X2_JobDriver_RepairDamagedRobot : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return true;
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            yield break;
        }
    }
}
