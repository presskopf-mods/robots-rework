// Robots Rework. Replaces the doctor patch of Misc. Robots++, which always answered "yes, there is a doctor".
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace AIRobot
{
    /// <summary>Count reachable robot doctors and, for android patients, available crafters.</summary>
    public static class Patch_AnyAvailableDoctorFor
    {
        private static bool patched;

        private static Func<Pawn, bool> isAndroid;

        public static PatchResult TryApply(Harmony harmony)
        {
            MethodInfo original = AccessTools.DeclaredMethod(typeof(WorkGiver_PatientGoToBedTreatment), "AnyAvailableDoctorFor", new[] { typeof(Pawn) });
            if (original == null || original.ReturnType != typeof(bool) || !original.IsStatic)
            {
                return PatchResult.Failed("WorkGiver_PatientGoToBedTreatment.AnyAvailableDoctorFor(Pawn) not found or changed");
            }
            harmony.Patch(original, postfix: new HarmonyMethod(typeof(Patch_AnyAvailableDoctorFor), nameof(Postfix)));
            patched = true;
            return PatchResult.Applied;
        }

        /// <summary>The android part of the postfix: VREAndroids.Utils.IsAndroid(Pawn) (the one-parameter overload) as a
        /// delegate. Found by type, so it works for any fork that keeps it.</summary>
        public static PatchResult TryBindAndroids(Harmony harmony)
        {
            Type utils = AccessTools.TypeByName("VREAndroids.Utils");
            if (utils == null)
            {
                return PatchResult.Absent("VRE Android");
            }
            if (!patched)
            {
                return PatchResult.Failed("needs the patch 'doctor'");
            }
            MethodInfo method = AccessTools.DeclaredMethod(utils, "IsAndroid", new[] { typeof(Pawn) });
            if (method == null || !method.IsStatic || method.ReturnType != typeof(bool))
            {
                return PatchResult.Failed("VREAndroids.Utils.IsAndroid(Pawn) not found or changed; robots are not counted as android repairers");
            }
            isAndroid = (Func<Pawn, bool>)Delegate.CreateDelegate(typeof(Func<Pawn, bool>), method);
            return PatchResult.Applied;
        }

        private static void Postfix(Pawn pawn, ref bool __result, bool __runOriginal)
        {
            if (__result || pawn == null)
            {
                return;
            }
            bool androidRepair = false;
            if (!__runOriginal)
            {
                // Another prefix answered. Only VREA's android case is extended; everything else is left alone.
                if (isAndroid == null || !isAndroid(pawn))
                {
                    return;
                }
                androidRepair = true;
            }
            Map map = pawn.MapHeld;
            if (map == null)
            {
                return;
            }
            List<X2_AIRobot> robots = map.GetComponent<MapComponent_Robots>()?.Robots;
            if (robots == null || robots.Count == 0)
            {
                return;
            }
            for (int i = 0; i < robots.Count; i++)
            {
                X2_AIRobot robot = robots[i];
                if (robot == pawn)
                {
                    continue;
                }
                if (CanHelp(robot, pawn, androidRepair))
                {
                    __result = true;
                    return;
                }
            }
        }

        private static bool CanHelp(X2_AIRobot robot, Pawn patient, bool androidRepair)
        {
            bool available = androidRepair
                ? RobotShelter.IsFitForWork(robot, WorkTypeDefOf.Crafting) && !RobotShelter.ShouldShelter(robot)
                : RobotShelter.CanDoMedicalWork(robot);
            return available && robot.CanReach(patient, PathEndMode.Touch, Danger.Deadly);
        }
    }
}
