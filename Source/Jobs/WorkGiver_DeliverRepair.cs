// Robots Rework.
using System.Collections.Generic;
using System.Text;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace AIRobot
{
    /// <summary>
    /// Work giver AIRobot_DeliverRepair (Crafting, skill 5+): bring the missing ingredients of an open repair/rebuild
    /// request to the station (job AIRobot_DeliverRepairIngredients). The job is only offered when the colony holds the
    /// complete missing set, reachable and unreserved, so a delivery always finishes the ingredient part. Candidates are
    /// the map component's open requests (no building scan); skipped when no request is open.
    /// </summary>
    public class WorkGiver_DeliverRepair : WorkGiver_Scanner
    {
        private static readonly List<ThingCount> found = new List<ThingCount>();

        private static readonly List<Thing> candidates = new List<Thing>();

        public override PathEndMode PathEndMode => PathEndMode.Touch;

        public override bool ShouldSkip(Pawn pawn, bool forced = false)
        {
            MapComponent_RobotRequests requests = pawn.MapHeld?.GetComponent<MapComponent_RobotRequests>();
            return requests == null || !requests.AnyOpen;
        }

        public override IEnumerable<Thing> PotentialWorkThingsGlobal(Pawn pawn)
        {
            return pawn.MapHeld?.GetComponent<MapComponent_RobotRequests>()?.OpenRequests;
        }

        public override bool HasJobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            return TryFindDelivery(pawn, t, forced, out _);
        }

        public override Job JobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            if (!TryFindDelivery(pawn, t, forced, out List<ThingCount> things))
            {
                return null;
            }
            Job job = JobMaker.MakeJob(AIRobotDefOf.AIRobot_DeliverRepairIngredients, t);
            job.targetQueueB = new List<LocalTargetInfo>(things.Count);
            job.countQueue = new List<int>(things.Count);
            for (int i = 0; i < things.Count; i++)
            {
                job.targetQueueB.Add(things[i].Thing);
                job.countQueue.Add(things[i].Count);
            }
            return job;
        }

        private static bool TryFindDelivery(Pawn pawn, Thing t, bool forced, out List<ThingCount> things)
        {
            things = null;
            X2_Building_AIRobotRechargeStation station = t as X2_Building_AIRobotRechargeStation;
            if (station == null || !station.Spawned || station.Destroyed || t.IsForbidden(pawn))
            {
                return false;
            }
            RobotRepairTransaction repair = station.ActiveRepair;
            if (repair == null || repair.AllDelivered)
            {
                return false;
            }
            if (!X2_WorkGiver_AIRobot_RepairRobot.RepairerCanWork(pawn))
            {
                JobFailReason.Is("RR_Job_RepairNeedsCrafting".Translate(RobotRepairTransaction.MinCraftingSkill));
                return false;
            }
            if (!pawn.CanReserveAndReach(t, PathEndMode.Touch, pawn.NormalMaxDanger(), 1, -1, null, forced))
            {
                return false;
            }
            if (!FindIngredients(pawn, repair, out string missing))
            {
                if (missing != null)
                {
                    JobFailReason.Is("RR_Job_RepairMissingIngredients".Translate(missing));
                }
                return false;
            }
            things = found;
            return true;
        }

        /// <summary>Fills <see cref="found"/> with stacks (and counts) covering everything the request still misses;
        /// false (with the missing list) when the colony cannot supply it right now.</summary>
        private static bool FindIngredients(Pawn pawn, RobotRepairTransaction repair, out string missingText)
        {
            found.Clear();
            missingText = null;
            Map map = pawn.MapHeld;
            StringBuilder missingBuilder = null;
            List<ThingDefCountClass> required = repair.required;
            for (int i = 0; i < required.Count; i++)
            {
                ThingDef def = required[i].thingDef;
                int needed = repair.CountMissing(def);
                if (needed <= 0)
                {
                    continue;
                }
                candidates.Clear();
                candidates.AddRange(map.listerThings.ThingsOfDef(def));
                IntVec3 from = pawn.Position;
                candidates.Sort((a, b) => (a.Position - from).LengthHorizontalSquared.CompareTo((b.Position - from).LengthHorizontalSquared));
                for (int j = 0; j < candidates.Count && needed > 0; j++)
                {
                    Thing candidate = candidates[j];
                    if (candidate.IsForbidden(pawn) || candidate.Position.Fogged(map) || candidate.IsBurning()
                        || !pawn.CanReserveAndReach(candidate, PathEndMode.ClosestTouch, pawn.NormalMaxDanger(), 1, Mathf.Min(needed, candidate.stackCount)))
                    {
                        continue;
                    }
                    int take = Mathf.Min(needed, candidate.stackCount);
                    found.Add(new ThingCount(candidate, take));
                    needed -= take;
                }
                if (needed > 0)
                {
                    if (missingBuilder == null)
                    {
                        missingBuilder = new StringBuilder();
                    }
                    if (missingBuilder.Length > 0)
                    {
                        missingBuilder.Append(", ");
                    }
                    missingBuilder.Append(needed).Append(' ').Append(def.label);
                }
            }
            candidates.Clear();
            if (missingBuilder != null)
            {
                missingText = missingBuilder.ToString();
                found.Clear();
                return false;
            }
            return found.Count > 0;
        }
    }
}
