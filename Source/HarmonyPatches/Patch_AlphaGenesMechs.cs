// Robots Rework.
using System;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace AIRobot
{
    /// <summary>
    /// Alpha Genes (sarg.alphagenes, workshop 2891845502): its two mechanitor abilities must not target own robots.
    /// Both are comps whose <c>Valid(LocalTargetInfo, bool)</c> accepts any mechanoid, and
    /// <c>CanApplyOn</c> calls <c>Valid</c>, so a false answer also blocks the targeting reticle:
    /// <list type="bullet">
    /// <item><c>AlphaGenes.CompMechConversion</c> (AG_MechConversion) makes the caster the robot's overseer and adds
    /// the hediff AG_ScrambledIFF, after which the robot turns into a hostile mechanoid after a day.</item>
    /// <item><c>AlphaGenes.CompBandwidthLoop</c> (AG_BandwidthLoop) explodes and kills a mech of the caster; a robot is a
    /// colony mech, so it was a valid victim.</item>
    /// </list>
    /// Both postfixes only turn true into false for an own robot. Separate TryApply names, one per comp; inert without
    /// the mod (type not found).
    /// </summary>
    public static class Patch_AlphaGenesMechs
    {
        public static PatchResult TryApplyConversion(Harmony harmony)
        {
            return Apply(harmony, "AlphaGenes.CompMechConversion");
        }

        public static PatchResult TryApplyBandwidthLoop(Harmony harmony)
        {
            return Apply(harmony, "AlphaGenes.CompBandwidthLoop");
        }

        private static PatchResult Apply(Harmony harmony, string typeName)
        {
            Type type = AccessTools.TypeByName(typeName);
            if (type == null)
            {
                return PatchResult.Absent("Alpha Genes");
            }
            MethodInfo original = AccessTools.DeclaredMethod(type, "Valid", new[] { typeof(LocalTargetInfo), typeof(bool) });
            if (original == null || original.ReturnType != typeof(bool) || original.IsStatic)
            {
                return PatchResult.Failed(typeName + ".Valid(LocalTargetInfo, bool) not found or changed");
            }
            harmony.Patch(original, postfix: new HarmonyMethod(typeof(Patch_AlphaGenesMechs), nameof(Postfix)));
            return PatchResult.Applied;
        }

        private static void Postfix(LocalTargetInfo target, ref bool __result)
        {
            if (__result && target.Thing is X2_AIRobot robot && robot.Faction == Faction.OfPlayer)
            {
                __result = false;
            }
        }
    }
}
