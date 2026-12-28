// Robots Rework. Save-contract type of Misc. Robots (Haplo), CC BY-SA 4.0; see CREDITS.md.
using Verse;

namespace AIRobot
{
    /// <summary>
    /// Legacy wreck of a destroyed robot (older Misc. Robots saves). Converts once after loading: its station
    /// records the robot as destroyed (rebuild available), the old refunds are left and the wreck is removed.
    /// </summary>
    public class X2_AIRobot_disabled : Building
    {
        public X2_Building_AIRobotRechargeStation rechargeStation;

        private bool converted;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref rechargeStation, "rechargestation");
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                RobotMigration.RegisterLegacyThing(this);
            }
        }

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            if (!respawningAfterLoad)
            {
                RobotMigration.RegisterLegacyThing(this);
            }
        }

        protected override void Tick()
        {
            base.Tick();
            ConvertLegacy();
        }

        public override void TickRare()
        {
            base.TickRare();
            ConvertLegacy();
        }

        public override void TickLong()
        {
            base.TickLong();
            ConvertLegacy();
        }

        /// <summary>Idempotent conversion; true when something was converted.</summary>
        internal bool ConvertLegacy()
        {
            if (converted || Destroyed)
            {
                return false;
            }
            converted = true;
            if (rechargeStation != null && !rechargeStation.Destroyed)
            {
                rechargeStation.Notify_LegacyWreck();
            }
            if (Spawned)
            {
                RobotRefunds.SpawnRefunds(rechargeStation?.Def2, def, Map, Position);
            }
            Destroy();
            return true;
        }
    }
}
