// Robots Rework. Derived from Misc. Robots (Haplo), CC BY-SA 4.0; see CREDITS.md.
using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Verse.AI;

namespace AIRobot
{
    /// <summary>
    /// The recharge station. Holds its robot in a ThingOwner whose contents are always suspended (a docked robot has
    /// no AI, no jobs, no need ticks); the station's own interval charges and slowly repairs it while powered.
    /// One robot per station, linked by reference both ways. Save contract: class name and the legacy keys
    /// robotSpawned, robotDestroyed, autospawn, isRechargeActive, isRepairRequestActive (written), robot,
    /// isRepairRequestCosts, container (read only); new keys innerContainer, rrRobot, rrRepair, rrThreatDock.
    /// </summary>
    public partial class X2_Building_AIRobotRechargeStation : Building, ISuspendableThingHolder
    {
        public const int StationIntervalTicks = 60;

        /// <summary>Station intervals between self-repair steps (5 x 60 = 300 ticks, as Misc. Robots).</summary>
        private const int SelfRepairEveryIntervals = 5;

        private const int ChargeMoteEveryIntervals = 5;

        private const int NoRobotMoteEveryIntervals = 13;

        /// <summary>Legacy "robotSpawned": a robot was generated or linked once.</summary>
        public bool robotSpawnedOnce;

        /// <summary>Legacy "robotDestroyed": the robot was destroyed; rebuild is available.</summary>
        public bool robotDestroyed;

        /// <summary>Legacy "autospawn": a docked robot leaves by itself once charged (false after a manual deactivate).</summary>
        public bool autospawn = true;

        /// <summary>Legacy "isRechargeActive": written as "the robot is charging here" for old readers.</summary>
        public bool isRechargeActive;

        /// <summary>Legacy "isRepairRequestActive": mirrors <see cref="ActiveRepair"/> != null.</summary>
        public bool isRepairRequestActive;

        private ThingOwner<Pawn> innerContainer;

        private X2_AIRobot robot;

        private RobotRepairTransaction repair;

        /// <summary>The docked robot shelters from a threat (saved "rrThreatDock"): it leaves only through
        /// <see cref="TryReleaseFromShelter"/> after the all-clear, never through the normal autospawn rule.</summary>
        private bool threatDocked;

        // Legacy load-only state (consumed by the migration).
        internal List<X2_AIRobot> legacyContainer;

        internal X2_AIRobot legacyRobotRef;

        internal Dictionary<ThingDef, int> legacyRepairCosts;

        // Transient.
        private CompPowerTrader powerComp;

        private Graphic secondaryGraphic;

        private bool graphicsResolved;

        private bool lastShowsRobot;

        private int intervalCounter;

        public X2_Building_AIRobotRechargeStation()
        {
            innerContainer = NewContainer();
        }

        private ThingOwner<Pawn> NewContainer()
        {
            return new ThingOwner<Pawn>(this, oneStackOnly: true, LookMode.Deep) { dontTickContents = true };
        }

        public X2_ThingDef_AIRobot_Building_RechargeStation Def2 => def as X2_ThingDef_AIRobot_Building_RechargeStation;

        public float RechargeEfficiency => Def2?.rechargeEfficiency ?? 1f;

        /// <summary>Spawned and powered (stations without a power comp count as powered).</summary>
        public bool PowerOn => Spawned && (powerComp == null || powerComp.PowerOn);

        /// <summary>The linked robot: active, docked here, on another map or in the world pawns. Null when none.</summary>
        public X2_AIRobot Robot => robot;

        /// <summary>The robot held inside this station, or null.</summary>
        public X2_AIRobot DockedRobot => innerContainer != null && innerContainer.Count > 0 ? innerContainer[0] as X2_AIRobot : null;

        public bool RobotIsDocked => DockedRobot != null;

        public RobotRepairTransaction ActiveRepair => repair;

        /// <summary>A robot is docked here sheltering from a threat (installed stations only: an uninstalled station runs
        /// no release, its occupant shows as docked; the field keeps the release rule for after the reinstall).</summary>
        public bool ThreatDocked => threatDocked && Spawned && DockedRobot != null;

        /// <summary>The station graphic shows a robot (docked, or a new station that has not released its robot yet).</summary>
        public bool ShowsRobot => RobotIsDocked || (!robotSpawnedOnce && !robotDestroyed && robot == null);

