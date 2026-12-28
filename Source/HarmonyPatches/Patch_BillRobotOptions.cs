// Robots Rework.
using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace AIRobot
{
    /// <summary>
    /// "Restrict this bill to robot X". Vanilla BillDialogUtility.GetPawnRestrictionOptionsForBill lists free
    /// colonists only; the postfix appends the player's robots whose def covers the bill's work type (the robot's work
    /// type is enabled, not disabled, and the work giver is usable by mechs under the robot policy). Choosing one sets
    /// the bill's pawn restriction; vanilla Bill.PawnAllowedToStartAnew already accepts exactly that pawn. "Any mech"
    /// bills keep excluding robots (vanilla rule: only overseen mechs). The robot list is built when the menu opens.
    /// </summary>
    public static class Patch_BillRobotOptions
    {
        public static PatchResult TryApply(Harmony harmony)
        {
            System.Reflection.MethodInfo original = AccessTools.DeclaredMethod(typeof(BillDialogUtility), "GetPawnRestrictionOptionsForBill", new[] { typeof(Bill), typeof(Func<Pawn, bool>) });
            if (original == null || !typeof(IEnumerable<Widgets.DropdownMenuElement<Pawn>>).IsAssignableFrom(original.ReturnType))
            {
                return PatchResult.Failed("BillDialogUtility.GetPawnRestrictionOptionsForBill(Bill, Func<Pawn,bool>) not found or changed");
            }
            harmony.Patch(original, postfix: new HarmonyMethod(typeof(Patch_BillRobotOptions), nameof(Postfix)));
            return PatchResult.Applied;
        }

        private static IEnumerable<Widgets.DropdownMenuElement<Pawn>> Postfix(IEnumerable<Widgets.DropdownMenuElement<Pawn>> __result, Bill bill, Func<Pawn, bool> pawnValidator)
        {
            foreach (Widgets.DropdownMenuElement<Pawn> element in __result)
            {
                yield return element;
            }
            WorkGiverDef workGiver = bill?.billStack?.billGiver?.GetWorkgiver();
            if (workGiver?.workType == null)
            {
                yield break;
            }
            List<X2_AIRobot> robots = CollectRobots();
            for (int i = 0; i < robots.Count; i++)
            {
                X2_AIRobot robot = robots[i];
                if (!CoversBill(robot, workGiver, pawnValidator))
                {
                    continue;
                }
                yield return MakeElement(bill, robot, workGiver);
            }
        }

        private static bool CoversBill(X2_AIRobot robot, WorkGiverDef workGiver, Func<Pawn, bool> pawnValidator)
        {
            if (robot.Faction != Faction.OfPlayer || robot.Dead || (pawnValidator != null && !pawnValidator(robot)))
            {
                return false;
            }
            if (robot.workSettings == null || robot.WorkTypeIsDisabled(workGiver.workType) || !robot.RaceProps.mechEnabledWorkTypes.Contains(workGiver.workType))
            {
                return false;
            }
            return RobotWorkGiverPolicy.CanBeDoneByMechs(robot, workGiver);
        }

        private static Widgets.DropdownMenuElement<Pawn> MakeElement(Bill bill, X2_AIRobot robot, WorkGiverDef workGiver)
        {
            SkillDef skill = bill.recipe.workSkill;
            string label = robot.LabelShortCap;
            if (skill != null)
            {
                int level = robot.skills != null ? robot.skills.GetSkill(skill).Level : robot.RaceProps.mechFixedSkillLevel;
                label += " (" + level + " " + skill.label + (robot.workSettings.WorkIsActive(workGiver.workType) ? "" : ", " + "NotAssigned".Translate()) + ")";
            }
            else if (!robot.workSettings.WorkIsActive(workGiver.workType))
            {
                label += " (" + "NotAssigned".Translate() + ")";
            }
            return new Widgets.DropdownMenuElement<Pawn>
            {
                option = new FloatMenuOption(label, delegate
                {
                    bill.SetPawnRestriction(robot);
                }),
                payload = robot
            };
        }

        /// <summary>The player's robots on all maps (spawned ones, and the ones docked in spawned stations).</summary>
        private static List<X2_AIRobot> CollectRobots()
        {
            List<X2_AIRobot> result = new List<X2_AIRobot>();
            List<Map> maps = Find.Maps;
            for (int i = 0; i < maps.Count; i++)
            {
                MapComponent_Robots comp = maps[i].GetComponent<MapComponent_Robots>();
                if (comp == null)
                {
                    continue;
                }
                for (int j = 0; j < comp.Robots.Count; j++)
                {
                    AddOnce(result, comp.Robots[j]);
                }
                for (int j = 0; j < comp.Stations.Count; j++)
                {
                    AddOnce(result, comp.Stations[j].DockedRobot);
                }
            }
            result.Sort((a, b) => string.Compare(a.LabelShortCap, b.LabelShortCap, StringComparison.OrdinalIgnoreCase));
            return result;
        }

        private static void AddOnce(List<X2_AIRobot> list, X2_AIRobot robot)
        {
            if (robot != null && !list.Contains(robot))
            {
                list.Add(robot);
            }
        }
    }
}
