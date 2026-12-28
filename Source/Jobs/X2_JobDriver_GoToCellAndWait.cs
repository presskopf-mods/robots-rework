// Robots Rework. Derived from Misc. Robots (Haplo), CC BY-SA 4.0; see CREDITS.md.
using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace AIRobot
{
    /// <summary>
    /// Job AIRobot_GoAndWait: walk to the robot's station (target A) and stand by on the pad. Standing on a powered
    /// pad charges the battery (the battery need counts this job as resting). While waiting, the think tree is
    /// consulted after <see cref="RobotJobUtility.OverrideCheckInterval"/> ticks; every check that finds nothing doubles
    /// the interval up to <see cref="RobotJobUtility.MaxStandbyCheckInterval"/> (the old mod polled every ~1400 ticks).
    /// </summary>
    public class X2_JobDriver_GoToCellAndWait : JobDriver
    {
        private int checkInterval = RobotJobUtility.OverrideCheckInterval;

        private int nextCheckTick = -1;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref checkInterval, "rrCheckInterval", RobotJobUtility.OverrideCheckInterval);
            Scribe_Values.Look(ref nextCheckTick, "rrNextCheckTick", -1);
        }

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return true;
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOn(() => !(pawn is X2_AIRobot robot) || !robot.StationAvailable || RobotJobUtility.IsStationForbiddenFlag(robot.Station));
            Toil arrive = ToilMaker.MakeToil("GoAndWaitArrive");
            arrive.initAction = delegate
            {
                X2_AIRobot robot = (X2_AIRobot)pawn;
                if (robot.IsOnStationPad)
                {
                    pawn.pather.StopDead();
                    ReadyForNextToil();
                }
                else
                {
                    pawn.pather.StartPath(TargetA, PathEndMode.OnCell);
                }
            };
            arrive.defaultCompleteMode = ToilCompleteMode.PatherArrival;
            yield return arrive;

            Toil wait = ToilMaker.MakeToil("GoAndWaitStandBy");
            wait.initAction = delegate
            {
                pawn.pather.StopDead();
                ((X2_AIRobot)pawn).Notify_StationReached();
                checkInterval = RobotJobUtility.OverrideCheckInterval;
                nextCheckTick = Find.TickManager.TicksGame + checkInterval;
            };
            wait.tickIntervalAction = delegate(int delta)
            {
                int now = Find.TickManager.TicksGame;
                if (job.playerForced || now < nextCheckTick)
                {
                    return;
                }
                pawn.jobs.CheckForJobOverride();
                if (pawn.CurJob == job)
                {
                    // Nothing more important: look again later, a little later each time.
                    checkInterval = System.Math.Min(checkInterval * 2, RobotJobUtility.MaxStandbyCheckInterval);
                    nextCheckTick = now + checkInterval;
                }
            };
            wait.defaultCompleteMode = ToilCompleteMode.Never;
            yield return wait;
        }
    }
}
