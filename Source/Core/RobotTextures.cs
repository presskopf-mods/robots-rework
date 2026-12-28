// Robots Rework. Icons from Misc. Robots (mrofa, Vas), CC BY-SA 4.0; see CREDITS.md.
using UnityEngine;
using Verse;

namespace AIRobot
{
    /// <summary>Gizmo icons of robots and stations, loaded once on the main thread.</summary>
    [StaticConstructorOnStartup]
    public static class RobotTextures
    {
        public static readonly Texture2D ShutDown = ContentFinder<Texture2D>.Get("UI/Commands/Robots/UI_ShutDown");

        public static readonly Texture2D ShutDownAll = ContentFinder<Texture2D>.Get("UI/Commands/Robots/UI_ShutDownAll");

        public static readonly Texture2D Start = ContentFinder<Texture2D>.Get("UI/Commands/Robots/UI_Start");

        public static readonly Texture2D StartAll = ContentFinder<Texture2D>.Get("UI/Commands/Robots/UI_StartAll");

        public static readonly Texture2D Search = ContentFinder<Texture2D>.Get("UI/Commands/Robots/UI_Search");

        public static readonly Texture2D ForceRecharge = ContentFinder<Texture2D>.Get("UI/Commands/Robots/UI_ForceRecharge");

        public static readonly Texture2D RepairActive = ContentFinder<Texture2D>.Get("UI/Commands/Robots/UI_Repair_Active");

        public static readonly Texture2D RepairNotActive = ContentFinder<Texture2D>.Get("UI/Commands/Robots/UI_Repair_NotActive");

        public static readonly Texture2D Adopt = ContentFinder<Texture2D>.Get("UI/Commands/Robots/UI_Start_Allow_IncidentMap");

        public static readonly Texture2D Info = ContentFinder<Texture2D>.Get("UI/Commands/Robots/UI_Info");
    }
}
