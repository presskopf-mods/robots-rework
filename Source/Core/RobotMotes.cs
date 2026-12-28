// Robots Rework. Derived from Misc. Robots (Haplo), CC BY-SA 4.0; see CREDITS.md.
using UnityEngine;
using Verse;

namespace AIRobot
{
    /// <summary>Battery and "no robot" motes over stations (mote defs kept from Misc. Robots).</summary>
    public static class RobotMotes
    {
        private static ThingDef batteryRed;

        private static ThingDef batteryYellow;

        private static ThingDef batteryYellowYellow;

        private static ThingDef batteryGreen;

        private static ThingDef noRobotSign;

        private static bool resolved;

        private static void Resolve()
        {
            if (resolved)
            {
                return;
            }
            resolved = true;
            batteryRed = DefDatabase<ThingDef>.GetNamedSilentFail("Mote_BatteryRed");
            batteryYellow = DefDatabase<ThingDef>.GetNamedSilentFail("Mote_BatteryYellow");
            batteryYellowYellow = DefDatabase<ThingDef>.GetNamedSilentFail("Mote_BatteryYellowYellow");
            batteryGreen = DefDatabase<ThingDef>.GetNamedSilentFail("Mote_BatteryGreen");
            noRobotSign = DefDatabase<ThingDef>.GetNamedSilentFail("Mote_NoRobotSign");
        }

        /// <summary>Throws the battery mote matching <paramref name="level"/> (nothing when full).</summary>
        public static void ThrowBattery(IntVec3 cell, Map map, float level)
        {
            if (level > 0.99f || map == null)
            {
                return;
            }
            Resolve();
            ThingDef moteDef = level > 0.9f ? batteryGreen : level > 0.7f ? batteryYellowYellow : level > 0.35f ? batteryYellow : batteryRed;
            Throw(moteDef, cell, map, 0.8f, 0.35f, 0.55f);
        }

        public static void ThrowNoRobot(IntVec3 cell, Map map)
        {
            if (map == null)
            {
                return;
            }
            Resolve();
            Throw(noRobotSign, cell, map, 0.8f, 0.15f, 0.35f);
        }

        private static void Throw(ThingDef moteDef, IntVec3 cell, Map map, float scale, float minSpeed, float maxSpeed)
        {
            if (moteDef != null && RimWorld.MoteMaker.MakeStaticMote(cell, map, moteDef, scale) is MoteThrown sign)
            {
                sign.SetVelocity(Rand.Range(20f, 50f), Rand.Range(minSpeed, maxSpeed));
            }
        }
    }
}
