// Robots Rework.
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace AIRobot
{
    /// <summary>
    /// Gravship launch and shut-down robots. RitualBehaviorWorker_GravshipLaunch.TryExecuteOn puts
    /// every spawned, non-downed colony mech into the grav engine's pawnsToBoard, shut-down robots included; such a
    /// robot never boards (it lies down) and the ritual stage waits for it forever. The postfix removes robots that are
    /// shut down (or lying down to shut down) from the list right after vanilla filled it. Robots that shut down later
    /// leave the list in X2_AIRobot.EnterShutdown, the constant tree never lets a shut-down robot board, and the load
    /// migration cleans a restored list. Early-out: an empty list or no robot in it.
    /// Launch during a threat: with "board colony mechs" on, robots the threat keeps in stations that are not
    /// on the ship are released (exempt) and added to the list; vanilla fills it from spawned pawns only, so they would be
    /// left behind (and lost with an abandoned map). Robots in stations on the ship fly docked, as before. When the ritual
    /// ends without them aboard (cancelled, failed boarding), the Cleanup postfix takes the exemption back.
    /// </summary>
    public static class Patch_GravshipLaunchShutdown
    {
        private static readonly Predicate<Pawn> IsShutDownRobot = static p => p is X2_AIRobot { IsShutDownOrShuttingDown: true };

        public static PatchResult TryApply(Harmony harmony)
        {
            if (!ModsConfig.OdysseyActive)
            {
                return PatchResult.Absent("Odyssey");
            }
            MethodInfo original = AccessTools.DeclaredMethod(typeof(RitualBehaviorWorker_GravshipLaunch), "TryExecuteOn",
                new[] { typeof(TargetInfo), typeof(Pawn), typeof(Precept_Ritual), typeof(RitualObligation), typeof(RitualRoleAssignments), typeof(bool) });
            if (original == null || original.ReturnType != typeof(void) || original.IsStatic)
            {
                return PatchResult.Failed("RitualBehaviorWorker_GravshipLaunch.TryExecuteOn(TargetInfo, Pawn, Precept_Ritual, RitualObligation, RitualRoleAssignments, bool) not found or changed");
            }
            FieldInfo boarding = AccessTools.Field(typeof(Building_GravEngine), "pawnsToBoard");
            FieldInfo engine = AccessTools.Field(typeof(CompGravshipFacility), "engine");
            if (boarding == null || boarding.FieldType != typeof(HashSet<Pawn>) || engine == null || engine.FieldType != typeof(Building_GravEngine))
            {
                return PatchResult.Failed("Building_GravEngine.pawnsToBoard or CompGravshipFacility.engine not found or changed");
            }
            harmony.Patch(original, postfix: new HarmonyMethod(typeof(Patch_GravshipLaunchShutdown), nameof(Postfix)));
            // Boarding exemptions are taken back when the ritual ends without the robot aboard (cancelled launch, failed
            // boarding). Without this patch boarding still works; the exemption then ends with the all-clear.
            MethodInfo cleanup = AccessTools.DeclaredMethod(typeof(RitualBehaviorWorker_GravshipLaunch), "Cleanup", new[] { typeof(LordJob_Ritual) });
            if (cleanup == null || cleanup.ReturnType != typeof(void) || cleanup.IsStatic)
            {
                return PatchResult.FellBack("RitualBehaviorWorker_GravshipLaunch.Cleanup(LordJob_Ritual) not found or changed; boarding exemptions end with the all-clear");
            }
            harmony.Patch(cleanup, postfix: new HarmonyMethod(typeof(Patch_GravshipLaunchShutdown), nameof(CleanupPostfix)));
            return PatchResult.Applied;
        }

        // Robots released for boarding during a threat (exempt) and the map they were released on; transient.
        private static readonly List<X2_AIRobot> releasedForBoarding = new List<X2_AIRobot>();

        private static Map releasedOn;

        /// <summary>The ritual ended: robots released for boarding that are still on the departure map and not aboard
        /// (not on the ship's substructure) lose the exemption, so they shelter again. Robots aboard keep it until they
        /// land (a new spawn ends it).</summary>
        private static void CleanupPostfix(LordJob_Ritual ritual)
        {
            if (releasedForBoarding.Count == 0)
            {
                return;
            }
            Building_GravEngine engine = ritual?.selectedTarget.Thing?.TryGetComp<CompPilotConsole>()?.engine;
            for (int i = 0; i < releasedForBoarding.Count; i++)
            {
                X2_AIRobot robot = releasedForBoarding[i];
                if (robot == null || robot.Destroyed || !robot.Spawned || robot.Map != releasedOn)
                {
                    continue;
                }
                if (engine != null && engine.Spawned && engine.Map == robot.Map && engine.OnValidSubstructure(robot))
                {
                    continue;
                }
                robot.ClearShelterExempt();
            }
            releasedForBoarding.Clear();
            releasedOn = null;
        }

        private static void Postfix(RitualBehaviorWorker_GravshipLaunch __instance, TargetInfo target)
        {
            Building_GravEngine engine = target.Thing?.TryGetComp<CompPilotConsole>()?.engine;
            HashSet<Pawn> boarding = engine?.pawnsToBoard;
            if (boarding == null)
            {
                return;
            }
            if (boarding.Count > 0)
            {
                boarding.RemoveWhere(IsShutDownRobot);
            }
            if (__instance != null && __instance.boardColonyMechs && ModsConfig.BiotechActive && target.Map != null && RobotShelter.ThreatActive(target.Map))
            {
                BoardHeldRobots(engine, boarding, target.Map);
            }
        }

        private static void BoardHeldRobots(Building_GravEngine engine, HashSet<Pawn> boarding, Map map)
        {
            List<X2_Building_AIRobotRechargeStation> stations = MapComponent_Robots.For(map)?.Stations;
            if (stations == null)
            {
                return;
            }
            // Releasing despawns nothing from this list (stations stay spawned), but iterate a copy to be safe.
            X2_Building_AIRobotRechargeStation[] copy = stations.ToArray();
            for (int i = 0; i < copy.Length; i++)
            {
                X2_Building_AIRobotRechargeStation station = copy[i];
                if (station == null || station.Faction != Faction.OfPlayer || engine.OnValidSubstructure(station))
                {
                    continue;
                }
                X2_AIRobot released = station.ReleaseForGravshipBoarding();
                if (released != null)
                {
                    boarding.Add(released);
                    releasedForBoarding.Add(released);
                    releasedOn = map;
                }
            }
        }
    }
}
