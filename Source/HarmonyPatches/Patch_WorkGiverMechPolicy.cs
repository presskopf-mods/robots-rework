// Robots Rework.
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using Verse;

namespace AIRobot
{
    /// <summary>
    /// Mech exclusion exceptions. JobGiver_Work.PawnCanUseWorkGiver refuses a mech every work giver whose def has
    /// canBeDoneByMechs = false (strip, fermenting barrels, deep drilling ...). The transpiler replaces exactly that one
    /// field read with RobotWorkGiverPolicy.CanBeDoneByMechs(pawn, def): the vanilla flag, or the robot's allowlist
    /// (RobotWorkGiverAllowlist). All other gates stay. The transpiler validates the code Harmony passes in, which other
    /// mods may have changed: the field read must occur exactly once, directly after the load of WorkGiver.def. Otherwise
    /// it returns the code unchanged, robots keep the pure vanilla mech gates, and the startup line says "fell back".
    /// </summary>
    public static class Patch_WorkGiverMechPolicy
    {
        private static readonly FieldInfo CanBeDoneByMechsField = AccessTools.Field(typeof(WorkGiverDef), nameof(WorkGiverDef.canBeDoneByMechs));

        private static readonly FieldInfo WorkGiverDefField = AccessTools.Field(typeof(WorkGiver), nameof(WorkGiver.def));

        private static readonly MethodInfo Replacement = AccessTools.Method(typeof(RobotWorkGiverPolicy), nameof(RobotWorkGiverPolicy.CanBeDoneByMechsAtCallSite));

        public static PatchResult TryApply(Harmony harmony)
        {
            MethodInfo original = AccessTools.DeclaredMethod(typeof(JobGiver_Work), "PawnCanUseWorkGiver", new[] { typeof(Pawn), typeof(WorkGiver) });
            if (original == null || original.ReturnType != typeof(bool) || original.IsStatic)
            {
                return PatchResult.Failed("JobGiver_Work.PawnCanUseWorkGiver(Pawn, WorkGiver) not found or changed");
            }
            if (CanBeDoneByMechsField == null || WorkGiverDefField == null || Replacement == null)
            {
                return PatchResult.Failed("WorkGiverDef.canBeDoneByMechs, WorkGiver.def or the replacement method is missing");
            }
            harmony.Patch(original, transpiler: new HarmonyMethod(typeof(Patch_WorkGiverMechPolicy), nameof(Transpiler)));
            return PatchResult.Applied;
        }

        /// <summary>Index of the single "ldfld WorkGiver.def; ldfld WorkGiverDef.canBeDoneByMechs" read, or -1.</summary>
        private static int FindRead(List<CodeInstruction> instructions)
        {
            int found = -1;
            for (int i = 0; i < instructions.Count; i++)
            {
                if (!instructions[i].LoadsField(CanBeDoneByMechsField))
                {
                    continue;
                }
                if (found >= 0 || i == 0 || !instructions[i - 1].LoadsField(WorkGiverDefField))
                {
                    return -1;
                }
                found = i;
            }
            return found;
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> list = new List<CodeInstruction>(instructions);
            int read = FindRead(list);
            if (read < 0)
            {
                RobotHarmony.ReportFallback("mech-exclusion", "JobGiver_Work.PawnCanUseWorkGiver does not read canBeDoneByMechs exactly once after WorkGiver.def; robots do no work that is closed to mechs");
                return list;
            }
            // Stack: [WorkGiverDef]. Add the pawn (argument 1) and call the policy (WorkGiverDef, Pawn). Labels and the start
            // of an exception block belong to the first new instruction, the end of a block to the last.
            CodeInstruction old = list[read];
            CodeInstruction loadPawn = new CodeInstruction(OpCodes.Ldarg_1) { labels = old.labels };
            CodeInstruction call = new CodeInstruction(OpCodes.Call, Replacement);
            foreach (ExceptionBlock block in old.blocks)
            {
                (block.blockType == ExceptionBlockType.EndExceptionBlock ? call : loadPawn).blocks.Add(block);
            }
            list[read] = loadPawn;
            list.Insert(read + 1, call);
            return list;
        }
    }
}
