// Robots Rework. Repair rules derived from Misc. Robots (Haplo), CC BY-SA 4.0; see CREDITS.md.
using System.Collections.Generic;
using System.Text;
using RimWorld;
using UnityEngine;
using Verse;

namespace AIRobot
{
    /// <summary>Repair cost computation, in-place restoration and the slow self-repair of docked robots.</summary>
    public static class RobotRepairUtility
    {
        /// <summary>Severity healed per self-repair step (every 300 ticks) times the robot's health scale
        /// (Misc. Robots: 22 x 0.1 x 0.25).</summary>
        public const float SelfRepairPerStep = 0.55f;

        public const float MissingPartCostShare = 0.25f;

        public static float HealthOf(Pawn robot)
        {
            if (robot?.health?.summaryHealth == null || robot.Dead)
            {
                return 0f;
            }
            return robot.health.summaryHealth.SummaryHealthPercent;
        }

        /// <summary>The share of the full repair cost a repair takes: the missing health, and at least a quarter when a part
        /// is missing. The game's health value counts injuries only, so a lost arm alone would cost nothing.</summary>
        public static float CostShareOf(Pawn robot)
        {
            float damage = 1f - HealthOf(robot);
            List<Hediff> hediffs = robot?.health?.hediffSet?.hediffs;
            if (hediffs != null && hediffs.Exists(h => h is Hediff_MissingPart))
            {
                damage = Mathf.Max(damage, MissingPartCostShare);
            }
            return damage;
        }

        /// <summary>True when the robot has injuries or missing parts.</summary>
        public static bool NeedsRepair(Pawn robot)
        {
            if (robot?.health?.hediffSet == null || robot.Dead)
            {
                return false;
            }
            List<Hediff> hediffs = robot.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                if (IsDamage(hediffs[i]))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Injuries and missing parts; never the power core, the shutdown marker, implants or other
        /// non-damage hediffs.</summary>
        public static bool IsDamage(Hediff hediff)
        {
            if (hediff == null || hediff.def == AIRobotDefOf.AIRobot_PowerCore || hediff.def == AIRobotDefOf.AIRobot_Shutdown)
            {
                return false;
            }
            return hediff is Hediff_Injury || hediff is Hediff_MissingPart;
        }

        /// <summary>
        /// Exact quantities for a repair of <paramref name="damage"/> (0..1): robotRepairCosts x damage, matrices
        /// rounded up, other ingredients rounded to the nearest unit, zeros dropped. Fallback without repair costs:
        /// 60 % of the station's build cost, else 45 steel and 3 components (Misc. Robots).
        /// </summary>
        public static List<ThingDefCountClass> ComputeCosts(X2_ThingDef_AIRobot_Building_RechargeStation stationDef, float damage)
        {
            List<ThingDefCountClass> result = new List<ThingDefCountClass>();
            damage = Mathf.Clamp01(damage);
            if (damage <= 0f)
            {
                return result;
            }
            List<ThingDefCountClass> source = stationDef?.robotRepairCosts;
            float factor = 1f;
            if (source == null || source.Count == 0)
            {
                source = stationDef?.costList;
                factor = 0.6f;
            }
            if (source == null || source.Count == 0)
            {
                source = new List<ThingDefCountClass>
                {
                    new ThingDefCountClass(ThingDefOf.Steel, 45),
                    new ThingDefCountClass(ThingDefOf.ComponentIndustrial, 3)
                };
                factor = 1f;
            }
            for (int i = 0; i < source.Count; i++)
            {
                ThingDefCountClass entry = source[i];
                if (entry?.thingDef == null || entry.count <= 0)
                {
                    continue;
                }
                float exact = entry.count * factor * damage;
                int count = IsMatrix(entry.thingDef) ? Mathf.CeilToInt(exact - 0.0001f) : Mathf.RoundToInt(exact);
                if (count > 0)
                {
                    result.Add(new ThingDefCountClass(entry.thingDef, count));
                }
            }
            return result;
        }

        public static bool IsMatrix(ThingDef def)
        {
            if (def == null)
            {
                return false;
            }
            if (def.thingCategories != null)
            {
                for (int i = 0; i < def.thingCategories.Count; i++)
                {
                    if (def.thingCategories[i]?.defName == "RPP_Matrices")
                    {
                        return true;
                    }
                }
            }
            return def.defName.StartsWith("RPP_Matrix_", System.StringComparison.Ordinal);
        }

        /// <summary>Heals every injury and restores every missing part in place. Power core, shutdown marker,
        /// implants, added parts and other mods' hediffs stay. Name, area, work, inventory and records are untouched.</summary>
        public static int RestoreFully(Pawn robot)
        {
            if (robot?.health?.hediffSet == null || robot.Dead)
            {
                return 0;
            }
            int removed = 0;
            List<Hediff> hediffs = robot.health.hediffSet.hediffs;
            for (int i = hediffs.Count - 1; i >= 0; i--)
            {
                if (i < hediffs.Count && IsDamage(hediffs[i]))
                {
                    robot.health.RemoveHediff(hediffs[i]);
                    removed++;
                }
            }
            robot.health.Notify_HediffChanged(null);
            return removed;
        }

        /// <summary>One slow self-repair step: heals the first healable (non-permanent, severity above 0) injury and
        /// removes it once healed. The removal matters for docked robots: vanilla drops healed hediffs only in the
        /// health tick, which never runs for a robot suspended in its station, so a healed injury left at severity 0
        /// would be picked again on every step. No allocations.</summary>
        public static bool SelfRepairStep(Pawn robot)
        {
            if (robot?.health?.hediffSet == null || robot.Dead)
            {
                return false;
            }
            List<Hediff> hediffs = robot.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                if (hediffs[i] is Hediff_Injury injury && !injury.IsPermanent() && injury.Severity > 0f)
                {
                    injury.Heal(SelfRepairPerStep * robot.HealthScale);
                    if (injury.ShouldRemove && robot.health.hediffSet.hediffs.Contains(injury))
                    {
                        robot.health.RemoveHediff(injury);
                    }
                    return true;
                }
            }
            return false;
        }

        /// <summary>"12x Steel, 1x Component" list for gizmo descriptions.</summary>
        public static string CostString(List<ThingDefCountClass> costs)
        {
            if (costs == null || costs.Count == 0)
            {
                return "RR_RepairFree".Translate();
            }
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < costs.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append(", ");
                }
                sb.Append(costs[i].count).Append("x ").Append(costs[i].thingDef.LabelCap);
            }
            return sb.ToString();
        }

        /// <summary>Colonists on <paramref name="map"/> able to repair robots (Crafting skill threshold).</summary>
        public static string PossibleRepairersString(Map map)
        {
            if (map == null)
            {
                return string.Empty;
            }
            StringBuilder sb = new StringBuilder();
            List<Pawn> colonists = map.mapPawns.FreeColonistsSpawned;
            for (int i = 0; i < colonists.Count; i++)
            {
                Pawn p = colonists[i];
                if (p.skills != null && !p.skills.GetSkill(SkillDefOf.Crafting).TotallyDisabled && p.skills.GetSkill(SkillDefOf.Crafting).Level >= RobotRepairTransaction.MinCraftingSkill)
                {
                    if (sb.Length > 0)
                    {
                        sb.Append(", ");
                    }
                    sb.Append(p.LabelShortCap);
                }
            }
            if (sb.Length == 0)
            {
                return "RR_NoRepairers".Translate(RobotRepairTransaction.MinCraftingSkill);
            }
            return "RR_Repairers".Translate(RobotRepairTransaction.MinCraftingSkill, sb.ToString());
        }
    }
}
