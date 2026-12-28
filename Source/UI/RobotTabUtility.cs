// Robots Rework. Robots tab helpers. Derived from Misc. Robots (Haplo), CC BY-SA 4.0; see CREDITS.md.
using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace AIRobot
{
    /// <summary>Row collection, colours and jump helpers shared by the Robots tab, its columns and the alerts.</summary>
    [StaticConstructorOnStartup]
    public static class RobotTabUtility
    {
        public static readonly Color StateGood = new Color(0.55f, 0.85f, 0.55f);

        public static readonly Color StateIdle = new Color(0.78f, 0.78f, 0.78f);

        public static readonly Color StateBad = new Color(0.95f, 0.45f, 0.4f);

        public static readonly Color StateWarn = new Color(0.95f, 0.75f, 0.35f);

        /// <summary>Sheltering from a threat: a deliberate, protective state, so neither good (green) nor a fault (red/amber).</summary>
        public static readonly Color StateShelter = new Color(0.55f, 0.75f, 0.95f);

        private static readonly Texture2D BatteryBarTex = SolidColorMaterials.NewSolidColorTexture(new Color(0.35f, 0.75f, 0.95f, 0.45f));

        private static readonly Texture2D LowBatteryBarTex = SolidColorMaterials.NewSolidColorTexture(new Color(0.95f, 0.35f, 0.3f, 0.5f));

        /// <summary>Whether the robot gets a row in the tab.</summary>
        public static bool IsListed(X2_AIRobot robot)
        {
            return robot != null && !robot.Dead && !robot.Destroyed && robot.Faction == Faction.OfPlayer;
        }

        /// <summary>Fills <paramref name="result"/> with the player's robots of <paramref name="map"/>: spawned ones
        /// (map registry) and docked ones, also those inside a minified (uninstalled) station. No map scan.</summary>
        public static void CollectRobots(Map map, List<Pawn> result)
        {
            result.Clear();
            if (map == null)
            {
                return;
            }
            MapComponent_Robots comp = MapComponent_Robots.For(map);
            List<X2_AIRobot> robots = comp.Robots;
            for (int i = 0; i < robots.Count; i++)
            {
                if (IsListed(robots[i]) && robots[i].Spawned)
                {
                    result.Add(robots[i]);
                }
            }
            List<X2_Building_AIRobotRechargeStation> stations = comp.Stations;
            for (int i = 0; i < stations.Count; i++)
            {
                AddDocked(stations[i], result);
            }
            List<Thing> minified = map.listerThings.ThingsOfDef(AIRobotDefOf.AIRobot_MinifiedRechargeStation);
            for (int i = 0; i < minified.Count; i++)
            {
                if (minified[i] is MinifiedThing thing)
                {
                    AddDocked(thing.InnerThing as X2_Building_AIRobotRechargeStation, result);
                }
            }
        }

        private static void AddDocked(X2_Building_AIRobotRechargeStation station, List<Pawn> result)
        {
            if (station == null || station.Destroyed)
            {
                return;
            }
            X2_AIRobot docked = station.DockedRobot;
            if (IsListed(docked) && !result.Contains(docked))
            {
                result.Add(docked);
            }
        }

        /// <summary>Order-insensitive fingerprint of the listed rows, to notice robots appearing or leaving.</summary>
        public static int Signature(List<Pawn> rows)
        {
            int sum = rows.Count;
            for (int i = 0; i < rows.Count; i++)
            {
                unchecked
                {
                    sum += rows[i].thingIDNumber * 31 + 7;
                }
            }
            return sum;
        }

        public static Color StateColor(RobotState state)
        {
            switch (state)
            {
                case RobotState.Working:
                case RobotState.Charging:
                    return StateGood;
                case RobotState.ShutDown:
                case RobotState.Downed:
                case RobotState.Dead:
                    return StateBad;
                case RobotState.NoStation:
                    return StateWarn;
                case RobotState.Sheltering:
                    return StateShelter;
                default:
                    return StateIdle;
            }
        }

        /// <summary>Battery bar with the percentage over <paramref name="cell"/> (the Robots tab column and the energy
        /// column of the vanilla Mechs tab); a grey dash for a robot without a battery.</summary>
        public static void DrawBatteryBar(Rect cell, X2_AIRobot robot)
        {
            if (robot.HasBattery)
            {
                float level = robot.BatteryLevel;
                Widgets.FillableBar(cell.ContractedBy(4f), Mathf.Clamp01(level), level < X2_AIRobot.RestartThreshold ? LowBatteryBarTex : BatteryBarTex,
                    BaseContent.ClearTex, doBorder: false);
                Text.Font = GameFont.Small;
                Text.Anchor = TextAnchor.MiddleCenter;
                Widgets.Label(cell, level.ToStringPercent());
                Text.Anchor = TextAnchor.UpperLeft;
            }
            else
            {
                DrawDash(cell);
            }
        }

        /// <summary>A centred grey dash: "does not apply to robots".</summary>
        public static void DrawDash(Rect cell)
        {
            TextAnchor anchor = Text.Anchor;
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.MiddleCenter;
            GUI.color = Color.gray;
            Widgets.Label(cell, "-");
            GUI.color = Color.white;
            Text.Anchor = anchor;
        }

        /// <summary>Whether the pawn is a player pawn with allowed-area selectors (robots are mechs without an overseer,
        /// which the vanilla area cell refuses).</summary>
        public static bool SupportsAreas(Pawn pawn)
        {
            return pawn.Faction == Faction.OfPlayer && pawn.playerSettings != null && pawn.playerSettings.SupportsAllowedAreas;
        }

        /// <summary>Closes the open main tab after a left click that jumped somewhere (as the vanilla columns do).</summary>
        public static void CloseTabAfterJump()
        {
            if (Current.ProgramState == ProgramState.Playing && Event.current.button == 0)
            {
                Find.MainTabsRoot.EscapeCurrentTab(playSound: false);
            }
        }

        /// <summary>Jumps to the robot's station (also an uninstalled one that is lying around), else to the robot.</summary>
        public static void JumpToStationOrRobot(X2_AIRobot robot)
        {
            X2_Building_AIRobotRechargeStation station = robot.Station;
            if (station != null && !station.Destroyed && station.SpawnedOrAnyParentSpawned)
            {
                CameraJumper.TryJumpAndSelect(new GlobalTargetInfo(station.SpawnedParentOrMe));
                CloseTabAfterJump();
            }
            else if (robot.SpawnedOrAnyParentSpawned)
            {
                CameraJumper.TryJumpAndSelect(new GlobalTargetInfo(robot.SpawnedParentOrMe));
                CloseTabAfterJump();
            }
        }

        /// <summary>Station line for tooltips: name, and why it may not work (not installed, no power).</summary>
        public static string StationLine(X2_AIRobot robot)
        {
            X2_Building_AIRobotRechargeStation station = robot.Station;
            if (station == null || station.Destroyed)
            {
                return "RR_NoStationAssigned".Translate();
            }
            string line = "RR_Tab_Station".Translate(station.LabelCap);
            if (!station.SpawnedOrAnyParentSpawned || !station.Spawned)
            {
                line += "\n" + "RR_StationNotInstalled".Translate();
            }
            else if (!station.PowerOn)
            {
                line += "\n" + "AIRobot_NoPower".Translate();
            }
            return line;
        }

        /// <summary>Centre of a square of <paramref name="size"/> in the first <paramref name="rowHeight"/> pixels of a cell.</summary>
        public static Rect CenteredSquare(Rect cell, float size, float rowHeight = 30f)
        {
            float height = Mathf.Min(cell.height, rowHeight);
            return new Rect(cell.x + (cell.width - size) / 2f, cell.y + (height - size) / 2f, size, size);
        }

        /// <summary>Image button that can be shown disabled (dimmed, with the reason as tooltip). True when clicked while enabled.</summary>
        public static bool IconButton(Rect rect, Texture2D icon, string tip, bool enabled)
        {
            if (enabled)
            {
                return Widgets.ButtonImage(rect, icon, true, tip);
            }
            GUI.color = new Color(1f, 1f, 1f, 0.35f);
            GUI.DrawTexture(rect, icon);
            GUI.color = Color.white;
            if (!tip.NullOrEmpty())
            {
                TooltipHandler.TipRegion(rect, tip);
            }
            return false;
        }
    }
}
