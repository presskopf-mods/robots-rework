// Robots Rework.
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace AIRobot
{
    /// <summary>
    /// Lists the player's robots in the vanilla Mechs tab. Vanilla shows only mechs
    /// with an overseer subject, which robots do not have. The postfix on the <c>MainTabWindow_Mechs.Pawns</c> getter
    /// appends the robots of the current map (spawned and docked, the same collection as the Robots tab). Only applied
    /// when <see cref="Patch_MechsTabColumns"/> made the Energy and area columns safe; the postfix checks the flag again.
    /// The getter runs when the table recaches (a refresh, not a frame), so building a list there is fine.
    /// </summary>
    public static class Patch_MechsTabRobots
    {
        public static PatchResult TryApply(Harmony harmony)
        {
            if (!Patch_MechsTabColumns.MandatoryApplied)
            {
                return PatchResult.Failed("the Mechs tab column guards were not applied (Energy and area cells would break on robot rows)");
            }
            MethodInfo getter = AccessTools.DeclaredPropertyGetter(typeof(MainTabWindow_Mechs), "Pawns");
            if (getter == null || getter.IsStatic || getter.ReturnType != typeof(IEnumerable<Pawn>))
            {
                return PatchResult.Failed("MainTabWindow_Mechs.Pawns getter not found or changed");
            }
            harmony.Patch(getter, postfix: new HarmonyMethod(typeof(Patch_MechsTabRobots), nameof(Postfix)));
            return PatchResult.Applied;
        }

        private static void Postfix(ref IEnumerable<Pawn> __result)
        {
            if (!Patch_MechsTabColumns.MandatoryApplied || Find.CurrentMap == null)
            {
                return;
            }
            List<Pawn> robots = new List<Pawn>();
            RobotTabUtility.CollectRobots(Find.CurrentMap, robots);
            if (robots.Count == 0)
            {
                return;
            }
            List<Pawn> all = new List<Pawn>();
            if (__result != null)
            {
                foreach (Pawn pawn in __result)
                {
                    all.Add(pawn);
                }
            }
            for (int i = 0; i < robots.Count; i++)
            {
                if (!all.Contains(robots[i]))
                {
                    all.Add(robots[i]);
                }
            }
            __result = all;
        }
    }
}
