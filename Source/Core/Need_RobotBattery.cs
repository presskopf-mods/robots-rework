// Robots Rework. Battery rates kept from Misc. Robots (Haplo), CC BY-SA 4.0; see CREDITS.md.
using System.Collections.Generic;
using RimWorld;
using Verse;

namespace AIRobot
{
    /// <summary>
    /// The robot battery (NeedDef AIRobot_Battery, enabled by the AIRobot_PowerCore hediff). Drains while the robot
    /// is out working, nothing in standby on its pad, charges on a powered pad in this need's own interval
    /// (150 ticks, the interval's ticks counted once). Docked robots are suspended: their station charges them.
    /// No allocations on the interval path.
    /// </summary>
    public class Need_RobotBattery : Need
    {
        /// <summary>Ticks between NeedInterval calls (vanilla Pawn_NeedsTracker).</summary>
        public const int IntervalTicks = 150;

        /// <summary>Drain per tick while working (the old Rest fall rate, so batteries last as long as before).</summary>
        public const float DrainPerTick = 1.5833333E-05f;

        /// <summary>Base charge per tick (Misc. Robots: 4e-5 x rechargeEfficiency inside, x2 on the pad).</summary>
        public const float ChargePerTickBase = 4E-05f;

        public const float PadChargeFactor = 2f;

        public Need_RobotBattery(Pawn pawn)
            : base(pawn)
        {
            threshPercents = new List<float> { X2_AIRobot.RestartThreshold };
        }

        public override int GUIChangeArrow
        {
            get
            {
                if (pawn is X2_AIRobot robot && !robot.Dead)
                {
                    float change = robot.IsDocked ? robot.DockedChangePerTick() : robot.BatteryChangePerTick();
                    if (change > 0f)
                    {
                        return 1;
                    }
                    if (change < 0f)
                    {
                        return -1;
                    }
                }
                return 0;
            }
        }

        public override void SetInitialLevel()
        {
            CurLevelPercentage = 1f;
        }

        public override void NeedInterval()
        {
            if (IsFrozen || pawn is not X2_AIRobot robot || robot.Dead)
            {
                return;
            }
            float perTick = robot.BatteryChangePerTick();
            if (perTick != 0f)
            {
                CurLevel += perTick * IntervalTicks;
            }
            robot.Notify_BatteryInterval(this);
        }

        public override string GetTipString()
        {
            string tip = base.GetTipString();
            if (pawn is X2_AIRobot robot)
            {
                tip += "\n\n" + "RR_State".Translate(robot.StateLabel);
            }
            return tip;
        }
    }
}
