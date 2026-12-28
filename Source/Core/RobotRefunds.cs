// Robots Rework. Derived from Misc. Robots (Haplo), CC BY-SA 4.0; see CREDITS.md.
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace AIRobot
{
    /// <summary>Resources left behind when a robot is destroyed (rules of Misc. Robots: 40 % of the station's
    /// repair cost, else 20 % of the station's build cost, else 30 % of the robot's cost list).</summary>
    public static class RobotRefunds
    {
        public const float FromRepairCosts = 0.4f;

        public const float FromStationCosts = 0.2f;

        public const float FromRobotCosts = 0.3f;

        public static void SpawnRefunds(X2_ThingDef_AIRobot_Building_RechargeStation stationDef, ThingDef robotDef, Map map, IntVec3 cell)
        {
            if (map == null || !cell.IsValid || !cell.InBounds(map))
            {
                return;
            }
            List<ThingDefCountClass> source;
            float factor;
            if (stationDef?.robotRepairCosts != null && stationDef.robotRepairCosts.Count > 0)
            {
                source = stationDef.robotRepairCosts;
                factor = FromRepairCosts;
            }
            else if (stationDef?.costList != null && stationDef.costList.Count > 0)
            {
                source = stationDef.costList;
                factor = FromStationCosts;
            }
            else
            {
                source = robotDef?.costList;
                factor = FromRobotCosts;
            }
            if (source == null)
            {
                return;
            }
            for (int i = 0; i < source.Count; i++)
            {
                ThingDefCountClass entry = source[i];
                if (entry?.thingDef == null)
                {
                    continue;
                }
                int count = Mathf.FloorToInt(entry.count * factor);
                if (count >= 1)
                {
                    SpawnStack(entry.thingDef, count, map, cell);
                }
            }
        }

        /// <summary>Places <paramref name="count"/> of <paramref name="def"/> near <paramref name="cell"/>, split
        /// into stacks the def allows.</summary>
        public static void SpawnStack(ThingDef def, int count, Map map, IntVec3 cell)
        {
            if (def == null || count <= 0 || map == null)
            {
                return;
            }
            while (count > 0)
            {
                ThingDef stuff = def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null;
                Thing thing = ThingMaker.MakeThing(def, stuff);
                int stack = Mathf.Min(count, Mathf.Max(1, def.stackLimit));
                thing.stackCount = stack;
                count -= stack;
                GenPlace.TryPlaceThing(thing, cell, map, ThingPlaceMode.Near);
            }
        }
    }
}