        // ---------------------------------------------------------------- IThingHolder

        public bool IsContentsSuspended => true;

        public ThingOwner GetDirectlyHeldThings()
        {
            return innerContainer;
        }

        public void GetChildHolders(List<IThingHolder> outChildren)
        {
            ThingOwnerUtility.AppendThingHoldersFromThings(outChildren, GetDirectlyHeldThings());
        }

        // ---------------------------------------------------------------- graphics

        public override Graphic Graphic
        {
            get
            {
                Graphic primary = base.Graphic;
                if (ShowsRobot || secondaryGraphic == null)
                {
                    return primary;
                }
                return secondaryGraphic;
            }
        }

        private void ResolveGraphics()
        {
            if (graphicsResolved)
            {
                return;
            }
            graphicsResolved = true;
            string path = Def2?.secondaryGraphicPath;
            GraphicData data = def.graphicData;
            if (path.NullOrEmpty() || data == null)
            {
                return;
            }
            secondaryGraphic = GraphicDatabase.Get<Graphic_Multi>(path, data.Graphic.Shader, data.drawSize, data.color, data.colorTwo);
            lastShowsRobot = !ShowsRobot;
            RefreshGraphic();
        }

        /// <summary>Re-prints the station when the robot/empty graphic changed.</summary>
        public void RefreshGraphic()
        {
            bool shows = ShowsRobot;
            if (shows == lastShowsRobot)
            {
                return;
            }
            lastShowsRobot = shows;
            if (Spawned)
            {
                DirtyMapMesh(Map);
            }
        }

        // ---------------------------------------------------------------- lifecycle

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            powerComp = GetComp<CompPowerTrader>();
            innerContainer ??= NewContainer();
            innerContainer.dontTickContents = true;
            MapComponent_Robots.For(map)?.Register(this);
            if (repair != null)
            {
                MapComponent_RobotRequests.For(map)?.Register(this);
            }
            lastShowsRobot = ShowsRobot;
            LongEventHandler.ExecuteWhenFinished(ResolveGraphics);
        }

        public override void DeSpawn(DestroyMode mode = DestroyMode.Vanish)
        {
            Map map = Map;
            if (repair != null && map != null && !BeingTransportedOnGravship)
            {
                // Uninstalled mid-request: give the delivered ingredients back. Not on a gravship launch: the ship's
                // thing list is already taken, refunds would stay on the departure map; SpawnSetup re-registers the
                // open request after landing.
                CancelRepairInt(map, Position);
            }
            base.DeSpawn(mode);
            if (map != null)
            {
                MapComponent_Robots.For(map)?.Deregister(this);
                MapComponent_RobotRequests.For(map)?.Deregister(this);
            }
        }

        public override void Destroy(DestroyMode mode = DestroyMode.Vanish)
        {
            if (!Destroyed)
            {
                Map map = Spawned ? Map : MapHeld;
                IntVec3 cell = Spawned ? Position : PositionHeld;
                EvacuateRobot(map, cell);
                CancelRepairInt(map, cell);
                UnlinkRobot();
            }
            base.Destroy(mode);
        }

        public override void Notify_MinifiedThingAboutToBeDestroyed(DestroyMode mode)
        {
            base.Notify_MinifiedThingAboutToBeDestroyed(mode);
            EvacuateRobot(MapHeld, PositionHeld);
            UnlinkRobot();
        }

