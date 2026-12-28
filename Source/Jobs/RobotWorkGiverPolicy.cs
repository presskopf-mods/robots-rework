// Robots Rework.
using RimWorld;
using Verse;

namespace AIRobot
{
    /// <summary>
    /// Which work givers a robot may use. Vanilla forbids mechs the work givers with canBeDoneByMechs = false (strip,
    /// fermenting barrels, deep drilling, research, ...). The robots keep that rule, except for the givers their def
    /// allows through <see cref="RobotWorkGiverAllowlist"/>. The robot repair and recovery givers are for colonists only.
    /// Used by the transpiler on JobGiver_Work.PawnCanUseWorkGiver (automatic work) and by the forced-work float menu.
    /// </summary>
    public static class RobotWorkGiverPolicy
    {
        /// <summary>The replacement of the canBeDoneByMechs read: vanilla flag, or the robot's allowlist.</summary>
        public static bool CanBeDoneByMechs(Pawn pawn, WorkGiverDef def)
        {
            if (IsColonistOnly(def))
            {
                return false;
            }
            if (def.canBeDoneByMechs)
            {
                return true;
            }
            return pawn is X2_AIRobot robot && RobotWorkGiverAllowlist.Allows(robot.def, def);
        }

        /// <summary>Argument order of the transpiled call site (the work giver def is already on the stack).</summary>
        public static bool CanBeDoneByMechsAtCallSite(WorkGiverDef def, Pawn pawn)
        {
            return CanBeDoneByMechs(pawn, def);
        }

        public static bool CanUseWorkGiver(Pawn pawn, WorkGiverDef def)
        {
            if (pawn.WorkTagIsDisabled(def.workTags))
            {
                return false;
            }
            var required = def.requiredCapacities;
            for (int i = 0; required != null && i < required.Count; i++)
            {
                if (!pawn.health.capacities.CapableOf(required[i]))
                {
                    return false;
                }
            }
            if (def.workType is WorkTypeDef type && pawn.WorkTypeIsDisabled(type))
            {
                return false;
            }
            if (pawn.RaceProps.IsMechanoid && !CanBeDoneByMechs(pawn, def))
            {
                return false;
            }
            return pawn.IsColonyMech || pawn.IsColonySubhuman || pawn.IsColonist || def.nonColonistsCanDo;
        }

        private static bool IsColonistOnly(WorkGiverDef def)
        {
            System.Type giver = def.giverClass;
            return giver == typeof(X2_WorkGiver_AIRobot_RepairRobot) || giver == typeof(WorkGiver_DeliverRepair)
                || giver == typeof(WorkGiver_RecoverShutDownRobot);
        }
    }
}
