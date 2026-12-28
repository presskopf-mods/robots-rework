// Robots Rework. Robots tab. Derived from Misc. Robots (Haplo), CC BY-SA 4.0; see CREDITS.md.
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace AIRobot
{
    /// <summary>
    /// The Robots main tab: every player robot of the current map, spawned or docked (also inside an
    /// uninstalled station), through the vanilla pawn-table machinery. The row set is rebuilt when robots appear
    /// or leave; everything else (battery, state, buttons) is read live by the column workers.
    /// </summary>
    public class X2_MainTabWindow_Robots : MainTabWindow_PawnTable
    {
        private const int MembershipCheckEveryFrames = 15;

        // Per window instance: a language change reloads the defs and with them the main button defs that own the
        // window objects, so a static cache would keep the old table def.
        private PawnTableDef pawnTableDef;

        // RobotRescueWorkType.Version the current table was built for (-1: none yet).
        private int builtVersion = -1;

        private readonly List<Pawn> scratch = new List<Pawn>();

        private int knownSignature;

        private int rowCount;

        /// <summary>Room for the "shelter from threats" switch above the table.</summary>
        protected override float ExtraTopSpace => 32f;

        protected override PawnTableDef PawnTableDef
        {
            get
            {
                if (pawnTableDef == null)
                {
                    pawnTableDef = DefDatabase<PawnTableDef>.GetNamed("AIRobots");
                }
                // O(1) when nothing changed; rebuilds after a rescue work type sync. Vanilla reads this only in
                // CreateTable, so PostOpen recreates a table built for an older version.
                RobotWorkColumns.EnsureColumns(pawnTableDef);
                builtVersion = RobotRescueWorkType.Version;
                return pawnTableDef;
            }
        }

        protected override IEnumerable<Pawn> Pawns
        {
            get
            {
                List<Pawn> rows = new List<Pawn>();
                RobotTabUtility.CollectRobots(Find.CurrentMap, rows);
                rowCount = rows.Count;
                knownSignature = RobotTabUtility.Signature(rows);
                return rows;
            }
        }

        public override void PostOpen()
        {
            if (builtVersion != -1 && builtVersion != RobotRescueWorkType.Version)
            {
                // The window keeps its table between openings; the work columns changed (Achtung's rescue work type).
                Notify_ResolutionChanged();
            }
            base.PostOpen();
        }

        public override void WindowUpdate()
        {
            base.WindowUpdate();
            if (Time.frameCount % MembershipCheckEveryFrames != 0 || Find.CurrentMap == null)
            {
                return;
            }
            RobotTabUtility.CollectRobots(Find.CurrentMap, scratch);
            if (RobotTabUtility.Signature(scratch) != knownSignature)
            {
                SetDirty();
            }
        }

        public override void DoWindowContents(Rect rect)
        {
            base.DoWindowContents(rect);
            DoShelterSwitch(new Rect(rect.x, rect.y, Mathf.Min(rect.width, 340f), 28f));
            if (rowCount == 0)
            {
                Text.Anchor = TextAnchor.MiddleCenter;
                GUI.color = Color.gray;
                Widgets.Label(new Rect(rect.x, rect.yMax - 40f, rect.width, 32f), "RR_Tab_NoRobots".Translate());
                GUI.color = Color.white;
                Text.Anchor = TextAnchor.UpperLeft;
            }
        }

        /// <summary>Header switch: sets "shelter from threats" for every robot on the map. Ticked when all robots have it
        /// on; a click then switches all off, otherwise all on.</summary>
        private void DoShelterSwitch(Rect rect)
        {
            Map map = Find.CurrentMap;
            if (map == null)
            {
                return;
            }
            bool all = RobotShelter.AllShelterOn(map);
            bool shown = all;
            Text.Font = GameFont.Small;
            Widgets.CheckboxLabeled(rect, "RR_Tab_ShelterAll".Translate(), ref shown, disabled: rowCount == 0);
            if (shown != all)
            {
                RobotShelter.SetShelterForAll(map, !all);
            }
            TooltipHandler.TipRegion(rect, "RR_Tab_ShelterAllTip".Translate());
        }
    }
}
