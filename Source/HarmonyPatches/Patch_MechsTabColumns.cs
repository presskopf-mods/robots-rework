// Robots Rework.
using System;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace AIRobot
{
    /// <summary>
    /// Makes the vanilla Mechs tab columns safe for robots before <see cref="Patch_MechsTabRobots"/> adds
    /// them as rows. Two columns would break, so they are mandatory: the Energy cell dereferences <c>needs.energy</c>
    /// (null for a robot: an exception every frame that aborts the table), and the area cell draws nothing for a mech
    /// without an overseer. Prefixes draw the robot's battery bar and the allowed-area selectors instead and skip the
    /// original; for every other pawn they do nothing (the area worker is shared with other tables, so the robot test
    /// comes first). The columns that do not apply to robots (draft, auto repair, overseer, control group, work mode)
    /// get a postfix that draws a grey dash; each of those is applied separately and a failure only loses the dash.
    /// <see cref="MandatoryApplied"/> is true when the two prefixes are in; the rows patch reads it.
    /// </summary>
    public static class Patch_MechsTabColumns
    {
        private static readonly Type[] DoCellParameters = { typeof(Rect), typeof(Pawn), typeof(PawnTable) };

        /// <summary>The Energy and AllowedArea prefixes are applied: robots may be listed in the Mechs tab.</summary>
        public static bool MandatoryApplied { get; private set; }

        public static PatchResult TryApply(Harmony harmony)
        {
            MandatoryApplied = false;
            MethodInfo energy = FindDoCell(typeof(PawnColumnWorker_Energy));
            MethodInfo area = FindDoCell(typeof(PawnColumnWorker_AllowedArea));
            if (energy == null || area == null)
            {
                return PatchResult.Failed("PawnColumnWorker_Energy.DoCell or PawnColumnWorker_AllowedArea.DoCell(Rect, Pawn, PawnTable) not found or changed");
            }
            harmony.Patch(energy, prefix: new HarmonyMethod(typeof(Patch_MechsTabColumns), nameof(EnergyPrefix)));
            harmony.Patch(area, prefix: new HarmonyMethod(typeof(Patch_MechsTabColumns), nameof(AreaPrefix)));
            MandatoryApplied = true;
            int missing = 0;
            foreach (Type worker in new[] { typeof(PawnColumnWorker_DraftMech), typeof(PawnColumnWorker_AutoRepair), typeof(PawnColumnWorker_Overseer),
                typeof(PawnColumnWorker_ControlGroup), typeof(PawnColumnWorker_WorkMode) })
            {
                missing += ApplyDash(harmony, worker) ? 0 : 1;
            }
            if (missing > 0)
            {
                return PatchResult.FellBack("no dash for robots in " + missing + " columns");
            }
            return PatchResult.Applied;
        }

        private static MethodInfo FindDoCell(Type worker)
        {
            MethodInfo method = AccessTools.DeclaredMethod(worker, "DoCell", DoCellParameters);
            return method == null || method.IsStatic || method.ReturnType != typeof(void) ? null : method;
        }

        private static bool ApplyDash(Harmony harmony, Type worker)
        {
            try
            {
                MethodInfo method = FindDoCell(worker);
                if (method == null)
                {
                    RobotHarmony.WarnOnce("mechs-dash-" + worker.Name, "Mechs tab dash for robots not applied: " + worker.Name
                        + ".DoCell(Rect, Pawn, PawnTable) not found or changed");
                    return false;
                }
                harmony.Patch(method, postfix: new HarmonyMethod(typeof(Patch_MechsTabColumns), nameof(DashPostfix)));
                return true;
            }
            catch (Exception ex)
            {
                RobotHarmony.WarnOnce("mechs-dash-" + worker.Name, "Mechs tab dash for robots failed on " + worker.Name + ": " + ex);
                return false;
            }
        }

        private static bool EnergyPrefix(Rect rect, Pawn pawn)
        {
            if (!(pawn is X2_AIRobot robot))
            {
                return true;
            }
            RobotTabUtility.DrawBatteryBar(rect, robot);
            return false;
        }

        private static bool AreaPrefix(Rect rect, Pawn pawn)
        {
            if (!(pawn is X2_AIRobot))
            {
                return true;
            }
            if (RobotTabUtility.SupportsAreas(pawn))
            {
                AreaAllowedGUI.DoAllowedAreaSelectors(rect, pawn);
            }
            return false;
        }

        private static void DashPostfix(Rect rect, Pawn pawn)
        {
            if (pawn is X2_AIRobot)
            {
                RobotTabUtility.DrawDash(rect);
            }
        }
    }
}
