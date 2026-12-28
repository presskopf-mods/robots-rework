// Robots Rework.
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Verse;

namespace AIRobot
{
    /// <summary>
    /// Pick Up And Haul. The mod remembers in a comp what a pawn has hauled into its inventory, and gives that comp only
    /// to things of the class Pawn; robots have their own class. One decision at startup, by the comp's type, so it holds
    /// for the original and for every fork that keeps the type: if it is loaded, every robot def carries the comp exactly
    /// once and robots empty their inventory (<see cref="ThinkNode_ConditionalRobotHasInventory"/>,
    /// <see cref="ThinkNode_RobotUnloadBeforeIdle"/>); if not, neither, and a robot keeps what it carries.
    /// </summary>
    public static class PickUpAndHaulSupport
    {
        private const string CompTypeName = "PickUpAndHaul.CompHauledToInventory";

        private const string UnloadTypeName = "PickUpAndHaul.PawnUnloadChecker";

        private static Action<Pawn, bool> requestUnload;

        /// <summary>Robots can haul into their inventory and have to unload it.</summary>
        public static bool Active { get; private set; }

        /// <summary>Runs once after all defs are loaded and before any pawn exists.</summary>
        public static PatchResult Apply()
        {
            Type compType = GenTypes.GetTypeInAnyAssembly(CompTypeName);
            if (compType == null)
            {
                return PatchResult.Absent("Pick Up And Haul");
            }
            if (!typeof(ThingComp).IsAssignableFrom(compType) || compType.IsAbstract)
            {
                return PatchResult.Failed(CompTypeName + " is not a usable comp");
            }
            MethodInfo unload = AccessTools.DeclaredMethod(GenTypes.GetTypeInAnyAssembly(UnloadTypeName) ?? typeof(object),
                "CheckIfPawnShouldUnloadInventory", new[] { typeof(Pawn), typeof(bool) });
            if (unload == null || !unload.IsStatic || unload.ReturnType != typeof(void))
            {
                return PatchResult.Failed(UnloadTypeName + ".CheckIfPawnShouldUnloadInventory(Pawn, bool) not found or changed; robots do not use the mod, because they could not empty their inventory");
            }
            requestUnload = (Action<Pawn, bool>)Delegate.CreateDelegate(typeof(Action<Pawn, bool>), unload);
            int robots = 0;
            int duplicates = 0;
            List<ThingDef> defs = DefDatabase<ThingDef>.AllDefsListForReading;
            for (int i = 0; i < defs.Count; i++)
            {
                if (defs[i] is X2_ThingDef_AIRobot robot)
                {
                    robots++;
                    duplicates += EnsureOne(robot, compType);
                }
            }
            Active = true;
            return PatchResult.AppliedWith(robots + " robots" + (duplicates > 0 ? ", " + duplicates + " duplicate comps removed" : ""));
        }

        /// <summary>The mod puts an unload job at the front of the pawn's queue, if the pawn carries something it hauled.</summary>
        public static void RequestUnload(Pawn pawn)
        {
            requestUnload(pawn, true);
        }

        /// <summary>Gives the def the comp, or removes all but the first. Returns how many were removed.</summary>
        public static int EnsureOne(ThingDef def, Type compType)
        {
            int first = def.comps.FindIndex(c => c.compClass == compType);
            if (first < 0)
            {
                def.comps.Add(new CompProperties(compType));
                return 0;
            }
            int removed = 0;
            for (int i = def.comps.Count - 1; i > first; i--)
            {
                if (def.comps[i].compClass == compType)
                {
                    def.comps.RemoveAt(i);
                    removed++;
                }
            }
            return removed;
        }
    }
}
