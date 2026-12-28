// Robots Rework.
using HarmonyLib;
using RimWorld;
using Verse;

namespace AIRobot
{
    /// <summary>
    /// "Any non-mech" bills are for humans. Vanilla Bill.PawnAllowedToStartAnew excludes only overseen mechs
    /// (IsColonyMechPlayerControlled) from a nonMechsOnly bill; robots are mechs without an overseer, so they would take
    /// work meant for humans. The postfix turns a "yes" into "no" for robots on such bills (a bill restricted to one
    /// specific pawn is not affected: vanilla answers that before it looks at nonMechsOnly).
    /// </summary>
    public static class Patch_BillNonMechsOnly
    {
        public static PatchResult TryApply(Harmony harmony)
        {
            System.Reflection.MethodInfo original = AccessTools.DeclaredMethod(typeof(Bill), "PawnAllowedToStartAnew", new[] { typeof(Pawn) });
            if (original == null || original.ReturnType != typeof(bool) || !original.IsVirtual
                || AccessTools.PropertyGetter(typeof(Bill), "NonMechsOnly") == null)
            {
                return PatchResult.Failed("Bill.PawnAllowedToStartAnew(Pawn) or Bill.NonMechsOnly not found or changed");
            }
            harmony.Patch(original, postfix: new HarmonyMethod(typeof(Patch_BillNonMechsOnly), nameof(Postfix)));
            return PatchResult.Applied;
        }

        private static void Postfix(Bill __instance, Pawn p, ref bool __result)
        {
            if (__result && p is X2_AIRobot && __instance.PawnRestriction == null && __instance.NonMechsOnly)
            {
                __result = false;
            }
        }
    }
}
