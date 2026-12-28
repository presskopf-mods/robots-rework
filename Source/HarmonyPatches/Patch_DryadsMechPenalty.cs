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
    /// Dryads &amp; Gauranlen Trees Reworked (RedMattis.Dryads, workshop 3334448055): robots do not lower the tree's
    /// harmony. <c>Dryad.CompNewTreeConnection.GetGauLevel()</c> (private instance)
    /// subtracts, per player-faction mechanoid on the map, ceil(body size) from the total harmony:
    /// <c>mapPawns.AllPawns.Where(p =&gt; p.Faction == Faction.OfPlayer &amp;&amp; p.RaceProps.IsMechanoid).Sum(...)</c>.
    /// With a dozen robots that is a large penalty. The prefix sits on the compiler-generated <c>bool(Pawn)</c> lambda of
    /// the Where and answers false for robots, which also removes them from the Sum (same filtered sequence); other
    /// mechanoids stay counted. The lambda's name (<c>&lt;GetGauLevel&gt;b__38_4</c>) changes with every rebuild of the mod,
    /// so it is found structurally: the candidates are the methods that GetGauLevel's IL loads with <c>ldftn</c>, with
    /// the signature <c>bool (Pawn)</c> and an IL body that calls <c>RaceProperties.get_IsMechanoid</c>; exactly one must
    /// match, otherwise nothing is patched and a problem is logged once. The prefix is allocation-free (it runs for
    /// every pawn of the map on each GetGauLevel call) and binds the pawn by position (__0), not by the lambda's
    /// parameter name. Inert without the mod.
    /// </summary>
    public static class Patch_DryadsMechPenalty
    {
        public static PatchResult TryApply(Harmony harmony)
        {
            Type outer = AccessTools.TypeByName("Dryad.CompNewTreeConnection");
            if (outer == null)
            {
                return PatchResult.Absent("Dryads & Gauranlen Trees Reworked");
            }
            MethodInfo gauLevel = AccessTools.DeclaredMethod(outer, "GetGauLevel", Type.EmptyTypes);
            if (gauLevel == null || gauLevel.IsStatic)
            {
                return PatchResult.Failed("Dryad.CompNewTreeConnection.GetGauLevel() not found or changed");
            }
            MethodInfo isMechanoid = AccessTools.PropertyGetter(typeof(RaceProperties), nameof(RaceProperties.IsMechanoid));
            if (isMechanoid == null)
            {
                return PatchResult.Failed("RaceProperties.IsMechanoid not found");
            }
            MethodInfo lambda = null;
            int matches = 0;
            List<CodeInstruction> instructions = PatchProcessor.GetOriginalInstructions(gauLevel);
            HashSet<MethodBase> seen = new HashSet<MethodBase>();
            for (int i = 0; i < instructions.Count; i++)
            {
                if (instructions[i].opcode != OpCodes.Ldftn || !(instructions[i].operand is MethodInfo candidate) || !seen.Add(candidate))
                {
                    continue;
                }
                if (IsMechanoidPredicate(candidate, isMechanoid))
                {
                    lambda = candidate;
                    matches++;
                }
            }
            if (matches != 1)
            {
                return PatchResult.Failed("GetGauLevel references " + matches + " bool(Pawn) lambdas that call RaceProperties.IsMechanoid, expected exactly one");
            }
            harmony.Patch(lambda, prefix: new HarmonyMethod(typeof(Patch_DryadsMechPenalty), nameof(Prefix)));
            return PatchResult.Applied;
        }

        private static bool IsMechanoidPredicate(MethodInfo method, MethodInfo isMechanoid)
        {
            ParameterInfo[] parameters = method.GetParameters();
            if (method.ReturnType != typeof(bool) || parameters.Length != 1 || parameters[0].ParameterType != typeof(Pawn))
            {
                return false;
            }
            List<CodeInstruction> body = PatchProcessor.GetOriginalInstructions(method);
            for (int i = 0; i < body.Count; i++)
            {
                if (body[i].Calls(isMechanoid))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool Prefix(Pawn __0, ref bool __result)
        {
            if (__0 is X2_AIRobot)
            {
                __result = false;
                return false;
            }
            return true;
        }
    }
}
