// Robots Rework. Derived from Misc. Robots (Haplo), CC BY-SA 4.0; see CREDITS.md.
using System.Collections.Generic;
using System.Text;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI;

namespace AIRobot
{
    public partial class X2_AIRobot
    {
        private const int GizmoGroupBase = 72910400;

        /// <summary>Vanilla's "flee" hostility-response icon (loaded by vanilla's own static constructor).</summary>
        private static Texture2D ShelterIcon => HostilityResponseMode.Flee.GetIcon();

        public override string GetInspectString()
        {
            StringBuilder sb = new StringBuilder(base.GetInspectString());
            if (HasBattery)
            {
                sb.AppendInNewLine("AIRobot_Battery".Translate() + " " + BatteryLevel.ToStringPercent());
            }
            sb.AppendInNewLine("RR_State".Translate(StateLabel));
            if (stationUnreachable)
            {
                sb.AppendInNewLine("RR_StationUnreachable".Translate());
            }
            if (StationAvailable && !station.Position.InAllowedArea(this))
            {
                sb.AppendInNewLine("RR_StationOutsideArea".Translate());
            }
            if (shelterExempt && Spawned && RobotShelter.ThreatActive(Map))
            {
                sb.AppendInNewLine("RR_ShelterExemptInspect".Translate());
            }
            else if (!shelterFromThreats)
            {
                sb.AppendInNewLine("RR_ShelterOffInspect".Translate());
            }
            return sb.ToString().TrimEndNewlines();
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo gizmo in base.GetGizmos())
            {
                yield return gizmo;
            }
            if (Faction == null || !Faction.IsPlayer || Dead)
            {
                yield break;
            }
            string reason = RobotCommandBlockReason();

            Command_Action deactivate = new Command_Action
            {
                defaultLabel = "AIRobot_Label_SendOwnerToRecharge".Translate(),
                defaultDesc = "AIRobot_SendOwnerToRecharge".Translate(),
                icon = RobotTextures.ShutDown,
                groupKey = GizmoGroupBase + 1,
                action = delegate
                {
                    station?.RecallRobot(manual: true);
                }
            };
            if (reason != null)
            {
                deactivate.Disable(reason);
            }
            yield return deactivate;

            Command_Action recharge = new Command_Action
            {
                defaultLabel = "RR_Label_RechargeNow".Translate(),
                defaultDesc = "RR_RechargeNow".Translate(),
                icon = RobotTextures.ForceRecharge,
                groupKey = GizmoGroupBase + 2,
                action = delegate
                {
                    SendToRecharge();
                }
            };
            if (reason != null)
            {
                recharge.Disable(reason);
            }
            yield return recharge;

            Command_Action find = new Command_Action
            {
                defaultLabel = "RR_Label_FindStation".Translate(),
                defaultDesc = "RR_FindStation".Translate(),
                icon = RobotTextures.Search,
                groupKey = GizmoGroupBase + 3,
                action = delegate
                {
                    if (station != null && !station.Destroyed && station.SpawnedOrAnyParentSpawned)
                    {
                        CameraJumper.TryJumpAndSelect(new GlobalTargetInfo(station.SpawnedParentOrMe));
                    }
                }
            };
            if (station == null || station.Destroyed)
            {
                find.Disable("RR_NoStationAssigned".Translate());
            }
            else if (!station.SpawnedOrAnyParentSpawned)
            {
                find.Disable("RR_StationNotInstalled".Translate());
            }
            yield return find;

            yield return new Command_Toggle
            {
                defaultLabel = "RR_Label_ShelterFromThreats".Translate(),
                defaultDesc = "RR_ShelterFromThreats".Translate(),
                icon = ShelterIcon,
                groupKey = GizmoGroupBase + 4,
                isActive = () => shelterFromThreats,
                toggleAction = delegate
                {
                    ShelterFromThreats = !shelterFromThreats;
                }
            };

            if (DebugSettings.godMode)
            {
                yield return new Command_Action
                {
                    defaultLabel = "DEV: Battery 0 %",
                    action = delegate
                    {
                        Need_RobotBattery battery = Battery;
                        if (battery != null)
                        {
                            battery.CurLevel = 0f;
                            Notify_BatteryInterval(battery);
                        }
                    }
                };
                yield return new Command_Action
                {
                    defaultLabel = "DEV: Battery 100 %",
                    action = delegate
                    {
                        Need_RobotBattery battery = Battery;
                        if (battery != null)
                        {
                            battery.CurLevel = 1f;
                            Notify_BatteryInterval(battery);
                        }
                    }
                };
                yield return new Command_Action
                {
                    defaultLabel = "DEV: Robot info",
                    icon = RobotTextures.Info,
                    action = DebugInfo
                };
            }
        }

        /// <summary>Why recall/recharge orders cannot be given now, or null.</summary>
        public string RobotCommandBlockReason()
        {
            if (station == null || station.Destroyed)
            {
                return "RR_NoStationAssigned".Translate();
            }
            if (!StationAvailable)
            {
                return "RR_NoStation".Translate();
            }
            if (IsShutDown)
            {
                return "RR_RobotShutDown".Translate();
            }
            if (Downed)
            {
                return "RR_RobotDowned".Translate();
            }
            return null;
        }

        /// <summary>Orders the robot to its pad to recharge (job AIRobot_GoRecharge on the station).</summary>
        public bool SendToRecharge()
        {
            if (RobotCommandBlockReason() != null || jobs == null)
            {
                return false;
            }
            if (Drafted)
            {
                drafter.Drafted = false;
            }
            return jobs.TryTakeOrderedJob(JobMaker.MakeJob(AIRobotDefOf.AIRobot_GoRecharge, station), JobTag.SatisfyingNeeds);
        }

        private void DebugInfo()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(LabelCap + " (" + def.defName + ", " + ThingID + ")");
            sb.AppendLine("State: " + State + ", battery " + BatteryLevel.ToStringPercent() + ", shut down " + IsShutDown);
            sb.AppendLine("Station: " + (station?.ThingID ?? "none") + ", available " + StationAvailable + ", docked " + IsDocked + ", unreachable " + stationUnreachable);
            if (skills != null)
            {
                sb.Append("Skills:");
                for (int i = 0; i < skills.skills.Count; i++)
                {
                    sb.Append(' ').Append(skills.skills[i].def.defName).Append('=').Append(skills.skills[i].Level);
                }
                sb.AppendLine();
            }
            if (workSettings != null && workSettings.Initialized)
            {
                sb.Append("Work:");
                List<WorkTypeDef> types = DefDatabase<WorkTypeDef>.AllDefsListForReading;
                for (int i = 0; i < types.Count; i++)
                {
                    int p = workSettings.GetPriority(types[i]);
                    if (p > 0)
                    {
                        sb.Append(' ').Append(types[i].defName).Append('=').Append(p);
                    }
                }
                sb.AppendLine();
            }
            Find.LetterStack.ReceiveLetter("Robot info " + LabelShort, sb.ToString(), LetterDefOf.NeutralEvent, this);
        }
    }
}
