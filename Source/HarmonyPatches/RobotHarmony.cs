// Robots Rework.
using System;
using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using Verse;

namespace AIRobot
{
    /// <summary>
    /// Applies the mod's Harmony patches and startup integrations. Vanilla data hooks come first; these are the few
    /// places XML cannot reach. Every patch is guarded: its target is resolved by name, the signature is verified, and
    /// the patch is applied inside try/catch, so a failure (a vanilla update, another mod) disables only that patch and
    /// is logged once. Most patched methods return at once for anything that is not a robot; where one also changes what
    /// happens to other pawns (patients of robot doctors, caravans), its own summary says so. One log line at the end says
    /// what each of them really did (<see cref="PatchState"/>).
    /// </summary>
    [StaticConstructorOnStartup]
    public static class RobotHarmony
    {
        public const string HarmonyId = "senorpresskopf.robots";

        private static readonly HashSet<string> logged = new HashSet<string>();

        private static readonly List<KeyValuePair<string, PatchResult>> results = new List<KeyValuePair<string, PatchResult>>();

        /// <summary>Transpilers that returned the code unchanged, by patch name (see <see cref="ReportFallback"/>).</summary>
        private static readonly Dictionary<string, string> fallbacks = new Dictionary<string, string>();

        static RobotHarmony()
        {
            Harmony harmony = new Harmony(HarmonyId);
            Apply(harmony, "doctor", Patch_AnyAvailableDoctorFor.TryApply);
            Apply(harmony, "doctor-androids", Patch_AnyAvailableDoctorFor.TryBindAndroids);
            Apply(harmony, "bill-robot-options", Patch_BillRobotOptions.TryApply);
            Apply(harmony, "bill-non-mech", Patch_BillNonMechsOnly.TryApply);
            Apply(harmony, "mech-exclusion", Patch_WorkGiverMechPolicy.TryApply);
            Apply(harmony, "skill-freeze", Patch_SkillFreeze.TryApply);
            Apply(harmony, "gravship-areas", Patch_GravshipAreas.TryApply);
            Apply(harmony, "map-removal", Patch_MapRemoval.TryApply);
            Apply(harmony, "def-subclass-lookup", Patch_DefSubclassLookup.TryApply);
            Apply(harmony, "gravship-launch-shutdown", Patch_GravshipLaunchShutdown.TryApply);
            // UI: the columns patch must come before the rows patch (the rows patch refuses without it).
            Apply(harmony, "mechs-tab-columns", Patch_MechsTabColumns.TryApply);
            Apply(harmony, "mechs-tab-rows", Patch_MechsTabRobots.TryApply);
            Apply(harmony, "mech-alert", Patch_MechAlertMissingPart.TryApply);
            Apply(harmony, "mech-work-warning", Patch_AnyMechCanDoWork.TryApply);
            Apply(harmony, "mech-bill-dialog", Patch_AnyMechCanDoWork.TryApplyBillDialog);
            // Caravans: robots never travel as pawns.
            Apply(harmony, "caravan-create", Patch_CaravanGuard.TryApplyCreate);
            Apply(harmony, "caravan-join", Patch_CaravanGuard.TryApplyJoin);
            Apply(harmony, "caravan-pawn-exit", Patch_CaravanGuard.TryApplyPawnExit);
            Apply(harmony, "caravan-carry-to-exit", Patch_CaravanGuard.TryApplyCarryToExit);
            Apply(harmony, "caravan-shuttle", Patch_CaravanGuard.TryApplyShuttle);
            Apply(harmony, "caravan-find", Patch_CaravanGuard.TryApplyFindCaravan);
            Apply(harmony, "caravan-carry-to-pod", Patch_CaravanGuard.TryApplyCarryToPod);
            // DLC and mod interaction. Each resolves its target by name and is inert when the target is absent.
            Apply(harmony, "abductor-robots", Patch_AbductorRobots.TryApply);
            Apply(harmony, "frame-style", Patch_FrameStyle.TryApply);
            Apply(harmony, "defensive-positions", Patch_DefensivePositions.TryApply);
            Apply(harmony, "grav-maintain", Patch_GravMaintain.TryApply);
            Apply(harmony, "dryads-mech-penalty", Patch_DryadsMechPenalty.TryApply);
            Apply(harmony, "alpha-genes-conversion", Patch_AlphaGenesMechs.TryApplyConversion);
            Apply(harmony, "alpha-genes-bandwidth", Patch_AlphaGenesMechs.TryApplyBandwidthLoop);
            Apply(harmony, "mechacker-self-destruct", Patch_MechackerSelfDestruct.TryApply);
            Apply(harmony, "pick-up-and-haul", _ => PickUpAndHaulSupport.Apply());
            Log.Message("[Robots Rework] Startup: " + Summary());
        }

        /// <summary>Every patch and integration in the order it ran, with what it did.</summary>
        public static IReadOnlyList<KeyValuePair<string, PatchResult>> Results => results;

        private static void Apply(Harmony harmony, string name, Func<Harmony, PatchResult> apply)
        {
            PatchResult result;
            try
            {
                result = apply(harmony);
            }
            catch (Exception ex)
            {
                result = PatchResult.Failed(ex.ToString());
            }
            // Harmony runs a transpiler while it patches, so a refusal is known here.
            if (result.State == PatchState.Applied && fallbacks.TryGetValue(name, out string problem))
            {
                result = PatchResult.FellBack(problem);
            }
            results.Add(new KeyValuePair<string, PatchResult>(name, result));
            if (result.State == PatchState.Failed)
            {
                WarnOnce(name, "patch '" + name + "' not applied: " + result.Detail);
            }
            else if (result.State == PatchState.FellBack)
            {
                WarnOnce(name, "patch '" + name + "' only partly in effect: " + result.Detail);
            }
        }

        /// <summary>For transpilers: the code Harmony passed in is not what the patch expects (another mod changed it), so it
        /// was returned unchanged. Also covers a later run, when a mod patches the same method after startup.</summary>
        public static void ReportFallback(string name, string problem)
        {
            fallbacks[name] = problem;
            if (results.Exists(r => r.Key == name))
            {
                WarnOnce(name, "patch '" + name + "' no longer in effect: " + problem);
            }
        }

        /// <summary>One line: "applied (n): ...; absent (n): name [mod], ...; fell back (n): ...; failed (n): ...".</summary>
        private static string Summary()
        {
            StringBuilder text = new StringBuilder();
            AppendState(text, PatchState.Applied, "applied");
            AppendState(text, PatchState.Absent, "absent");
            AppendState(text, PatchState.FellBack, "fell back");
            AppendState(text, PatchState.Failed, "failed");
            return text.Append('.').ToString();
        }

        private static void AppendState(StringBuilder text, PatchState state, string label)
        {
            List<KeyValuePair<string, PatchResult>> matching = results.FindAll(r => r.Value.State == state);
            text.Append(text.Length > 0 ? "; " : "").Append(label).Append(" (").Append(matching.Count).Append(')');
            for (int i = 0; i < matching.Count; i++)
            {
                text.Append(i == 0 ? ": " : ", ").Append(matching[i].Key);
                // The details of problems are in their own warnings.
                if (state <= PatchState.Absent && matching[i].Value.Detail != null)
                {
                    text.Append(" [").Append(matching[i].Value.Detail).Append(']');
                }
            }
        }

        /// <summary>Warns once per key for the whole game.</summary>
        public static void WarnOnce(string key, string message)
        {
            if (logged.Add(key))
            {
                Log.Warning("[Robots Rework] " + message);
            }
        }
    }
}
