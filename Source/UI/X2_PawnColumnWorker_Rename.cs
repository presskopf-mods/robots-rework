// Robots Rework. Robots tab. Derived from Misc. Robots (Haplo), CC BY-SA 4.0; see CREDITS.md.
using RimWorld;
using UnityEngine;
using Verse;

namespace AIRobot
{
    /// <summary>Rename button (the vanilla naming dialog: nickname and title are editable).</summary>
    public class X2_PawnColumnWorker_Rename : PawnColumnWorker
    {
        private const int Width = 30;

        private const float ButtonSize = 24f;

        private string tip;

        public override void Recache()
        {
            tip = "AIRobot_RenameRobot".Translate();
        }

        public override void DoCell(Rect rect, Pawn pawn, PawnTable table)
        {
            X2_AIRobot robot = pawn as X2_AIRobot;
            if (robot == null || robot.Dead)
            {
                return;
            }
            if (Widgets.ButtonImage(RobotTabUtility.CenteredSquare(rect, ButtonSize), TexButton.Rename, true, tip))
            {
                if (robot.Name == null)
                {
                    robot.Name = RobotNaming.NewName(robot);
                }
                Find.WindowStack.Add(robot.NamePawnDialog());
            }
        }

        public override int GetMinWidth(PawnTable table)
        {
            return Width;
        }

        public override int GetOptimalWidth(PawnTable table)
        {
            return Width;
        }

        public override int GetMaxWidth(PawnTable table)
        {
            return Width;
        }
    }
}
