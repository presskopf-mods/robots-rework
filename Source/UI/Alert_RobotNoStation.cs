// Robots Rework. Alerts.
namespace AIRobot
{
    /// <summary>A robot on the map whose station is gone, uninstalled or on another map: it cannot recharge.</summary>
    public class Alert_RobotNoStation : Alert_RobotsBase
    {
        public Alert_RobotNoStation()
        {
            defaultPriority = RimWorld.AlertPriority.High;
        }

        protected override string LabelKey => "RR_Alert_NoStation";

        protected override string ExplanationKey => "RR_Alert_NoStationDesc";

        protected override bool Matches(X2_AIRobot robot)
        {
            return robot.IsHomeless;
        }
    }
}
