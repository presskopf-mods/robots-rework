// Robots Rework. Derived from Misc. Robots (Haplo), CC BY-SA 4.0; see CREDITS.md.
using System.Collections.Generic;
using RimWorld;
using Verse;

namespace AIRobot
{
    /// <summary>
    /// Def class of every robot ThingDef (save contract: the name appears as defType in tales and as XML Class).
    /// Work types come from race.mechEnabledWorkTypes / mechWorkTypePriorities; <see cref="robotWorkTypes"/> is
    /// the legacy list of the old mods, read for <see cref="robotWorkTags"/> and checked against race.mechEnabledWorkTypes. <see cref="robotSkills"/> are the fixed skill levels.
    /// </summary>
    public class X2_ThingDef_AIRobot : ThingDef
    {
        public class RobotSkills
        {
            public SkillDef skillDef;

            public int level;

            public Passion passion = Passion.None;
        }

        public class RobotWorkTypes
        {
            public WorkTypeDef workTypeDef;

            public int priority = 1;
        }

        /// <summary>Thing left behind when the robot is destroyed (legacy, optional).</summary>
        public ThingDef destroyedDef;

        /// <summary>Legacy flag; learning is frozen for all robots (skills follow robotSkills/mechFixedSkillLevel).</summary>
        public bool allowLearning;

        public List<RobotSkills> robotSkills = new List<RobotSkills>();

        /// <summary>Legacy work-type list of the old mods. The robots' work does not come from it.</summary>
        public List<RobotWorkTypes> robotWorkTypes = new List<RobotWorkTypes>();

        private WorkTags robotWorkTagsInt = WorkTags.None;

        private bool robotWorkTagsResolved;

        /// <summary>Union of the work tags of the robot's work types (legacy list, else mechEnabledWorkTypes).</summary>
        public WorkTags robotWorkTags
        {
            get
            {
                if (!robotWorkTagsResolved)
                {
                    robotWorkTagsInt = ComputeWorkTags();
                    robotWorkTagsResolved = true;
                }
                return robotWorkTagsInt;
            }
            set
            {
                robotWorkTagsInt = value;
                robotWorkTagsResolved = true;
            }
        }

        /// <summary>The fixed level of a skill: robotSkills entry, else the race's mechFixedSkillLevel when a
        /// work type the robot can do uses the skill, else -1 (leave unchanged).</summary>
        public int FixedSkillLevel(SkillDef skill, out Passion passion)
        {
            passion = Passion.None;
            if (skill == null)
            {
                return -1;
            }
            for (int i = 0; i < robotSkills.Count; i++)
            {
                RobotSkills rs = robotSkills[i];
                if (rs != null && rs.skillDef == skill)
                {
                    passion = rs.passion;
                    return rs.level;
                }
            }
            if (race?.mechEnabledWorkTypes != null)
            {
                List<WorkTypeDef> types = race.mechEnabledWorkTypes;
                for (int i = 0; i < types.Count; i++)
                {
                    if (types[i]?.relevantSkills != null && types[i].relevantSkills.Contains(skill))
                    {
                        return race.mechFixedSkillLevel;
                    }
                }
            }
            return -1;
        }

        private WorkTags ComputeWorkTags()
        {
            WorkTags tags = WorkTags.None;
            for (int i = 0; i < robotWorkTypes.Count; i++)
            {
                if (robotWorkTypes[i]?.workTypeDef != null)
                {
                    tags |= robotWorkTypes[i].workTypeDef.workTags;
                }
            }
            if (tags == WorkTags.None && race?.mechEnabledWorkTypes != null)
            {
                for (int i = 0; i < race.mechEnabledWorkTypes.Count; i++)
                {
                    if (race.mechEnabledWorkTypes[i] != null)
                    {
                        tags |= race.mechEnabledWorkTypes[i].workTags;
                    }
                }
            }
            return tags;
        }

        public override IEnumerable<string> ConfigErrors()
        {
            foreach (string error in base.ConfigErrors())
            {
                yield return error;
            }
            if (race == null)
            {
                yield return "robot def without race properties";
                yield break;
            }
            if (race.needsRest)
            {
                yield return "robot def should set race.needsRest false (the battery replaces the rest need)";
            }
            if (robotWorkTypes != null && race.mechEnabledWorkTypes != null)
            {
                for (int i = 0; i < robotWorkTypes.Count; i++)
                {
                    WorkTypeDef w = robotWorkTypes[i]?.workTypeDef;
                    if (w != null && !race.mechEnabledWorkTypes.Contains(w))
                    {
                        yield return "legacy robotWorkTypes entry " + w.defName + " is missing from race.mechEnabledWorkTypes (saved priorities would be zeroed on load)";
                    }
                }
            }
        }
    }
}
