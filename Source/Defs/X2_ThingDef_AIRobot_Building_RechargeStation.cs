// Robots Rework. Derived from Misc. Robots (Haplo), CC BY-SA 4.0; see CREDITS.md.
using System.Collections.Generic;
using Verse;

namespace AIRobot
{
    /// <summary>Def class of every recharge station (save contract name, XML Class of all station defs).</summary>
    public class X2_ThingDef_AIRobot_Building_RechargeStation : ThingDef
    {
        /// <summary>Graphic of the empty station (robot out, destroyed or not yet built).</summary>
        public string secondaryGraphicPath = "";

        /// <summary>defName of the robot ThingDef (and PawnKindDef) this station holds.</summary>
        public string spawnThingDef;

        public float rechargeEfficiency = 1f;

        /// <summary>Full repair/rebuild cost; a repair costs this times <see cref="RobotRepairUtility.CostShareOf"/>.</summary>
        public List<ThingDefCountClass> robotRepairCosts = new List<ThingDefCountClass>();

        [Unsaved(false)]
        private PawnKindDef robotKindInt;

        [Unsaved(false)]
        private bool resolvedRobot;

        /// <summary>The robot PawnKindDef named by <see cref="spawnThingDef"/>, or null.</summary>
        public PawnKindDef RobotKind
        {
            get
            {
                ResolveRobot();
                return robotKindInt;
            }
        }

        private void ResolveRobot()
        {
            if (resolvedRobot)
            {
                return;
            }
            resolvedRobot = true;
            if (!spawnThingDef.NullOrEmpty())
            {
                robotKindInt = DefDatabase<PawnKindDef>.GetNamedSilentFail(spawnThingDef);
            }
        }

        public override IEnumerable<string> ConfigErrors()
        {
            foreach (string error in base.ConfigErrors())
            {
                yield return error;
            }
            if (spawnThingDef.NullOrEmpty())
            {
                yield return "recharge station without spawnThingDef";
            }
            else if (DefDatabase<PawnKindDef>.GetNamedSilentFail(spawnThingDef) == null)
            {
                yield return "spawnThingDef " + spawnThingDef + " has no PawnKindDef of the same name";
            }
            if (rechargeEfficiency <= 0f)
            {
                yield return "rechargeEfficiency must be positive";
            }
        }
    }
}
