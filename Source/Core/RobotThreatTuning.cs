// Robots Rework.
namespace AIRobot
{
    /// <summary>Tuning numbers of the shelter-from-threats rules. All in game ticks or cells.</summary>
    public static class RobotThreatTuning
    {
        /// <summary>How often a map re-evaluates its threat flag (hash-offset by the map).</summary>
        public const int EvaluateIntervalTicks = 120;

        /// <summary>The flag clears only after this many ticks without any active threat (hysteresis).</summary>
        public const int ClearAfterTicks = 900;

        /// <summary>A robot runs from a danger within this radius (JobGiver_RobotImminentFlee). The game uses the same 8 cells
        /// for colonists.</summary>
        public const float ImminentRadius = 8f;

        /// <summary>A station with an active hostile within this radius is compromised: no docking, no standby there.</summary>
        public const float StationCompromisedRadius = 12f;

        /// <summary>After a failed shelter dock (job incompletable) the robot does not try to dock again for this long.</summary>
        public const int DockRetryCooldownTicks = 600;

        /// <summary>A Doctor robot searches for medical work during a threat at most this often.</summary>
        public const int MedicalSearchIntervalTicks = 60;

        /// <summary>Minimum battery for medical work during a threat.</summary>
        public const float MedicalMinBattery = 0.25f;

        /// <summary>Length of the wait-in-place fallback before the robot thinks again.</summary>
        public const int WaitFallbackTicks = 250;

        /// <summary>A shelter-docked robot leaves after the all-clear with at least this battery (powered station).</summary>
        public const float ReleaseLevelPowered = 0.5f;

        /// <summary>The same for an unpowered station (it cannot charge there anyway).</summary>
        public const float ReleaseLevelUnpowered = 0.2f;

        /// <summary>Colonists do not go to carry a shut-down robot while an enemy is this close to it (unless forced).</summary>
        public const float RecoverEnemyRadius = 25f;

        /// <summary>How often the station-compromised fail condition of the dock job is tested.</summary>
        public const int DockCompromisedCheckTicks = 30;

        /// <summary>The dock walk ends as incompletable when the robot has not changed its cell for this long (blocked
        /// path, stopped pather: a PatherArrival toil has no timeout of its own). A shelter dock then waits out the
        /// retry cooldown.</summary>
        public const int DockWalkStuckTicks = 600;
    }
}
