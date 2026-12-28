// Robots Rework.
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace AIRobot
{
    /// <summary>
    /// Rescue as its own work type (Achtung!'s optional setting, Brrainz DynamicWorkTypes): at world load it adds a
    /// WorkTypeDef "Rescuing" at runtime and moves the work giver DoctorRescue onto it. Vanilla disables every work type
    /// a mech race does not list in mechEnabledWorkTypes, so no robot could rescue any more, against this mod's rule
    /// "robots stay out of conflict zones, except for rescue". This class follows the giver: whatever work type
    /// DoctorRescue belongs to (other than Doctor), every robot def with Doctor enabled gets it too, with Doctor's
    /// def priority; each robot enables it once at that priority through the gained-work-type rule of
    /// WorkSettingsMigration (rrWorkDefaults), and the player can change it in the Robots tab afterwards. When the giver
    /// moves back (setting turned off), the type is removed again. Synced at world init (before PostLoadInit re-disables
    /// work types, so a saved rescue job and priority survive the load), map init, before the load migration and every
    /// in-game hour (a reference compare); robots refresh when they spawn and in the migration.
    /// </summary>
    public static class RobotRescueWorkType
    {
        private const string RescueGiverName = "DoctorRescue";

        // The extra work type the robot defs were last synced to (null: none, DoctorRescue is Doctor work).
        private static WorkTypeDef synced;

        // Bumped on every change; robots compare their last refresh with it.
        private static int version;

        // Pawn_WorkSettings.priorities (DefMap<WorkTypeDef, int>) and its value list, read by reflection (never through
        // a ref-returning accessor): Achtung extends only spawned pawns' lists when it adds the type during play.
        private static readonly FieldInfo PrioritiesField = AccessTools.Field(typeof(Pawn_WorkSettings), "priorities");

        private static readonly FieldInfo DefMapValuesField = AccessTools.Field(typeof(DefMap<WorkTypeDef, int>), "values");

        private static readonly List<Pawn> tmpRobots = new List<Pawn>();

        /// <summary>The extra rescue work type robots with Doctor get now, or null.</summary>
        public static WorkTypeDef Current => synced;

        public static int Version => version;

        /// <summary>Re-reads DoctorRescue's work type and updates the robot defs, the spawned robots and the Robots tab
        /// columns when it changed. Cheap when nothing changed.</summary>
        public static void Sync()
        {
            WorkGiverDef giver = DefDatabase<WorkGiverDef>.GetNamedSilentFail(RescueGiverName);
            WorkTypeDef target = null;
            if (giver?.workType != null && giver.workType != WorkTypeDefOf.Doctor
                && DefDatabase<WorkTypeDef>.GetNamedSilentFail(giver.workType.defName) == giver.workType)
            {
                target = giver.workType;
            }
            if (target == synced)
            {
                return;
            }
            List<ThingDef> defs = DefDatabase<ThingDef>.AllDefsListForReading;
            for (int i = 0; i < defs.Count; i++)
            {
                RaceProperties race = (defs[i] as X2_ThingDef_AIRobot)?.race;
                if (race?.mechEnabledWorkTypes == null)
                {
                    continue;
                }
                if (synced != null)
                {
                    RemoveType(race, synced);
                }
                if (target != null && race.mechEnabledWorkTypes.Contains(WorkTypeDefOf.Doctor))
                {
                    AddType(race, target);
                }
            }
            WorkTypeDef previous = synced;
            synced = target;
            version++;
            RobotWorkColumns.Invalidate();
            List<Map> maps = Verse.Current.Game?.Maps;
            if (maps == null)
            {
                return;
            }
            // Every robot on the maps, also docked and in minified stations (the Robots tab set): their priority lists
            // must be padded before a tab cell or an undock reads the new slot.
            for (int m = 0; m < maps.Count; m++)
            {
                tmpRobots.Clear();
                RobotTabUtility.CollectRobots(maps[m], tmpRobots);
                for (int i = 0; i < tmpRobots.Count; i++)
                {
                    X2_AIRobot robot = tmpRobots[i] as X2_AIRobot;
                    if (robot == null)
                    {
                        continue;
                    }
                    if (previous != null)
                    {
                        // The removed type no longer counts as known: when Achtung adds it again (a new def object with
                        // the same name), it is gained again and enabled at the def priority.
                        robot.workDefaults?.Remove(previous.defName);
                    }
                    Refresh(robot);
                }
            }
            tmpRobots.Clear();
        }

        /// <summary>Applies the current sync to one robot (once per change): its cached disabled work types are
        /// recomputed, and a rescue type the robot's def gained since its last load or refresh (rrWorkDefaults, the
        /// mechanism of WorkSettingsMigration) is enabled at the def priority (Doctor's). A robot without work defaults
        /// yet (first import of an old-mod robot) is left to the migration.</summary>
        public static void Refresh(X2_AIRobot robot)
        {
            if (robot == null || robot.rescueSyncVersion == version)
            {
                return;
            }
            try
            {
                Pawn_WorkSettings work = robot.workSettings;
                PadPriorities(work);
                robot.Notify_DisabledWorkTypesChanged();
                WorkTypeDef type = synced;
                if (type == null || work == null || !work.Initialized || robot.workDefaults == null || robot.workDefaults.Contains(type.defName)
                    || robot.WorkTypeIsDisabled(type))
                {
                    return;
                }
                if (work.GetPriority(type) == 0)
                {
                    work.SetPriority(type, RobotSetup.DefaultPriority(robot, type));
                }
                robot.workDefaults.Add(type.defName);
            }
            catch (Exception ex)
            {
                RobotHarmony.WarnOnce("rescue-refresh", "rescue work type refresh failed for " + robot + ": " + ex);
            }
            finally
            {
                // Once per change also on failure (no retry storm on every spawn).
                robot.rescueSyncVersion = version;
            }
        }

        /// <summary>Extends the priority list to the current number of work types (new slots 0, like vanilla's load
        /// padding). Achtung's UpdatePawns only extends spawned pawns, so a docked robot's list can be one short.</summary>
        private static void PadPriorities(Pawn_WorkSettings work)
        {
            if (work == null || PrioritiesField == null || DefMapValuesField == null)
            {
                return;
            }
            object map = PrioritiesField.GetValue(work);
            if (map == null || !(DefMapValuesField.GetValue(map) is List<int> values))
            {
                return;
            }
            int count = DefDatabase<WorkTypeDef>.AllDefsListForReading.Count;
            while (values.Count < count)
            {
                values.Add(0);
            }
        }

        private static void AddType(RaceProperties race, WorkTypeDef type)
        {
            if (!race.mechEnabledWorkTypes.Contains(type))
            {
                race.mechEnabledWorkTypes.Add(type);
            }
            if (race.mechWorkTypePriorities == null)
            {
                return;
            }
            int doctor = 0;
            for (int i = 0; i < race.mechWorkTypePriorities.Count; i++)
            {
                MechWorkTypePriority p = race.mechWorkTypePriorities[i];
                if (p.def == type)
                {
                    return;
                }
                if (p.def == WorkTypeDefOf.Doctor)
                {
                    doctor = p.priority;
                }
            }
            race.mechWorkTypePriorities.Add(new MechWorkTypePriority { def = type, priority = doctor });
        }

        private static void RemoveType(RaceProperties race, WorkTypeDef type)
        {
            race.mechEnabledWorkTypes.Remove(type);
            race.mechWorkTypePriorities?.RemoveAll(p => p.def == type);
        }
    }
}
