// Robots Rework.
using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;

namespace AIRobot
{
    /// <summary>Offer direct work orders from the selected robot's eligible scanners.</summary>
    public class FloatMenuOptionProvider_RobotWork : FloatMenuOptionProvider
    {
        protected override bool Drafted => true;
        protected override bool Undrafted => true;
        protected override bool Multiselect => false;
        protected override bool MechanoidCanDo => true;
        protected override bool CanSelfTarget => true;

        private readonly HashSet<string> labels = new HashSet<string>();
        private readonly HashSet<WorkGiverDef> failed = new HashSet<WorkGiverDef>();
        private readonly Dictionary<WorkGiverDef, HashSet<int>> listedThings = new Dictionary<WorkGiverDef, HashSet<int>>();

        public override bool SelectedPawnValid(Pawn pawn, FloatMenuContext context)
        {
            return context.allSelectedPawns.Count == 1 && pawn is X2_AIRobot && pawn.Faction?.IsPlayer == true
                && base.SelectedPawnValid(pawn, context);
        }

        public override IEnumerable<FloatMenuOption> GetOptions(FloatMenuContext context)
        {
            labels.Clear();
            failed.Clear();
            listedThings.Clear();
            return Offers(context, null);
        }

        public override IEnumerable<FloatMenuOption> GetOptionsFor(Thing clickedThing, FloatMenuContext context)
        {
            return Offers(context, clickedThing);
        }

        private IEnumerable<FloatMenuOption> Offers(FloatMenuContext context, Thing thing)
        {
            if (context.FirstSelectedPawn is not X2_AIRobot robot || !SelectedPawnValid(robot, context))
            {
                yield break;
            }
            if (robot.IsShutDown)
            {
                if (thing == null)
                {
                    yield return new FloatMenuOption("RR_Job_CannotOrderShutDown".Translate(robot.LabelShortCap), null);
                }
                yield break;
            }
            if (robot.workSettings?.EverWork != true)
            {
                yield break;
            }

            LocalTargetInfo target = thing == null ? new LocalTargetInfo(context.ClickedCell) : thing;
            Dictionary<Def, FloatMenuOption> choices = new Dictionary<Def, FloatMenuOption>();
            foreach (WorkTypeDef type in WorkTypeDefsUtility.WorkTypeDefsInPriorityOrder)
            {
                foreach (WorkGiverDef def in type.workGiversByPriority)
                {
                    if (!def.directOrderable || failed.Contains(def) || (thing == null ? !def.scanCells : !def.scanThings))
                    {
                        continue;
                    }
                    // A shared slot lets the first order replace the first refusal.
                    Def slot = thing == null ? def : (Def)def.equivalenceGroup ?? def;
                    if (choices.TryGetValue(slot, out FloatMenuOption previous) && !previous.Disabled)
                    {
                        continue;
                    }
                    try
                    {
                        JobFailReason.Clear();
                        if (!RobotWorkGiverPolicy.CanUseWorkGiver(robot, def) || def.Worker is not WorkGiver_Scanner scanner
                            || scanner.ShouldSkip(robot, forced: true))
                        {
                            continue;
                        }
                        FloatMenuOption option = Offer(robot, scanner, target, context.ClickedCell);
                        if (option != null && (previous == null || !option.Disabled))
                        {
                            choices[slot] = FloatMenuUtility.DecoratePrioritizedTask(option, robot, target);
                        }
                    }
                    catch (Exception ex)
                    {
                        failed.Add(def);
                        Log.Error("[Robots Rework] Cannot offer " + def.defName + ": " + ex);
                    }
                }
            }
            foreach (FloatMenuOption choice in choices.Values)
            {
                if (labels.Add(choice.Label))
                {
                    yield return choice;
                }
            }
        }

