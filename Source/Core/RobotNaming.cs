// Robots Rework. Naming of robots; the NameTriple handling keeps the Misc. Robots (Haplo) scheme, CC BY-SA 4.0;
// see CREDITS.md.
using System;
using System.Collections.Generic;
using RimWorld;
using Verse;

namespace AIRobot
{
    /// <summary>
    /// Robot names follow vanilla's numeric mech scheme: NameSingle("&lt;kind label&gt; &lt;n&gt;", numerical), the name
    /// PawnGenerator already gives every player mech (Pawn.GenerateNecessaryName, NameStyle.Numeric) and the one all
    /// robots of Misc. Robots++ in old saves carry ("Hauler Bot (Tier 1) 1"). Robots named by the old Misc. Robots code keep
    /// their NameTriple("Robot", "&lt;label&gt; &lt;n&gt;", "...") when they are renumbered.
    /// </summary>
    public static class RobotNaming
    {
        /// <summary>A fresh vanilla numeric name (lowest number not used by any NameSingle, as vanilla does).</summary>
        public static Name NewName(X2_AIRobot robot)
        {
            return PawnBioAndNameGenerator.GeneratePawnName(robot, NameStyle.Numeric);
        }

        /// <summary>The prefix of the robot's numeric name: its kind label, as vanilla's numeric naming uses it.</summary>
        public static string NumberLabel(Pawn robot)
        {
            return robot.KindLabel.CapitalizeFirst();
        }

        /// <summary>The number at the end of the robot's name: vanilla scheme (kind label) first, then the old
        /// Misc. Robots scheme (thing label).</summary>
        public static bool TryParseOwnNumber(Pawn robot, out int number)
        {
            return TryParseNumber(robot.Name, NumberLabel(robot), out number)
                || TryParseNumber(robot.Name, robot.def.LabelCap.ToString(), out number);
        }

        public static bool TryParseNumber(Name name, string label, out int number)
        {
            number = 0;
            string nick = (name as NameTriple)?.Nick ?? (name as NameSingle)?.Name;
            if (nick == null || label == null || nick.Length <= label.Length + 1 || !nick.StartsWith(label + " ", StringComparison.Ordinal))
            {
                return false;
            }
            return int.TryParse(nick.AsSpan(label.Length + 1), out number);
        }

        /// <summary>Renumbers robots that share a full name with an earlier robot (the old mods could create two
        /// "Hauler Bot (Tier 1) 1"). A NameSingle robot gets the next free vanilla numeric name; a legacy NameTriple
        /// robot keeps first and last name and gets a free number in its nickname. Returns the number renamed.</summary>
        public static int RenumberDuplicates()
        {
            List<Pawn> pawns = PawnsFinder.AllMapsWorldAndTemporary_Alive;
            List<X2_AIRobot> robots = new List<X2_AIRobot>();
            for (int i = 0; i < pawns.Count; i++)
            {
                if (pawns[i] is X2_AIRobot r && r.Name != null)
                {
                    robots.Add(r);
                }
            }
            robots.SortBy(r => r.thingIDNumber);
            HashSet<string> seen = new HashSet<string>();
            Dictionary<string, HashSet<int>> reserved = new Dictionary<string, HashSet<int>>();
            int renamed = 0;
            for (int i = 0; i < robots.Count; i++)
            {
                X2_AIRobot r = robots[i];
                string full = r.Name.ToStringFull;
                if (seen.Add(full))
                {
                    continue;
                }
                if (r.Name is NameTriple old && TrySplitNick(old.Nick, out string label))
                {
                    if (!reserved.TryGetValue(label, out HashSet<int> taken))
                    {
                        taken = new HashSet<int>();
                        reserved[label] = taken;
                    }
                    int number = NextFreeTripleNumber(label, taken);
                    taken.Add(number);
                    r.Name = new NameTriple(old.First, label + " " + number, old.Last);
                }
                else
                {
                    // The vanilla generator skips every NameSingle in use, this robot's duplicate included.
                    r.Name = NewName(r);
                }
                seen.Add(r.Name.ToStringFull);
                renamed++;
            }
            return renamed;
        }

        /// <summary>"Hauling Bot 3" -> "Hauling Bot". False when the nickname does not end in a number.</summary>
        private static bool TrySplitNick(string nick, out string label)
        {
            label = null;
            if (nick == null)
            {
                return false;
            }
            int space = nick.LastIndexOf(' ');
            if (space <= 0 || !int.TryParse(nick.AsSpan(space + 1), out _))
            {
                return false;
            }
            label = nick.Substring(0, space);
            return true;
        }

        /// <summary>1 + the highest number in a NameTriple nickname "&lt;label&gt; &lt;n&gt;" of any living robot, also
        /// above the numbers <paramref name="extraTaken"/> the caller reserved.</summary>
        private static int NextFreeTripleNumber(string label, HashSet<int> extraTaken)
        {
            int max = 0;
            List<Pawn> pawns = PawnsFinder.AllMapsWorldAndTemporary_Alive;
            for (int i = 0; i < pawns.Count; i++)
            {
                if (pawns[i] is X2_AIRobot r && r.Name is NameTriple && TryParseNumber(r.Name, label, out int n) && n > max)
                {
                    max = n;
                }
            }
            foreach (int n in extraTaken)
            {
                if (n > max)
                {
                    max = n;
                }
            }
            return max + 1;
        }
    }
}
