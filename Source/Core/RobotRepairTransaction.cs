// Robots Rework.
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using Verse;

namespace AIRobot
{
    /// <summary>
    /// A saved repair (or rebuild) request on a station: target robot (reference), exact ingredient quantities,
    /// delivered quantities and work progress. Delivered ingredients are consumed on delivery and refunded if the
    /// request is cancelled; completion (station.TryCompleteRepair) revalidates the target and applies the repair.
    /// Owned and deep-saved by its station (key "rrRepair").
    /// </summary>
    public class RobotRepairTransaction : IExposable
    {
        /// <summary>Minimum Crafting skill of a colonist who delivers or works a robot repair.</summary>
        public const int MinCraftingSkill = 5;

        public const float RepairWorkBase = 500f;

        public const float RepairWorkPerDamage = 2500f;

        public const float RebuildWork = 3000f;

        /// <summary>The robot being repaired (null for a rebuild).</summary>
        public X2_AIRobot target;

        public bool isRebuild;

        public List<ThingDefCountClass> required = new List<ThingDefCountClass>();

        public List<ThingDefCountClass> delivered = new List<ThingDefCountClass>();

        public float workDone;

        public float workTotal = RepairWorkBase;

        public int openedTick = -1;

        public static RobotRepairTransaction Create(X2_Building_AIRobotRechargeStation station, X2_AIRobot target, bool rebuild)
        {
            RobotRepairTransaction t = new RobotRepairTransaction
            {
                target = rebuild ? null : target,
                isRebuild = rebuild,
                openedTick = Find.TickManager?.TicksGame ?? 0
            };
            float damage = rebuild ? 1f : 1f - RobotRepairUtility.HealthOf(target);
            t.required = RobotRepairUtility.ComputeCosts(station?.Def2, rebuild ? 1f : RobotRepairUtility.CostShareOf(target));
            t.workTotal = rebuild ? RebuildWork : RepairWorkBase + RepairWorkPerDamage * Mathf.Clamp01(damage);
            return t;
        }

        public void ExposeData()
        {
            Scribe_References.Look(ref target, "target");
            Scribe_Values.Look(ref isRebuild, "isRebuild", false);
            Scribe_Collections.Look(ref required, "required", LookMode.Deep);
            Scribe_Collections.Look(ref delivered, "delivered", LookMode.Deep);
            Scribe_Values.Look(ref workDone, "workDone", 0f);
            Scribe_Values.Look(ref workTotal, "workTotal", RepairWorkBase);
            Scribe_Values.Look(ref openedTick, "openedTick", -1);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                required ??= new List<ThingDefCountClass>();
                delivered ??= new List<ThingDefCountClass>();
                required.RemoveAll(x => x?.thingDef == null);
                delivered.RemoveAll(x => x?.thingDef == null);
                if (workTotal <= 0f)
                {
                    workTotal = RepairWorkBase;
                }
            }
        }

        public int CountRequired(ThingDef def)
        {
            return CountIn(required, def);
        }

        public int CountDelivered(ThingDef def)
        {
            return CountIn(delivered, def);
        }

        /// <summary>How many of <paramref name="def"/> still have to be delivered.</summary>
        public int CountMissing(ThingDef def)
        {
            return Mathf.Max(0, CountRequired(def) - CountDelivered(def));
        }

        public bool AllDelivered
        {
            get
            {
                for (int i = 0; i < required.Count; i++)
                {
                    if (CountMissing(required[i].thingDef) > 0)
                    {
                        return false;
                    }
                }
                return true;
            }
        }

        public float WorkLeft => Mathf.Max(0f, workTotal - workDone);

        public bool WorkDone => workDone >= workTotal;

        public float WorkProgress => workTotal > 0f ? Mathf.Clamp01(workDone / workTotal) : 1f;

        /// <summary>Consumes up to the missing amount from <paramref name="thing"/> (split off and destroyed) and
        /// records it as delivered. Returns the number taken.</summary>
        public int AcceptDelivery(Thing thing)
        {
            if (thing == null || thing.Destroyed || thing.stackCount <= 0)
            {
                return 0;
            }
            int take = Mathf.Min(thing.stackCount, CountMissing(thing.def));
            if (take <= 0)
            {
                return 0;
            }
            ThingDef def = thing.def;
            Thing part = thing.SplitOff(take);
            if (!part.Destroyed)
            {
                part.Destroy();
            }
            AddTo(delivered, def, take);
            return take;
        }

        /// <summary>Adds repair work (already scaled by the worker's speed).</summary>
        public void DoWork(float amount)
        {
            if (amount > 0f)
            {
                workDone = Mathf.Min(workTotal, workDone + amount);
            }
        }

        /// <summary>Places every delivered ingredient back near <paramref name="cell"/> and forgets it.</summary>
        public void RefundDelivered(Map map, IntVec3 cell)
        {
            if (map != null && cell.IsValid)
            {
                for (int i = 0; i < delivered.Count; i++)
                {
                    RobotRefunds.SpawnStack(delivered[i].thingDef, delivered[i].count, map, cell);
                }
            }
            delivered.Clear();
        }

        /// <summary>Marks the delivered ingredients as used (they were consumed on delivery).</summary>
        public void Consume()
        {
            delivered.Clear();
            required.Clear();
        }

        /// <summary>"12/20 steel, 1/2 components; work 40 %" style status.</summary>
        public string StatusString()
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < required.Count; i++)
            {
                ThingDef def = required[i].thingDef;
                if (i > 0)
                {
                    sb.Append(", ");
                }
                sb.Append(CountDelivered(def)).Append('/').Append(required[i].count).Append(' ').Append(def.label);
            }
            if (sb.Length > 0)
            {
                sb.Append("; ");
            }
            sb.Append("RR_RepairWork".Translate(WorkProgress.ToStringPercent()).Resolve());
            return sb.ToString();
        }

        private static int CountIn(List<ThingDefCountClass> list, ThingDef def)
        {
            if (list == null || def == null)
            {
                return 0;
            }
            int sum = 0;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].thingDef == def)
                {
                    sum += list[i].count;
                }
            }
            return sum;
        }

        private static void AddTo(List<ThingDefCountClass> list, ThingDef def, int count)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].thingDef == def)
                {
                    list[i].count += count;
                    return;
                }
            }
            list.Add(new ThingDefCountClass(def, count));
        }
    }
}
