// Robots Rework.
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace AIRobot
{
    /// <summary>
    /// "Nobody can do this" warnings. Two vanilla warnings only look at colonists and overseen mechs, so
    /// they warn although a robot could do the job. Both only warn; nothing is blocked.
    /// <list type="bullet">
    /// <item><c>MechanitorUtility.AnyPlayerMechCanDoWork(WorkTypeDef, int, out Pawn)</c> (Designator_Build "a mech can
    /// build this", Command_SetPlantToGrow): when vanilla says no, the postfix accepts a spawned, awake, working own
    /// robot on the current map whose def enables the work type, whose fixed skill level is high enough and whose work
    /// type is active in its work settings (robots have priorities; a robot with the work switched off would
    /// silence the warning but never do the job). Same "current map" assumption as vanilla.</item>
    /// <item><c>Bill.CreateNoPawnsWithSkillDialog(RecipeDef)</c> (bill menu, surgery menu): the prefix skips the dialog
    /// only when one robot satisfies every skill requirement of the recipe and has an active work type with a
    /// <c>WorkGiver_DoBill</c> giver that robots may use (<see cref="RobotWorkGiverPolicy.CanUseWorkGiver"/>), whose
    /// bill givers include one of the recipe's users, and whose work type matches
    /// <c>recipe.requiredGiverWorkType</c> when that is set (medical bills follow the same rule).</item>
    /// </list>
    /// Both run on a click or a designator hover, not per tick; the robot registry of the current map is the source.
    /// </summary>
    public static class Patch_AnyMechCanDoWork
    {
        public static PatchResult TryApply(Harmony harmony)
        {
            MethodInfo original = AccessTools.DeclaredMethod(typeof(MechanitorUtility), "AnyPlayerMechCanDoWork",
                new[] { typeof(WorkTypeDef), typeof(int), typeof(Pawn).MakeByRefType() });
            if (original == null || original.ReturnType != typeof(bool) || !original.IsStatic)
            {
                return PatchResult.Failed("MechanitorUtility.AnyPlayerMechCanDoWork(WorkTypeDef, int, out Pawn) not found or changed");
            }
            harmony.Patch(original, postfix: new HarmonyMethod(typeof(Patch_AnyMechCanDoWork), nameof(WorkPostfix)));
            return PatchResult.Applied;
        }

        public static PatchResult TryApplyBillDialog(Harmony harmony)
        {
            MethodInfo original = AccessTools.DeclaredMethod(typeof(Bill), "CreateNoPawnsWithSkillDialog", new[] { typeof(RecipeDef) });
            if (original == null || !original.IsStatic || original.ReturnType != typeof(void))
            {
                return PatchResult.Failed("Bill.CreateNoPawnsWithSkillDialog(RecipeDef) not found or changed");
            }
            harmony.Patch(original, prefix: new HarmonyMethod(typeof(Patch_AnyMechCanDoWork), nameof(DialogPrefix)));
            return PatchResult.Applied;
        }

        private static void WorkPostfix(WorkTypeDef workType, int skillRequired, ref Pawn pawn, ref bool __result)
        {
            if (__result || workType == null)
            {
                return;
            }
            List<X2_AIRobot> robots = CurrentMapRobots();
            if (robots == null)
            {
                return;
            }
            for (int i = 0; i < robots.Count; i++)
            {
                X2_AIRobot robot = robots[i];
                if (IsWorkingRobot(robot) && robot.RaceProps.mechEnabledWorkTypes != null
                    && robot.RaceProps.mechEnabledWorkTypes.Contains(workType) && robot.RaceProps.mechFixedSkillLevel >= skillRequired
                    && robot.workSettings.WorkIsActive(workType))
                {
                    pawn = robot;
                    __result = true;
                    return;
                }
            }
        }

        /// <summary>Returns false (skip the dialog) when a robot can do the recipe.</summary>
        private static bool DialogPrefix(RecipeDef recipe)
        {
            if (recipe == null)
            {
                return true;
            }
            List<X2_AIRobot> robots = CurrentMapRobots();
            if (robots == null)
            {
                return true;
            }
            for (int i = 0; i < robots.Count; i++)
            {
                X2_AIRobot robot = robots[i];
                if (IsWorkingRobot(robot) && recipe.PawnSatisfiesSkillRequirements(robot) && RobotCanWorkRecipe(robot, recipe))
                {
                    return false;
                }
            }
            return true;
        }

        private static List<X2_AIRobot> CurrentMapRobots()
        {
            Map map = Find.CurrentMap;
            return map?.GetComponent<MapComponent_Robots>()?.Robots;
        }

        /// <summary>Spawned, awake own robot with initialised work settings.</summary>
        private static bool IsWorkingRobot(X2_AIRobot robot)
        {
            return robot != null && robot.Spawned && !robot.Dead && !robot.Downed && !robot.IsShutDown
                && robot.Faction == Faction.OfPlayer && robot.workSettings != null && robot.workSettings.EverWork;
        }

        private static bool RobotCanWorkRecipe(X2_AIRobot robot, RecipeDef recipe)
        {
            List<WorkTypeDef> workTypes = robot.RaceProps.mechEnabledWorkTypes;
            if (workTypes == null)
            {
                return false;
            }
            for (int i = 0; i < workTypes.Count; i++)
            {
                WorkTypeDef workType = workTypes[i];
                if (workType == null || !robot.workSettings.WorkIsActive(workType))
                {
                    continue;
                }
                if (recipe.requiredGiverWorkType != null && recipe.requiredGiverWorkType != workType)
                {
                    continue;
                }
                List<WorkGiverDef> givers = workType.workGiversByPriority;
                for (int j = 0; j < givers.Count; j++)
                {
                    WorkGiverDef giver = givers[j];
                    if (giver.giverClass != null && typeof(WorkGiver_DoBill).IsAssignableFrom(giver.giverClass)
                        && RobotWorkGiverPolicy.CanUseWorkGiver(robot, giver) && GiverServesRecipe(giver, recipe))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        /// <summary>One of the recipe's users is a bill giver of the work giver (the same test as
        /// WorkGiver_DoBill.ThingIsUsableBillGiver, on defs instead of things).</summary>
        private static bool GiverServesRecipe(WorkGiverDef giver, RecipeDef recipe)
        {
            foreach (ThingDef user in recipe.AllRecipeUsers)
            {
                if (giver.fixedBillGiverDefs != null && giver.fixedBillGiverDefs.Contains(user))
                {
                    return true;
                }
                RaceProperties race = user.race;
                if (race != null && ((giver.billGiversAllHumanlikes && race.Humanlike)
                    || (giver.billGiversAllMechanoids && race.IsMechanoid)
                    || (giver.billGiversAllAnimals && race.Animal)))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
