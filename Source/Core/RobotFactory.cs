// Robots Rework. Derived from Misc. Robots (Haplo), CC BY-SA 4.0; see CREDITS.md.
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace AIRobot
{
    /// <summary>Creates robots: generated, set up (trackers, fixed skills, name, power core, full battery,
    /// vanilla work settings) and either returned unspawned or spawned. Used by stations and tests.</summary>
    public static class RobotFactory
    {
        /// <summary>A new, unspawned, fully set-up robot of <paramref name="kind"/>, or null.</summary>
        public static X2_AIRobot Generate(PawnKindDef kind, Faction faction)
        {
            if (kind == null)
            {
                Log.Error("[Robots Rework] RobotFactory.Generate called without a PawnKindDef.");
                return null;
            }
            faction ??= Faction.OfPlayerSilentFail;
            PawnGenerationRequest request = new PawnGenerationRequest(kind, faction, PawnGenerationContext.NonPlayer,
                forceGenerateNewPawn: true, canGeneratePawnRelations: false, colonistRelationChanceFactor: 0f,
                allowFood: false, allowAddictions: false, forceNoIdeo: true, forceNoBackstory: true, forceNoGear: true);
            Pawn pawn = PawnGenerator.GeneratePawn(request);
            if (pawn is not X2_AIRobot robot)
            {
                Log.Error("[Robots Rework] PawnKindDef " + kind.defName + " did not generate an AIRobot.X2_AIRobot (thingClass of race " + kind.race?.defName + "?).");
                if (pawn != null && !pawn.Destroyed)
                {
                    Find.WorldPawns.PassToWorld(pawn, PawnDiscardDecideMode.Discard);
                }
                return null;
            }
            SetUpNewRobot(robot);
            return robot;
        }

        public static X2_AIRobot Generate(string kindDefName, Faction faction)
        {
            PawnKindDef kind = DefDatabase<PawnKindDef>.GetNamedSilentFail(kindDefName);
            if (kind == null)
            {
                Log.Error("[Robots Rework] Unknown robot PawnKindDef " + kindDefName + ".");
                return null;
            }
            return Generate(kind, faction);
        }

        /// <summary>Generates and spawns a robot at (or near) <paramref name="cell"/>.</summary>
        public static X2_AIRobot Spawn(PawnKindDef kind, IntVec3 cell, Map map, Faction faction)
        {
            if (map == null)
            {
                return null;
            }
            X2_AIRobot robot = Generate(kind, faction);
            if (robot == null)
            {
                return null;
            }
            if (!cell.IsValid || !cell.InBounds(map) || !cell.Standable(map))
            {
                if (!CellFinder.TryFindRandomSpawnCellForPawnNear(cell.IsValid && cell.InBounds(map) ? cell : map.Center, map, out cell))
                {
                    cell = map.Center;
                }
            }
            GenSpawn.Spawn(robot, cell, map);
            return robot;
        }

        public static X2_AIRobot Spawn(string kindDefName, IntVec3 cell, Map map, Faction faction)
        {
            PawnKindDef kind = DefDatabase<PawnKindDef>.GetNamedSilentFail(kindDefName);
            if (kind == null)
            {
                Log.Error("[Robots Rework] Unknown robot PawnKindDef " + kindDefName + ".");
                return null;
            }
            return Spawn(kind, cell, map, faction);
        }

        /// <summary>Set-up of a freshly generated robot. Public for callers that generate pawns themselves.</summary>
        public static void SetUpNewRobot(X2_AIRobot robot)
        {
            robot.skillsInitialized = false;
            RobotSetup.EnsureTrackers(robot);
            if (robot.Name == null)
            {
                robot.Name = RobotNaming.NewName(robot);
            }
            RobotSetup.EnsureBattery(robot, 1f);
            robot.workDefaults ??= RobotSetup.DefaultWorkTypeNames(robot);
        }
    }
}
