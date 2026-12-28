// Robots Rework.
using Verse;

namespace AIRobot
{
    /// <summary>Drives <see cref="RobotMigration"/> after loading and remembers whether this game was already
    /// migrated from the old mods (key rrMigrationVersion; absent in old saves).</summary>
    public class GameComponent_RobotMigration : GameComponent
    {
        public const int CurrentVersion = 1;

        private int migrationVersion;

        public GameComponent_RobotMigration(Game game)
        {
            RobotMigration.Reset();
        }

        public override void ExposeData()
        {
            Scribe_Values.Look(ref migrationVersion, "rrMigrationVersion", 0);
        }

        public override void FinalizeInit()
        {
            // Before the migration: the robot defs must already list Achtung's rescue work type (if any), so its saved
            // priority is restored and a newly gained type is enabled.
            RobotRescueWorkType.Sync();
            RobotMigration.Run(legacyGame: migrationVersion < CurrentVersion);
            migrationVersion = CurrentVersion;
        }

        public override void StartedNewGame()
        {
            migrationVersion = CurrentVersion;
        }

        public override void GameComponentTick()
        {
            if (RobotMigration.HasPending)
            {
                RobotMigration.Run(legacyGame: false);
            }
        }
    }
}
