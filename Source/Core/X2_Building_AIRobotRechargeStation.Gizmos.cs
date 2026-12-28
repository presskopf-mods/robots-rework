// Robots Rework. Derived from Misc. Robots (Haplo), CC BY-SA 4.0; see CREDITS.md.
using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace AIRobot
{
    public partial class X2_Building_AIRobotRechargeStation
    {
        private const int GizmoGroupBase = 31367676;

        private const int RepairDescCacheTicks = 120;

        private string repairDescCache;

        private int repairDescCacheTick = -99999;

        private bool repairDescCacheRebuild;

        private bool repairDescCacheOpen;

        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo gizmo in base.GetGizmos())
            {
                yield return gizmo;
            }
            if (Faction == null || !Faction.IsPlayer)
            {
                yield break;
            }
            X2_AIRobot docked = DockedRobot;
            if (docked != null)
            {
                Gizmo select = SelectContainedItemGizmo(this, docked);
                if (select != null)
                {
                    yield return select;
                }
            }

            // Activate: release the docked robot, or create the first one.
            if (docked != null || robot == null)
            {
                Command_Action activate = new Command_Action
                {
                    defaultLabel = "AIRobot_Label_SpawnRobot".Translate(),
                    defaultDesc = threatDocked && docked != null
                        ? "AIRobot_SpawnRobot".Translate() + "\n\n" + "RR_ActivateDuringThreat".Translate(docked.LabelShort)
                        : "AIRobot_SpawnRobot".Translate(),
                    icon = RobotTextures.Start,
                    groupKey = GizmoGroupBase + 1,
                    action = Button_Activate
                };
                AcceptanceReport can = CanActivate();
                if (!can.Accepted)
                {
                    activate.Disable(can.Reason);
                }
                yield return activate;
            }

            // Deactivate: recall the active robot into the station.
            if (robot != null && docked == null)
            {
                Command_Action deactivate = new Command_Action
                {
                    defaultLabel = "AIRobot_Label_SendOwnerToRecharge".Translate(),
                    defaultDesc = "AIRobot_SendOwnerToRecharge".Translate(),
                    icon = RobotTextures.ShutDown,
                    groupKey = GizmoGroupBase + 2,
                    action = delegate
                    {
                        RecallRobot(manual: true);
                    }
                };
                string reason = robot.RobotCommandBlockReason();
                if (reason != null)
                {
                    deactivate.Disable(reason);
                }
                yield return deactivate;
            }

            if (Spawned)
            {
                yield return new Command_Action
                {
                    defaultLabel = "AIRobot_Label_RecallAllRobots".Translate(),
                    defaultDesc = "AIRobot_RecallAllRobots".Translate(),
                    icon = RobotTextures.ShutDownAll,
                    groupKey = GizmoGroupBase + 3,
                    action = delegate
                    {
                        RecallAll(Map);
                    }
                };
                yield return new Command_Action
                {
                    defaultLabel = "AIRobot_Label_ActivateAllRobots".Translate(),
                    defaultDesc = "AIRobot_ActivateAllRobots".Translate(),
                    icon = RobotTextures.StartAll,
                    groupKey = GizmoGroupBase + 4,
                    action = delegate
                    {
                        ActivateAll(Map);
                    }
                };
            }

            Command_Action find = new Command_Action
            {
                defaultLabel = "AIRobot_Label_FindRobot".Translate(),
                defaultDesc = "AIRobot_FindRobot".Translate(),
                icon = RobotTextures.Search,
                groupKey = GizmoGroupBase + 5,
                action = Button_FindRobot
            };
            if (robot == null)
            {
                find.Disable("RR_NoRobotLinked".Translate());
            }
            yield return find;

            // Repair / rebuild request (toggle).
            if (repair != null || RequestWouldRebuild || (robot != null && RobotRepairUtility.NeedsRepair(robot)))
            {
                bool rebuild = repair != null ? repair.isRebuild : RequestWouldRebuild;
                Command_Action repairCmd = new Command_Action
                {
                    defaultLabel = repair != null ? "RR_Label_CancelRepair".Translate() : (rebuild ? "RR_Label_RebuildRobot".Translate() : "AIRobot_RepairRobot".Translate()),
                    defaultDesc = RepairDescription(rebuild),
                    icon = repair != null ? RobotTextures.RepairActive : RobotTextures.RepairNotActive,
                    groupKey = GizmoGroupBase + 6,
                    action = delegate
                    {
                        if (repair != null)
                        {
                            CancelRepair();
                        }
                        else
                        {
                            RequestRepair();
                        }
                    }
                };
                if (repair == null)
                {
                    AcceptanceReport can = CanRequestRepair();
                    if (!can.Accepted)
                    {
                        repairCmd.Disable(can.Reason);
                    }
                }
                yield return repairCmd;
            }

            // Adoption of a homeless robot of this type.
            if (robot == null && docked == null && Spawned)
            {
                Command_Action adopt = new Command_Action
                {
                    defaultLabel = "RR_Label_AdoptRobot".Translate(),
                    defaultDesc = "RR_AdoptRobot".Translate(),
                    icon = RobotTextures.Adopt,
                    groupKey = GizmoGroupBase + 7,
                    action = Button_Adopt
                };
                if (CountHomelessCompatible() == 0)
                {
                    adopt.Disable("RR_NoHomelessRobots".Translate());
                }
                yield return adopt;
            }

            if (DebugSettings.godMode)
            {
                yield return new Command_Action
                {
                    defaultLabel = "DEV: Reset destroyed robot",
                    action = delegate
                    {
                        if (robot == null && DockedRobot == null)
                        {
                            CancelRepair();
                            robotDestroyed = false;
                            GenerateRobotInto();
                        }
                    }
                };
                yield return new Command_Action
                {
                    defaultLabel = "DEV: Finish repair",
                    action = delegate
                    {
                        if (repair == null)
                        {
                            return;
                        }
                        for (int i = 0; i < repair.required.Count; i++)
                        {
                            int missing = repair.CountMissing(repair.required[i].thingDef);
                            if (missing > 0)
                            {
                                repair.delivered.Add(new ThingDefCountClass(repair.required[i].thingDef, missing));
                            }
                        }
                        repair.DoWork(repair.WorkLeft);
                        TryCompleteRepair(null);
                    }
                };
                yield return new Command_Action
                {
                    defaultLabel = "DEV: Fill docked battery",
                    action = delegate
                    {
                        Need_RobotBattery battery = DockedRobot?.Battery;
                        if (battery != null)
                        {
                            battery.CurLevel = 1f;
                        }
                    }
                };
            }
        }

        private void Button_Activate()
        {
            if (DockedRobot != null || robot != null)
            {
                ActivateRobot();
                return;
            }
            int homeless = CountHomelessCompatible();
            if (homeless == 0)
            {
                ActivateRobot();
                return;
            }
            Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("RR_ConfirmNewRobotWhileHomeless".Translate(homeless), delegate
            {
                ActivateRobot(forceNew: true);
            }));
        }

        private void Button_Adopt()
        {
            List<X2_AIRobot> candidates = HomelessCompatibleRobots();
            if (candidates.Count == 0)
            {
                return;
            }
            List<FloatMenuOption> options = new List<FloatMenuOption>();
            for (int i = 0; i < candidates.Count; i++)
            {
                X2_AIRobot candidate = candidates[i];
                options.Add(new FloatMenuOption(candidate.LabelShortCap, delegate
                {
                    Adopt(candidate);
                }));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }

        private void Button_FindRobot()
        {
            X2_AIRobot r = robot;
            if (r == null)
            {
                return;
            }
            if (r.Spawned)
            {
                CameraJumper.TryJumpAndSelect(r);
                return;
            }
            if (r.IsDocked && r.DockedIn != null && r.DockedIn.SpawnedOrAnyParentSpawned)
            {
                CameraJumper.TryJumpAndSelect(new GlobalTargetInfo(r.DockedIn.SpawnedParentOrMe));
                Messages.Message("RR_RobotDocked".Translate(r.LabelShort), MessageTypeDefOf.RejectInput, historical: false);
                return;
            }
            Thing parent = r.SpawnedParentOrMe;
            if (parent != null)
            {
                CameraJumper.TryJumpAndSelect(new GlobalTargetInfo(parent));
                return;
            }
            Messages.Message("RR_RobotNotFound".Translate(r.LabelShort), MessageTypeDefOf.RejectInput, historical: false);
        }

        /// <summary>Cost and repairers text; rebuilt at most every two seconds (gizmos are drawn every frame).</summary>
        private string RepairDescription(bool rebuild)
        {
            int now = Find.TickManager.TicksGame;
            if (repairDescCache != null && repairDescCacheRebuild == rebuild && repairDescCacheOpen == (repair != null) && now - repairDescCacheTick < RepairDescCacheTicks && now >= repairDescCacheTick)
            {
                return repairDescCache;
            }
            string text;
            if (repair != null)
            {
                text = (repair.isRebuild ? "RR_RebuildStatus" : "RR_RepairStatus").Translate(repair.StatusString());
            }
            else
            {
                text = (rebuild ? "RR_RebuildRobot_hint" : "AIRobot_RepairRobot_hint").Translate() + "\n" + RobotRepairUtility.CostString(QuoteRepairCosts());
            }
            text += "\n" + RobotRepairUtility.PossibleRepairersString(MapHeld);
            repairDescCache = text;
            repairDescCacheTick = now;
            repairDescCacheRebuild = rebuild;
            repairDescCacheOpen = repair != null;
            return text;
        }
    }
}
