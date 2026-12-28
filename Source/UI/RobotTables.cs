// Robots Rework. Robots tab.
using RimWorld;

namespace AIRobot
{
    /// <summary>Refresh of the open pawn-table tabs (Robots and Mechs) after a robot appeared or left without a
    /// spawn/despawn event the vanilla lists would notice: generated inside a station, destroyed while docked, a
    /// station minified with a robot inside. Vanilla guards the call against a missing window stack and non-main
    /// threads.</summary>
    public static class RobotTables
    {
        public static void NotifyChanged()
        {
            MainTabWindowUtility.NotifyAllPawnTables_PawnsChanged();
        }
    }
}
