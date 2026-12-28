// Robots Rework.
using RimWorld;
using Verse;

namespace AIRobot
{
    public partial class X2_Building_AIRobotRechargeStation
    {
        /// <summary>The robot is docked here, or lies shut down/downed on or next to the station.</summary>
        public bool IsRobotAtStation(X2_AIRobot r)
        {
            if (r == null || r.Dead || r.Destroyed)
            {
                return false;
            }
            if (r == DockedRobot)
            {
                return true;
            }
            return Spawned && r.Spawned && r.Map == Map && (r.IsShutDown || r.Downed) && r.Position.AdjacentTo8WayOrInside(this);
        }

        /// <summary>A rebuild (not a repair) is what a request would open now.</summary>
        public bool RequestWouldRebuild => robotDestroyed && robot == null && DockedRobot == null;

        public AcceptanceReport CanRequestRepair()
        {
            if (repair != null)
            {
                return "AIRobot_RepairRobotInProgress".Translate();
            }
            if (!Spawned)
            {
                return "RR_StationNotInstalled".Translate();
            }
            if (RequestWouldRebuild)
            {
                return Def2?.RobotKind != null ? true : (AcceptanceReport)"RR_NoRobotKind".Translate();
            }
            if (robot == null)
            {
                return "RR_NoRobotLinked".Translate();
            }
            if (!RobotRepairUtility.NeedsRepair(robot))
            {
                return "RR_RepairNotNeeded".Translate();
            }
            if (!IsRobotAtStation(robot))
            {
                return "AIRobot_CannotRepairRobotIsActive".Translate();
            }
            return true;
        }

        /// <summary>Opens a repair transaction for the docked/adjacent damaged robot, or a rebuild after the robot
        /// was destroyed. Registers it with the map's request list.</summary>
        public bool RequestRepair()
        {
            if (!CanRequestRepair().Accepted)
            {
                return false;
            }
            bool rebuild = RequestWouldRebuild;
            repair = RobotRepairTransaction.Create(this, rebuild ? null : robot, rebuild);
            isRepairRequestActive = true;
            MapComponent_RobotRequests.For(Map)?.Register(this);
            return true;
        }

        /// <summary>Cancels the open request; delivered ingredients are placed back next to the station.</summary>
        public void CancelRepair()
        {
            CancelRepairInt(MapHeld, PositionHeld);
        }

        private void CancelRepairInt(Map map, IntVec3 cell)
        {
            if (repair == null)
            {
                return;
            }
            repair.RefundDelivered(map, cell);
            repair = null;
            isRepairRequestActive = false;
            if (map != null)
            {
                MapComponent_RobotRequests.For(map)?.Deregister(this);
            }
        }

        /// <summary>Description of the robot a repair would fix / the cost a request would quote now.</summary>
        public System.Collections.Generic.List<ThingDefCountClass> QuoteRepairCosts()
        {
            return RobotRepairUtility.ComputeCosts(Def2, RequestWouldRebuild ? 1f : RobotRepairUtility.CostShareOf(robot));
        }

        /// <summary>
        /// Completes the open request once every ingredient is delivered and the work is done. Revalidates the target
        /// (same pawn, docked or lying at the station); a repair heals injuries and restores parts in place, a rebuild
        /// generates a new docked robot. Returns false (request kept) when the target is not at the station.
        /// </summary>
        public bool TryCompleteRepair(Pawn worker)
        {
            if (repair == null || !repair.AllDelivered || !repair.WorkDone)
            {
                return false;
            }
            Map map = MapHeld;
            if (repair.isRebuild)
            {
                if (robot != null || DockedRobot != null)
                {
                    // Something took the station meanwhile (adoption); nothing to rebuild.
                    CancelRepairInt(map, PositionHeld);
                    return false;
                }
                robotDestroyed = false;
                X2_AIRobot rebuilt = GenerateRobotInto();
                if (rebuilt == null)
                {
                    robotDestroyed = true;
                    return false;
                }
                FinishRepair(map);
                Messages.Message("RR_RobotRebuilt".Translate(rebuilt.LabelShort), this, MessageTypeDefOf.PositiveEvent, historical: false);
                return true;
            }
            X2_AIRobot target = repair.target;
            if (target == null || target.Dead || target.Destroyed)
            {
                CancelRepairInt(map, PositionHeld);
                return false;
            }
            if (target != robot || !IsRobotAtStation(target))
            {
                return false;
            }
            RobotRepairUtility.RestoreFully(target);
            FinishRepair(map);
            Messages.Message("RR_RobotRepaired".Translate(target.LabelShort), this, MessageTypeDefOf.PositiveEvent, historical: false);
            return true;
        }

        private void FinishRepair(Map map)
        {
            repair.Consume();
            repair = null;
            isRepairRequestActive = false;
            if (map != null)
            {
                MapComponent_RobotRequests.For(map)?.Deregister(this);
            }
            map?.resourceCounter?.UpdateResourceCounts();
            RefreshGraphic();
        }
    }
}
