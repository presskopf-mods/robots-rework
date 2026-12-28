// Robots Rework. Robots tab.
using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace AIRobot
{
    /// <summary>The robots table: rows ordered by robot type, then by the number in the robot's name.</summary>
    public class X2_PawnTable_Robots : PawnTable
    {
        public X2_PawnTable_Robots(PawnTableDef def, Func<IEnumerable<Pawn>> pawnsGetter, int uiWidth, int uiHeight)
            : base(def, pawnsGetter, uiWidth, uiHeight)
        {
        }

        protected override IEnumerable<Pawn> LabelSortFunction(IEnumerable<Pawn> input)
        {
            return input.OrderBy(p => p.def.label, StringComparer.OrdinalIgnoreCase).ThenBy(NumberInName).ThenBy(p => p.thingIDNumber);
        }

        private static int NumberInName(Pawn pawn)
        {
            return RobotNaming.TryParseOwnNumber(pawn, out int number) ? number : int.MaxValue;
        }
    }
}
