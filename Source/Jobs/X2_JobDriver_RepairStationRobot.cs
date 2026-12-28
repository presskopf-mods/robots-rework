// Robots Rework. Derived from Misc. Robots (Haplo), CC BY-SA 4.0; see CREDITS.md.
namespace AIRobot
{
    /// <summary>
    /// Driver of the kept JobDef AIRobot_RepairStationRobot: works the repair transaction of a station. It is the same
    /// behaviour as <see cref="JobDriver_WorkRepair"/> (the class name is kept for saves; the old driver also hauled the
    /// ingredients and completed the repair even when interrupted, both fixed: delivery is its own job).
    /// </summary>
    public class X2_JobDriver_RepairStationRobot : JobDriver_WorkRepair
    {
    }
}
