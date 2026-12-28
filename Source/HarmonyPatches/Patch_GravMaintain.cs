// Robots Rework.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using Verse;

namespace AIRobot
{
    /// <summary>
    /// Vanilla Gravship Expanded (vanillaexpanded.gravship, workshop 3609835606): Builder and Omni robots maintain grav
    /// components. <c>WorkGiver_MaintainGrav.HasJobOnThing(Pawn, Thing, bool)</c> refuses every colony
    /// mech except the mod's own astronaut: <c>if (pawn.IsColonyMech &amp;&amp; pawn.def != VGE_Astronaut) return false</c>.
    /// Later gates (faction, forbidden, reservation, deconstruct, burning, thresholds, CanMaintain) have no mech check,
    /// and the job driver is robot-safe (null-guarded skills), so only this one gate has to be lifted. A transpiler
    /// replaces the single <c>Pawn.get_IsColonyMech</c> call by <see cref="ColonyMechBlocks"/>, which is the same
    /// answer except for robots that can do Construction (Builder, Omni); a prefix or postfix would have to repeat all
    /// the later gates.
    /// The original IL is validated before anything is patched (the mod's 1.6 build runs on 1.7): exactly one call to
    /// the getter and exactly one load of the field <c>VGEDefOf.VGE_Astronaut</c> as the sanity anchor; otherwise
    /// nothing is patched and TryApply reports the problem. The transpiler validates the instruction list Harmony passes
    /// in again (another mod's transpiler may have changed it) and returns it unchanged on a mismatch, which is
    /// reported as a fallback. Labels and blocks stay with the replaced instruction.
    /// Automatic work and forced work (the Rework float menu) both go through HasJobOnThing. Inert without the mod.
    /// </summary>
    public static class Patch_GravMaintain
    {
        private static readonly MethodInfo IsColonyMechGetter = AccessTools.PropertyGetter(typeof(Pawn), nameof(Pawn.IsColonyMech));

        private static readonly MethodInfo Replacement = AccessTools.Method(typeof(Patch_GravMaintain), nameof(ColonyMechBlocks));

        public static PatchResult TryApply(Harmony harmony)
        {
            Type giver = AccessTools.TypeByName("VanillaGravshipExpanded.WorkGiver_MaintainGrav");
            if (giver == null)
            {
                return PatchResult.Absent("Vanilla Gravship Expanded");
            }
            MethodInfo original = AccessTools.DeclaredMethod(giver, "HasJobOnThing", new[] { typeof(Pawn), typeof(Thing), typeof(bool) });
            if (original == null || original.ReturnType != typeof(bool) || original.IsStatic)
            {
                return PatchResult.Failed("VanillaGravshipExpanded.WorkGiver_MaintainGrav.HasJobOnThing(Pawn, Thing, bool) not found or changed");
            }
            if (IsColonyMechGetter == null || Replacement == null)
            {
                return PatchResult.Failed("Pawn.IsColonyMech or the replacement method is missing");
            }
            List<CodeInstruction> instructions = PatchProcessor.GetOriginalInstructions(original);
            string problem = Validate(instructions);
            if (problem != null)
            {
                return PatchResult.Failed("WorkGiver_MaintainGrav.HasJobOnThing: " + problem);
            }
            harmony.Patch(original, transpiler: new HarmonyMethod(typeof(Patch_GravMaintain), nameof(Transpiler)));
            return PatchResult.Applied;
        }

        /// <summary>Null when the list holds exactly one IsColonyMech call and exactly one VGE_Astronaut field load.</summary>
        private static string Validate(List<CodeInstruction> instructions)
        {
            int calls = 0;
            int anchors = 0;
            for (int i = 0; i < instructions.Count; i++)
            {
                CodeInstruction instruction = instructions[i];
                if (instruction.Calls(IsColonyMechGetter))
                {
                    calls++;
                }
                else if ((instruction.opcode == OpCodes.Ldsfld || instruction.opcode == OpCodes.Ldsflda)
                    && instruction.operand is FieldInfo field && field.Name == "VGE_Astronaut")
                {
                    anchors++;
                }
            }
            if (calls != 1)
            {
                return "expected exactly one call of Pawn.IsColonyMech, found " + calls;
            }
            if (anchors != 1)
            {
                return "expected exactly one load of VGEDefOf.VGE_Astronaut, found " + anchors;
            }
            return null;
        }

        /// <summary>Works on the list Harmony passes in (other transpilers may have run first): the
        /// same validation as the pre-check; on a mismatch the list is returned unchanged and reported as a fallback.</summary>
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> list = new List<CodeInstruction>(instructions);
            string problem = Validate(list);
            if (problem != null)
            {
                RobotHarmony.ReportFallback("grav-maintain", "another mod changed WorkGiver_MaintainGrav.HasJobOnThing: " + problem);
                return list;
            }
            for (int i = 0; i < list.Count; i++)
            {
                CodeInstruction instruction = list[i];
                if (instruction.Calls(IsColonyMechGetter))
                {
                    // Same stack shape (Pawn -> bool); keep labels and exception blocks of the replaced instruction.
                    list[i] = new CodeInstruction(OpCodes.Call, Replacement) { labels = instruction.labels, blocks = instruction.blocks };
                }
            }
            return list;
        }

        /// <summary>The vanilla answer (<c>pawn.IsColonyMech</c>), except false for a robot that can do Construction.</summary>
        public static bool ColonyMechBlocks(Pawn pawn)
        {
            return pawn.IsColonyMech && !(pawn is X2_AIRobot && !pawn.WorkTypeIsDisabled(WorkTypeDefOf.Construction));
        }
    }
}
