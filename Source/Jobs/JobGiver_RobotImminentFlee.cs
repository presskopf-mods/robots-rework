// Robots Rework.
using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace AIRobot
{
    /// <summary>Nearby danger starts a flight, but the escape route accounts for the whole map.</summary>
    public class JobGiver_RobotImminentFlee : ThinkNode_JobGiver
    {
        protected override Job TryGiveJob(Pawn pawn)
        {
            if (!(pawn is X2_AIRobot robot) || !RobotShelter.MayFlee(robot)
                || PawnUtility.PlayerForcedJobNowOrSoon(robot) || RobotShelter.IsCarryingPawn(robot)
                || (RobotShelter.IsMedicalJob(robot.CurJob) && RobotShelter.IsDoctorActive(robot)))
            {
                return null;
            }

            List<Thing> hazards = robot.Map.listerThings.ThingsInGroup(ThingRequestGroup.AlwaysFlee);
            if (!DangerClose(robot, hazards))
            {
                return null;
            }
            if (robot.CurJobDef == JobDefOf.FleeAndCower)
            {
                return JobMaker.MakeJob(JobDefOf.FleeAndCower, robot.CurJob.targetA);
            }

            List<Thing> dangers = new List<Thing>(hazards);
            foreach (IAttackTarget target in robot.Map.attackTargetsCache.GetPotentialTargetsFor(robot))
            {
                Thing thing = target.Thing;
                if (IsDanger(robot, thing, requireSight: false))
                {
                    dangers.Add(thing);
                }
            }
            return dangers.Count == 0 ? null : JobMaker.MakeJob(JobDefOf.FleeAndCower, CellFinderLoose.GetFleeDest(robot, dangers));
        }

        private static bool DangerClose(Pawn robot, List<Thing> hazards)
        {
            IntVec3 origin = robot.Position;
            const float limit = RobotThreatTuning.ImminentRadius * RobotThreatTuning.ImminentRadius;
            foreach (Thing hazard in hazards)
            {
                if (origin.DistanceToSquared(hazard.Position) <= limit)
                {
                    return true;
                }
            }
            foreach (IAttackTarget target in robot.Map.attackTargetsCache.TargetsHostileToFaction(robot.Faction))
            {
                Thing thing = target.Thing;
                if (origin.DistanceToSquared(thing.Position) <= limit && IsDanger(robot, thing, requireSight: true))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool IsDanger(Pawn robot, Thing thing, bool requireSight)
        {
            if (thing is Pawn captive && captive.IsPrisoner && !captive.InAggroMentalState && !PrisonBreakUtility.IsPrisonBreaking(captive))
            {
                return false;
            }
            return FleeUtility.ShouldFleeFrom(thing, robot, checkDistance: false, checkLOS: requireSight);
        }
    }
}
