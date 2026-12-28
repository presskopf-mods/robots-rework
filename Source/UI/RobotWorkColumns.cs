// Robots Rework. Robots tab.
using System;
using System.Collections.Generic;
using RimWorld;
using Verse;

namespace AIRobot
{
    /// <summary>
    /// Builds the work priority columns of the Robots tab at startup: the union of
    /// <c>race.mechEnabledWorkTypes</c> over every robot def (after the compat patches), visible types only, ordered
    /// like the vanilla Work tab (natural priority, highest first). One new <see cref="PawnColumnDef"/> per type, worker
    /// <see cref="X2_PawnColumnWorker_RobotWorkPriority"/>, inserted into the "AIRobots" table between the
    /// activation column and the area column. Built in code because the set depends on the mod list (Allow Tool,
    /// Rimatomics, Odyssey fishing ...) and the label heights must alternate over exactly this subset (vanilla's own
    /// WorkPriority_* defs alternate over all work types and would overlap here). The defs are not added to the
    /// DefDatabase: the table only needs the objects in its column list. Idempotent; re-run by the Robots tab for a
    /// reloaded table def (language change) and rebuilt after a rescue work type sync (Achtung's Rescuing type is added
    /// at world load, after startup).
    /// </summary>
    [StaticConstructorOnStartup]
    public static class RobotWorkColumns
    {
        public const string ColumnPrefix = "RobotWorkPriority_";

        private const string TableDefName = "AIRobots";

        private const string InsertBeforeColumn = "AIRobot_AllowedAreaWide";

        private const string GapColumn = "GapTiny";

        // The table def the columns were last ensured for: a language change reloads all defs (new PawnTableDef
        // object) without running static constructors again, so the Robots tab re-ensures through EnsureColumns.
        private static PawnTableDef ensuredFor;

        // RobotRescueWorkType.Version the columns were built for (a rescue work type sync changes the set).
        private static int ensuredVersion = -1;

        static RobotWorkColumns()
        {
            EnsureColumns(DefDatabase<PawnTableDef>.GetNamedSilentFail(TableDefName));
        }

        /// <summary>Adds the work columns to <paramref name="table"/> once per def object (idempotent, O(1) after the
        /// first call; problems are logged once). Called at startup and by the Robots tab.</summary>
        public static void EnsureColumns(PawnTableDef table)
        {
            if (table == null)
            {
                RobotHarmony.WarnOnce("work-columns-table", "work priority columns not added: PawnTableDef " + TableDefName + " not found");
                return;
            }
            if (table == ensuredFor && ensuredVersion == RobotRescueWorkType.Version)
            {
                return;
            }
            ensuredFor = table;
            ensuredVersion = RobotRescueWorkType.Version;
            try
            {
                string problem = Build(table, out _);
                if (problem != null)
                {
                    RobotHarmony.WarnOnce("work-columns", "work priority columns not added: " + problem);
                }
            }
            catch (Exception ex)
            {
                RobotHarmony.WarnOnce("work-columns-exception", "work priority columns failed: " + ex);
            }
        }

        /// <summary>The robot defs' work types changed (rescue work type sync): the next EnsureColumns rebuilds.</summary>
        public static void Invalidate()
        {
            ensuredFor = null;
        }

        /// <summary>The work types shown in the Robots tab, in column order (for tests).</summary>
        public static List<WorkTypeDef> ColumnWorkTypes()
        {
            List<WorkTypeDef> types = new List<WorkTypeDef>();
            List<ThingDef> defs = DefDatabase<ThingDef>.AllDefsListForReading;
            for (int i = 0; i < defs.Count; i++)
            {
                if (!(defs[i] is X2_ThingDef_AIRobot) || defs[i].race?.mechEnabledWorkTypes == null)
                {
                    continue;
                }
                List<WorkTypeDef> enabled = defs[i].race.mechEnabledWorkTypes;
                for (int j = 0; j < enabled.Count; j++)
                {
                    WorkTypeDef type = enabled[j];
                    if (type != null && type.visible && !types.Contains(type))
                    {
                        types.Add(type);
                    }
                }
            }
            types.Sort(CompareByNaturalPriority);
            return types;
        }

        private static int CompareByNaturalPriority(WorkTypeDef a, WorkTypeDef b)
        {
            int byPriority = b.naturalPriority.CompareTo(a.naturalPriority);
            return byPriority != 0 ? byPriority : string.CompareOrdinal(a.defName, b.defName);
        }

        private static string Build(PawnTableDef table, out int added)
        {
            added = 0;
            RemoveBuilt(table);
            int at = table.columns.FindIndex(c => c.defName == InsertBeforeColumn);
            if (at < 0)
            {
                return "column " + InsertBeforeColumn + " not found in " + TableDefName;
            }
            List<WorkTypeDef> types = ColumnWorkTypes();
            for (int i = 0; i < types.Count; i++)
            {
                string name = ColumnPrefix + types[i].defName;
                if (table.columns.Exists(c => c.defName == name))
                {
                    continue;
                }
                PawnColumnDef column = new PawnColumnDef
                {
                    defName = name,
                    workType = types[i],
                    workerClass = typeof(X2_PawnColumnWorker_RobotWorkPriority),
                    sortable = true,
                    moveWorkTypeLabelDown = i % 2 == 1
                };
                table.columns.Insert(at, column);
                at++;
                added++;
            }
            PawnColumnDef gap = DefDatabase<PawnColumnDef>.GetNamedSilentFail(GapColumn);
            if (added > 0 && gap != null)
            {
                table.columns.Insert(at, gap);
            }
            return null;
        }

        /// <summary>Removes the columns an earlier build inserted (our work columns and the gap right after them), so a
        /// rebuild sorts and alternates over the new set.</summary>
        private static void RemoveBuilt(PawnTableDef table)
        {
            int last = table.columns.FindLastIndex(c => c.defName != null && c.defName.StartsWith(ColumnPrefix, StringComparison.Ordinal));
            if (last < 0)
            {
                return;
            }
            if (last + 1 < table.columns.Count && table.columns[last + 1].defName == GapColumn)
            {
                table.columns.RemoveAt(last + 1);
            }
            table.columns.RemoveAll(c => c.defName != null && c.defName.StartsWith(ColumnPrefix, StringComparison.Ordinal));
        }
    }
}
