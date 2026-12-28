// Robots Rework.
using System.Collections.Generic;
using RimWorld;
using Verse;

namespace AIRobot
{
    /// <summary>
    /// Work-priority import.
    /// First import (a robot saved by the old mods, no rrWorkDefaults yet): the saved priorities are NOT player
    /// choices. Misc. Robots wrote them once when the robot was built and never read them again: its work search used
    /// only def.robotWorkTypes (old X2_AIRobot.GetPriority), and nothing in the game could edit them. A saved zero
    /// therefore says nothing (a hauler with NuclearWork 0 still did nuclear work through the Rimatomics compat
    /// patch). The import gives every work type the def enables its def priority (race.mechWorkTypePriorities,
    /// which mirrors robotWorkTypes plus the compat additions), i.e. the work set the robot really did, plus the
    /// fixed capabilities.
    /// Later loads: priorities vanilla zeroed on load for a work type the robot can still do are restored from the
    /// LoadingVars capture, and work types the def gained since the last load (rrWorkDefaults) are enabled at their
    /// default priority; removed capabilities are disabled by vanilla.
    /// </summary>
    public static class WorkSettingsMigration
    {
        public static void Apply(X2_AIRobot robot, RobotMigration.Stats stats)
        {
            Pawn_WorkSettings ws = robot.workSettings;
            if (ws == null || !ws.Initialized)
            {
                return;
            }
            List<WorkTypeDef> enabled = robot.RaceProps.mechEnabledWorkTypes;
            if (robot.workDefaults == null)
            {
                ImportLegacy(robot, ws, enabled, stats);
                robot.workDefaults = RobotSetup.DefaultWorkTypeNames(robot);
                return;
            }
            List<WorkTypeDef> all = DefDatabase<WorkTypeDef>.AllDefsListForReading;
            int[] saved = robot.legacyPriorities;
            if (saved != null && enabled != null)
            {
                for (int i = 0; i < all.Count && i < saved.Length; i++)
                {
                    WorkTypeDef w = all[i];
                    if (saved[i] > 0 && enabled.Contains(w) && ws.GetPriority(w) == 0 && !robot.WorkTypeIsDisabled(w))
                    {
                        ws.SetPriority(w, saved[i]);
                        stats.prioritiesRestored++;
                    }
                }
            }
            if (enabled != null)
            {
                for (int i = 0; i < enabled.Count; i++)
                {
                    WorkTypeDef w = enabled[i];
                    if (w == null || robot.workDefaults.Contains(w.defName))
                    {
                        continue;
                    }
                    if (ws.GetPriority(w) == 0 && !robot.WorkTypeIsDisabled(w))
                    {
                        ws.SetPriority(w, RobotSetup.DefaultPriority(robot, w));
                        stats.workTypesAdded++;
                    }
                }
            }
            robot.workDefaults = RobotSetup.DefaultWorkTypeNames(robot);
        }

        /// <summary>First import of an old-mod robot: every enabled work type at its def default priority. Types the
        /// def does not enable stay as vanilla left them (disabled on load).</summary>
        private static void ImportLegacy(X2_AIRobot robot, Pawn_WorkSettings ws, List<WorkTypeDef> enabled, RobotMigration.Stats stats)
        {
            if (enabled == null)
            {
                return;
            }
            for (int i = 0; i < enabled.Count; i++)
            {
                WorkTypeDef w = enabled[i];
                if (w == null || robot.WorkTypeIsDisabled(w))
                {
                    continue;
                }
                int priority = RobotSetup.DefaultPriority(robot, w);
                if (ws.GetPriority(w) != priority)
                {
                    ws.SetPriority(w, priority);
                    stats.prioritiesFromDefs++;
                }
            }
        }
    }
}
