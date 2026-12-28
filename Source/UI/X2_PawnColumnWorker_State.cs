// Robots Rework. Robots tab. Derived from Misc. Robots (Haplo), CC BY-SA 4.0; see CREDITS.md.
using RimWorld;
using UnityEngine;
using Verse;

namespace AIRobot
{
    /// <summary>State column (working, charging, standby, shut down, downed, docked, no station). Click jumps
    /// to the robot's station; the tooltip names the station and why it may not work.</summary>
    public class X2_PawnColumnWorker_State : PawnColumnWorker
    {
        private const int Min = 90;

        private const int Optimal = 110;

        private readonly string[] labels = new string[(int)RobotState.Dead + 1];

        private string jumpHint;

        private string unreachable;

        public override void Recache()
        {
            for (int i = 0; i < labels.Length; i++)
            {
                labels[i] = X2_AIRobot.StateLabelFor((RobotState)i).CapitalizeFirst();
            }
            jumpHint = "RR_Tab_ClickToJumpToStation".Translate();
            unreachable = "RR_StationUnreachable".Translate();
        }

        public override void DoCell(Rect rect, Pawn pawn, PawnTable table)
        {
            X2_AIRobot robot = pawn as X2_AIRobot;
            if (robot == null)
            {
                return;
            }
            Rect cell = new Rect(rect.x, rect.y, rect.width, Mathf.Min(rect.height, GetMinCellHeight(pawn)));
            RobotState state = robot.State;
            if (Mouse.IsOver(cell))
            {
                Widgets.DrawHighlight(cell);
            }
            Rect textRect = cell;
            textRect.xMin += 4f;
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.MiddleLeft;
            Text.WordWrap = false;
            GUI.color = RobotTabUtility.StateColor(state);
            Widgets.Label(textRect, labels[(int)state] ?? string.Empty);
            GUI.color = Color.white;
            Text.WordWrap = true;
            Text.Anchor = TextAnchor.UpperLeft;
            if (Widgets.ButtonInvisible(cell))
            {
                RobotTabUtility.JumpToStationOrRobot(robot);
            }
            else if (Mouse.IsOver(cell))
            {
                TooltipHandler.TipRegion(cell, new TipSignal(() => TipFor(robot), robot.thingIDNumber * 8 + 4));
            }
        }

        private string TipFor(X2_AIRobot robot)
        {
            string tip = RobotTabUtility.StationLine(robot);
            if (robot.StationUnreachable)
            {
                tip += "\n" + unreachable;
            }
            return tip + "\n\n" + jumpHint;
        }

        public override int Compare(Pawn a, Pawn b)
        {
            return StateOf(a).CompareTo(StateOf(b));
        }

        private static int StateOf(Pawn pawn)
        {
            X2_AIRobot robot = pawn as X2_AIRobot;
            return robot != null ? (int)robot.State : -1;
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
