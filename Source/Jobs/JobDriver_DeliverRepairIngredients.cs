// Robots Rework. Derived from Misc. Robots (Haplo), CC BY-SA 4.0; see CREDITS.md.
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace AIRobot
{
    /// <summary>
    /// Job AIRobot_DeliverRepairIngredients: bring the ingredients of an open repair/rebuild request to its station.
    /// Target A = station, queue B = ingredient stacks with the exact counts in countQueue (chosen by
    /// WorkGiver_DeliverRepair, reserved here). Each stack is carried to the station and handed to the saved repair
    /// transaction (RobotRepairTransaction.AcceptDelivery), which consumes it and records the delivered quantity, so an
    /// interrupted job loses nothing (Misc. Robots kept the ingredients in an unsaved list). Whatever the transaction
    /// does not need is put down next to the station.
    /// </summary>
    public class JobDriver_DeliverRepairIngredients : JobDriver
    {
        private X2_Building_AIRobotRechargeStation Station => TargetA.Thing as X2_Building_AIRobotRechargeStation;

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            if (!pawn.Reserve(TargetA, job, 1, -1, null, errorOnFailed))
            {
                return false;
            }
            List<LocalTargetInfo> queue = job.GetTargetQueue(TargetIndex.B);
            for (int i = 0; i < queue.Count; i++)
            {
                int count = job.countQueue != null && i < job.countQueue.Count ? job.countQueue[i] : 1;
                pawn.Reserve(queue[i], job, 1, Mathf.Max(1, count), null, errorOnFailed: false);
            }
            return true;
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDestroyedOrNull(TargetIndex.A);
            this.FailOn(() => Station == null || !Station.Spawned || Station.ActiveRepair == null);
            this.FailOnForbidden(TargetIndex.A);
            AddFinishAction(delegate
            {
                if (pawn.carryTracker.CarriedThing != null)
                {
                    pawn.carryTracker.TryDropCarriedThing(pawn.Position, ThingPlaceMode.Near, out Thing _);
                }
            });

            Toil extract = Toils_JobTransforms.ExtractNextTargetFromQueue(TargetIndex.B);
            yield return extract;
            Toil getIngredient = Toils_Goto.GotoThing(TargetIndex.B, PathEndMode.ClosestTouch)
                .FailOnDespawnedNullOrForbidden(TargetIndex.B)
                .FailOnSomeonePhysicallyInteracting(TargetIndex.B);
            yield return getIngredient;
            yield return Toils_Haul.StartCarryThing(TargetIndex.B, putRemainderInQueue: false, subtractNumTakenFromJobCount: true);
            yield return JobDriver_DoBill.JumpToCollectNextIntoHandsForBill(getIngredient, TargetIndex.B);
            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);

            Toil deliver = ToilMaker.MakeToil("DeliverRepairHandOver");
            deliver.initAction = delegate
            {
                X2_Building_AIRobotRechargeStation station = Station;
                Thing carried = pawn.carryTracker.CarriedThing;
                if (station?.ActiveRepair != null && carried != null)
                {
                    station.ActiveRepair.AcceptDelivery(carried);
                    pawn.MapHeld?.resourceCounter?.UpdateResourceCounts();
                }
                if (pawn.carryTracker.CarriedThing != null)
                {
                    // Surplus the transaction did not take.
                    pawn.carryTracker.TryDropCarriedThing(pawn.Position, ThingPlaceMode.Near, out Thing _);
                }
            };
            deliver.defaultCompleteMode = ToilCompleteMode.Instant;
            yield return deliver;
            yield return Toils_Jump.JumpIfHaveTargetInQueue(TargetIndex.B, extract);
        }
    }
}
