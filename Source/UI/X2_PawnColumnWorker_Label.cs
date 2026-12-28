// Robots Rework. Robots tab.
using System;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace AIRobot
{
    /// <summary>Show a robot's name and condition, with a shortcut to its current location.</summary>
    public class X2_PawnColumnWorker_Label : PawnColumnWorker
    {
        public override int GetMinWidth(PawnTable table) => Mathf.Max(140, base.GetMinWidth(table));

        public override int GetOptimalWidth(PawnTable table) => Mathf.Clamp(235, GetMinWidth(table), GetMaxWidth(table));

        private static string DisplayName(Pawn pawn) => pawn.Name?.ToStringShort ?? pawn.LabelShort;

        public override int Compare(Pawn a, Pawn b) => StringComparer.CurrentCultureIgnoreCase.Compare(DisplayName(a), DisplayName(b));

        public override void DoCell(Rect rect, Pawn pawn, PawnTable table)
        {
            Widgets.DrawHighlightIfMouseover(rect);
            Widgets.ThingIcon(new Rect(rect.x, rect.center.y - 13f, 26f, 26f), pawn);
            Rect line = rect;
            line.xMin += 30f;
            line.xMax -= 4f;
            float health = pawn.health.summaryHealth.SummaryHealthPercent;
            if (health < 0.99f)
            {
                Rect bar = line.ContractedBy(1f, 4f);
                Widgets.DrawBoxSolid(bar, new Color(0.65f, 0.18f, 0.12f, 0.4f));
                bar.width *= health;
                Widgets.DrawBoxSolid(bar, new Color(0.18f, 0.58f, 0.34f, 0.65f));
            }

            GameFont font = Text.Font;
            TextAnchor anchor = Text.Anchor;
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.MiddleLeft;
            string name = DisplayName(pawn);
            string kind = pawn.KindLabel;
            Widgets.Label(line, name.Truncate(line.width).Colorize(PawnNameColorUtility.PawnNameColorOf(pawn)));
            // Older robots used the race label in their nickname.
            if (!name.Contains(kind, StringComparison.CurrentCultureIgnoreCase)
                && !(pawn.Name is NameTriple && name.Contains(pawn.def.label, StringComparison.CurrentCultureIgnoreCase)))
            {
                line.xMin += Text.CalcSize(name).x;
                if (line.width > 20f)
                {
                    Widgets.Label(line, (", " + kind).Truncate(line.width).Colorize(Color.gray));
                }
            }
            Text.Anchor = anchor;
            Text.Font = font;

            if (Mouse.IsOver(rect))
            {
                TipSignal tip = pawn.GetTooltip();
                TooltipHandler.TipRegion(rect, (tip.textGetter?.Invoke() ?? tip.text) + "\n\n" + "ClickToJumpTo".Translate());
            }
            if (Widgets.ButtonInvisible(rect))
            {
                CameraJumper.TryJumpAndSelect(new GlobalTargetInfo(pawn.SpawnedParentOrMe));
                RobotTabUtility.CloseTabAfterJump();
            }
        }
    }
}
