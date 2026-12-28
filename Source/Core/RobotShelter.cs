// Robots Rework.
using System;
using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace AIRobot
{
    /// <summary>Why a robot is put into its station (the station commits the shelter mark only after containment).</summary>
    public enum DockReason
    {
        /// <summary>Recall, recovery by a colonist, legacy docking.</summary>
        Normal,

        /// <summary>The robot docked to shelter from a threat (job AIRobot_ShelterDock).</summary>
        Shelter
    }

    /// <summary>Defs of the shelter rules.</summary>
    [DefOf]
    public static class RobotShelterDefOf
    {
        /// <summary>Dock in the robot's station to shelter from a threat (driver X2_JobDriver_GoDespawning).</summary>
        public static JobDef AIRobot_ShelterDock;

        static RobotShelterDefOf()
        {
            DefOfHelper.EnsureInitializedInCtor(typeof(RobotShelterDefOf));
        }
    }

    /// <summary>
    /// Shelter from threats: the shared rules of the map flag, the main-tree shelter node, the work
    /// condition, the imminent-flee giver, the station and the doctor-availability patch. Everything but the search for
    /// medical work is O(1) or bounded by short lists and safe to call from think nodes and UI.
    /// </summary>
    public static class RobotShelter
    {
        private static readonly string[] MedicalGiverNames =
        {
            "DoctorRescue", "DoctorTendEmergency", "DoctorTendToHumanlikes", "DoBillsMedicalHumanOperation"
        };

        private static WorkGiverDef[] medicalGivers;

        /// <summary>The medical work givers a Doctor robot keeps during a threat, in search order (missing defs
        /// are left out). Rebuilt when the defs were reloaded (a language change creates new def objects).</summary>
        public static WorkGiverDef[] MedicalGivers
        {
            get
            {
                if (medicalGivers == null || (medicalGivers.Length > 0 && DefDatabase<WorkGiverDef>.GetNamedSilentFail(medicalGivers[0].defName) != medicalGivers[0]))
                {
                    List<WorkGiverDef> found = new List<WorkGiverDef>();
                    for (int i = 0; i < MedicalGiverNames.Length; i++)
                    {
                        WorkGiverDef def = DefDatabase<WorkGiverDef>.GetNamedSilentFail(MedicalGiverNames[i]);
                        if (def != null)
                        {
                            found.Add(def);
                        }
                    }
                    medicalGivers = found.ToArray();
                }
                return medicalGivers;
            }
        }

        // ---------------------------------------------------------------- map flag

        /// <summary>The cached threat flag of <paramref name="map"/> (false for null).</summary>
        public static bool ThreatActive(Map map)
        {
            MapComponent_Robots comp = MapComponent_Robots.For(map);
            return comp != null && comp.ThreatActive;
        }

        /// <summary>Re-evaluates the map's flag if it is older than the evaluation interval, then answers. Call before
        /// releasing or generating a robot.</summary>
        public static bool ThreatActiveFresh(Map map)
        {
            MapComponent_Robots comp = MapComponent_Robots.For(map);
            if (comp == null)
            {
                return false;
            }
            comp.EnsureFresh();
            return comp.ThreatActive;
        }

        // ---------------------------------------------------------------- predicate

        /// <summary>The robot must shelter now: it may flee (<see cref="MayFlee"/>) and its map has an active threat.</summary>
        public static bool ShouldShelter(X2_AIRobot robot)
        {
            return MayFlee(robot) && ThreatActive(robot.Map);
        }

        /// <summary>Ordinary (non-medical) autonomous work is blocked: the robot shelters. Used by the work condition
        /// in front of both work nodes, so a robot that cannot dock still never takes ordinary work.</summary>
        public static bool BlocksAutonomousWork(X2_AIRobot robot)
        {
            return ShouldShelter(robot);
        }

        /// <summary>The imminent-flee giver may act for this robot: toggle on, not exempt, own, spawned, not dead,
        /// downed, shut down, on the way to shut down, or drafted. Independent of the map flag.</summary>
        public static bool MayFlee(X2_AIRobot robot)
        {
            return robot != null && robot.Spawned && !robot.Dead && !robot.Downed && robot.ShelterFromThreats && !robot.ShelterExempt
                && robot.Faction != null && robot.Faction.IsPlayer && !robot.Drafted && !robot.IsShutDownOrShuttingDown;
        }

        /// <summary>Onset: the current job is ended unless it is player-forced, medical (Doctor robots), a dock or
        /// recall, a flight, or the robot carries a pawn.</summary>
        public static bool OnsetInterrupts(X2_AIRobot robot)
        {
            Job job = robot.CurJob;
            if (job == null || robot.jobs == null)
            {
                return false;
            }
            if (job.playerForced || IsDockJob(job.def) || job.def == JobDefOf.FleeAndCower || IsCarryingPawn(robot))
            {
                return false;
            }
            return !(IsDoctorActive(robot) && IsMedicalJob(job));
        }

        /// <summary>The shelter node keeps the current job: a player-forced job (also the shelter-compatible orders
        /// that do not exempt: recharge, stand-by), a rescue, a medical job of a Doctor robot, a dock or recall, or
        /// anything while the robot carries a pawn.</summary>
        public static bool KeepsCurrentJob(X2_AIRobot robot, Job job, bool doctor)
        {
            if (job == null)
            {
                return false;
            }
            if (job.playerForced || job.def == JobDefOf.Rescue || IsDockJob(job.def) || IsCarryingPawn(robot))
            {
                return true;
            }
            return doctor && IsMedicalJob(job);
        }

        public static bool IsDockJob(JobDef def)
        {
            return def != null && (def == RobotShelterDefOf.AIRobot_ShelterDock || def == AIRobotDefOf.AIRobot_GoDespawn);
        }

        public static bool IsCarryingPawn(Pawn pawn)
        {
            return pawn.carryTracker != null && pawn.carryTracker.CarriedThing is Pawn;
        }

        /// <summary>Rescue, tending, or any job a Doctor work giver produced (operations included).</summary>
        public static bool IsMedicalJob(Job job)
        {
            if (job == null)
            {
                return false;
            }
            if (job.def == JobDefOf.Rescue || job.def == JobDefOf.TendPatient)
            {
                return true;
            }
            return job.workGiverDef != null && job.workGiverDef.workType == WorkTypeDefOf.Doctor;
        }

        /// <summary>Doctor work is active for the robot (EverWork guards the uninitialised work settings).</summary>
        public static bool IsDoctorActive(Pawn robot)
        {
            return robot.workSettings != null && robot.workSettings.EverWork && robot.workSettings.WorkIsActive(WorkTypeDefOf.Doctor);
        }

        public static bool IsFitForWork(X2_AIRobot robot, WorkTypeDef workType)
        {
            return robot != null && workType != null && robot.Spawned && robot.IsColonyMech
                && !robot.Downed && !robot.IsShutDown && robot.Awake()
                && robot.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation)
                && robot.workSettings?.EverWork == true && robot.workSettings.WorkIsActive(workType);
        }

        public static bool CanDoMedicalWork(X2_AIRobot robot)
        {
            if (!IsFitForWork(robot, WorkTypeDefOf.Doctor)
                || (ThreatActive(robot.Map) && robot.HasBattery && robot.BatteryLevel < RobotThreatTuning.MedicalMinBattery))
            {
                return false;
            }
            foreach (WorkGiverDef def in MedicalGivers)
            {
                if (GiverWorkActive(robot, def) && RobotWorkGiverPolicy.CanUseWorkGiver(robot, def))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool GiverWorkActive(Pawn robot, WorkGiverDef def)
        {
            return def.workType == null || robot.workSettings == null || robot.workSettings.WorkIsActive(def.workType);
        }

        public static Job TryFindMedicalJob(X2_AIRobot robot, out WorkGiverDef giverDef)
        {
            giverDef = null;
            List<(int distance, Thing target)> candidates = null;
            foreach (WorkGiverDef def in MedicalGivers)
            {
                try
                {
                    if (!def.scanThings || !GiverWorkActive(robot, def) || !RobotWorkGiverPolicy.CanUseWorkGiver(robot, def)
                        || !(def.Worker is WorkGiver_Scanner scanner) || scanner.ShouldSkip(robot))
                    {
                        continue;
                    }
                    IEnumerable<Thing> targets = scanner.PotentialWorkThingsGlobal(robot)
                        ?? robot.Map.listerThings.ThingsMatching(scanner.PotentialWorkThingRequest);
                    candidates?.Clear();
                    foreach (Thing target in targets)
                    {
                        if (target.Spawned && target.Map == robot.Map && !target.IsForbidden(robot))
                        {
                            candidates ??= new List<(int, Thing)>();
                            candidates.Add((robot.Position.DistanceToSquared(target.Position), target));
                        }
                    }
                    if (candidates == null || candidates.Count == 0)
                    {
                        continue;
                    }
                    // Search in distance order so only reachable candidates need a job check.
                    candidates.Sort(static (a, b) => a.distance.CompareTo(b.distance));
                    Danger danger = scanner.MaxPathDanger(robot);
                    foreach (var candidate in candidates)
                    {
                        Thing target = candidate.target;
                        if (!robot.CanReach(target, scanner.PathEndMode, danger) || !scanner.HasJobOnThing(robot, target))
                        {
                            continue;
                        }
                        Job job = scanner.JobOnThing(robot, target);
                        if (job != null)
                        {
                            job.workGiverDef = giverDef = def;
                            return job;
                        }
                    }
                }
                catch (Exception ex)
                {
                    RobotHarmony.WarnOnce("medical-" + def.defName, "Medical search for " + robot.LabelShort
                        + " failed in " + def.defName + ": " + ex);
                }
            }
            return null;
        }

        // ---------------------------------------------------------------- stations

        /// <summary>An active hostile is within 12 cells of the station (vanilla's test with hive defenders counted
        /// wherever they stand: this is a local check, used only while the map flag is set).</summary>
        public static bool IsStationCompromised(X2_Building_AIRobotRechargeStation station)
        {
            if (station == null || !station.Spawned)
            {
                return false;
            }
            Map map = station.Map;
            Faction player = Faction.OfPlayerSilentFail;
            if (player == null || map.attackTargetsCache == null)
            {
                return false;
            }
            IntVec3 center = station.Position;
            float radiusSq = RobotThreatTuning.StationCompromisedRadius * RobotThreatTuning.StationCompromisedRadius;
            foreach (IAttackTarget target in map.attackTargetsCache.TargetsHostileToFaction(player))
            {
                Thing thing = target.Thing;
                if (thing == null || !thing.Spawned || thing.Map != map || (thing.Position - center).LengthHorizontalSquared > radiusSq)
                {
                    continue;
                }
                if (GenHostility.IsActiveThreatTo(target, player, ignoreHives: false, canBeFogged: false))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// The map-flag threat test for one target: vanilla's <c>IsActiveThreatTo</c> with hives ignored, plus a hive
        /// defender (lord <c>LordJob_DefendAndExpandHive</c>, not assaulting; vanilla's ignoreHives rule) only while it
        /// stands in the home area. A tolerated hive outside the base (cave hives of map generation, a walled-off
        /// infestation) would otherwise keep the flag on for good; an infestation inside the base still counts.
        /// Allocation-free.
        /// </summary>
        public static bool IsMapThreat(IAttackTarget target, Faction player, Map map)
        {
            if (GenHostility.IsActiveThreatTo(target, player, ignoreHives: true, canBeFogged: false))
            {
                return true;
            }
            Thing thing = target.Thing;
            if (!(thing is Pawn) || !thing.Spawned || thing.Map != map || map.areaManager?.Home == null
                || !map.areaManager
                    .Home[thing.Position])
            {
                return false;
            }
            // Only a hive defender can differ between the two tests.
            return GenHostility.IsActiveThreatTo(target, player, ignoreHives: false, canBeFogged: false);
        }

        /// <summary>The robot's own station can take it in for shelter now: on the robot's map, not forbidden,
        /// compatible, free, not compromised and reachable (keeps the unreachable alert state current).</summary>
        public static bool CanShelterAtStation(X2_AIRobot robot, out X2_Building_AIRobotRechargeStation station)
        {
            station = null;
            if (!robot.StationAvailable)
            {
                return false;
            }
            X2_Building_AIRobotRechargeStation s = robot.Station;
            if (RobotJobUtility.IsStationForbiddenFlag(s) || !robot.IsCompatibleWith(s))
            {
                return false;
            }
            X2_AIRobot docked = s.DockedRobot;
            if ((docked != null && docked != robot) || (s.Robot != null && s.Robot != robot))
            {
                return false;
            }
            if (IsStationCompromised(s) || !RobotJobUtility.CheckStationReachable(robot, s))
            {
                return false;
            }
            station = s;
            return true;
        }

        /// <summary>Doctor stand-by: the station pad is usable (same map, not forbidden, not compromised, reachable).</summary>
        public static bool CanStandByAtStation(X2_AIRobot robot, out X2_Building_AIRobotRechargeStation station)
        {
            station = null;
            if (!robot.StationAvailable)
            {
                return false;
            }
            X2_Building_AIRobotRechargeStation s = robot.Station;
            if (RobotJobUtility.IsStationForbiddenFlag(s) || IsStationCompromised(s) || !RobotJobUtility.CheckStationReachable(robot, s))
            {
                return false;
            }
            station = s;
            return true;
        }

        // ---------------------------------------------------------------- player overrides (UI API)

        /// <summary>Sets the shelter toggle of every player robot on <paramref name="map"/>, spawned or docked in a
        /// station there, also an uninstalled (minified) one (the Robots tab collection). Returns the number of robots changed.</summary>
        public static int SetShelterForAll(Map map, bool on)
        {
            MapComponent_Robots comp = MapComponent_Robots.For(map);
            if (comp == null)
            {
                return 0;
            }
            int changed = 0;
            List<X2_AIRobot> robots = comp.Robots;
            // Backwards: turning the toggle on during a threat ends the current job, and a robot standing on its pad
            // docks synchronously and leaves this live list (an index loop forwards would skip the next robot).
            for (int i = robots.Count - 1; i >= 0; i--)
            {
                if (i >= robots.Count)
                {
                    continue;
                }
                if (robots[i].Faction == Faction.OfPlayer && robots[i].ShelterFromThreats != on)
                {
                    robots[i].ShelterFromThreats = on;
                    changed++;
                }
            }
            List<X2_Building_AIRobotRechargeStation> stations = comp.Stations;
            for (int i = 0; i < stations.Count; i++)
            {
                if (SetDocked(stations[i], on))
                {
                    changed++;
                }
            }
            List<Thing> minified = map.listerThings.ThingsOfDef(AIRobotDefOf.AIRobot_MinifiedRechargeStation);
            for (int i = 0; i < minified.Count; i++)
            {
                if (SetDocked(MinifiedStation(minified[i]), on))
                {
                    changed++;
                }
            }
            return changed;
        }

        private static bool SetDocked(X2_Building_AIRobotRechargeStation station, bool on)
        {
            X2_AIRobot docked = station?.DockedRobot;
            if (docked == null || docked.Faction != Faction.OfPlayer || docked.ShelterFromThreats == on)
            {
                return false;
            }
            docked.ShelterFromThreats = on;
            return true;
        }

        /// <summary>The station inside a minified (uninstalled) recharge station, or null.</summary>
        private static X2_Building_AIRobotRechargeStation MinifiedStation(Thing thing)
        {
            return (thing as MinifiedThing)?.InnerThing as X2_Building_AIRobotRechargeStation;
        }

        /// <summary>-1: a player robot docked in <paramref name="station"/> has the toggle off; 1: on; 0: none.</summary>
        private static int DockedShelterState(X2_Building_AIRobotRechargeStation station)
        {
            X2_AIRobot docked = station?.DockedRobot;
            if (docked == null || docked.Faction != Faction.OfPlayer)
            {
                return 0;
            }
            return docked.ShelterFromThreats ? 1 : -1;
        }

        /// <summary>Whether every player robot on <paramref name="map"/> (spawned or docked there, also in a minified
        /// station) has the toggle on;
        /// false when there is none. Allocation-free (for a header button state).</summary>
        public static bool AllShelterOn(Map map)
        {
            MapComponent_Robots comp = MapComponent_Robots.For(map);
            if (comp == null)
            {
                return false;
            }
            bool any = false;
            List<X2_AIRobot> robots = comp.Robots;
            for (int i = 0; i < robots.Count; i++)
            {
                if (robots[i].Faction == Faction.OfPlayer)
                {
                    if (!robots[i].ShelterFromThreats)
                    {
                        return false;
                    }
                    any = true;
                }
            }
            List<X2_Building_AIRobotRechargeStation> stations = comp.Stations;
            for (int i = 0; i < stations.Count; i++)
            {
                int state = DockedShelterState(stations[i]);
                if (state < 0)
                {
                    return false;
                }
                any |= state > 0;
            }
            List<Thing> minified = map.listerThings.ThingsOfDef(AIRobotDefOf.AIRobot_MinifiedRechargeStation);
            for (int i = 0; i < minified.Count; i++)
            {
                int state = DockedShelterState(MinifiedStation(minified[i]));
                if (state < 0)
                {
                    return false;
                }
                any |= state > 0;
            }
            return any;
        }
    }
}
