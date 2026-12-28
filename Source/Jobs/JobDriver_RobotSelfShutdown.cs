// Robots Rework.
using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace AIRobot
{
    /// <summary>
    /// Job AIRobot_SelfShutdown: an empty battery. The robot goes to the lie-down cell (target A, normally its own cell
    /// or a spot a few cells away) and lies there until the core ends the job (battery restarted, station charged it).
    /// No capacity change, nothing dropped: inventory and equipment stay with the robot.
    /// </summary>
    public class JobDriver_RobotSelfShutdown : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            // Nothing to reserve: a shut-down robot lies wherever it is.
            return true;
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            Toil lay = Toils_LayDown.SelfShutdown();
            Toil goTo = ToilMaker.MakeToil("SelfShutdownGoto");
            goTo.initAction = delegate
            {
                IntVec3 cell = TargetA.Cell;
                if (!cell.IsValid || pawn.Position == cell || !pawn.CanReach(cell, PathEndMode.OnCell, Danger.Deadly))
                {
                    JumpToToil(lay);
                    return;
                }
                pawn.pather.StartPath(cell, PathEndMode.OnCell);
            };
            goTo.defaultCompleteMode = ToilCompleteMode.PatherArrival;
            yield return goTo;

            lay.AddPreTickIntervalAction(delegate(int delta)
            {
                X2_AIRobot robot = pawn as X2_AIRobot;
                if (robot != null && !robot.IsShutDown && pawn.IsHashIntervalTick(60, delta))
                {
                    // Shutdown ended some other way (dev tools, another mod): stop lying.
                    EndJobWith(JobCondition.Succeeded);
                }
            });
            lay.PlaySoundAtStart(SoundDefOf.MechSelfShutdown);
            yield return lay;
        }
    }
}
