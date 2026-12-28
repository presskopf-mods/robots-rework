// Robots Rework. Derived from Misc. Robots (Haplo), CC BY-SA 4.0; see CREDITS.md.
using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace AIRobot
{
    /// <summary>
    /// Jobs AIRobot_GoDespawn (deactivate) and AIRobot_ShelterDock (shelter from a threat): walk onto the station
    /// (target A) and dock there. The station takes the robot into its suspended container
    /// (X2_Building_AIRobotRechargeStation.DockRobot); a manual recall keeps it docked (the station decided that when it
    /// issued the job), otherwise it leaves again once charged. The dock reason is taken from the JobDef before anything
    /// despawns and handed to the station, which marks a shelterer only after containment. A shelter dock fails as soon
    /// as the station is compromised (an active hostile within 12 cells, tested every 30 ticks); a failed shelter dock
    /// starts the robot's 600-tick retry cooldown. The walk ends as incompletable when the robot makes no progress (same
    /// cell) for RobotThreatTuning.DockWalkStuckTicks, so a blocked path cannot hold the job for good.
    /// </summary>
    public class X2_JobDriver_GoDespawning : JobDriver
    {
        // Walk progress (transient: after a load the first tick restarts the count).
        private IntVec3 lastCell = IntVec3.Invalid;

        private int lastProgressTick = -1;

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return true;
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            bool shelter = job.def == RobotShelterDefOf.AIRobot_ShelterDock;
            DockReason reason = shelter ? DockReason.Shelter : DockReason.Normal;
            this.FailOnDespawnedOrNull(TargetIndex.A);
            this.FailOn(() => !(TargetA.Thing is X2_Building_AIRobotRechargeStation) || !(pawn is X2_AIRobot) || RobotJobUtility.IsStationForbiddenFlag(TargetA.Thing as X2_Building_AIRobotRechargeStation));
            if (shelter)
            {
                this.FailOn(() => pawn.IsHashIntervalTick(RobotThreatTuning.DockCompromisedCheckTicks)
                    && RobotShelter.IsStationCompromised(TargetA.Thing as X2_Building_AIRobotRechargeStation));
                AddFinishAction(delegate(JobCondition condition)
                {
                    if ((condition == JobCondition.Incompletable || condition == JobCondition.Errored) && pawn is X2_AIRobot r)
                    {
                        r.shelterDockRetryTick = Find.TickManager.TicksGame + RobotThreatTuning.DockRetryCooldownTicks;
                    }
                });
            }
            Toil walk = ToilMaker.MakeToil("GoDespawnWalk");
            walk.initAction = delegate
            {
                if (pawn.Position == TargetA.Thing.Position)
                {
                    pawn.pather.StopDead();
                    ReadyForNextToil();
                }
                else
                {
                    pawn.pather.StartPath(TargetA, PathEndMode.OnCell);
                }
            };
            walk.tickIntervalAction = delegate(int delta)
            {
                int now = Find.TickManager.TicksGame;
                if (pawn.Position != lastCell || lastProgressTick < 0)
                {
                    lastCell = pawn.Position;
                    lastProgressTick = now;
                    return;
                }
                if (now - lastProgressTick > RobotThreatTuning.DockWalkStuckTicks)
                {
                    EndJobWith(JobCondition.Incompletable);
                }
            };
            walk.defaultCompleteMode = ToilCompleteMode.PatherArrival;
            yield return walk;

            Toil dock = ToilMaker.MakeToil("GoDespawnDock");
            dock.initAction = delegate
            {
                X2_AIRobot robot = (X2_AIRobot)pawn;
                X2_Building_AIRobotRechargeStation station = (X2_Building_AIRobotRechargeStation)TargetA.Thing;
                if (!station.DockRobot(robot, reason))
                {
                    EndJobWith(JobCondition.Incompletable);
                }
            };
            dock.defaultCompleteMode = ToilCompleteMode.Instant;
            yield return dock;
        }
    }
}
