// Robots Rework.
using System.Collections.Generic;
using Verse.AI;

namespace AIRobot
{
    /// <summary>Legacy driver of the kept JobDef AIRobot_DeconstructDamagedRobot (disabled robots no longer exist:
    /// an empty battery means shutdown now). Kept so saves that mention it load; it ends at once and changes nothing.</summary>
    public class X2_JobDriver_GoToCellAndDeconstructDisabledRobot : JobDriver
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
