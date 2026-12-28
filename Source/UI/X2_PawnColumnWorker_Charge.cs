// Robots Rework. Robots tab. Derived from Misc. Robots (Haplo), CC BY-SA 4.0; see CREDITS.md.
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace AIRobot
{
    /// <summary>Battery column: fillable bar with the percentage. Left click sends the robot to recharge.</summary>
    public class X2_PawnColumnWorker_Charge : PawnColumnWorker
    {
        private const int Min = 100;

        private const int Optimal = 130;

        private string batteryLabel;

        private string rechargeHint;

        public override void Recache()
        {
            batteryLabel = "AIRobot_Battery".Translate();
            rechargeHint = "AIRobot_MainTab_SendRobotToRecharge".Translate();
        }

        public override void DoCell(Rect rect, Pawn pawn, PawnTable table)
        {
            X2_AIRobot robot = pawn as X2_AIRobot;
            if (robot == null)
            {
                return;
            }
            Rect cell = new Rect(rect.x, rect.y, rect.width, Mathf.Min(rect.height, GetMinCellHeight(pawn)));
            RobotTabUtility.DrawBatteryBar(cell, robot);
            if (Mouse.IsOver(cell))
            {
                Widgets.DrawHighlight(cell);
            }
            if (Widgets.ButtonInvisible(cell))
            {
                if (!robot.IsDocked)
                {
                    string reason = robot.RobotCommandBlockReason();
                    if (reason == null)
                    {
                        if (robot.SendToRecharge())
                        {
                            SoundDefOf.Tick_High.PlayOneShotOnCamera();
                        }
                    }
                    else
                    {
                        Messages.Message(reason, robot, MessageTypeDefOf.RejectInput, historical: false);
                    }
                }
            }
            else if (Mouse.IsOver(cell))
            {
                TooltipHandler.TipRegion(cell, new TipSignal(() => TipFor(robot), robot.thingIDNumber * 8 + 3));
            }
        }

        private string TipFor(X2_AIRobot robot)
        {
            string tip = robot.LabelShortCap + "\n" + batteryLabel + " " + robot.BatteryLevel.ToStringPercent();
            if (robot.IsDocked)
            {
                return tip + "\n" + X2_AIRobot.StateLabelFor(RobotState.Docked).CapitalizeFirst();
            }
            string reason = robot.RobotCommandBlockReason();
            return tip + "\n\n" + (reason ?? rechargeHint);
        }

        public override int Compare(Pawn a, Pawn b)
        {
            return LevelOf(a).CompareTo(LevelOf(b));
        }

        private static float LevelOf(Pawn pawn)
        {
            return (pawn as X2_AIRobot)?.BatteryLevel ?? -1f;
        }

        public override int GetMinWidth(PawnTable table)
        {
            return Mathf.Max(base.GetMinWidth(table), Min);
        }

        public override int GetOptimalWidth(PawnTable table)
        {
            return Mathf.Clamp(Optimal, GetMinWidth(table), GetMaxWidth(table));
        }
    }
}
