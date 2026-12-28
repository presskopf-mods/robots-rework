// Robots Rework.
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace AIRobot
{
    /// <summary>
    /// Robots never travel in caravans, shuttles or pods. The XML line
    /// <c>allowedOnCaravan false</c> on the robot race base closes everything that goes through
    /// <c>CaravanFormingUtility.AllSendablePawns</c> (form-caravan dialog, reform sweep, "add to caravan" gizmo,
    /// transport-pod, shuttle and portal dialogs). The routes that never read that flag are closed here, each by its own
    /// patch (separate TryApply names, so one vanilla change disables only that part):
    /// <list type="bullet">
    /// <item><b>caravan-create</b>: prefix on the canonical <c>CaravanExitMapUtility.ExitMapAndCreateCaravan(IEnumerable
    /// &lt;Pawn&gt;, Faction, PlanetTile, PlanetTile, PlanetTile, bool)</c> (the Direction8Way overload calls it). Vanilla
    /// transfers the passengers (<c>Caravan.AddPawn</c> takes a carried pawn along) before any <c>ExitMap</c> runs, so the
    /// guard has to act first: every pawn of the group that carries a robot drops it on its cell (the robot stays
    /// spawned on the map) and robots in the group are filtered out. <b>Empty group</b>: if nothing is left, the
    /// original is skipped and null is returned. Callers read in the 1.7 decompile: ForceReform and the debug "force
    /// reform" action only start it when a colonist-owner is among the pawns (and ignore the result), so the group
    /// cannot become empty there; CaravanFormingUtility.FormAndCreateCaravan (from the caravan lord and the form dialog)
    /// ignores the result; Dialog_FormCaravan.TryReformCaravan dereferences it but CheckForErrors demands an owner
    /// (CaravanUtility.IsOwner is false for a robot, which is not humanlike), so its group always keeps that owner;
    /// ExitMapAndJoinOrCreateCaravan passes the single exiting colonist. The empty case therefore only arises from other
    /// mods, which get null (no caravan, no robot lost) and a one-time warning instead of a caravan full of robots.</item>
    /// <item><b>caravan-join</b>: prefix on <c>ExitMapAndJoinOrCreateCaravan(Pawn, Rot4)</c>: a carried robot is dropped
    /// first (Caravan.AddPawn would take it along).</item>
    /// <item><b>pawn-exit</b>: prefix on <c>Pawn.ExitMap(bool, Rot4)</c> as the last guard for every other exit (pawn
    /// leaves with a robot in its arms; vanilla would pass the robot to the world pawns, where it is discarded): the
    /// robot is dropped, a message says so, the exit itself is never cancelled (a cancelled exit would be retried every
    /// tick by Goto/toil exits). A teleporting carrier (Farskip) keeps its load. A mod that overrides ExitMap without
    /// calling the base bypasses this guard.</item>
    /// <item><b>carry-to-exit</b>: postfix on <c>FloatMenuOptionProvider_CarryPawnToExit.GetSingleOptionFor(Pawn,
    /// FloatMenuContext)</c> removes the "carry to exit" option for robots.</item>
    /// <item><b>shuttle</b>: postfix on <c>CompShuttle.IsAllowed(Thing)</c> answers false for robots (it feeds
    /// IsAllowedNow, CarryToShuttle, the shuttle branch of "place in", TransporterUtility and EnterTransporter). A quest
    /// cannot demand a robot passenger.</item>
    /// <item><b>caravan-find</b>: postfix on <c>CaravanExitMapUtility.FindCaravanToJoinFor(Pawn)</c> answers null for
    /// robots (no "someone tries to join" confirmation, no map-removal blocking by a robot next to a caravan).</item>
    /// <item><b>carry-to-pod</b>: prefix on the private <c>FloatMenuOptionProvider_CarryingPawn.CarryToTransporter
    /// (Thing, FloatMenuContext, Pawn, out FloatMenuOption)</c>: no "place in" option for a carried robot (plain pods
    /// have no admission check at all).</item>
    /// </list>
    /// Gravship boarding stays allowed (not a caravan). A docked robot in a minified station travels as an item.
    /// Every body starts with a type test; these are rare calls.
    /// </summary>
    public static class Patch_CaravanGuard
    {
        public static PatchResult TryApplyCreate(Harmony harmony)
        {
            MethodInfo original = AccessTools.DeclaredMethod(typeof(CaravanExitMapUtility), "ExitMapAndCreateCaravan",
                new[] { typeof(IEnumerable<Pawn>), typeof(Faction), typeof(PlanetTile), typeof(PlanetTile), typeof(PlanetTile), typeof(bool) });
            if (original == null || original.ReturnType != typeof(Caravan) || !original.IsStatic)
            {
                return PatchResult.Failed("CaravanExitMapUtility.ExitMapAndCreateCaravan(IEnumerable<Pawn>, Faction, PlanetTile, PlanetTile, PlanetTile, bool) not found or changed");
            }
            harmony.Patch(original, prefix: new HarmonyMethod(typeof(Patch_CaravanGuard), nameof(CreatePrefix)));
            return PatchResult.Applied;
        }

        public static PatchResult TryApplyJoin(Harmony harmony)
        {
            MethodInfo original = AccessTools.DeclaredMethod(typeof(CaravanExitMapUtility), "ExitMapAndJoinOrCreateCaravan", new[] { typeof(Pawn), typeof(Rot4) });
            if (original == null || original.ReturnType != typeof(void) || !original.IsStatic)
            {
                return PatchResult.Failed("CaravanExitMapUtility.ExitMapAndJoinOrCreateCaravan(Pawn, Rot4) not found or changed");
            }
            harmony.Patch(original, prefix: new HarmonyMethod(typeof(Patch_CaravanGuard), nameof(JoinPrefix)));
            return PatchResult.Applied;
        }

        public static PatchResult TryApplyPawnExit(Harmony harmony)
        {
            MethodInfo original = AccessTools.DeclaredMethod(typeof(Pawn), "ExitMap", new[] { typeof(bool), typeof(Rot4) });
            if (original == null || original.ReturnType != typeof(void) || original.IsStatic)
            {
                return PatchResult.Failed("Pawn.ExitMap(bool, Rot4) not found or changed");
            }
            harmony.Patch(original, prefix: new HarmonyMethod(typeof(Patch_CaravanGuard), nameof(ExitMapPrefix)));
            return PatchResult.Applied;
        }

        public static PatchResult TryApplyCarryToExit(Harmony harmony)
        {
            MethodInfo original = AccessTools.DeclaredMethod(typeof(FloatMenuOptionProvider_CarryPawnToExit), "GetSingleOptionFor", new[] { typeof(Pawn), typeof(FloatMenuContext) });
            if (original == null || original.ReturnType != typeof(FloatMenuOption) || original.IsStatic)
            {
                return PatchResult.Failed("FloatMenuOptionProvider_CarryPawnToExit.GetSingleOptionFor(Pawn, FloatMenuContext) not found or changed");
            }
            harmony.Patch(original, postfix: new HarmonyMethod(typeof(Patch_CaravanGuard), nameof(CarryToExitPostfix)));
            return PatchResult.Applied;
        }

        public static PatchResult TryApplyShuttle(Harmony harmony)
        {
            MethodInfo original = AccessTools.DeclaredMethod(typeof(CompShuttle), "IsAllowed", new[] { typeof(Thing) });
            if (original == null || original.ReturnType != typeof(bool) || original.IsStatic)
            {
                return PatchResult.Failed("CompShuttle.IsAllowed(Thing) not found or changed");
            }
            harmony.Patch(original, postfix: new HarmonyMethod(typeof(Patch_CaravanGuard), nameof(ShuttlePostfix)));
            return PatchResult.Applied;
        }

        public static PatchResult TryApplyFindCaravan(Harmony harmony)
        {
            MethodInfo original = AccessTools.DeclaredMethod(typeof(CaravanExitMapUtility), "FindCaravanToJoinFor", new[] { typeof(Pawn) });
            if (original == null || original.ReturnType != typeof(Caravan) || !original.IsStatic)
            {
                return PatchResult.Failed("CaravanExitMapUtility.FindCaravanToJoinFor(Pawn) not found or changed");
            }
            harmony.Patch(original, postfix: new HarmonyMethod(typeof(Patch_CaravanGuard), nameof(FindCaravanPostfix)));
            return PatchResult.Applied;
        }

        public static PatchResult TryApplyCarryToPod(Harmony harmony)
        {
            MethodInfo original = AccessTools.DeclaredMethod(typeof(FloatMenuOptionProvider_CarryingPawn), "CarryToTransporter",
                new[] { typeof(Thing), typeof(FloatMenuContext), typeof(Pawn), typeof(FloatMenuOption).MakeByRefType() });
            if (original == null || original.ReturnType != typeof(bool) || original.IsStatic)
            {
                return PatchResult.Failed("FloatMenuOptionProvider_CarryingPawn.CarryToTransporter(Thing, FloatMenuContext, Pawn, out FloatMenuOption) not found or changed");
            }
            harmony.Patch(original, prefix: new HarmonyMethod(typeof(Patch_CaravanGuard), nameof(CarryToPodPrefix)));
            return PatchResult.Applied;
        }

        /// <summary>Drops a robot the carrier holds, on the carrier's cell. False when it carries no robot or the drop
        /// failed (logged once); the robot then stays carried.</summary>
        private static bool DropCarriedRobot(Pawn carrier)
        {
            Pawn_CarryTracker tracker = carrier.carryTracker;
            if (tracker == null || !(tracker.CarriedThing is X2_AIRobot robot) || carrier.MapHeld == null)
            {
                return false;
            }
            if (!tracker.TryDropCarriedThing(carrier.PositionHeld, ThingPlaceMode.Near, out Thing _))
            {
                RobotHarmony.WarnOnce("caravan-drop", "A carrier left the map while carrying a robot and the robot could not be put down; vanilla will take it along.");
                return false;
            }
            Messages.Message("RR_RobotDroppedAtExit".Translate(robot.LabelShort, carrier.LabelShort), robot, MessageTypeDefOf.NeutralEvent, historical: false);
            return true;
        }

        private static bool CreatePrefix(ref IEnumerable<Pawn> pawns, ref Caravan __result)
        {
            if (pawns == null)
            {
                return true;
            }
            // Copy first: the argument may be a live collection or a lazy query, and dropping a robot changes the map.
            List<Pawn> group = new List<Pawn>(pawns);
            bool changed = false;
            for (int i = group.Count - 1; i >= 0; i--)
            {
                Pawn pawn = group[i];
                if (pawn is X2_AIRobot)
                {
                    group.RemoveAt(i);
                    changed = true;
                }
                else if (pawn != null && DropCarriedRobot(pawn))
                {
                    changed = true;
                }
            }
            if (group.Count == 0 && changed)
            {
                RobotHarmony.WarnOnce("caravan-empty", "A caravan was about to be created from robots only; it was skipped (robots never travel in caravans).");
                __result = null;
                return false;
            }
            pawns = group;
            return true;
        }

        private static void JoinPrefix(Pawn pawn)
        {
            if (pawn != null)
            {
                DropCarriedRobot(pawn);
            }
        }

        private static void ExitMapPrefix(Pawn __instance)
        {
            if (__instance.carryTracker != null && !__instance.teleporting)
            {
                DropCarriedRobot(__instance);
            }
        }

        private static void CarryToExitPostfix(Pawn clickedPawn, ref FloatMenuOption __result)
        {
            if (__result != null && clickedPawn is X2_AIRobot)
            {
                __result = null;
            }
        }

        private static void ShuttlePostfix(Thing t, ref bool __result)
        {
            if (__result && t is X2_AIRobot)
            {
                __result = false;
            }
        }

        private static void FindCaravanPostfix(Pawn pawn, ref Caravan __result)
        {
            if (__result != null && pawn is X2_AIRobot)
            {
                __result = null;
            }
        }

        private static bool CarryToPodPrefix(Pawn carriedPawn, ref bool __result, ref FloatMenuOption option)
        {
            if (carriedPawn is X2_AIRobot)
            {
                option = null;
                __result = false;
                return false;
            }
            return true;
        }
    }
}
