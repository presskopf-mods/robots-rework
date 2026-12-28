// Robots Rework.
using RimWorld.Planet;

namespace AIRobot
{
    /// <summary>
    /// Syncs the rescue work type (RobotRescueWorkType) at world init. World.FinalizeInit runs after Achtung added its
    /// "Rescuing" type in the World.ExposeData prefix and before the PostLoadInit pass, where vanilla re-disables every
    /// work type a race does not enable: without this a robot saved during a rescue would lose the job (ended while
    /// unspawned) and its saved rescue priority would be zeroed. No saved state; created automatically for old saves.
    /// </summary>
    public class WorldComponent_RobotRescueSync : WorldComponent
    {
        public WorldComponent_RobotRescueSync(World world)
            : base(world)
        {
        }

        public override void FinalizeInit(bool fromLoad)
        {
            base.FinalizeInit(fromLoad);
            RobotRescueWorkType.Sync();
        }
    }
}
