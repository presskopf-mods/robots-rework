// Robots Rework. Alerts.
namespace AIRobot
{
    /// <summary>Robots that ran out of battery and lie shut down where they stopped; they have to be carried
    /// to their station.</summary>
    public class Alert_RobotShutDown : Alert_RobotsBase
    {
        public Alert_RobotShutDown()
        {
            defaultPriority = RimWorld.AlertPriority.High;
        }

        protected override string LabelKey => "RR_Alert_ShutDown";

        protected override string ExplanationKey => "RR_Alert_ShutDownDesc";

        protected override bool Matches(X2_AIRobot robot)
        {
            return robot.IsShutDown;
        }
    }
}
