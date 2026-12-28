// Robots Rework.
using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace AIRobot
{
    /// <summary>
    /// Work giver AIRobot_RecoverShutDownRobot (Hauling): carry a shut-down (or downed) robot of the player to its
    /// recharge station (job AIRobot_RecoverRobot). The candidates are the robots registered on the map; the giver is
    /// skipped when none needs recovery. Never offered when the station is missing, forbidden, of another type, already
    /// holds another robot or cannot be reached, nor (unless forced) while an enemy is within 25 cells of the robot;
    /// robots do not carry robots.
    /// </summary>
    public class WorkGiver_RecoverShutDownRobot : WorkGiver_Scanner
    {
        public override PathEndMode PathEndMode => PathEndMode.ClosestTouch;

        public override Danger MaxPathDanger(Pawn pawn)
        {
            return Danger.Deadly;
        }

        public override bool ShouldSkip(Pawn pawn, bool forced = false)
        {
            List<X2_AIRobot> robots = pawn.MapHeld?.GetComponent<MapComponent_Robots>()?.Robots;
            if (robots == null)
            {
                return true;
            }
            for (int i = 0; i < robots.Count; i++)
            {
                if (NeedsRecovery(robots[i]))
                {
                    return false;
                }
            }
            return true;
        }

        public override IEnumerable<Thing> PotentialWorkThingsGlobal(Pawn pawn)
        {
            List<X2_AIRobot> robots = pawn.MapHeld?.GetComponent<MapComponent_Robots>()?.Robots;
            if (robots == null)
            {
                yield break;
            }
            for (int i = 0; i < robots.Count; i++)
            {
                if (NeedsRecovery(robots[i]))
                {
                    yield return robots[i];
                }
            }
        }

        public override bool HasJobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            return Check(pawn, t, forced, out _);
        }

        public override Job JobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            if (!Check(pawn, t, forced, out X2_Building_AIRobotRechargeStation station))
            {
                return null;
            }
            Job job = JobMaker.MakeJob(AIRobotDefOf.AIRobot_RecoverRobot, t, station);
            job.count = 1;
            return job;
        }

        private static bool NeedsRecovery(X2_AIRobot robot)
        {
            return robot != null && robot.Spawned && !robot.Dead && robot.Faction == Faction.OfPlayer && (robot.IsShutDown || robot.Downed);
        }

        private static bool Check(Pawn pawn, Thing t, bool forced, out X2_Building_AIRobotRechargeStation station)
        {
            station = null;
            X2_AIRobot robot = t as X2_AIRobot;
            if (robot == null || !NeedsRecovery(robot) || pawn.RaceProps.IsMechanoid || pawn == robot)
            {
                return false;
            }
            station = robot.Station;
            if (station == null || !robot.StationAvailable || station.Destroyed)
            {
                JobFailReason.Is("RR_Job_RecoverNoStation".Translate(robot.LabelShort));
                return false;
            }
            if (station.IsForbidden(pawn) || !robot.IsCompatibleWith(station))
            {
                return false;
            }
            X2_AIRobot docked = station.DockedRobot;
            if (docked != null && docked != robot)
            {
                JobFailReason.Is("RR_Job_RecoverStationFull".Translate(station.LabelShort));
                return false;
            }
            // Colonists are not sent into a fight to fetch a robot (as vanilla rescue: CanRescueNow); forced orders still work.
            if (!forced && GenAI.EnemyIsNear(robot, RobotThreatTuning.RecoverEnemyRadius))
            {
                return false;
            }
            if (!pawn.CanReserveAndReach(robot, PathEndMode.ClosestTouch, Danger.Deadly, 1, -1, null, forced)
                || !pawn.CanReach(station, PathEndMode.Touch, Danger.Deadly))
            {
                return false;
            }
            return true;
        }
    }
}
