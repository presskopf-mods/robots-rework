// Robots Rework.
using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace AIRobot
{
    /// <summary>Return a disabled robot to its station, leaving it nearby if the trip is interrupted.</summary>
    public class JobDriver_RecoverRobot : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return pawn.Reserve(TargetA, job, errorOnFailed: errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            X2_AIRobot robot = (X2_AIRobot)TargetA.Thing;
            X2_Building_AIRobotRechargeStation station = (X2_Building_AIRobotRechargeStation)TargetB.Thing;
            AddFinishAction(delegate
            {
                if (robot != null && pawn.carryTracker.CarriedThing == robot)
                {
                    pawn.carryTracker.TryDropCarriedThing(pawn.Position, ThingPlaceMode.Near, out _);
                }
            });
            this.FailOn(() => robot == null || robot.Destroyed || robot.Dead || station == null
                || !station.Spawned || station.Map != pawn.Map);

            Toil BeforePickup(Toil step)
            {
                return step.FailOnDespawnedNullOrForbidden(TargetIndex.A)
                    .FailOnSomeonePhysicallyInteracting(TargetIndex.A)
                    .FailOn(() => !robot.IsShutDown && !robot.Downed);
            }

            yield return BeforePickup(Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.ClosestTouch));
            yield return BeforePickup(Toils_Haul.StartCarryThing(TargetIndex.A, reserve: false));
            yield return Toils_Goto.GotoThing(TargetIndex.B, PathEndMode.Touch)
                .FailOn(() => pawn.carryTracker.CarriedThing != robot);
            yield return Toils_General.Do(delegate
            {
                if (pawn.carryTracker.CarriedThing != robot || !station.DockRobot(robot))
                {
                    EndJobWith(JobCondition.Incompletable);
                    return;
                }
                Messages.Message("RR_Job_RobotRecovered".Translate(robot.LabelShort, station.LabelShort),
                    station, MessageTypeDefOf.PositiveEvent, historical: false);
            });
        }
    }
}
