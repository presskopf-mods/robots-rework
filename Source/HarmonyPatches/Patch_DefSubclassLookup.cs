// Robots Rework.
using System;
using System.Reflection;
using HarmonyLib;
using Verse;

namespace AIRobot
{
    /// <summary>
    /// Def lookups by the robot def subclasses. Saved tales store a def as name + runtime type
    /// (TaleData_Def: "defType" = def.GetType()), so a station's construction tale is saved with
    /// AIRobot.X2_ThingDef_AIRobot_Building_RechargeStation. On load GenDefDatabase.GetDef asks
    /// DefDatabase&lt;that subclass&gt;, which vanilla never fills (a ThingDef subclass has no database of its own,
    /// GenDefDatabase.AllDefTypesWithDatabases), so every such tale logged "Failed to find ... There are 0 defs of
    /// this type loaded" and lost its def (one per station built; the old mods had the
    /// same noise). The prefix answers lookups for the two robot def classes from DefDatabase&lt;ThingDef&gt; when the
    /// def found there really is of the requested class; anything else, and every other type, goes to vanilla
    /// unchanged (one type comparison). Nothing is added to the subclass databases (DefDatabase.Add would rewrite
    /// def.index and corrupt the ThingDef indices).
    /// </summary>
    public static class Patch_DefSubclassLookup
    {
        public static PatchResult TryApply(Harmony harmony)
        {
            MethodInfo target = AccessTools.Method(typeof(GenDefDatabase), "GetDef", new[] { typeof(Type), typeof(string), typeof(bool) });
            if (target == null || !target.IsStatic || target.ReturnType != typeof(Def))
            {
                return PatchResult.Failed("GenDefDatabase.GetDef(Type, string, bool) not found or changed");
            }
            harmony.Patch(target, prefix: new HarmonyMethod(typeof(Patch_DefSubclassLookup), nameof(Prefix)));
            return PatchResult.Applied;
        }

        private static bool Prefix(Type defType, string defName, ref Def __result)
        {
            if (defType != typeof(X2_ThingDef_AIRobot_Building_RechargeStation) && defType != typeof(X2_ThingDef_AIRobot))
            {
                return true;
            }
            if (defName == null)
            {
                return true;
            }
            ThingDef found = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            if (found == null || !defType.IsInstanceOfType(found))
            {
                return true;
            }
            __result = found;
            return false;
        }
    }
}
