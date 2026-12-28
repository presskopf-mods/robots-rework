// Robots Rework.
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace AIRobot
{
    /// <summary>
    /// Building style of robot-built buildings. Frame.CompleteConstruction copies the blueprint's
    /// non-precept style to the finished building only when Frame.GetIdeoForStyle(worker) is not null: the worker's own
    /// ideo, or the overseer's for a colony mech. Robots have neither, so a styled blueprint came out unstyled. The
    /// postfix answers the player's primary ideo for an own robot when vanilla answered null (the result is only
    /// null-tested). Building style only: the robot itself stays ideology-neutral. Crafted items
    /// already get the primary ideo's style through the bill's global style, so nothing else is patched.
    /// </summary>
    public static class Patch_FrameStyle
    {
        public static PatchResult TryApply(Harmony harmony)
        {
            if (!ModsConfig.IdeologyActive)
            {
                return PatchResult.Absent("Ideology");
            }
            MethodInfo original = AccessTools.DeclaredMethod(typeof(Frame), "GetIdeoForStyle", new[] { typeof(Pawn) });
            if (original == null || original.ReturnType != typeof(Ideo) || original.IsStatic)
            {
                return PatchResult.Failed("Frame.GetIdeoForStyle(Pawn) not found or changed");
            }
            harmony.Patch(original, postfix: new HarmonyMethod(typeof(Patch_FrameStyle), nameof(Postfix)));
            return PatchResult.Applied;
        }

        private static void Postfix(Pawn worker, ref Ideo __result)
        {
            if (__result != null || !(worker is X2_AIRobot) || worker.Faction != Faction.OfPlayer)
            {
                return;
            }
            Ideo primary = Faction.OfPlayer.ideos?.PrimaryIdeo;
            if (primary != null)
            {
                __result = primary;
            }
        }
    }
}
