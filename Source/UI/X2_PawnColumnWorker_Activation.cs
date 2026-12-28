// Robots Rework. Robots tab. Derived from Misc. Robots (Haplo), CC BY-SA 4.0; see CREDITS.md.
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace AIRobot
{
    /// <summary>
    /// Deactivate / activate column. An active robot gets "deactivate" (recall it into its station and keep it
    /// docked), a docked robot gets "activate" (release it). The header holds "deactivate all" and "activate
    /// all" for every station on the map. Disabled buttons show the reason as tooltip.
    /// </summary>
    public class X2_PawnColumnWorker_Activation : PawnColumnWorker
    {
        private const float IconSize = 24f;

        private const float IconGap = 4f;

        private const int Width = 64;

        private string deactivateTip;

        private string activateTip;

        private string deactivateAllTip;

        private string activateAllTip;

        public override void Recache()
        {
            deactivateTip = "AIRobot_ShutDownRobot".Translate();
            activateTip = "RR_Tab_ActivateRobot".Translate();
            deactivateAllTip = "AIRobot_ShutDownAllRobots".Translate();
            activateAllTip = "AIRobot_ActivateAllRobots".Translate();
        }

        public override void DoHeader(Rect rect, PawnTable table)
        {
            base.DoHeader(rect, table);
            Map map = Find.CurrentMap;
            if (map == null)
            {
                return;
            }
            float x = rect.x + (rect.width - (IconSize * 2f + IconGap)) / 2f;
            float y = rect.yMax - IconSize - 2f;
            Rect deactivateAll = new Rect(x, y, IconSize, IconSize);
            Rect activateAll = new Rect(x + IconSize + IconGap, y, IconSize, IconSize);
            if (Widgets.ButtonImage(deactivateAll, RobotTextures.ShutDownAll, true, deactivateAllTip))
            {
                X2_Building_AIRobotRechargeStation.RecallAll(map);
                SoundDefOf.Tick_High.PlayOneShotOnCamera();
            }
            if (Widgets.ButtonImage(activateAll, RobotTextures.StartAll, true, activateAllTip))
            {
                X2_Building_AIRobotRechargeStation.ActivateAll(map);
                SoundDefOf.Tick_High.PlayOneShotOnCamera();
            }
        }

        public override void DoCell(Rect rect, Pawn pawn, PawnTable table)
        {
            X2_AIRobot robot = pawn as X2_AIRobot;
            if (robot == null || robot.Dead)
            {
                return;
            }
            Rect button = RobotTabUtility.CenteredSquare(rect, IconSize);
            X2_Building_AIRobotRechargeStation docked = robot.DockedIn;
            if (docked != null)
            {
                AcceptanceReport report = docked.CanActivate();
                string tip = report.Accepted ? activateTip : report.Reason;
                if (report.Accepted && docked.ThreatDocked)
                {
                    tip += "\n\n" + "RR_ActivateDuringThreat".Translate(docked.DockedRobot.LabelShort);
                }
                if (RobotTabUtility.IconButton(button, RobotTextures.Start, tip, report.Accepted))
                {
                    if (docked.ActivateRobot())
                    {
                        SoundDefOf.Tick_High.PlayOneShotOnCamera();
                    }
                }
            }
            else if (robot.Spawned && robot.Station != null)
            {
                string reason = robot.RobotCommandBlockReason();
                if (RobotTabUtility.IconButton(button, RobotTextures.ShutDown, reason ?? deactivateTip, reason == null))
                {
                    if (robot.Station.RecallRobot(manual: true))
                    {
                        SoundDefOf.Tick_High.PlayOneShotOnCamera();
                    }
                }
            }
        }

        public override int GetMinHeaderHeight(PawnTable table)
        {
            return Mathf.Max(base.GetMinHeaderHeight(table), (int)IconSize + 4);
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
