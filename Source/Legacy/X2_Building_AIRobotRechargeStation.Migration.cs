// Robots Rework.
using System.Collections.Generic;
using RimWorld.Planet;
using Verse;

namespace AIRobot
{
    public partial class X2_Building_AIRobotRechargeStation
    {
        /// <summary>Reads the Misc. Robots keys that are no longer written: "container" (deep list of docked
        /// robots), "robot" (reference to the active robot), "isRepairRequestCosts".</summary>
        private void ExposeLegacyData()
        {
            if (Scribe.mode == LoadSaveMode.LoadingVars || Scribe.mode == LoadSaveMode.ResolvingCrossRefs)
            {
                Scribe_References.Look(ref legacyRobotRef, "robot");
            }
            if (Scribe.mode == LoadSaveMode.LoadingVars)
            {
                Scribe_Collections.Look(ref legacyContainer, "container", LookMode.Deep);
                Scribe_Collections.Look(ref legacyRepairCosts, "isRepairRequestCosts", LookMode.Def, LookMode.Value);
            }
        }

        /// <summary>After-load reconciliation of one station (idempotent): legacy docked robots move into the
        /// container, the link is rebuilt from both sides, an old repair request is reopened.</summary>
        internal void MigrateAfterLoad(RobotMigration.Stats stats)
        {
            if (Destroyed)
            {
                return;
            }
            stats.stations++;
            innerContainer ??= NewContainer();
            innerContainer.dontTickContents = true;
            if (legacyContainer != null)
            {
                List<X2_AIRobot> list = legacyContainer;
                legacyContainer = null;
                for (int i = 0; i < list.Count; i++)
                {
                    X2_AIRobot r = list[i];
                    if (r == null || r.Destroyed || r.Spawned || r.holdingOwner != null)
                    {
                        continue;
                    }
                    if (innerContainer.Count == 0 && innerContainer.TryAdd(r))
                    {
                        stats.dockedMoved++;
                    }
                    else
                    {
                        // Only one robot per station: any extra is placed out (or kept as a world pawn) once the
                        // robot migration has run for it (RobotMigration.Run).
                        RobotMigration.DeferPlaceOut(this, r);
                    }
                }
            }
            if (robot == null && legacyRobotRef != null && !legacyRobotRef.Destroyed)
            {
                robot = legacyRobotRef;
            }
            legacyRobotRef = null;
            X2_AIRobot docked = DockedRobot;
            if (docked != null && robot != docked)
            {
                if (robot != null)
                {
                    robot.ClearStation(this);
                }
                robot = docked;
            }
            if (robot != null)
            {
                if (robot.Dead || robot.Destroyed)
                {
                    robot = null;
                    robotDestroyed = true;
                    robotSpawnedOnce = true;
                }
                else if (robot.Station == null || robot.Station == this || robot.Station.Destroyed)
                {
                    if (robot.Station != this)
                    {
                        stats.linksRebuilt++;
                    }
                    robot.SetStation(this);
                    robotSpawnedOnce = true;
                    robotDestroyed = false;
                }
                else
                {
                    // The robot belongs to another station.
                    robot = null;
                }
            }
            if (isRepairRequestActive && repair == null)
            {
                isRepairRequestActive = false;
                if (RequestRepair())
                {
                    stats.repairsReopened++;
                }
            }
            legacyRepairCosts = null;
            RefreshGraphic();
        }

        /// <summary>Robot side of the link rebuild: a station without a robot takes back a robot that names it.</summary>
        internal bool TryRelinkFromRobot(X2_AIRobot r)
        {
            if (r == null || Destroyed)
            {
                return false;
            }
            if (robot == r)
            {
                return true;
            }
            if (robot != null || DockedRobot != null)
            {
                return false;
            }
            robot = r;
            robotSpawnedOnce = true;
            robotDestroyed = false;
            RefreshGraphic();
            return true;
        }

        internal void PlaceOutLegacyExtra(X2_AIRobot r)
        {
            Map map = MapHeld;
            IntVec3 cell = PositionHeld;
            if (map != null && cell.IsValid && cell.InBounds(map))
            {
                GenPlace.TryPlaceThing(r, cell, map, ThingPlaceMode.Near);
            }
            if (!r.Spawned && !r.IsWorldPawn())
            {
                Find.WorldPawns.PassToWorld(r, RimWorld.Planet.PawnDiscardDecideMode.KeepForever);
            }
            r.ClearStation(this);
        }
    }
}
