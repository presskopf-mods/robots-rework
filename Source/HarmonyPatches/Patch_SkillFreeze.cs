// Robots Rework.
using HarmonyLib;
using RimWorld;
using Verse;

namespace AIRobot
{
    /// <summary>
    /// Robot skills are fixed by their def (robotSkills / mechFixedSkillLevel). Vanilla SkillRecord.Learn both trains
    /// and (with negative experience, from SkillRecord.Interval) decays a skill, so one prefix freezes both for
    /// robots: stats, recipe requirements and product quality stay consistent with the fixed level. Pure type check on
    /// the owning pawn; every other pawn runs the original untouched.
    /// </summary>
    public static class Patch_SkillFreeze
    {
        public static PatchResult TryApply(Harmony harmony)
        {
            System.Reflection.MethodInfo original = AccessTools.DeclaredMethod(typeof(SkillRecord), "Learn", new[] { typeof(float), typeof(bool), typeof(bool) });
            if (original == null || AccessTools.Field(typeof(SkillRecord), "pawn") == null || AccessTools.Field(typeof(SkillRecord), "pawn").FieldType != typeof(Pawn))
            {
                return PatchResult.Failed("SkillRecord.Learn(float, bool, bool) or SkillRecord.pawn not found or changed");
            }
            harmony.Patch(original, prefix: new HarmonyMethod(typeof(Patch_SkillFreeze), nameof(Prefix)));
            return PatchResult.Applied;
        }

        private static bool Prefix(Pawn ___pawn)
        {
            return !(___pawn is X2_AIRobot);
        }
    }
}
