// Robots Rework. Robots tab.
using RimWorld;
using UnityEngine;
using Verse;

namespace AIRobot
{
    /// <summary>
    /// Work priority column of the Robots tab. Robots always use their real numbers 1-4: vanilla
    /// collapses priorities to 3 only for humanlikes, so with "manual priorities" off a robot still orders its work by
    /// its raw numbers while the vanilla cell would only show a tick. The cell, the header tip and the shift-click
    /// bulk edit therefore run with the numeric mode forced (restored in a finally block). The base DoCell is still
    /// called, so Compact Work Tab's scroll-wheel postfix on it keeps working. Sorting is by the priority number
    /// (vanilla sorts by skill, which for robots is just their tier), the header sits on the bottom 50 px of the taller
    /// robots header row where the label tick lines expect it.
    /// </summary>
    public class X2_PawnColumnWorker_RobotWorkPriority : PawnColumnWorker_WorkPriority
    {
        private const float LabelRowHeight = 50f;

        public override void DoCell(Rect rect, Pawn pawn, PawnTable table)
        {
            PlaySettings settings = Find.PlaySettings;
            bool previous = settings.useWorkPriorities;
            settings.useWorkPriorities = true;
            try
            {
                base.DoCell(rect, pawn, table);
            }
            finally
            {
                settings.useWorkPriorities = previous;
            }
        }

        public override void DoHeader(Rect rect, PawnTable table)
        {
            if (rect.height > LabelRowHeight)
            {
                rect = new Rect(rect.x, rect.yMax - LabelRowHeight, rect.width, LabelRowHeight);
            }
            PlaySettings settings = Find.PlaySettings;
            bool previous = settings.useWorkPriorities;
            settings.useWorkPriorities = true;
            try
            {
                base.DoHeader(rect, table);
            }
            finally
            {
                settings.useWorkPriorities = previous;
            }
        }

        public override int Compare(Pawn a, Pawn b)
        {
            int Rank(Pawn pawn)
            {
                if (pawn.workSettings?.EverWork != true || pawn.WorkTypeIsDisabled(def.workType))
                {
                    return -1;
                }
                int priority = pawn.workSettings.GetPriority(def.workType);
                return priority == 0 ? 0 : 5 - priority;
            }

            return Rank(a).CompareTo(Rank(b));
        }
    }
}
