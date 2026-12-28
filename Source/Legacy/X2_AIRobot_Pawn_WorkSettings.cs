// Robots Rework. Save-contract type of Misc. Robots (Haplo), CC BY-SA 4.0; see CREDITS.md.
using RimWorld;
using Verse;

namespace AIRobot
{
    /// <summary>
    /// Kept only so saved robots load: their workSettings node carries Class="AIRobot.X2_AIRobot_Pawn_WorkSettings"
    /// and is created through ScribeExtractor with the pawn as constructor argument. No initialisation in either
    /// constructor: Scribe restores the saved priorities. New robots use vanilla Pawn_WorkSettings.
    /// </summary>
    public sealed class X2_AIRobot_Pawn_WorkSettings : Pawn_WorkSettings
    {
        public X2_AIRobot_Pawn_WorkSettings()
        {
        }

        public X2_AIRobot_Pawn_WorkSettings(Pawn pawn)
            : base(pawn)
        {
        }
    }
}
