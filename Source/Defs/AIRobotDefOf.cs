// Robots Rework.
using RimWorld;
using Verse;

namespace AIRobot
{
    /// <summary>The Robots Rework defs referenced from code. Kept JobDefs of the old mods are included so the
    /// core never references driver classes.</summary>
    [DefOf]
    public static class AIRobotDefOf
    {
        public static HediffDef AIRobot_PowerCore;

        public static HediffDef AIRobot_Shutdown;

        public static JobDef AIRobot_SelfShutdown;

        public static JobDef AIRobot_RecoverRobot;

        public static JobDef AIRobot_DeliverRepairIngredients;

        public static JobDef AIRobot_WorkRepair;

        public static JobDef AIRobot_GoRecharge;

        public static JobDef AIRobot_GoDespawn;

        public static JobDef AIRobot_GoAndWait;

        public static ThingDef AIRobot_MinifiedRechargeStation;

        static AIRobotDefOf()
        {
            DefOfHelper.EnsureInitializedInCtor(typeof(AIRobotDefOf));
        }
    }
}
