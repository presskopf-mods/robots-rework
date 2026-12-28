// Robots Rework.
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace AIRobot
{
    /// <summary>
    /// Gravship flights and docked robots. Gravship.CopyAreas copies the ordinary allowed-area assignments only for
    /// Gravship.Pawns (spawned pawns on the ship), the Home area also for pawns held by things on the ship. A robot
    /// docked in a recharge station that travels (installed or packed) is held, not spawned, so it would lose its allowed area on landing.
    /// The postfix adds such robots to the matching movable allowed areas (matched by area id) and detaches them from the
    /// old map's entry like vanilla does for the others.
    /// </summary>
    public static class Patch_GravshipAreas
    {
        private static FieldInfo moveableAreaId;

        public static PatchResult TryApply(Harmony harmony)
        {
            MethodInfo original = AccessTools.DeclaredMethod(typeof(Gravship), "CopyAreas", new[] { typeof(Map), typeof(IntVec3), typeof(HashSet<IntVec3>) });
            moveableAreaId = AccessTools.Field(typeof(MoveableArea), "id");
            if (original == null || moveableAreaId == null || moveableAreaId.FieldType != typeof(int)
                || AccessTools.Field(typeof(Gravship), "areas") == null)
            {
                return PatchResult.Failed("Gravship.CopyAreas(Map, IntVec3, HashSet<IntVec3>) or MoveableArea.id not found or changed");
            }
            harmony.Patch(original, postfix: new HarmonyMethod(typeof(Patch_GravshipAreas), nameof(Postfix)));
            return PatchResult.Applied;
        }

        private static void Postfix(Gravship __instance, Map oldMap)
        {
            if (__instance?.areas?.allowedAreas == null || __instance.areas.allowedAreas.Count == 0)
            {
                return;
            }
            foreach (Thing thing in __instance.Things)
            {
                if (thing.GetInnerIfMinified() is not X2_Building_AIRobotRechargeStation station)
                {
                    continue;
                }
                X2_AIRobot robot = station.DockedRobot;
                Area_Allowed area = robot?.playerSettings?.AreaRestrictionInPawnCurrentMap as Area_Allowed;
                if (area == null)
                {
                    continue;
                }
                List<MoveableArea_Allowed> moveables = __instance.areas.allowedAreas;
                for (int i = 0; i < moveables.Count; i++)
                {
                    if ((int)moveableAreaId.GetValue(moveables[i]) == area.ID)
                    {
                        if (!moveables[i].assignedPawns.Contains(robot))
                        {
                            moveables[i].assignedPawns.Add(robot);
                            robot.playerSettings.Notify_MapRemoved(oldMap);
                        }
                        break;
                    }
                }
            }
        }
    }
}
