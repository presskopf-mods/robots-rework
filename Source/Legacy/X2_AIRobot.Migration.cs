// Robots Rework.
using Verse;

namespace AIRobot
{
    public partial class X2_AIRobot
    {
        /// <summary>After-load reconciliation of one robot (idempotent). Stations ran first.</summary>
        internal void MigrateAfterLoad(RobotMigration.Stats stats)
        {
            if (Destroyed)
            {
                return;
            }
            stats.robots++;
            if (Dead || needs == null || health == null)
            {
                // Dead robots kept by tales (world pawns): nothing to reconcile.
                stats.deadSkipped++;
                legacyRestLevel = -1f;
                legacyPriorities = null;
                return;
            }
            if (station != null && station.Destroyed)
            {
                station = null;
            }
            if (station != null && station.Robot != this)
            {
                if (station.TryRelinkFromRobot(this))
                {
                    stats.linksRebuilt++;
                }
                else
                {
                    station = null;
                }
            }
            RobotSetup.EnsureTrackers(this);
            if (RobotSetup.EnsurePowerCore(this))
            {
                stats.powerCores++;
            }
            // Unspawned robots (docked, in minified stations, world pawns) never reach SpawnSetup, where vanilla
            // re-evaluates needs; do it explicitly.
            needs.AddOrRemoveNeedsAsAppropriate();
            Need_RobotBattery battery = Battery;
            if (battery != null && !batteryInitialized)
            {
                if (legacyRestLevel >= 0f)
                {
                    battery.CurLevel = legacyRestLevel;
                    stats.batteriesFromRest++;
                }
                else
                {
                    battery.CurLevel = 1f;
                }
                batteryInitialized = true;
            }
            // The disabled-work-type cache may predate the rescue type sync (vanilla's load path queries it).
            RobotRescueWorkType.Refresh(this);
            WorkSettingsMigration.Apply(this, stats);
            if (Name == null)
            {
                Name = RobotNaming.NewName(this);
            }
            if (battery != null && IsShutDown && battery.CurLevel >= RestartThreshold)
            {
                LeaveShutdown();
            }
            legacyRestLevel = -1f;
            legacyPriorities = null;
        }
    }
}
