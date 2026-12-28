// Robots Rework.
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace AIRobot
{
    /// <summary>
    /// Defensive Positions (UnlimitedHugs, workshop 761219125): no gizmo on robots. The mod postfixes
    /// <c>Pawn_DraftController.GetGizmos</c> through <c>DefensivePositions.DraftController_GetGizmos_Patch.
    /// InsertDefensivePositionGizmo(Pawn_DraftController __instance, ref IEnumerable&lt;Gizmo&gt; __result)</c>; robots have a
    /// drafter (colony mechs) but no draft toggle, so the button was added to every robot (and a saved per-pawn handler
    /// created), although the drafting jobs fail for pawns without an overseer. The patch is a prefix on that static
    /// postfix method, so it does not depend on Harmony ordering: it returns false for robots and the method does
    /// nothing. The postfix's parameters are literally named __instance/__result, which Harmony would bind to the
    /// (null) instance and the result of OUR patched method, so the controller is bound by position (__0).
    /// Inert without the mod: the type is not found and nothing is patched.
    /// </summary>
    public static class Patch_DefensivePositions
    {
        public static PatchResult TryApply(Harmony harmony)
        {
            Type type = AccessTools.TypeByName("DefensivePositions.DraftController_GetGizmos_Patch");
            if (type == null)
            {
                return PatchResult.Absent("Defensive Positions");
            }
            MethodInfo original = AccessTools.DeclaredMethod(type, "InsertDefensivePositionGizmo",
                new[] { typeof(Pawn_DraftController), typeof(IEnumerable<Gizmo>).MakeByRefType() });
            if (original == null || !original.IsStatic || original.ReturnType != typeof(void))
            {
                return PatchResult.Failed("DefensivePositions.DraftController_GetGizmos_Patch.InsertDefensivePositionGizmo(Pawn_DraftController, ref IEnumerable<Gizmo>) not found or changed");
            }
            harmony.Patch(original, prefix: new HarmonyMethod(typeof(Patch_DefensivePositions), nameof(Prefix)));
            return PatchResult.Applied;
        }

        private static bool Prefix(Pawn_DraftController __0)
        {
            return !(__0.pawn is X2_AIRobot);
        }
    }
}
