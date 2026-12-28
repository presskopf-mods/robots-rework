// Robots Rework. Derived from Misc. Robots (Haplo), CC BY-SA 4.0; see CREDITS.md.
using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace AIRobot
{
    /// <summary>
    /// Job AIRobot_GoRecharge: walk to the robot's station (target A) and charge on its pad until the battery is full.
    /// The station cell may be entered even outside the robot's allowed area; a station flagged forbidden is refused
    /// and a station without power ends the job. Above 50 % the think tree is consulted every
    /// <see cref="RobotJobUtility.OverrideCheckInterval"/> ticks, so emergency work can interrupt the charge; below
    /// 50 % the robot stays (hysteresis). A player-ordered recharge is never overridden.
    /// </summary>
    public class X2_JobDriver_GoRecharging : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            // No reservation: colonists must still be able to work on or move the station.
            return true;
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedOrNull(TargetIndex.A);
            this.FailOn(() => !(pawn is X2_AIRobot robot) || robot.IsShutDown || !(TargetA.Thing is X2_Building_AIRobotRechargeStation station)
                || station != robot.Station || RobotJobUtility.IsStationForbiddenFlag(station));
            Toil arrive = ToilMaker.MakeToil("GoRechargeArrive");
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

            Toil charge = ToilMaker.MakeToil("GoRechargeCharge");
            charge.initAction = delegate
            {
                X2_AIRobot robot = (X2_AIRobot)pawn;
                pawn.pather.StopDead();
                robot.Notify_StationReached();
                if (robot.IsBatteryFull || !robot.Station.PowerOn)
                {
                    EndJobWith(robot.IsBatteryFull ? JobCondition.Succeeded : JobCondition.Incompletable);
                }
            };
            charge.tickIntervalAction = delegate(int delta)
            {
                X2_AIRobot robot = (X2_AIRobot)pawn;
                if (!robot.Station.PowerOn)
                {
                    EndJobWith(JobCondition.Incompletable);
                    return;
                }
                if (robot.IsBatteryFull)
                {
                    EndJobWith(JobCondition.Succeeded);
                    return;
                }
                if (!job.playerForced && robot.BatteryLevel >= RobotJobUtility.InterruptibleLevel
                    && pawn.IsHashIntervalTick(RobotJobUtility.OverrideCheckInterval, delta))
                {
                    pawn.jobs.CheckForJobOverride();
                }
            };
            charge.defaultCompleteMode = ToilCompleteMode.Never;
            yield return charge;
        }
    }
}
