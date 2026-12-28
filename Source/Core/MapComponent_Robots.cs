// Robots Rework.
using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace AIRobot
{
    /// <summary>Per-map registry of spawned stations and spawned robots, maintained on spawn/despawn, so nothing
    /// needs a map-wide scan (recall/activate all, adoption candidates, alerts, Robots tab). Also holds the map's
    /// threat flag: map-wide vanilla threat test, evaluated every 120 ticks, set on the first hit,
    /// cleared after 900 ticks without one, saved (rrThreatActive, rrLastThreatTick).</summary>
    public class MapComponent_Robots : MapComponent
    {
        private readonly List<X2_Building_AIRobotRechargeStation> stations = new List<X2_Building_AIRobotRechargeStation>();

        private readonly List<X2_AIRobot> robots = new List<X2_AIRobot>();

        private bool threatActive;

        private int lastThreatTick = -99999;

        // Transient.
        private int lastEvalTick = -99999;

        private bool pendingOnset;

        private bool pendingClear;

        private static readonly List<X2_AIRobot> tmpRobots = new List<X2_AIRobot>();

        // One-entry lookup cache: For(map) is called from per-frame and per-think paths.
        private static Map cachedMap;

        private static MapComponent_Robots cachedComp;

        public MapComponent_Robots(Map map)
            : base(map)
        {
            // Vanilla builds this component for every map of every new or loaded game: drop the previous game's entry,
            // which would otherwise keep its robots, stations and power nets reachable from a static.
            cachedMap = null;
            cachedComp = null;
        }

        /// <summary>Spawned stations on this map (read only; do not modify).</summary>
        public List<X2_Building_AIRobotRechargeStation> Stations => stations;

        /// <summary>Spawned robots on this map (read only; do not modify).</summary>
        public List<X2_AIRobot> Robots => robots;

        /// <summary>An active hostile threat to the player is on this map (or was, less than 900 ticks ago). Cached;
        /// use <see cref="RobotShelter.ThreatActiveFresh"/> before releasing or generating a robot.</summary>
        public bool ThreatActive => threatActive;

        /// <summary>Game tick of the last evaluation that found a threat.</summary>
        public int LastThreatTick => lastThreatTick;

        public static MapComponent_Robots For(Map map)
        {
            if (map == null)
            {
                return null;
            }
            if (map == cachedMap && cachedComp != null)
            {
                return cachedComp;
            }
            MapComponent_Robots comp = map.GetComponent<MapComponent_Robots>();
            if (comp == null)
            {
                comp = new MapComponent_Robots(map);
                map.components.Add(comp);
            }
            cachedMap = map;
            cachedComp = comp;
            return comp;
        }

        public void Register(X2_Building_AIRobotRechargeStation station)
        {
            if (station != null && !stations.Contains(station))
            {
                bool first = stations.Count == 0 && robots.Count == 0;
                stations.Add(station);
                if (first)
                {
                    EnsureFreshDuringPlay();
                }
            }
        }

        public void Deregister(X2_Building_AIRobotRechargeStation station)
        {
            stations.Remove(station);
        }

        public void Register(X2_AIRobot robot)
        {
            if (robot != null && !robots.Contains(robot))
            {
                bool first = stations.Count == 0 && robots.Count == 0;
                robots.Add(robot);
                if (first)
                {
                    EnsureFreshDuringPlay();
                }
            }
        }

        public void Deregister(X2_AIRobot robot)
        {
            robots.Remove(robot);
        }

        // ---------------------------------------------------------------- threat flag

        /// <summary>Re-evaluates the flag now if the last evaluation is older than the evaluation interval.</summary>
        public void EnsureFresh()
        {
            if (Find.TickManager == null)
            {
                return;
            }
            if (Find.TickManager.TicksGame - lastEvalTick >= RobotThreatTuning.EvaluateIntervalTicks)
            {
                Evaluate();
            }
        }

        /// <summary>First registration: only during play (while loading, the saved flag and FinalizeInit apply).</summary>
        private void EnsureFreshDuringPlay()
        {
            if (Current.ProgramState == ProgramState.Playing)
            {
                EnsureFresh();
            }
        }

        public override void FinalizeInit()
        {
            base.FinalizeInit();
            RobotRescueWorkType.Sync();
            Evaluate();
            // The pending onset is transient: a game saved between a flag flip and the next map tick (or loaded during
            // a threat at all) still interrupts ordinary work once. Repeating it is harmless (sheltering, medical,
            // dock, forced and flee jobs are kept by OnsetInterrupts).
            if (threatActive)
            {
                pendingOnset = true;
                pendingClear = false;
            }
            else
            {
                // Likewise the pending all-clear: a save between the clearing evaluation and the next map tick would
                // keep shelter exemptions into the next threat. Exemptions are only valid while the flag is set.
                pendingClear = true;
                pendingOnset = false;
            }
        }

        public override void MapComponentTick()
        {
            base.MapComponentTick();
            if (pendingOnset || pendingClear)
            {
                ProcessPendingTransitions();
            }
            if ((stations.Count > 0 || robots.Count > 0) && map.IsHashIntervalTick(RobotThreatTuning.EvaluateIntervalTicks))
            {
                Evaluate();
            }
            if (robots.Count > 0 && map.IsHashIntervalTick(GenDate.TicksPerHour))
            {
                // Achtung's rescue work type can be switched in its mod settings during play.
                RobotRescueWorkType.Sync();
            }
        }

        private void Evaluate()
        {
            int now = Find.TickManager.TicksGame;
            lastEvalTick = now;
            if (AnyActiveThreat())
            {
                lastThreatTick = now;
                if (!threatActive)
                {
                    threatActive = true;
                    pendingOnset = true;
                    pendingClear = false;
                }
            }
            else if (threatActive && now - lastThreatTick >= RobotThreatTuning.ClearAfterTicks)
            {
                threatActive = false;
                pendingClear = true;
                pendingOnset = false;
            }
        }

        /// <summary>Vanilla's own threat test, map-wide (GenHostility.AnyHostileActiveThreatTo): awake raiders,
        /// manhunters, mech clusters, powered and manned hostile turrets; hive defenders only inside the home area
        /// (<see cref="RobotShelter.IsMapThreat"/>); fogged targets do not count. Allocation-free.</summary>
        private bool AnyActiveThreat()
        {
            Faction player = Faction.OfPlayerSilentFail;
            if (player == null || map.attackTargetsCache == null)
            {
                return false;
            }
            foreach (IAttackTarget target in map.attackTargetsCache.TargetsHostileToFaction(player))
            {
                if (RobotShelter.IsMapThreat(target, player, map))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Onset: ends the current job of every sheltering robot (not player-forced, medical, dock/recall,
        /// flee or carrying a pawn) so the main tree picks the shelter response. All-clear: shelter exemptions end.
        /// Runs from the map tick, never inside a spawn or job call.</summary>
        private void ProcessPendingTransitions()
        {
            bool onset = pendingOnset && threatActive;
            bool clear = pendingClear && !threatActive;
            pendingOnset = false;
            pendingClear = false;
            tmpRobots.Clear();
            tmpRobots.AddRange(robots);
            try
            {
                for (int i = 0; i < tmpRobots.Count; i++)
                {
                    X2_AIRobot r = tmpRobots[i];
                    if (r == null || r.Destroyed)
                    {
                        continue;
                    }
                    // Exemptions belong to one threat and end with the all-clear (they are granted only while the flag
                    // is set, so none can be stale at an onset).
                    if (clear)
                    {
                        r.ClearShelterExempt();
                    }
                    if (onset && r.Spawned && r.Map == map && RobotShelter.ShouldShelter(r) && RobotShelter.OnsetInterrupts(r))
                    {
                        r.jobs.EndCurrentJob(JobCondition.InterruptForced);
                    }
                }
            }
            finally
            {
                tmpRobots.Clear();
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref threatActive, "rrThreatActive", false);
            Scribe_Values.Look(ref lastThreatTick, "rrLastThreatTick", -99999);
        }
    }
}
