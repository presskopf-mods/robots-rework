// Robots Rework. Alerts.
using Verse;

namespace AIRobot
{
    /// <summary>A robot whose recharge station has no path from where it is (set by the recharge/recall jobs).
    /// Shown only after a short grace period so a momentary path failure does not flash the alert.</summary>
    public class Alert_RobotStationUnreachable : Alert_RobotsBase
    {
        private const int GraceTicks = 250;

        public Alert_RobotStationUnreachable()
        {
            defaultPriority = RimWorld.AlertPriority.High;
        }

        protected override string LabelKey => "RR_Alert_StationUnreachable";

        protected override string ExplanationKey => "RR_Alert_StationUnreachableDesc";

        protected override bool Matches(X2_AIRobot robot)
        {
            return robot.StationUnreachable && Find.TickManager.TicksGame - robot.StationUnreachableSinceTick >= GraceTicks;
        }
    }
}
