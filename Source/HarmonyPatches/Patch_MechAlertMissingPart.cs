// Robots Rework.
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace AIRobot
{
    /// <summary>
    /// Keeps robots out of the vanilla "mech missing body part" alert: its text is about mechanitors and
    /// robots have their own <see cref="Alert_RobotNeedsRepair"/>. <c>Alert_MechMissingBodyPart.HasMissingBodyPart(Pawn)</c>
    /// is a private instance method that only <c>GetTargets</c> calls; the postfix turns a "true" into "false" for robots.
    /// </summary>
    public static class Patch_MechAlertMissingPart
    {
        public static PatchResult TryApply(Harmony harmony)
        {
            MethodInfo original = AccessTools.DeclaredMethod(typeof(Alert_MechMissingBodyPart), "HasMissingBodyPart", new[] { typeof(Pawn) });
            if (original == null || original.IsStatic || original.ReturnType != typeof(bool))
            {
                return PatchResult.Failed("Alert_MechMissingBodyPart.HasMissingBodyPart(Pawn) not found or changed");
            }
            harmony.Patch(original, postfix: new HarmonyMethod(typeof(Patch_MechAlertMissingPart), nameof(Postfix)));
            return PatchResult.Applied;
        }

        private static void Postfix(Pawn pawn, ref bool __result)
        {
            if (__result && pawn is X2_AIRobot)
            {
                __result = false;
            }
        }
    }
}
