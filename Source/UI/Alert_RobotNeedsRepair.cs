// Robots Rework. Alerts.
using System.Collections.Generic;
using System.Text;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace AIRobot
{
    /// <summary>
    /// Robots with damage that heals by itself never (a missing part or a permanent injury) and that could be repaired
    /// at their station now (replaces the vanilla "mech missing body part" alert for robots, which
    /// talks about mechanitors). Covers spawned robots and the docked occupants of installed stations; the culprit of a
    /// docked robot is its station. The condition must hold for <see cref="HoldTicks"/> game ticks without a break (first
    /// seen tick per robot, game time, so pausing and speed do not matter) before the alert shows. A robot with a repair
    /// request open, a shut-down robot (the shut-down alert covers it) and a robot without a usable station are skipped.
    /// </summary>
    public class Alert_RobotNeedsRepair : Alert
    {
        public const int HoldTicks = 2500;

        private struct Seen
        {
            public int firstTick;

            public int pass;
        }

        private readonly Dictionary<int, Seen> seen = new Dictionary<int, Seen>();

        private readonly List<int> stale = new List<int>();

        private readonly List<X2_AIRobot> robots = new List<X2_AIRobot>();

        private readonly List<GlobalTargetInfo> culprits = new List<GlobalTargetInfo>();

        private int pass;

        public Alert_RobotNeedsRepair()
        {
            defaultPriority = AlertPriority.Medium;
        }

        public override AlertReport GetReport()
        {
            pass++;
            int now = Find.TickManager.TicksGame;
            robots.Clear();
            culprits.Clear();
            List<Map> maps = Find.Maps;
            for (int i = 0; i < maps.Count; i++)
            {
                MapComponent_Robots comp = maps[i].GetComponent<MapComponent_Robots>();
                if (comp == null)
                {
                    continue;
                }
                List<X2_AIRobot> spawned = comp.Robots;
                for (int j = 0; j < spawned.Count; j++)
                {
                    X2_AIRobot robot = spawned[j];
                    if (robot.Spawned && robot.StationAvailable && Qualifies(robot, robot.Station) && Held(robot, now))
                    {
                        robots.Add(robot);
                        culprits.Add(new GlobalTargetInfo(robot));
                    }
                }
                List<X2_Building_AIRobotRechargeStation> stations = comp.Stations;
                for (int j = 0; j < stations.Count; j++)
                {
                    X2_Building_AIRobotRechargeStation station = stations[j];
                    X2_AIRobot docked = station.DockedRobot;
                    if (docked != null && station.Spawned && Qualifies(docked, station) && Held(docked, now))
                    {
                        robots.Add(docked);
                        culprits.Add(new GlobalTargetInfo(station));
                    }
                }
            }
            DropStale();
            return AlertReport.CulpritsAre(culprits);
        }

        public override string GetLabel()
        {
            return "RR_Alert_NeedsRepair".Translate(robots.Count);
        }

        public override TaggedString GetExplanation()
        {
            StringBuilder list = new StringBuilder();
            for (int i = 0; i < robots.Count; i++)
            {
                list.AppendLine("  - " + robots[i].LabelShortCap);
            }
            return "RR_Alert_NeedsRepairDesc".Translate(list.ToString().TrimEndNewlines());
        }

        /// <summary>Damage only a station repair fixes, a station that could take the request, nothing open, not shut down.</summary>
        private static bool Qualifies(X2_AIRobot robot, X2_Building_AIRobotRechargeStation station)
        {
            if (robot.Dead || robot.Faction != Faction.OfPlayer || robot.IsShutDown || station == null || station.Destroyed
                || station.ActiveRepair != null || robot.health?.hediffSet == null)
            {
                return false;
            }
            List<Hediff> hediffs = robot.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                Hediff hediff = hediffs[i];
                if (hediff is Hediff_MissingPart || (hediff is Hediff_Injury && hediff.IsPermanent()))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Marks the robot as seen in this pass and answers whether it has qualified for <see cref="HoldTicks"/>.</summary>
        private bool Held(X2_AIRobot robot, int now)
        {
            int id = robot.thingIDNumber;
            if (!seen.TryGetValue(id, out Seen entry))
            {
                entry.firstTick = now;
            }
            entry.pass = pass;
            seen[id] = entry;
            return now - entry.firstTick >= HoldTicks;
        }

        /// <summary>Forgets robots that did not qualify in this pass (their timer restarts when they qualify again).</summary>
        private void DropStale()
        {
            stale.Clear();
            foreach (KeyValuePair<int, Seen> pair in seen)
            {
                if (pair.Value.pass != pass)
                {
                    stale.Add(pair.Key);
                }
            }
            for (int i = 0; i < stale.Count; i++)
            {
                seen.Remove(stale[i]);
            }
        }
    }
}
