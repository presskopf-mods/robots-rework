// Robots Rework.
using System.Collections.Generic;
using RimWorld;
using Verse;

namespace AIRobot
{
    /// <summary>
    /// Explicit tracker setup for colony mechs without CompOverseerSubject. Vanilla only creates work settings (and relations) for
    /// overseer subjects and skills/story/timetable for humanlikes (PawnComponentsUtility), so robots create and
    /// keep their own. Everything here is idempotent: it fills gaps and never wipes existing state.
    /// No trait is given: the old mods never assigned AIRobot_BaseTrait to a robot, so adding
    /// it would grant stat offsets (MoveSpeed +0.1, WorkSpeedGlobal +0.2) the robots never had. The TraitDef stays
    /// only as a kept defName.
    /// </summary>
    public static class RobotSetup
    {
        /// <summary>Creates missing trackers. Skills are set to the fixed levels; passions only the first time.</summary>
        public static void EnsureTrackers(X2_AIRobot robot)
        {
            if (robot == null || robot.Dead)
            {
                return;
            }
            if (robot.skills == null)
            {
                robot.skills = new Pawn_SkillTracker(robot);
                robot.skillsInitialized = false;
            }
            ApplyFixedSkills(robot, setPassion: !robot.skillsInitialized);
            robot.skillsInitialized = true;
            if (robot.story == null)
            {
                robot.story = new Pawn_StoryTracker(robot);
                robot.story.bodyType = robot.gender == Gender.Female ? BodyTypeDefOf.Female : BodyTypeDefOf.Male;
            }
            if (robot.relations == null)
            {
                robot.relations = new Pawn_RelationsTracker(robot);
            }
            if (robot.timetable == null)
            {
                robot.timetable = new Pawn_TimetableTracker(robot);
                for (int hour = 0; hour < 24; hour++)
                {
                    robot.timetable.SetAssignment(hour, TimeAssignmentDefOf.Work);
                }
            }
            if (robot.playerSettings == null && robot.Faction != null && robot.Faction.IsPlayer)
            {
                robot.playerSettings = new Pawn_PlayerSettings(robot);
            }
            if (robot.inventory == null)
            {
                robot.inventory = new Pawn_InventoryTracker(robot);
            }
            if (robot.equipment == null)
            {
                robot.equipment = new Pawn_EquipmentTracker(robot);
            }
            if (robot.apparel == null)
            {
                robot.apparel = new Pawn_ApparelTracker(robot);
            }
            if (robot.workSettings == null)
            {
                robot.workSettings = new Pawn_WorkSettings(robot);
                robot.workSettings.EnableAndInitialize();
                robot.workDefaults = DefaultWorkTypeNames(robot);
            }
            else if (!robot.workSettings.Initialized)
            {
                robot.workSettings.EnableAndInitialize();
                robot.workDefaults = DefaultWorkTypeNames(robot);
            }
        }

        /// <summary>Sets every skill the def fixes (robotSkills, else mechFixedSkillLevel for skills of enabled work
        /// types) and clears its XP progress. Learning itself is frozen by Patch_SkillFreeze.</summary>
        public static void ApplyFixedSkills(X2_AIRobot robot, bool setPassion)
        {
            X2_ThingDef_AIRobot def = robot.RobotDef;
            if (def == null || robot.skills?.skills == null)
            {
                return;
            }
            List<SkillRecord> records = robot.skills.skills;
            for (int i = 0; i < records.Count; i++)
            {
                SkillRecord record = records[i];
                if (record?.def == null)
                {
                    continue;
                }
                int level = def.FixedSkillLevel(record.def, out Passion passion);
                if (level < 0)
                {
                    continue;
                }
                record.Level = level;
                record.xpSinceLastLevel = 0f;
                record.xpSinceMidnight = 0f;
                if (setPassion)
                {
                    record.passion = passion;
                }
            }
        }

        /// <summary>Adds the whole-body power core (enables the battery need). True when it was added.</summary>
        public static bool EnsurePowerCore(X2_AIRobot robot)
        {
            if (robot?.health?.hediffSet == null || robot.Dead || robot.health.hediffSet.HasHediff(AIRobotDefOf.AIRobot_PowerCore))
            {
                return false;
            }
            robot.health.AddHediff(AIRobotDefOf.AIRobot_PowerCore);
            return true;
        }

        /// <summary>Power core, needs re-evaluation (also for unspawned robots) and a one-time battery start level.</summary>
        public static void EnsureBattery(X2_AIRobot robot, float initialLevel)
        {
            if (robot?.needs == null || robot.Dead)
            {
                return;
            }
            EnsurePowerCore(robot);
            if (robot.Battery == null)
            {
                robot.needs.AddOrRemoveNeedsAsAppropriate();
            }
            Need_RobotBattery battery = robot.Battery;
            if (battery != null && !robot.batteryInitialized)
            {
                battery.CurLevel = initialLevel;
                robot.batteryInitialized = true;
            }
        }

        public static List<string> DefaultWorkTypeNames(Pawn robot)
        {
            List<string> names = new List<string>();
            List<WorkTypeDef> enabled = robot.RaceProps?.mechEnabledWorkTypes;
            if (enabled != null)
            {
                for (int i = 0; i < enabled.Count; i++)
                {
                    if (enabled[i] != null)
                    {
                        names.Add(enabled[i].defName);
                    }
                }
            }
            return names;
        }

        /// <summary>Def default priority of a work type: race.mechWorkTypePriorities, else 3.</summary>
        public static int DefaultPriority(Pawn robot, WorkTypeDef workType)
        {
            List<MechWorkTypePriority> priorities = robot.RaceProps?.mechWorkTypePriorities;
            if (priorities != null)
            {
                for (int i = 0; i < priorities.Count; i++)
                {
                    if (priorities[i]?.def == workType)
                    {
                        return priorities[i].priority;
                    }
                }
            }
            return Pawn_WorkSettings.DefaultPriority;
        }
    }
}
