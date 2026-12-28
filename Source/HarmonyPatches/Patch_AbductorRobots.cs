// Robots Rework.
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace AIRobot
{
    /// <summary>
    /// Anomaly obelisk abductor and robots. CompObelisk_Abductor.OnActivityActivated takes a share of
    /// the "other" targets from <c>IsValidOther(Pawn)</c> (decompile 1.7 lines 98 and 118): animals and colony mechs.
    /// Robots are colony mechs (Biotech, player faction), so they would be teleported into the labyrinth with the
    /// colonists. The postfix turns true into false for robots only, so every other path is unchanged. The private
    /// static method is a short body, so a JIT inlining of the call site is possible in theory; the guarded
    /// TryApply checks the shape (private static bool, one Pawn parameter).
    /// </summary>
    public static class Patch_AbductorRobots
    {
        public static PatchResult TryApply(Harmony harmony)
        {
            if (!ModsConfig.AnomalyActive)
            {
                return PatchResult.Absent("Anomaly");
            }
            MethodInfo original = AccessTools.DeclaredMethod(typeof(CompObelisk_Abductor), "IsValidOther", new[] { typeof(Pawn) });
            if (original == null || original.ReturnType != typeof(bool) || !original.IsStatic)
            {
                return PatchResult.Failed("CompObelisk_Abductor.IsValidOther(Pawn) not found or changed");
            }
            harmony.Patch(original, postfix: new HarmonyMethod(typeof(Patch_AbductorRobots), nameof(Postfix)));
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