        protected override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!this.IsHashIntervalTick(StationIntervalTicks, delta))
            {
                return;
            }
            intervalCounter++;
            StationInterval();
        }

        /// <summary>Every 60 ticks: charge and repair the docked robot, autospawn, motes, graphic.</summary>
        private void StationInterval()
        {
            if (robot != null && (robot.Destroyed || robot.Dead) && !robot.IsDocked)
            {
                // Safety net; normally the robot reports its own destruction.
                Notify_RobotDestroyed(robot, null, IntVec3.Invalid);
            }
            X2_AIRobot docked = DockedRobot;
            bool powered = PowerOn;
            isRechargeActive = false;
            if (docked == null)
            {
                threatDocked = false;
            }
            if (docked != null)
            {
                if (powered)
                {
                    isRechargeActive = true;
                    TickDocked(docked);
                }
                if (threatDocked)
                {
                    // Independent of power and CanActivate: an unpowered station still lets its shelterer go.
                    TryReleaseFromShelter();
                }
            }
            else if (Spawned && robot != null && robot.Spawned && robot.IsChargingOnPad)
            {
                isRechargeActive = true;
                if (intervalCounter % ChargeMoteEveryIntervals == 0)
                {
                    RobotMotes.ThrowBattery(Position, Map, robot.BatteryLevel);
                }
            }
            else if (Spawned && robotDestroyed && robot == null && intervalCounter % NoRobotMoteEveryIntervals == 0)
            {
                RobotMotes.ThrowNoRobot(Position, Map);
            }
            RefreshGraphic();
        }

        private void TickDocked(X2_AIRobot docked)
        {
            Need_RobotBattery battery = docked.Battery;
            if (battery != null)
            {
                if (battery.CurLevel < 1f)
                {
                    battery.CurLevel += Need_RobotBattery.ChargePerTickBase * RechargeEfficiency * StationIntervalTicks;
                    if (intervalCounter % ChargeMoteEveryIntervals == 0)
                    {
                        RobotMotes.ThrowBattery(Position, Map, battery.CurLevel);
                    }
                }
                if (docked.IsShutDown && battery.CurLevel >= X2_AIRobot.RestartThreshold)
                {
                    docked.LeaveShutdown();
                }
            }
            if (intervalCounter % SelfRepairEveryIntervals == 0 && RobotRepairUtility.SelfRepairStep(docked))
            {
                FleckMaker.ThrowMetaIcon(Position, Map, FleckDefOf.HealingCross);
            }
            // A downed robot (e.g. a missing leg) stays docked until it is repaired or its injuries heal; releasing it
            // would leave it downed next to the station and the rescue job would carry it straight back.
            // During a threat the normal autospawn release is suspended for an occupant with the toggle on (held, not
            // marked as a shelterer: after the all-clear the normal rules above apply again, so a robot docked to
            // charge still leaves only when full and on power). Doctor robots are released as usual: they keep
            // medical work during threats.
            if (autospawn && !threatDocked && repair == null && !docked.IsShutDown && !docked.Downed && (battery == null || battery.CurLevel >= X2_AIRobot.FullThreshold)
                && CanActivate().Accepted && !HeldDuringThreat(docked))
            {
                ReleaseDocked(docked, out _);
            }
        }

        /// <summary>
        /// Gravship launch with "board colony mechs" (Patch_GravshipLaunchShutdown): a robot the threat keeps in this
        /// station (shelter-docked, or a normal occupant held during the threat) is released and exempt, so it can board
        /// instead of being left behind when the station is not on the ship. Never a manual deactivation (autospawn off),
        /// a shut-down or downed robot, or an open repair. Null when nothing was released.
        /// </summary>
        internal X2_AIRobot ReleaseForGravshipBoarding()
        {
            X2_AIRobot docked = DockedRobot;
            if (docked == null || !Spawned || !autospawn || repair != null || docked.IsShutDown || docked.Downed)
            {
                return null;
            }
            if (!threatDocked && !HeldDuringThreat(docked))
            {
                return null;
            }
            if (!ReleaseDocked(docked, out X2_AIRobot released) || released == null)
            {
                return null;
            }
            released.GrantShelterExempt();
            return released;
        }

        /// <summary>A normal occupant stays in the station while its map has an active threat (fresh flag): toggle on
        /// and Doctor work not active.</summary>
        private bool HeldDuringThreat(X2_AIRobot docked)
        {
            return docked.ShelterFromThreats && !RobotShelter.IsDoctorActive(docked) && RobotShelter.ThreatActiveFresh(Map);
        }

        /// <summary>
        /// Lets a shelter-docked robot go once its map is clear (fresh flag) or its toggle is off: autospawn, no open
        /// repair, not shut down or downed, battery at least 0.5 on a powered station or 0.2 on an unpowered one.
        /// During the threat only a robot whose Doctor work was switched on while it sheltered leaves (battery at least
        /// the medical minimum 0.25 as well), like the Doctor occupants HeldDuringThreat does not hold.
        /// Independent of power and <see cref="CanActivate"/>; runs every station interval.
        /// </summary>
        public bool TryReleaseFromShelter()
        {
            X2_AIRobot docked = DockedRobot;
            if (!threatDocked || docked == null || !Spawned)
            {
                return false;
            }
            bool threat = docked.ShelterFromThreats && RobotShelter.ThreatActiveFresh(Map);
            if (threat && !RobotShelter.IsDoctorActive(docked))
            {
                return false;
            }
            if (!autospawn || repair != null || docked.IsShutDown || docked.Downed)
            {
                return false;
            }
            Need_RobotBattery battery = docked.Battery;
            float minLevel = PowerOn ? RobotThreatTuning.ReleaseLevelPowered : RobotThreatTuning.ReleaseLevelUnpowered;
            if (threat)
            {
                // Doctor work switched on while it sheltered: it leaves during the threat for medical work, but only with
                // the battery that medical work needs (else it would stand on the exposed pad).
                minLevel = System.Math.Max(minLevel, RobotThreatTuning.MedicalMinBattery);
            }
            if (battery != null && battery.CurLevel < minLevel)
            {
                return false;
            }
            return ReleaseDocked(docked, out _);
        }

        // ---------------------------------------------------------------- activation / docking

        /// <summary>Whether <see cref="ActivateRobot"/> can release (or create) the robot now.</summary>
        public AcceptanceReport CanActivate()
        {
            if (!Spawned)
            {
                return "RR_StationNotInstalled".Translate();
            }
            if (repair != null)
            {
                return "AIRobot_RepairRobotInProgress".Translate();
            }
            if (!PowerOn)
            {
                return "AIRobot_NoPower".Translate();
            }
            X2_AIRobot docked = DockedRobot;
            if (docked != null)
            {
                if (docked.IsShutDown)
                {
                    return "RR_RobotShutDown".Translate();
                }
                if (docked.Downed)
                {
                    return "RR_RobotDowned".Translate();
                }
                return true;
            }
            if (robot != null)
            {
                return "RR_RobotIsActive".Translate();
            }
            if (robotDestroyed)
            {
                return "AIRobot_RobotIsDestroyed".Translate();
            }
            if (Def2?.RobotKind == null)
            {
                return "RR_NoRobotKind".Translate();
            }
            return true;
        }

        /// <summary>Manual activation (gizmo, Robots tab, "activate all"): releases the docked robot next to the
        /// station; a station without any robot generates its first one (only when no homeless compatible robot is on
        /// the map, unless <paramref name="forceNew"/>). During a threat the released robot is exempt from sheltering
        /// until the all-clear (the player's decision wins). The automatic releases use other paths.</summary>
        public bool ActivateRobot(bool forceNew = false)
        {
            if (!CanActivate().Accepted)
            {
                return false;
            }
            bool threat = RobotShelter.ThreatActiveFresh(Map);
            X2_AIRobot r = DockedRobot;
            if (r == null)
            {
                if (!forceNew && CountHomelessCompatible() > 0)
                {
                    return false;
                }
                r = GenerateRobotInto();
                if (r == null)
                {
                    return false;
                }
            }
            if (!ReleaseDocked(r, out X2_AIRobot released))
            {
                return false;
            }
            if (threat && released.ShelterFromThreats)
            {
                released.GrantShelterExempt();
            }
            return true;
        }

        /// <summary>Drops <paramref name="r"/> out of the container next to the station and links it.</summary>
        private bool ReleaseDocked(X2_AIRobot r, out X2_AIRobot released)
        {
            released = null;
            if (!Spawned || !innerContainer.TryDrop(r, Position, Map, ThingPlaceMode.Near, out Pawn dropped))
            {
                return false;
            }
            released = dropped as X2_AIRobot ?? r;
            robot = released;
            released.SetStation(this);
            robotSpawnedOnce = true;
            robotDestroyed = false;
            autospawn = true;
            threatDocked = false;
            RefreshGraphic();
            RobotTables.NotifyChanged();
            return true;
        }

        /// <summary>Generates the station's robot type straight into the container (docked). Null on failure.</summary>
        public X2_AIRobot GenerateRobotInto()
        {
            if (DockedRobot != null || robot != null)
            {
                return null;
            }
            X2_AIRobot r = RobotFactory.Generate(Def2?.RobotKind, Faction ?? Faction.OfPlayerSilentFail);
            if (r == null)
            {
                return null;
            }
            if (!innerContainer.TryAdd(r))
            {
                Find.WorldPawns.PassToWorld(r, PawnDiscardDecideMode.Discard);
                return null;
            }
            robot = r;
            r.SetStation(this);
            robotSpawnedOnce = true;
            robotDestroyed = false;
            // Generated during a threat: the robot shelters in the station until the all-clear (a manual activation
            // releases it at once and makes it exempt). Not a Doctor robot: it is released for medical work by the
            // normal rules (TickDocked).
            threatDocked = Spawned && !RobotShelter.IsDoctorActive(r) && RobotShelter.ThreatActiveFresh(Map);
            // A deactivation of the dead robot (also a stale one from an old-mod save) does not carry over to the new
            // one, which would otherwise never be released.
            autospawn = true;
            RefreshGraphic();
            RobotTables.NotifyChanged();
            return r;
        }

        /// <summary>Sends the active robot into the station (job AIRobot_GoDespawn). <paramref name="manual"/>:
        /// the player deactivated it, so it stays docked; otherwise it leaves again once charged.</summary>
        public bool RecallRobot(bool manual)
        {
            X2_AIRobot r = robot;
            if (r == null || !r.Spawned || r.Dead || !r.StationAvailable || r.IsShutDown || r.Downed || r.jobs == null)
            {
                return false;
            }
            autospawn = !manual;
            if (manual)
            {
                threatDocked = false;
            }
            if (r.Drafted)
            {
                r.drafter.Drafted = false;
            }
            return r.jobs.TryTakeOrderedJob(JobMaker.MakeJob(AIRobotDefOf.AIRobot_GoDespawn, this), JobTag.Misc);
        }

        /// <summary>
        /// Puts <paramref name="r"/> into the station: from the map (despawned), from another container (e.g. a
        /// colonist carrying it) or from the world pawns. Used by the despawn and rescue jobs. Links the robot.
        /// </summary>
        public bool DockRobot(X2_AIRobot r)
        {
            return DockRobot(r, DockReason.Normal);
        }

        /// <summary>
        /// <see cref="DockRobot(X2_AIRobot)"/> with the reason captured by the caller before anything despawned:
        /// <see cref="DockReason.Shelter"/> marks the occupant as sheltering, committed only after containment.
        /// </summary>
        public bool DockRobot(X2_AIRobot r, DockReason reason)
        {
            if (r == null || r.Dead || r.Destroyed || Destroyed)
            {
                return false;
            }
            X2_AIRobot docked = DockedRobot;
            if (docked != null)
            {
                return docked == r;
            }
            if (robot != null && robot != r)
            {
                return false;
            }
            if (!r.IsCompatibleWith(this))
            {
                return false;
            }
            if (r.Spawned)
            {
                if (r.HasAttachment(ThingDefOf.Fire))
                {
                    r.GetAttachment(ThingDefOf.Fire)?.Destroy();
                }
                if (r.Drafted)
                {
                    r.drafter.Drafted = false;
                }
                r.Map.designationManager.RemoveAllDesignationsOn(r);
                IntVec3 cell = r.Position;
                Map map = r.Map;
                r.DeSpawnOrDeselect();
                if (!innerContainer.TryAdd(r))
                {
                    GenSpawn.Spawn(r, cell, map);
                    return false;
                }
            }
            else if (r.holdingOwner != null)
            {
                if (!r.holdingOwner.TryTransferToContainer(r, innerContainer))
                {
                    return false;
                }
            }
            else
            {
                if (r.IsWorldPawn())
                {
                    Find.WorldPawns.RemovePawn(r);
                }
                if (!innerContainer.TryAdd(r))
                {
                    return false;
                }
            }
            robot = r;
            r.SetStation(this);
            robotSpawnedOnce = true;
            robotDestroyed = false;
            r.ClearShelterExempt();
            threatDocked = reason == DockReason.Shelter;
            if (threatDocked)
            {
                // A shelter dock is never a player deactivation: a stale autospawn=false (a deactivation that was
                // overridden by a later order) would keep the robot docked after the all-clear for good.
                autospawn = true;
            }
            RefreshGraphic();
            RobotTables.NotifyChanged();
            return true;
        }

        /// <summary>Recall (deactivate) every active robot on <paramref name="map"/>.</summary>
        public static void RecallAll(Map map)
        {
            List<X2_Building_AIRobotRechargeStation> stations = MapComponent_Robots.For(map)?.Stations;
            if (stations == null)
            {
                return;
            }
            for (int i = 0; i < stations.Count; i++)
            {
                stations[i].RecallRobot(manual: true);
            }
        }

        /// <summary>Activate every docked robot on <paramref name="map"/> (no new robots are generated).</summary>
        public static void ActivateAll(Map map)
        {
            List<X2_Building_AIRobotRechargeStation> stations = MapComponent_Robots.For(map)?.Stations;
            if (stations == null)
            {
                return;
            }
            for (int i = 0; i < stations.Count; i++)
            {
                if (stations[i].RobotIsDocked)
                {
                    stations[i].ActivateRobot();
                }
            }
        }

        // ---------------------------------------------------------------- adoption

        /// <summary>A living, homeless robot of this station's type (on a player map) can be adopted.</summary>
        public bool CanAdopt(X2_AIRobot r)
        {
            return r != null && !r.Dead && !r.Destroyed && robot == null && DockedRobot == null && Spawned
                && r.Faction != null && r.Faction == Faction && r.IsCompatibleWith(this) && r.IsHomeless && !r.IsDocked;
        }

        /// <summary>Homeless compatible robots spawned on this station's map. Allocates; call from UI actions only.</summary>
        public List<X2_AIRobot> HomelessCompatibleRobots()
        {
            List<X2_AIRobot> result = new List<X2_AIRobot>();
            List<X2_AIRobot> robots = MapComponent_Robots.For(Map)?.Robots;
            if (robots != null)
            {
                for (int i = 0; i < robots.Count; i++)
                {
                    if (CanAdopt(robots[i]))
                    {
                        result.Add(robots[i]);
                    }
                }
            }
            return result;
        }

        /// <summary>Allocation-free count of <see cref="HomelessCompatibleRobots"/>.</summary>
        public int CountHomelessCompatible()
        {
            int count = 0;
            List<X2_AIRobot> robots = Spawned ? MapComponent_Robots.For(Map)?.Robots : null;
            if (robots != null)
            {
                for (int i = 0; i < robots.Count; i++)
                {
                    if (CanAdopt(robots[i]))
                    {
                        count++;
                    }
                }
            }
            return count;
        }

        /// <summary>Makes <paramref name="r"/> this station's robot (its old, unavailable station lets it go).</summary>
        public bool Adopt(X2_AIRobot r)
        {
            if (!CanAdopt(r))
            {
                return false;
            }
            X2_Building_AIRobotRechargeStation old = r.Station;
            if (old != null && old != this)
            {
                old.Notify_RobotAdoptedElsewhere(r);
            }
            robot = r;
            r.SetStation(this);
            robotSpawnedOnce = true;
            robotDestroyed = false;
            if (repair != null && repair.isRebuild)
            {
                CancelRepairInt(Map, Position);
            }
            Messages.Message("RR_RobotAdopted".Translate(r.LabelShort, LabelShort), new LookTargets(r, this), MessageTypeDefOf.PositiveEvent, historical: false);
            RefreshGraphic();
            return true;
        }

        internal void Notify_RobotAdoptedElsewhere(X2_AIRobot r)
        {
            if (robot == r)
            {
                robot = null;
                RefreshGraphic();
            }
        }

        // ---------------------------------------------------------------- loss / evacuation

        /// <summary>The robot was destroyed: rebuild becomes available, refunds are left (Misc. Robots rules).</summary>
        public void Notify_RobotDestroyed(X2_AIRobot r, Map map, IntVec3 cell)
        {
            if (r == null || r != robot)
            {
                return;
            }
            robot = null;
            robotDestroyed = true;
            robotSpawnedOnce = true;
            threatDocked = false;
            // A deactivation belonged to the dead robot; the rebuilt one leaves by itself again.
            autospawn = true;
            r.ClearStation(this);
            if (repair != null && !repair.isRebuild)
            {
                CancelRepairInt(MapHeld, PositionHeld);
            }
            RobotRefunds.SpawnRefunds(Def2, r.def, map, cell);
            RefreshGraphic();
            RobotTables.NotifyChanged();
        }

        /// <summary>Legacy wreck (X2_AIRobot_disabled) found on load: the robot counts as destroyed.</summary>
        public void Notify_LegacyWreck()
        {
            if (robot == null && DockedRobot == null)
            {
                robotDestroyed = true;
                robotSpawnedOnce = true;
                RefreshGraphic();
            }
        }

        /// <summary>Lets go of the linked robot (station destroyed/uninstalled for good).</summary>
        private void UnlinkRobot()
        {
            threatDocked = false;
            if (robot != null)
            {
                robot.ClearStation(this);
                robot = null;
            }
        }

        /// <summary>Empties the station before it is destroyed: the docked robot is placed near
        /// <paramref name="cell"/>; if that is impossible it is passed to the world pawns (kept) and marked lost.</summary>
        private void EvacuateRobot(Map map, IntVec3 cell)
        {
            threatDocked = false;
            if (innerContainer == null)
            {
                return;
            }
            while (innerContainer.Count > 0)
            {
                Pawn p = innerContainer[0];
                X2_AIRobot r = p as X2_AIRobot;
                bool placed = false;
                if (map != null && cell.IsValid && cell.InBounds(map))
                {
                    placed = innerContainer.TryDrop(p, cell, map, ThingPlaceMode.Near, out Pawn _);
                }
                if (!placed)
                {
                    innerContainer.Remove(p);
                    if (!p.Destroyed && !p.IsWorldPawn())
                    {
                        Find.WorldPawns.PassToWorld(p, PawnDiscardDecideMode.KeepForever);
                    }
                    r?.MarkLostToWorld();
                    Messages.Message("RR_RobotLost".Translate(p.LabelShort), MessageTypeDefOf.NegativeEvent, historical: false);
                }
                else
                {
                    Messages.Message("RR_RobotEvacuated".Translate(p.LabelShort), p, MessageTypeDefOf.NeutralEvent, historical: false);
                }
                if (r != null)
                {
                    r.ClearStation(this);
                    if (robot == r)
                    {
                        robot = null;
                    }
                }
            }
        }

        // ---------------------------------------------------------------- save

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref robotSpawnedOnce, "robotSpawned", false);
            Scribe_Values.Look(ref robotDestroyed, "robotDestroyed", false);
            Scribe_Values.Look(ref autospawn, "autospawn", true);
            Scribe_Values.Look(ref isRechargeActive, "isRechargeActive", false);
            if (Scribe.mode == LoadSaveMode.Saving)
            {
                isRepairRequestActive = repair != null;
                if (robot != null && (robot.Destroyed || robot.Discarded))
                {
                    robot = null;
                }
            }
            Scribe_Values.Look(ref isRepairRequestActive, "isRepairRequestActive", false);
            Scribe_References.Look(ref robot, "rrRobot");
            Scribe_Deep.Look(ref innerContainer, "innerContainer", this);
            Scribe_Deep.Look(ref repair, "rrRepair");
            Scribe_Values.Look(ref threatDocked, "rrThreatDock", false);
            ExposeLegacyData();
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                innerContainer ??= NewContainer();
                innerContainer.dontTickContents = true;
                RobotMigration.Register(this);
            }
        }

        // ---------------------------------------------------------------- inspect

        public override string GetInspectString()
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder(base.GetInspectString());
            X2_AIRobot docked = DockedRobot;
            if (robot != null)
            {
                sb.AppendInNewLine("AIRobot_RobotIs".Translate() + " " + robot.LabelShort + " (" + robot.StateLabel + ")");
                Need_RobotBattery battery = robot.Battery;
                if (battery != null)
                {
                    sb.AppendInNewLine("AIRobot_Battery".Translate() + " " + battery.CurLevel.ToStringPercent());
                }
                if (robot.Spawned && Spawned && robot.Map == Map && !Position.InAllowedArea(robot))
                {
                    sb.AppendInNewLine("RR_StationOutsideArea".Translate());
                }
            }
            else if (robotDestroyed)
            {
                sb.AppendInNewLine("AIRobot_RobotIsDestroyed".Translate());
            }
            else if (!robotSpawnedOnce && docked == null)
            {
                sb.AppendInNewLine("RR_RobotNotActivated".Translate());
            }
            else
            {
                sb.AppendInNewLine("RR_NoRobotLinked".Translate());
            }
            if (repair != null)
            {
                sb.AppendInNewLine((repair.isRebuild ? "RR_RebuildStatus" : "RR_RepairStatus").Translate(repair.StatusString()));
            }
            if (threatDocked && docked != null)
            {
                sb.AppendInNewLine("RR_StationSheltering".Translate(docked.LabelShort));
            }
            return sb.ToString().TrimEndNewlines();
        }
    }
}
