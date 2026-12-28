// Robots Rework. Derived from Misc. Robots (Haplo), CC BY-SA 4.0; see CREDITS.md.
using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace AIRobot
{
    /// <summary>
    /// Job AIRobot_WorkRepair: work the repair (or rebuild) transaction of the station, target A, once all ingredients
    /// are delivered. The progress is saved in the transaction, so an interrupted job costs nothing and the repair never
    /// completes by interruption (Misc. Robots ran its completion as a finish action). When the work is done the station
    /// completes the repair in place (heals the same robot) or finishes the rebuild.
    /// </summary>
    public class JobDriver_WorkRepair : JobDriver
    {
        /// <summary>Crafting experience per tick of repair work (vanilla crafting: 0.1).</summary>
        public const float XpPerTick = 0.1f;

        private X2_Building_AIRobotRechargeStation Station => TargetA.Thing as X2_Building_AIRobotRechargeStation;

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return pawn.Reserve(TargetA, job, 1, -1, null, errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDestroyedOrNull(TargetIndex.A);
            this.FailOn(() => Station == null || !Station.Spawned || Station.ActiveRepair == null || !Station.ActiveRepair.AllDelivered);
            this.FailOnForbidden(TargetIndex.A);
            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);

            Toil work = ToilMaker.MakeToil("RepairRobotWork");
            work.initAction = delegate
            {
                pawn.pather.StopDead();
            };
            work.tickIntervalAction = delegate(int delta)
            {
                RobotRepairTransaction repair = Station.ActiveRepair;
                repair.DoWork(pawn.GetStatValue(StatDefOf.WorkSpeedGlobal) * delta);
                pawn.skills?.Learn(SkillDefOf.Crafting, XpPerTick * delta);
                pawn.rotationTracker.FaceTarget(TargetA);
                if (repair.WorkDone)
                {
                    ReadyForNextToil();
                }
            };
            work.defaultCompleteMode = ToilCompleteMode.Never;
            work.handlingFacing = true;
            work.FailOnCannotTouch(TargetIndex.A, PathEndMode.Touch);
            work.WithProgressBar(TargetIndex.A, () => Station.ActiveRepair != null ? Station.ActiveRepair.WorkProgress : 1f);
            work.WithEffect(EffecterDefOf.ConstructMetal, TargetIndex.A);
            work.activeSkill = () => SkillDefOf.Crafting;
            yield return work;

            Toil complete = ToilMaker.MakeToil("RepairRobotComplete");
            complete.initAction = delegate
            {
                X2_Building_AIRobotRechargeStation station = Station;
                if (station != null && !station.TryCompleteRepair(pawn))
                {
                    // The robot is not at its station (yet): the request stays open with its work done.
                    EndJobWith(JobCondition.Incompletable);
                }
            };
            complete.defaultCompleteMode = ToilCompleteMode.Instant;
            yield return complete;
        }
    }
}
