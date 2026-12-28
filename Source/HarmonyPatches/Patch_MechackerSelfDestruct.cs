// Robots Rework.
using System;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace AIRobot
{
    /// <summary>
    /// Vanilla Ideology Expanded - Memes and Structures (VanillaExpanded.VMemesE, workshop 2636329500): the Mechacker
    /// ability VME_EnableSelfDestruct must not blow up own robots. Its comp
    /// <c>VanillaMemesExpanded.CompAbilityEnableSelfDestruct.Apply(LocalTargetInfo, LocalTargetInfo)</c> (public override)
    /// kills any mechanoid target with a 5.9 cell explosion and has no faction or colony check. The prefix skips Apply
    /// for an own robot and says why (key RR_MechackerRobotRefused). The comp does not override Valid, and a postfix on
    /// the shared base-class Valid would run for every ability, so the targeting reticle still accepts the robot; the
    /// cast then resolves without effect. Inert without the mod (type not found).
    /// </summary>
    public static class Patch_MechackerSelfDestruct
    {
        public static PatchResult TryApply(Harmony harmony)
        {
            Type type = AccessTools.TypeByName("VanillaMemesExpanded.CompAbilityEnableSelfDestruct");
            if (type == null)
            {
                return PatchResult.Absent("Vanilla Ideology Expanded - Memes");
            }
            MethodInfo original = AccessTools.DeclaredMethod(type, "Apply", new[] { typeof(LocalTargetInfo), typeof(LocalTargetInfo) });
            if (original == null || original.ReturnType != typeof(void) || original.IsStatic)
            {
                return PatchResult.Failed("VanillaMemesExpanded.CompAbilityEnableSelfDestruct.Apply(LocalTargetInfo, LocalTargetInfo) not found or changed");
            }
            harmony.Patch(original, prefix: new HarmonyMethod(typeof(Patch_MechackerSelfDestruct), nameof(Prefix)));
            return PatchResult.Applied;
        }

        private static bool Prefix(LocalTargetInfo target)
        {
            if (target.Thing is X2_AIRobot robot && robot.Faction == Faction.OfPlayer)
            {
                Messages.Message("RR_MechackerRobotRefused".Translate(robot.LabelShort), robot, MessageTypeDefOf.RejectInput, historical: false);
                return false;
            }
            return true;
        }
    }
}
