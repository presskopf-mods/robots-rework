// Robots Rework.
using System.Collections.Generic;
using RimWorld;
using Verse;

namespace AIRobot
{
    /// <summary>Apply the player's current mech labour precepts to robot work speed.</summary>
    public class StatPart_RobotIdeoMechOffset : StatPart
    {
        /// <summary>The offset stat whose precept values are summed (WorkSpeedGlobalOffsetMech), set from XML.</summary>
        public StatDef stat;

        public override void TransformValue(StatRequest req, ref float val)
        {
            val += TotalOffset(req);
        }

        public override string ExplanationPart(StatRequest req)
        {
            float offset = TotalOffset(req);
            if (offset == 0f)
            {
                return null;
            }
            string sign = offset > 0f ? "+" : "";
            return "RR_StatPart_IdeoMechOffset".Translate() + ": " + sign + offset.ToStringPercent();
        }

        public override IEnumerable<string> ConfigErrors()
        {
            foreach (string error in base.ConfigErrors())
            {
                yield return error;
            }
            if (stat == null)
            {
                yield return "StatPart_RobotIdeoMechOffset without a stat";
            }
        }

        private float TotalOffset(StatRequest req)
        {
            if (!ModsConfig.IdeologyActive || stat == null || req.Thing is not X2_AIRobot robot)
            {
                return 0f;
            }
            Faction faction = robot.Faction;
            if (faction?.IsPlayer != true || faction.ideos?.PrimaryIdeo is not Ideo primary)
            {
                return 0f;
            }
            float total = 0f;
            foreach (Precept precept in primary.PreceptsListForReading)
            {
                total += precept.def.statOffsets.GetStatOffsetFromList(stat);
            }
            return total;
        }
    }
}
