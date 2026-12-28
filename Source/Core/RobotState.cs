// Robots Rework.
namespace AIRobot
{
    /// <summary>What a robot is doing, for the inspect string and the Robots tab.</summary>
    public enum RobotState
    {
        Working,
        Charging,
        Standby,
        ShutDown,
        Downed,
        Docked,
        NoStation,

        /// <summary>Sheltering from a threat: docked for shelter, on the way, waiting, or (Doctor robots) standing by.
        /// Kept before Dead, which stays the last value (the Robots tab sizes its label cache by it).</summary>
        Sheltering,
        Dead
    }
}
