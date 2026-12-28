// Robots Rework. Save-contract type of Misc. Robots (Haplo), CC BY-SA 4.0; see CREDITS.md.
using RimWorld;
using Verse;

namespace AIRobot
{
    /// <summary>
    /// Legacy debug building of Misc. Robots that spawned a hauler robot and removed itself. Converts the same way
    /// once after loading. <see cref="CreateRobot(string, IntVec3, Map, Faction)"/> stays public for tests.
    /// </summary>
    public class X2_Building_AIRobotCreator : Building
    {
        public const string DefaultRobotKind = "AIRobot_Hauler";

        private bool converted;

        public override void ExposeData()
        {
            base.ExposeData();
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

        internal bool ConvertLegacy()
        {
            if (converted || Destroyed)
            {
                return false;
            }
            converted = true;
            if (Spawned)
            {
                CreateRobot(DefaultRobotKind, Position, Map, Faction ?? Faction.OfPlayerSilentFail);
            }
            Destroy();
            return true;
        }

        /// <summary>Generates and spawns a fully set-up robot (see <see cref="RobotFactory"/>).</summary>
        public static X2_AIRobot CreateRobot(string pawnKindDefName, IntVec3 position, Map map, Faction faction)
        {
            return RobotFactory.Spawn(pawnKindDefName, position, map, faction);
        }
    }
}