        private bool ListsThing(Pawn robot, WorkGiver_Scanner scanner, Thing thing)
        {
            ThingRequest request = scanner.PotentialWorkThingRequest;
            if (!request.IsUndefined && request.Accepts(thing))
            {
                return true;
            }
            // Keep only IDs so a menu cannot keep the map alive.
            if (!listedThings.TryGetValue(scanner.def, out HashSet<int> ids))
            {
                IEnumerable<Thing> targets = scanner.PotentialWorkThingsGlobal(robot);
                ids = targets?.Select(t => t.thingIDNumber).ToHashSet();
                listedThings.Add(scanner.def, ids);
            }
            return ids != null && ids.Contains(thing.thingIDNumber);
        }

        private FloatMenuOption Offer(Pawn robot, WorkGiver_Scanner scanner, LocalTargetInfo target, IntVec3 click)
        {
            Thing thing = target.Thing;
            Job job = null;
            if (thing != null)
            {
                if (!ListsThing(robot, scanner, thing))
                {
                    return null;
                }
                if (scanner.HasJobOnThing(robot, thing, forced: true))
                {
                    job = scanner.JobOnThing(robot, thing, forced: true);
                }
            }
            else
            {
                IEnumerable<IntVec3> cells = scanner.PotentialWorkCellsGlobal(robot);
                if (cells == null || !cells.Contains(click))
                {
                    return null;
                }
                if (scanner.HasJobOnCell(robot, click, forced: true))
                {
                    job = scanner.JobOnCell(robot, click, forced: true);
                }
            }

            if (job == null && !JobFailReason.HaveReason)
            {
                return null;
            }
            WorkGiverDef def = scanner.def;
            string label = thing?.Label ?? "AreaLower".Translate().ToString();
            if (job == null)
            {
                return Refusal(JobFailReason.Reason.CapitalizeFirst());
            }
            job.workGiverDef = def;
            string gerund = scanner.PostProcessedGerund(job);
            if (robot.CurJob?.JobIsSameAs(robot, job) == true)
            {
                return new FloatMenuOption(thing == null ? "CannotGenericAlreadyAmCustom".Translate(gerund)
                    : "CannotGenericAlreadyAm".Translate(gerund, thing.LabelShort, thing), null);
            }
            if (!robot.workSettings.WorkIsActive(def.workType))
            {
                return Refusal("CannotPrioritizeWorkTypeDisabled".Translate(def.workType.pawnLabel));
            }
            Area area = robot.playerSettings?.EffectiveAreaRestrictionInPawnCurrentMap;
            if (area != null && !target.Cell.InAllowedArea(robot))
            {
                return Refusal("CannotPrioritizeForbiddenOutsideAllowedArea".Translate() + " (" + area.Label + ")");
            }
            if (thing == null ? click.IsForbidden(robot) : thing.IsForbidden(robot))
            {
                return Refusal(thing == null ? "CannotPrioritizeCellForbidden".Translate()
                    : "CannotPrioritizeForbidden".Translate(label, thing));
            }
            if (!robot.CanReach(target, thing == null ? PathEndMode.Touch : scanner.PathEndMode, Danger.Deadly))
            {
                return Refusal("NoPath".Translate().CapitalizeFirst());
            }

            string title = thing != null || job.def.displayAsAreaInFloatMenu
                ? "PrioritizeGeneric".Translate(gerund, label) : "PrioritizeGenericSimple".Translate(gerund);
            return new FloatMenuOption(title, delegate
            {
                if (!robot.jobs.TryTakeOrderedJobPrioritizedWork(job, scanner, click))
                {
                    return;
                }
                if (def.forceMote != null)
                {
                    MoteMaker.MakeStaticMote(click, robot.Map, def.forceMote);
                }
                if (def.forceFleck != null)
                {
                    FleckMaker.Static(click, robot.Map, def.forceFleck);
                }
            });

            FloatMenuOption Refusal(string reason)
            {
                string custom = JobFailReason.CustomJobString;
                string prefix = string.IsNullOrEmpty(custom) ? "CannotGenericWork".Translate(def.verb, label)
                    : "CannotGenericWorkCustom".Translate(custom.CapitalizeFirst());
                return new FloatMenuOption(prefix + ": " + reason, null);
            }
        }
    }
}
