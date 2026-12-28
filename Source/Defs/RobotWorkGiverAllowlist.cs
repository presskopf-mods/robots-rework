// Robots Rework.
using System.Collections.Generic;
using RimWorld;
using Verse;

namespace AIRobot
{
    /// <summary>
    /// Mod extension on robot ThingDefs: work givers vanilla forbids to mechs (canBeDoneByMechs false) that this
    /// robot may still use. Read by <see cref="RobotWorkGiverPolicy"/>.
    /// </summary>
    public class RobotWorkGiverAllowlist : DefModExtension
    {
        public List<WorkGiverDef> allow = new List<WorkGiverDef>();

        /// <summary>True when <paramref name="robotDef"/> carries an allowlist that contains <paramref name="giver"/>.</summary>
        public static bool Allows(ThingDef robotDef, WorkGiverDef giver)
        {
            if (robotDef == null || giver == null || robotDef.modExtensions == null)
            {
                return false;
            }
            List<DefModExtension> exts = robotDef.modExtensions;
            for (int i = 0; i < exts.Count; i++)
            {
                if (exts[i] is RobotWorkGiverAllowlist list && list.allow != null && list.allow.Contains(giver))
                {
                    return true;
                }
            }
            return false;
        }

        public override IEnumerable<string> ConfigErrors()
        {
            foreach (string error in base.ConfigErrors())
            {
                yield return error;
            }
            if (allow == null || allow.Count == 0)
            {
                yield return "RobotWorkGiverAllowlist with an empty allow list";
            }
        }
    }
}
