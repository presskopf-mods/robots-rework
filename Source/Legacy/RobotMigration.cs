// Robots Rework.
using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace AIRobot
{
    /// <summary>
    /// Phased load migration. LoadingVars: robots capture the saved Rest level and work priorities,
    /// stations read the legacy keys. PostLoadInit: every robot, station and legacy thing registers here (post-load
    /// inits have no parent-first order, so nothing is changed there). After loading and spawning
    /// (GameComponent.FinalizeInit, or the first tick for late registrations) <see cref="Run"/> does the work,
    /// stations first, then robots, then (first load after the switch only) legacy jobs and duplicate names.
    /// Everything is idempotent; one summary line per load.
    /// </summary>
    public static class RobotMigration
    {
        public class Stats
        {
            public int stations;
            public int robots;
            public int dockedMoved;
            public int extraEvacuated;
            public int linksRebuilt;
            public int powerCores;
            public int batteriesFromRest;
            public int prioritiesRestored;
            public int prioritiesFromDefs;
            public int workTypesAdded;
            public int repairsReopened;
            public int deadSkipped;
            public int legacyJobsCancelled;
            public int namesRenumbered;
            public int legacyThings;
            public int boardingRemoved;

            public bool AnyChange => dockedMoved + extraEvacuated + linksRebuilt + powerCores + batteriesFromRest + prioritiesRestored
                + prioritiesFromDefs + workTypesAdded + repairsReopened + legacyJobsCancelled + namesRenumbered + legacyThings
                + boardingRemoved > 0;
        }

        private static readonly List<X2_AIRobot> pendingRobots = new List<X2_AIRobot>();

        private static readonly List<X2_Building_AIRobotRechargeStation> pendingStations = new List<X2_Building_AIRobotRechargeStation>();

        private static readonly List<Thing> pendingLegacyThings = new List<Thing>();

        /// <summary>Extra robots of an old station container (one robot per station now). They are placed out only
        /// after the robot loop, so their own migration (battery from Rest, work import) runs first and SpawnSetup's
        /// new-robot set-up does not pre-empt it.</summary>
        private static readonly List<KeyValuePair<X2_Building_AIRobotRechargeStation, X2_AIRobot>> deferredPlaceOut =
            new List<KeyValuePair<X2_Building_AIRobotRechargeStation, X2_AIRobot>>();

        private static bool hasPending;

        /// <summary>Kept JobDefs of the old mods whose drivers changed layout; such saved jobs are cancelled once.</summary>
        private static readonly string[] LegacyCustomJobDefs =
        {
            "AIRobot_GoRecharge", "AIRobot_GoDespawn", "AIRobot_GoAndWait", "AIRobot_RepairStationRobot",
            "AIRobot_DeconstructDamagedRobot", "AIRobot_RepairDamagedRobot"
        };

        public static bool HasPending => hasPending;

        internal static void Reset()
        {
            pendingRobots.Clear();
            pendingStations.Clear();
            pendingLegacyThings.Clear();
            deferredPlaceOut.Clear();
            hasPending = false;
        }

        internal static void Register(X2_AIRobot robot)
        {
            if (robot != null && !pendingRobots.Contains(robot))
            {
                pendingRobots.Add(robot);
                hasPending = true;
            }
        }

        internal static void Register(X2_Building_AIRobotRechargeStation station)
        {
            if (station != null && !pendingStations.Contains(station))
            {
                pendingStations.Add(station);
                hasPending = true;
            }
        }

        internal static void RegisterLegacyThing(Thing thing)
        {
            if (thing != null && !pendingLegacyThings.Contains(thing))
            {
                pendingLegacyThings.Add(thing);
                hasPending = true;
            }
        }

        /// <summary>Station migration: queue an extra legacy robot to be placed out after the robot loop.</summary>
        internal static void DeferPlaceOut(X2_Building_AIRobotRechargeStation station, X2_AIRobot robot)
        {
            deferredPlaceOut.Add(new KeyValuePair<X2_Building_AIRobotRechargeStation, X2_AIRobot>(station, robot));
        }

        /// <summary>LoadingVars (robot): remember what vanilla may drop or zero before the migration runs.</summary>
        internal static void CaptureLoadedState(X2_AIRobot robot)
        {
            robot.legacyRestLevel = robot.needs?.rest != null ? robot.needs.rest.CurLevel : -1f;
            Pawn_WorkSettings ws = robot.workSettings;
            if (ws != null && ws.Initialized)
            {
                List<WorkTypeDef> all = DefDatabase<WorkTypeDef>.AllDefsListForReading;
                int[] saved = new int[all.Count];
                for (int i = 0; i < all.Count; i++)
                {
                    saved[i] = ws.GetPriority(all[i]);
                }
                robot.legacyPriorities = saved;
            }
        }

        /// <summary>Runs the pending migration. <paramref name="legacyGame"/>: first load of a save made with the
        /// old mods (legacy job cancellation and name renumbering).</summary>
        public static void Run(bool legacyGame)
        {
            if (!hasPending)
            {
                return;
            }
            Stats stats = new Stats();
            List<X2_Building_AIRobotRechargeStation> stations = new List<X2_Building_AIRobotRechargeStation>(pendingStations);
            List<X2_AIRobot> robots = new List<X2_AIRobot>(pendingRobots);
            List<Thing> legacyThings = new List<Thing>(pendingLegacyThings);
            Reset();

            for (int i = 0; i < stations.Count; i++)
            {
                Guard("station " + stations[i].ThingID, () => stations[i].MigrateAfterLoad(stats));
            }
            for (int i = 0; i < robots.Count; i++)
            {
                Guard("robot " + robots[i].ThingID, () => robots[i].MigrateAfterLoad(stats));
            }
            List<KeyValuePair<X2_Building_AIRobotRechargeStation, X2_AIRobot>> extras =
                new List<KeyValuePair<X2_Building_AIRobotRechargeStation, X2_AIRobot>>(deferredPlaceOut);
            deferredPlaceOut.Clear();
            for (int i = 0; i < extras.Count; i++)
            {
                KeyValuePair<X2_Building_AIRobotRechargeStation, X2_AIRobot> extra = extras[i];
                if (!robots.Contains(extra.Value))
                {
                    // Not registered by its own PostLoadInit (should not happen): migrate it here, before placing.
                    Guard("robot " + extra.Value.ThingID, () => extra.Value.MigrateAfterLoad(stats));
                }
                Guard("extra robot " + extra.Value.ThingID, delegate
                {
                    extra.Key.PlaceOutLegacyExtra(extra.Value);
                    stats.extraEvacuated++;
                });
            }
            for (int i = 0; i < legacyThings.Count; i++)
            {
                Thing thing = legacyThings[i];
                Guard("legacy thing " + thing.ThingID, delegate
                {
                    bool done = thing is X2_AIRobot_disabled wreck ? wreck.ConvertLegacy()
                        : thing is X2_Building_AIRobotCreator creator && creator.ConvertLegacy();
                    if (done)
                    {
                        stats.legacyThings++;
                    }
                });
            }
            if (robots.Count > 0 && ModsConfig.OdysseyActive)
            {
                Guard("gravship boarding", () => stats.boardingRemoved = SanitizeGravshipBoarding());
            }
            if (legacyGame && (robots.Count > 0 || stations.Count > 0))
            {
                Guard("legacy jobs", () => stats.legacyJobsCancelled = CancelLegacyJobs());
                Guard("robot names", () => stats.namesRenumbered = RobotNaming.RenumberDuplicates());
            }
            if (legacyGame || stats.AnyChange)
            {
                Log.Message("[Robots Rework] " + (legacyGame ? "Save migration" : "Load check") + ": " + stats.robots + " robots, " + stats.stations
                    + " stations; " + stats.dockedMoved + " docked robots moved into stations, " + stats.extraEvacuated + " extra robots placed out, "
                    + stats.linksRebuilt + " station links rebuilt, " + stats.powerCores + " power cores added, " + stats.batteriesFromRest
                    + " batteries set from Rest, " + stats.prioritiesFromDefs + " legacy work priorities set from the robot defs, "
                    + stats.prioritiesRestored + " work priorities restored, " + stats.workTypesAdded
                    + " new work types enabled, " + stats.repairsReopened + " repair requests reopened, " + stats.legacyJobsCancelled
                    + " legacy jobs cancelled, " + stats.namesRenumbered + " duplicate names renumbered, " + stats.legacyThings
                    + " legacy things converted, " + stats.boardingRemoved + " shut-down robots removed from gravship boarding, "
                    + stats.deadSkipped + " dead robots skipped.");
            }
        }

        private static void Guard(string what, System.Action action)
        {
            try
            {
                action();
            }
            catch (System.Exception ex)
            {
                Log.Error("[Robots Rework] Migration step failed for " + what + ": " + ex);
            }
        }

        /// <summary>A save made during a gravship launch restores the engine's boarding list; a shut-down robot in it
        /// would hold the ritual stage forever (it never boards). Removes such robots.</summary>
        private static int SanitizeGravshipBoarding()
        {
            int removed = 0;
            List<Map> maps = Find.Maps;
            for (int m = 0; m < maps.Count; m++)
            {
                HashSet<Pawn> boarding = GravshipUtility.GetPlayerGravEngine_NewTemp(maps[m])?.pawnsToBoard;
                if (boarding != null)
                {
                    removed += boarding.RemoveWhere(static p => p is X2_AIRobot { IsShutDownOrShuttingDown: true });
                }
            }
            return removed;
        }

        /// <summary>Ends (side-effect-free: no new job started) the saved jobs of the old custom drivers on every
        /// spawned pawn and drops such queued jobs; other queued jobs stay. The repair requests were reopened by the stations.</summary>
        private static int CancelLegacyJobs()
        {
            HashSet<JobDef> legacy = new HashSet<JobDef>();
            for (int i = 0; i < LegacyCustomJobDefs.Length; i++)
            {
                JobDef jd = DefDatabase<JobDef>.GetNamedSilentFail(LegacyCustomJobDefs[i]);
                if (jd != null)
                {
                    legacy.Add(jd);
                }
            }
            int cancelled = 0;
            List<Map> maps = Find.Maps;
            for (int m = 0; m < maps.Count; m++)
            {
                List<Pawn> pawns = new List<Pawn>(maps[m].mapPawns.AllPawnsSpawned);
                for (int i = 0; i < pawns.Count; i++)
                {
                    Pawn_JobTracker jobs = pawns[i].jobs;
                    if (jobs == null)
                    {
                        continue;
                    }
                    jobs.jobQueue.RemoveAll(pawns[i], job => job?.def != null && legacy.Contains(job.def));
                    if (jobs.curJob?.def != null && legacy.Contains(jobs.curJob.def))
                    {
                        jobs.EndCurrentJob(JobCondition.InterruptForced, startNewJob: false);
                        cancelled++;
                    }
                }
            }
            return cancelled;
        }
    }
}
