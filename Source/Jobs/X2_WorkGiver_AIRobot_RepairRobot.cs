// Robots Rework. Derived from Misc. Robots (Haplo), CC BY-SA 4.0; see CREDITS.md.
using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace AIRobot
{
    /// <summary>
    /// Work giver DoBillAIRobotRepairAtStation (Crafting): work the open repair/rebuild request of a station once its
    /// ingredients are delivered (job AIRobot_WorkRepair). The candidate stations are the map component's open requests,
    /// so there is no building scan, and the giver is skipped when no request is open. Colonists with Crafting 5+ only.
    /// </summary>
    public class X2_WorkGiver_AIRobot_RepairRobot : WorkGiver_Scanner
    {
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
            return CanWork(pawn, t, forced);
        }

        public override Job JobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            return CanWork(pawn, t, forced) ? JobMaker.MakeJob(AIRobotDefOf.AIRobot_WorkRepair, t) : null;
        }

        internal static bool CanWork(Pawn pawn, Thing t, bool forced)
        {
            X2_Building_AIRobotRechargeStation station = t as X2_Building_AIRobotRechargeStation;
            if (station == null || !station.Spawned || station.Destroyed)
            {
                return false;
            }
            RobotRepairTransaction repair = station.ActiveRepair;
            if (repair == null || !repair.AllDelivered)
            {
                return false;
            }
            if (!RepairerCanWork(pawn))
            {
                JobFailReason.Is("RR_Job_RepairNeedsCrafting".Translate(RobotRepairTransaction.MinCraftingSkill));
                return false;
            }
            if (!repair.isRebuild && !station.IsRobotAtStation(repair.target))
            {
                // The robot is not docked or lying at the station: nothing to repair yet.
                return false;
            }
            if (t.IsForbidden(pawn))
            {
                return false;
            }
            return pawn.CanReserveAndReach(t, PathEndMode.Touch, pawn.NormalMaxDanger(), 1, -1, null, forced);
        }

        /// <summary>A colonist (not a robot) with the Crafting skill the repair needs.</summary>
        internal static bool RepairerCanWork(Pawn pawn)
        {
            return RobotJobUtility.IsHumanWorker(pawn) && pawn.skills.GetSkill(SkillDefOf.Crafting).Level >= RobotRepairTransaction.MinCraftingSkill;
        }
    }
}
