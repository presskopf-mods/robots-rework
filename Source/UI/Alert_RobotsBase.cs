// Robots Rework. Alerts.
using System.Collections.Generic;
using System.Text;
using RimWorld;
using Verse;

namespace AIRobot
{
    /// <summary>Base of the robot alerts: collects the spawned player robots of all maps that match, through the
    /// per-map robot registry (no map scan). Subclasses are discovered by the vanilla alert readout.</summary>
    public abstract class Alert_RobotsBase : Alert
    {
        private readonly List<Pawn> culprits = new List<Pawn>();

        /// <summary>Key of the label; {0} is the number of robots.</summary>
        protected abstract string LabelKey { get; }

        /// <summary>Key of the explanation; {0} is the list of robots.</summary>
        protected abstract string ExplanationKey { get; }

        protected abstract bool Matches(X2_AIRobot robot);

        public override AlertReport GetReport()
        {
            culprits.Clear();
            List<Map> maps = Find.Maps;
            for (int i = 0; i < maps.Count; i++)
            {
                MapComponent_Robots comp = maps[i].GetComponent<MapComponent_Robots>();
                if (comp == null)
                {
                    continue;
                }
                List<X2_AIRobot> robots = comp.Robots;
                for (int j = 0; j < robots.Count; j++)
                {
                    X2_AIRobot robot = robots[j];
                    if (robot.Spawned && !robot.Dead && robot.Faction == Faction.OfPlayer && Matches(robot))
                    {
                        culprits.Add(robot);
                    }
                }
            }
            return AlertReport.CulpritsAre(culprits);
        }

        public override string GetLabel()
        {
            return LabelKey.Translate(culprits.Count);
        }

        public override TaggedString GetExplanation()
        {
            StringBuilder list = new StringBuilder();
            for (int i = 0; i < culprits.Count; i++)
            {
                list.AppendLine("  - " + culprits[i].LabelShortCap);
            }
            return ExplanationKey.Translate(list.ToString().TrimEndNewlines());
        }
    }
}
