// Robots Rework. Derived from Misc. Robots (Haplo), CC BY-SA 4.0; see CREDITS.md.
using System;
using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace AIRobot
{
    /// <summary>
    /// The robot: an unoverseen colony mech (no CompOverseerSubject) that keeps its own trackers, runs on
    /// a battery need and belongs to one recharge station (link saved by reference on both sides).
    /// Save contract: class name kept; legacy key "activePawns"; new keys "rr*".
    /// </summary>
    public partial class X2_AIRobot : Pawn
    {
        /// <summary>A shut-down robot restarts once its battery is back above this level.</summary>
        public const float RestartThreshold = 0.2f;

        /// <summary>Battery level counted as full (autospawn from the station, end of recharging).</summary>
        public const float FullThreshold = 0.99f;

        public const int SelfRepairIntervalTicks = 300;

        private const int UnwantedHediffIntervalTicks = 500;

        /// <summary>How often a robot flagged "station unreachable" re-checks the path (the flag is otherwise only
        /// cleared by the recharge/idle nodes, which a robot working above the recall level never reaches).</summary>
        private const int UnreachableRecheckIntervalTicks = 250;

        /// <summary>Hediff classes a robot never keeps (Misc. Robots list).</summary>
        private static readonly Type[] UnwantedHediffClasses =
        {
            typeof(Hediff_Alcohol),
            typeof(Hediff_Hangover),
            typeof(Hediff_Addiction),
            typeof(Hediff_HeartAttack),
            typeof(Hediff_Pregnant),
            typeof(Hediff_PsychicLove),
            typeof(Hediff_Psylink)
        };

        /// <summary>Legacy static counter of Misc. Robots (saved per robot under "activePawns"); unused for naming.</summary>
        private static int activePawns;

        private X2_Building_AIRobotRechargeStation station;

        internal bool batteryInitialized;

        internal bool skillsInitialized;

        /// <summary>defNames of the def's enabled work types when this robot's priorities were last reconciled.</summary>
        internal List<string> workDefaults;

        /// <summary>Set when the robot had to be passed to the world pawns (its station was destroyed off-map).</summary>
        private bool lostToWorld;

        private bool lossHandled;

        private bool stationUnreachable;

        private int stationUnreachableSinceTick = -1;

        /// <summary>Not saved. Earliest tick for the next unload before idling (<see cref="ThinkNode_RobotUnloadBeforeIdle"/>).</summary>
        internal int nextIdleUnloadTick;

        /// <summary>Per-robot toggle: shelter from threats (saved "rrShelter", default on).</summary>
        private bool shelterFromThreats = true;

        /// <summary>Exempt from sheltering until the map's threat clears: manual activation or a player-forced job
        /// during the threat (saved "rrShelterExempt").</summary>
        private bool shelterExempt;

        // Transient shelter state (think-node throttles; think nodes are shared between pawns).
        internal int shelterDockRetryTick = -99999;

        internal int nextMedicalSearchTick = -99999;

        // RobotRescueWorkType version this robot was last refreshed for (transient).
        internal int rescueSyncVersion = -1;

        // Captured in LoadingVars for the migration (transient).
        internal float legacyRestLevel = -1f;

        internal int[] legacyPriorities;

        public X2_ThingDef_AIRobot RobotDef => def as X2_ThingDef_AIRobot;

        /// <summary>The robot's station (may be unspawned, minified or on another map), or null.</summary>
        public X2_Building_AIRobotRechargeStation Station => station;

        public Need_RobotBattery Battery => needs?.TryGetNeed<Need_RobotBattery>();

        public bool HasBattery => Battery != null;

        /// <summary>Battery level 0..1 (0 without a battery need).</summary>
        public float BatteryLevel => Battery?.CurLevel ?? 0f;

        public bool IsBatteryFull => BatteryLevel >= FullThreshold;

        public bool IsShutDown => health?.hediffSet != null && health.hediffSet.HasHediff(AIRobotDefOf.AIRobot_Shutdown);

        /// <summary>Shut down, or on the way to the cell where it lies down to shut down.</summary>
        public bool IsShutDownOrShuttingDown => IsShutDown || CurJobDef == AIRobotDefOf.AIRobot_SelfShutdown;

        /// <summary>True while the robot is held (suspended) inside a recharge station.</summary>
        public bool IsDocked => ParentHolder is X2_Building_AIRobotRechargeStation;

        public X2_Building_AIRobotRechargeStation DockedIn => ParentHolder as X2_Building_AIRobotRechargeStation;

        /// <summary>No station, or the station is destroyed, uninstalled or on another map.</summary>
        public bool IsHomeless => station == null || station.Destroyed || (!IsDocked && (!station.Spawned || (Spawned && station.Map != Map)));

        /// <summary>The station is spawned on the robot's map (the robot can walk to it).</summary>
        public bool StationAvailable => Spawned && station != null && station.Spawned && !station.Destroyed && station.Map == Map;

        public bool StationUnreachable => stationUnreachable;

        public int StationUnreachableSinceTick => stationUnreachableSinceTick;

        /// <summary>The robot shelters from threats (docks, or stands by for medical work) while its map has an
        /// active threat. Default on. Switching it on during a threat ends ordinary work at once, like the onset.</summary>
        public bool ShelterFromThreats
        {
            get => shelterFromThreats;
            set
            {
                bool turnedOn = value && !shelterFromThreats;
                shelterFromThreats = value;
                if (turnedOn && RobotShelter.ShouldShelter(this) && RobotShelter.OnsetInterrupts(this))
                {
                    jobs.EndCurrentJob(JobCondition.InterruptForced);
                }
            }
        }

        /// <summary>Exempt from sheltering until the current threat on its map clears.</summary>
        public bool ShelterExempt => shelterExempt;

        /// <summary>Marks the robot exempt (manual activation or a player-forced job during a threat).</summary>
        internal void GrantShelterExempt()
        {
            shelterExempt = true;
        }

        /// <summary>Ends the exemption (all-clear on its map, docking, a new spawn).</summary>
        internal void ClearShelterExempt()
        {
            shelterExempt = false;
        }

        /// <summary>On the station cell or next to it.</summary>
        public bool IsOnStationPad => StationAvailable && Position.AdjacentTo8WayOrInside(station);

        /// <summary>On the pad with a resting job (charging, waiting at the station or lying shut down).</summary>
        public bool IsResting => IsOnStationPad && IsRestingJob(CurJobDef);

        /// <summary>Resting on a powered pad with a battery below full.</summary>
        public bool IsChargingOnPad => IsResting && station.PowerOn && !IsBatteryFull;

        /// <summary>Jobs during which a robot on its pad counts as in standby (no drain, charging when powered).</summary>
        public static bool IsRestingJob(JobDef job)
        {
            return job != null && (job == AIRobotDefOf.AIRobot_GoRecharge || job == AIRobotDefOf.AIRobot_GoAndWait
                || job == AIRobotDefOf.AIRobot_SelfShutdown || job == JobDefOf.Wait || job == JobDefOf.Wait_MaintainPosture
                || job == JobDefOf.Wait_Downed);
        }

        public bool IsCompatibleWith(X2_Building_AIRobotRechargeStation candidate)
        {
            string wanted = candidate?.Def2?.spawnThingDef;
            return wanted != null && def.defName == wanted;
        }

        public RobotState State
        {
            get
            {
                if (Dead)
                {
                    return RobotState.Dead;
                }
                if (IsDocked)
                {
                    X2_Building_AIRobotRechargeStation holder = DockedIn;
                    return holder != null && holder.ThreatDocked ? RobotState.Sheltering : RobotState.Docked;
                }
                if (IsShutDown)
                {
                    return RobotState.ShutDown;
                }
                if (Downed)
                {
                    return RobotState.Downed;
                }
                if (RobotShelter.ShouldShelter(this) && !(RobotShelter.IsDoctorActive(this) && RobotShelter.IsMedicalJob(CurJob)))
                {
                    return RobotState.Sheltering;
                }
                if (!StationAvailable)
                {
                    return RobotState.NoStation;
                }
                if (IsResting)
                {
                    return station.PowerOn && !IsBatteryFull ? RobotState.Charging : RobotState.Standby;
                }
                return RobotState.Working;
            }
        }

        public string StateLabel => StateLabelFor(State);

        public static string StateLabelFor(RobotState state)
        {
            switch (state)
            {
                case RobotState.Charging:
                    return "RR_State_Charging".Translate();
                case RobotState.Standby:
                    return "RR_State_Standby".Translate();
                case RobotState.ShutDown:
                    return "RR_State_ShutDown".Translate();
                case RobotState.Downed:
                    return "RR_State_Downed".Translate();
                case RobotState.Docked:
                    return "RR_State_Docked".Translate();
                case RobotState.NoStation:
                    return "RR_State_NoStation".Translate();
                case RobotState.Sheltering:
                    return "RR_State_Sheltering".Translate();
                case RobotState.Dead:
                    return "RR_State_Dead".Translate();
                default:
                    return "RR_State_Working".Translate();
            }
        }

        // ---------------------------------------------------------------- battery

        /// <summary>Battery change per tick for a spawned robot: charge on a powered pad, nothing in standby,
        /// shut down or downed, drain otherwise.</summary>
        public float BatteryChangePerTick()
        {
            if (Dead || !Spawned)
            {
                return 0f;
            }
            if (IsResting)
            {
                return station.PowerOn ? Need_RobotBattery.ChargePerTickBase * station.RechargeEfficiency * Need_RobotBattery.PadChargeFactor : 0f;
            }
            if (IsShutDown || Downed)
            {
                return 0f;
            }
            return -Need_RobotBattery.DrainPerTick * this.GetStatValue(StatDefOf.RestFallRateFactor);
        }

        /// <summary>Battery change per tick while docked (applied by the station's interval).</summary>
        public float DockedChangePerTick()
        {
            X2_Building_AIRobotRechargeStation holder = DockedIn;
            if (holder == null || !holder.Spawned || !holder.PowerOn)
            {
                return 0f;
            }
            return Need_RobotBattery.ChargePerTickBase * holder.RechargeEfficiency;
        }

        /// <summary>Called by the battery after each interval: enters shutdown at 0 %, leaves it above the restart
        /// threshold and keeps a shut-down robot lying down.</summary>
        public void Notify_BatteryInterval(Need_RobotBattery battery)
        {
            if (Dead || battery == null)
            {
                return;
            }
            bool shutDown = IsShutDown;
            if (!shutDown && battery.CurLevel <= 0f)
            {
                EnterShutdown();
            }
            else if (shutDown && battery.CurLevel >= RestartThreshold)
            {
                LeaveShutdown();
            }
            else if (shutDown && Spawned && !Downed && jobs != null && CurJobDef != AIRobotDefOf.AIRobot_SelfShutdown)
            {
                StartSelfShutdownJob();
            }
        }

        /// <summary>Marks the robot shut down (hediff AIRobot_Shutdown) and makes it lie down in place. It keeps its
        /// inventory; colonists carry it to its station (AIRobot_RecoverRobot).</summary>
        public void EnterShutdown()
        {
            if (Dead || health == null)
            {
                return;
            }
            if (!health.hediffSet.HasHediff(AIRobotDefOf.AIRobot_Shutdown))
            {
                health.AddHediff(AIRobotDefOf.AIRobot_Shutdown);
                if (Spawned && Faction != null && Faction.IsPlayer)
                {
                    Messages.Message("RR_RobotShutDownMessage".Translate(LabelShort), this, MessageTypeDefOf.NegativeEvent, historical: false);
                }
            }
            RemoveFromGravshipBoarding();
            if (Spawned && !Downed && jobs != null)
            {
                StartSelfShutdownJob();
            }
        }

        /// <summary>A shut-down robot cannot board: it leaves the player grav engine's boarding list, so a launch
        /// ritual does not wait for it forever (Odyssey only; the list exists only during a launch).</summary>
        private void RemoveFromGravshipBoarding()
        {
            if (!ModsConfig.OdysseyActive || !Spawned)
            {
                return;
            }
            GravshipUtility.GetPlayerGravEngine_NewTemp(Map)?.pawnsToBoard?.Remove(this);
        }

        /// <summary>Ends the shutdown state (hediff removed, self-shutdown job ended).</summary>
        public void LeaveShutdown()
        {
            Hediff hediff = health?.hediffSet?.GetFirstHediffOfDef(AIRobotDefOf.AIRobot_Shutdown);
            if (hediff != null)
            {
                health.RemoveHediff(hediff);
            }
            if (Spawned && jobs != null && CurJobDef == AIRobotDefOf.AIRobot_SelfShutdown)
            {
                jobs.EndCurrentJob(JobCondition.Succeeded);
            }
        }

        private void StartSelfShutdownJob()
        {
            if (Drafted)
            {
                drafter.Drafted = false;
            }
            // The shutdown node picks the resting cell as soon as the robot thinks again.
            jobs.EndCurrentJob(JobCondition.InterruptForced);
        }

        // ---------------------------------------------------------------- station link

        /// <summary>Links the robot to <paramref name="newStation"/> (station side is set by the station).</summary>
        internal void SetStation(X2_Building_AIRobotRechargeStation newStation)
        {
            station = newStation;
            lostToWorld = false;
            ClearUnreachable();
        }

        /// <summary>Clears the link if it points at <paramref name="oldStation"/>.</summary>
        internal void ClearStation(X2_Building_AIRobotRechargeStation oldStation)
        {
            if (station == oldStation)
            {
                station = null;
                ClearUnreachable();
            }
        }

        internal void MarkLostToWorld()
        {
            lostToWorld = true;
        }

        /// <summary>The charging/recall giver could not reach the station. Feeds the alert.</summary>
        public void Notify_StationUnreachable()
        {
            if (!stationUnreachable)
            {
                stationUnreachable = true;
                stationUnreachableSinceTick = Find.TickManager.TicksGame;
            }
        }

        /// <summary>The station was reached (or became reachable again).</summary>
        public void Notify_StationReached()
        {
            ClearUnreachable();
        }

        private void ClearUnreachable()
        {
            stationUnreachable = false;
            stationUnreachableSinceTick = -1;
        }

        // ---------------------------------------------------------------- lifecycle

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref activePawns, "activePawns", 0);
            if (Scribe.mode == LoadSaveMode.Saving && station != null && station.Destroyed)
            {
                station = null;
            }
            Scribe_References.Look(ref station, "rrStation");
            Scribe_Values.Look(ref batteryInitialized, "rrBatteryInit", false);
            Scribe_Values.Look(ref skillsInitialized, "rrSkillsInit", false);
            Scribe_Values.Look(ref lostToWorld, "rrLost", false);
            Scribe_Collections.Look(ref workDefaults, "rrWorkDefaults", LookMode.Value);
            Scribe_Values.Look(ref shelterFromThreats, "rrShelter", true);
            Scribe_Values.Look(ref shelterExempt, "rrShelterExempt", false);
            if (Scribe.mode == LoadSaveMode.LoadingVars)
            {
                RobotMigration.CaptureLoadedState(this);
            }
            else if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                RobotMigration.Register(this);
            }
        }

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            if (!Spawned || Dead)
            {
                return;
            }
            lostToWorld = false;
            lossHandled = false;
            if (!respawningAfterLoad)
            {
                // A shelter exemption belongs to the threat on the map where it was granted (a manual activation
                // grants it right after this spawn).
                shelterExempt = false;
                // Robots made by other means (dev tools, traders, other mods) get the same set-up; the load path is
                // handled by the migration after all things are spawned.
                RobotSetup.EnsureTrackers(this);
                if (Name == null)
                {
                    Name = RobotNaming.NewName(this);
                }
                RobotSetup.EnsureBattery(this, 1f);
                workDefaults ??= RobotSetup.DefaultWorkTypeNames(this);
            }
            MapComponent_Robots.For(map)?.Register(this);
            RobotRescueWorkType.Refresh(this);
        }

        public override void DeSpawn(DestroyMode mode = DestroyMode.Vanish)
        {
            Map map = Map;
            base.DeSpawn(mode);
            if (map != null)
            {
                MapComponent_Robots.For(map)?.Deregister(this);
            }
        }

        protected override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!Spawned || Dead)
            {
                return;
            }
            // Misc. Robots: robots put out fires on themselves at once.
            if (this.HasAttachment(ThingDefOf.Fire))
            {
                this.GetAttachment(ThingDefOf.Fire)?.Destroy();
            }
            if (this.IsHashIntervalTick(SelfRepairIntervalTicks, delta) && IsResting && station.PowerOn)
            {
                RobotRepairUtility.SelfRepairStep(this);
            }
            if (this.IsHashIntervalTick(UnwantedHediffIntervalTicks, delta))
            {
                RemoveUnwantedHediffs();
            }
            if (stationUnreachable && this.IsHashIntervalTick(UnreachableRecheckIntervalTicks, delta))
            {
                RecheckStationReachable();
            }
            if (!shelterExempt && shelterFromThreats)
            {
                CheckPlayerForcedExemption();
            }
        }

        /// <summary>A player-forced job during a threat exempts the robot from sheltering until the all-clear (the
        /// recall, recharge and stand-by orders are shelter-compatible and do not). O(1) unless a forced job runs.</summary>
        private void CheckPlayerForcedExemption()
        {
            Job cur = jobs?.curJob;
            if (cur == null || !cur.playerForced)
            {
                return;
            }
            JobDef d = cur.def;
            if (d == AIRobotDefOf.AIRobot_GoDespawn || d == AIRobotDefOf.AIRobot_GoRecharge || d == AIRobotDefOf.AIRobot_GoAndWait
                || d == RobotShelterDefOf.AIRobot_ShelterDock || d == AIRobotDefOf.AIRobot_SelfShutdown)
            {
                return;
            }
            if (RobotShelter.ThreatActive(Map))
            {
                shelterExempt = true;
            }
        }

        /// <summary>Vanilla draws the self-shutdown overlay only for mechs with an energy need; robots get the same
        /// overlay while shut down (RestUtility.IsSelfShutdown is not patched).</summary>
        public override void DrawGUIOverlay()
        {
            base.DrawGUIOverlay();
            if (Spawned && ModsConfig.BiotechActive && IsShutDown)
            {
                Map.overlayDrawer.DrawOverlay(this, OverlayTypes.SelfShutdown);
            }
        }

        /// <summary>Clears a stale "station unreachable" flag once the station can be reached again (region-based
        /// CanReach, only while the flag is set). A station that left the map is the NoStation state, not this one.</summary>
        private void RecheckStationReachable()
        {
            if (!StationAvailable)
            {
                ClearUnreachable();
                return;
            }
            if (IsOnStationPad || this.CanReach(station, PathEndMode.OnCell, Danger.Deadly))
            {
                ClearUnreachable();
            }
        }

        private void RemoveUnwantedHediffs()
        {
            List<Hediff> hediffs = health?.hediffSet?.hediffs;
            if (hediffs == null)
            {
                return;
            }
            for (int i = hediffs.Count - 1; i >= 0; i--)
            {
                if (i >= hediffs.Count)
                {
                    continue;
                }
                Type cls = hediffs[i].def.hediffClass;
                for (int j = 0; j < UnwantedHediffClasses.Length; j++)
                {
                    if (cls == UnwantedHediffClasses[j])
                    {
                        health.RemoveHediff(hediffs[i]);
                        break;
                    }
                }
            }
        }

        public override void Kill(DamageInfo? dinfo, Hediff exactCulprit = null)
        {
            Map map = MapHeld;
            IntVec3 cell = PositionHeld;
            base.Kill(dinfo, exactCulprit);
            if (!Dead)
            {
                return;
            }
            HandleLoss(map, cell);
            // Misc. Robots: the wreck does not stay; inventory is dropped, the corpse removed.
            Corpse corpse = Corpse;
            if (corpse != null && corpse.Spawned && !corpse.Destroyed)
            {
                Map corpseMap = corpse.Map;
                IntVec3 corpseCell = corpse.Position;
                // Without room for the goods the wreck stays: a colonist can strip it like any corpse.
                if (inventory?.innerContainer == null || inventory.innerContainer.TryDropAll(corpseCell, corpseMap, ThingPlaceMode.Near))
                {
                    corpse.Destroy();
                }
            }
        }

        public override void Destroy(DestroyMode mode = DestroyMode.Vanish)
        {
            Map map = MapHeld;
            IntVec3 cell = PositionHeld;
            bool wasAlive = !Dead;
            base.Destroy(mode);
            if (wasAlive)
            {
                HandleLoss(map, cell);
            }
        }

        /// <summary>Destruction bookkeeping, once: the station records the loss (rebuild becomes available) and
        /// the refunds are left where the robot was.</summary>
        private void HandleLoss(Map map, IntVec3 cell)
        {
            if (lossHandled)
            {
                return;
            }
            lossHandled = true;
            X2_Building_AIRobotRechargeStation owner = station;
            station = null;
            if (owner != null && !owner.Destroyed)
            {
                owner.Notify_RobotDestroyed(this, map, cell);
            }
            else
            {
                RobotRefunds.SpawnRefunds(null, def, map, cell);
            }
        }
    }
}
