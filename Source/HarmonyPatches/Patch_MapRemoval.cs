// Robots Rework.
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace AIRobot
{
    /// <summary>
    /// Temporary maps and robots. MapPawns.AnyPawnBlockingMapRemoval counts colonists and overseen mechs, not robots
    /// (mechs without an overseer), so a site could be closed while robots are still on it (or docked in a station on
    /// it). The postfix turns "nothing blocks" into "blocks" when a living player robot is spawned on the map or docked
    /// in a station on it, installed or packed. Cheap: a few list reads on the map's robot registry.
    /// </summary>
    public static class Patch_MapRemoval
    {
        public static PatchResult TryApply(Harmony harmony)
        {
            System.Reflection.MethodInfo getter = AccessTools.PropertyGetter(typeof(MapPawns), "AnyPawnBlockingMapRemoval");
            System.Reflection.FieldInfo mapField = AccessTools.Field(typeof(MapPawns), "map");
            if (getter == null || getter.ReturnType != typeof(bool) || mapField == null || mapField.FieldType != typeof(Map))
            {
                return PatchResult.Failed("MapPawns.AnyPawnBlockingMapRemoval or MapPawns.map not found or changed");
            }
            harmony.Patch(getter, postfix: new HarmonyMethod(typeof(Patch_MapRemoval), nameof(Postfix)));
            return PatchResult.Applied;
        }

        private static void Postfix(ref bool __result, Map ___map)
        {
            if (__result || ___map == null)
            {
                return;
            }
            MapComponent_Robots comp = ___map.GetComponent<MapComponent_Robots>();
            if (comp == null)
            {
                return;
            }
            List<X2_AIRobot> robots = comp.Robots;
            for (int i = 0; i < robots.Count; i++)
            {
                if (IsLivingPlayerRobot(robots[i]))
                {
                    __result = true;
                    return;
                }
            }
            List<X2_Building_AIRobotRechargeStation> stations = comp.Stations;
            for (int i = 0; i < stations.Count; i++)
            {
                if (IsLivingPlayerRobot(stations[i].DockedRobot))
                {
                    __result = true;
                    return;
                }
            }
            List<Thing> packed = ___map.listerThings.ThingsOfDef(AIRobotDefOf.AIRobot_MinifiedRechargeStation);
            for (int i = 0; i < packed.Count; i++)
            {
                if (IsLivingPlayerRobot((packed[i].GetInnerIfMinified() as X2_Building_AIRobotRechargeStation)?.DockedRobot))
                {
                    __result = true;
                    return;
                }
            }
        }

        private static bool IsLivingPlayerRobot(X2_AIRobot robot)
        {
            return robot != null && !robot.Dead && !robot.Destroyed && robot.Faction == Faction.OfPlayer;
        }
    }
}
