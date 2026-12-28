// Robots Rework. Robots tab. Derived from Misc. Robots (Haplo), CC BY-SA 4.0; see CREDITS.md.
using RimWorld;
using UnityEngine;
using Verse;

namespace AIRobot
{
    /// <summary>
    /// Allowed-area selectors for robots. The vanilla column hides its controls for mechs without an overseer
    /// (<c>PawnColumnWorker_AllowedArea.DoCell</c>), which is what robots are, so the cell is drawn here.
    /// Header (manage areas, shift-click for all rows) and widths stay vanilla.
    /// </summary>
    public class X2_PawnColumnWorker_AllowedAreaWide : PawnColumnWorker_AllowedAreaWide
    {
        public override void DoCell(Rect rect, Pawn pawn, PawnTable table)
        {
            if (RobotTabUtility.SupportsAreas(pawn))
            {
                AreaAllowedGUI.DoAllowedAreaSelectors(rect, pawn);
            }
        }
    }
}
