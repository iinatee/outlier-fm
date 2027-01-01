using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Which moving picture of FM's belongs to a role (RoleMap.cs), without FM or Unity. FM's roles pop-up asks for the picture by a name its
// database gives, and when no picture has that name it says nothing and keeps the last one (FMBodymovinWidget.LoadAndParseData and
// OnJsonLoaded): in 0.16 the Second Striker ran the way of the role chosen before him (owner, 23 Dec 17:12). His picture is there, under
// a name written another way. So the role's own number (FM.UI.InPossessionRole, OutOfPossessionRole: one bit each) says which it is.
internal static class RoleNames
{
    private static readonly Dictionary<long, string> With = Bits(
        (0, "Goalkeeper"), (12, "Goalkeeper-BallPlaying"), (53, "Goalkeeper-NoNonsense"),
        (1, "Centre-Back"), (14, "Centre-Back-Advanced"), (24, "Centre-Back-BallPlaying"), (29, "Centre Back - No Nonsense"), (51, "Centre-Back-Wide"), (54, "CentreBack-Overlapping"),
        (2, "FullBack"), (52, "FullBack-Inverted"), (3, "WingBack"), (38, "WingBack-Advanced"), (44, "WingBack-Inverted"), (55, "WingBack-Playmaking"),
        (4, "DefensiveMidfielder"), (15, "DefensiveMidfielder-DeepLyingPlaymaker"), (16, "DefensiveMidfielder-BoxtoBox"), (46, "DefensiveMidfielder-BoxtoBoxPlaymaker"), (35, "DefensiveMidfielder-Half-Back"),
        (5, "CentralMidfielder"), (57, "CentralMidfielder-Playmaker"), (48, "CentralMidfielder-Wide"), (6, "WideMidfielder"),
        (7, "Winger"), (49, "Winger-HalfSpace"), (27, "Winger-HalfSpaceForward"), (45, "Winger-WideForward"), (43, "Winger-WidePlaymaker"),
        (9, "AttackMidfielder"), (17, "AttackMidfielder-AdvancedPlaymaker"), (56, "AttackMidfielder-Channel"), (32, "AttackMidfielder-FreeRole"), (41, "Attack Midfielder - Second Striker"),
        (11, "CentreForward"), (31, "CentreForward-Channel"), (10, "CentreForward-Deep Lying"), (40, "CentreForward-FalseNine"), (19, "CentreForward-Poacher"), (18, "CentreForward-Target"));

    private static readonly Dictionary<long, string> Without = Bits(
        (0, "OPGoalkeeper"), (1, "OPGoalkeeper-Sweeper"), (2, "OPGoalkeeper-LineHolding"),
        (3, "OPCentralDefender"), (4, "OPCentralDefender-Stopping"), (5, "OPCentralDefender-Covering"),
        (6, "OPWideCentralDefender"), (7, "OPWideCentralDefender-Stopper"), (8, "OPWideCentralDefender-Covering"),
        (9, "OPFullBack"), (10, "OPFullBack-Pressing"), (11, "OPFullBack-Holding"), (12, "OPWingBack"), (13, "OPWingBack-Pressing"), (14, "OPWingBack-Holding"),
        (15, "OPDefensiveMidfielder"), (16, "OPDefensiveMidfielder-Dropping"), (17, "OPDefensiveMidfielder-Pressing"), (18, "OPDefensiveMidfielder-Screener"), (19, "OPDefensiveMidfielder-WideCover"),
        (20, "OPCentralMidfielder"), (27, "OPCentralMidfielder-Pressing"), (28, "OPCentralMidfielder-Screener"), (29, "OPCentralMidfielder-WideCover"),
        (30, "OPAttackingMidfielder"), (31, "OPAttackingMidfielder-Tracking"), (32, "OPAttackingMidfielder-CentralOutlet"), (33, "OPAttackingMidfielder-SplittingOutlet"),
        (35, "OPWideMidfielder"), (36, "OPWideMidfielder-Tracker"), (37, "OPWideMidfielder-WideOutlet"),
        (38, "OPWinger"), (39, "OPWinger-Tracker"), (40, "OPWinger-InvertingOutlet"), (41, "OPWinger-WideOutlet"),
        (42, "OPCentreForward"), (43, "OPCentreForward-Tracker"), (44, "OPCentreForward - CentralOutlet"), (45, "OPCentreForward-SplittingOutlet"));

    // As FM's own screens write them. FM gives the name of a role only in a few places, and the number everywhere (27.2.1)
    private static readonly Dictionary<long, string> Said_ = Bits(
        (0, "Goalkeeper"), (12, "Ball-Playing Goalkeeper"), (53, "No-Nonsense Goalkeeper"),
        (1, "Centre-Back"), (14, "Advanced Centre-Back"), (24, "Ball-Playing Centre-Back"), (29, "No-Nonsense Centre-Back"), (51, "Wide Centre-Back"), (54, "Overlapping Centre-Back"),
        (2, "Full-Back"), (52, "Inside Full-Back"), (3, "Wing-Back"), (38, "Advanced Wing-Back"), (44, "Inside Wing-Back"), (55, "Playmaking Wing-Back"),
        (4, "Defensive Midfielder"), (15, "Deep-Lying Playmaker"), (16, "Box-to-Box Midfielder"), (46, "Box-to-Box Playmaker"), (35, "Half-Back"),
        (5, "Central Midfielder"), (57, "Midfield Playmaker"), (48, "Wide Central Midfielder"), (6, "Wide Midfielder"),
        (7, "Winger"), (49, "Inside Winger"), (27, "Inside Forward"), (45, "Wide Forward"), (43, "Playmaking Winger"),
        (9, "Attacking Midfielder"), (17, "Advanced Playmaker"), (56, "Channel Midfielder"), (32, "Free Role"), (41, "Second Striker"),
        (11, "Centre Forward"), (31, "Channel Forward"), (10, "Deep-Lying Forward"), (40, "False Nine"), (19, "Poacher"), (18, "Target Forward"));
    private static readonly Dictionary<long, string> SaidWithout = Bits(
        (0, "Goalkeeper"), (1, "Sweeper Keeper"), (2, "Line-Holding Keeper"), (3, "Centre-Back"), (4, "Stopping Centre-Back"), (5, "Covering Centre-Back"),
        (6, "Wide Centre-Back"), (7, "Stopping Wide Centre-Back"), (8, "Covering Wide Centre-Back"),
        (9, "Full-Back"), (10, "Pressing Full-Back"), (11, "Holding Full-Back"), (12, "Wing-Back"), (13, "Pressing Wing-Back"), (14, "Holding Wing-Back"),
        (15, "Defensive Midfielder"), (16, "Dropping Defensive Midfielder"), (17, "Pressing Defensive Midfielder"), (18, "Screening Defensive Midfielder"), (19, "Wide Covering Defensive Midfielder"),
        (20, "Central Midfielder"), (27, "Pressing Central Midfielder"), (28, "Screening Central Midfielder"), (29, "Wide Covering Central Midfielder"),
        (30, "Attacking Midfielder"), (31, "Tracking Attacking Midfielder"), (32, "Central Outlet Attacking Midfielder"), (33, "Splitting Outlet Attacking Midfielder"),
        (35, "Wide Midfielder"), (36, "Tracking Wide Midfielder"), (37, "Wide Outlet Wide Midfielder"),
        (38, "Winger"), (39, "Tracking Winger"), (40, "Inside Outlet Winger"), (41, "Wide Outlet Winger"),
        (42, "Centre Forward"), (43, "Tracking Centre Forward"), (44, "Central Outlet Centre Forward"), (45, "Splitting Outlet Centre Forward"));
    // The role's name; "" where the number is none we know
    internal static string Said(bool with, double role) => role >= 1 && role < 9e18 && (with ? Said_ : SaidWithout).TryGetValue((long)role, out var s) ? s : "";

    internal static bool Keeper(bool with, double role) => Said(with, role) is "Goalkeeper" or "Ball-Playing Goalkeeper" or "No-Nonsense Goalkeeper" or "Sweeper Keeper" or "Line-Holding Keeper";
    // The roles that can be played in a position (FM's bits for it: 16 is the centre-back's), ours from FM's own pop-up of them; three: of three in a line, whose outer ones have a few of their own
    private static readonly (int Mask, string With, string Without)[] At_ =
    {
        (1, "0 12 53", "0 1 2"), (16, "1 24 14 29", "3 4 5"), (4 | 8, "2 52 3 44 55 38", "9 10 11 12 13 14"), (32 | 64, "3 38 44 55", "12 13 14"), (128, "4 15 35 16 46", "15 17 18 16 19"), (1024, "5 16 46 57 48 17 56", "20 27 28 29"),
        (256 | 512, "6 7 49 43", "35 36 37"), (2048 | 4096, "7 49 27 45 43", "38 39 40 41"), (8192, "9 17 56 32 41", "30 31 32 33"), (16384, "11 31 10 40 19 18", "42 43 44 45"),
    };
    internal static IEnumerable<long> Here(bool with, int mask, int places)
    {
        foreach (var (of, a, b) in At_) if ((of & mask) != 0) foreach (string bit in ((with ? a : b) + (of == 16 && places > 2 ? with ? " 51 54" : " 6 7 8" : "")).Split(' ')) yield return 1L << int.Parse(bit);
    }

    // In letters, as FM's tables have them. Those seen on FM's own Tactics page stand before ours (Learn): the match page and Tactics say the same of a man
    private static readonly Dictionary<long, string> Letters = Bits(
        (0, "GK"), (12, "BGK"), (53, "NGK"), (1, "CB"), (14, "ACB"), (24, "BCB"), (29, "NCB"), (51, "WCB"), (54, "OCB"), (2, "FB"), (36, "NFB"), (52, "IFB"), (3, "WB"), (38, "AWB"), (44, "IWB"), (55, "PWB"),
        (4, "DM"), (15, "DLP"), (16, "BBM"), (46, "BBP"), (35, "HB"), (28, "BWM"), (33, "A"), (39, "REG"), (50, "SV"), (5, "CM"), (57, "MP"), (47, "MEZ"), (48, "WCM"), (6, "WM"),
        (7, "W"), (49, "IW"), (27, "IF"), (45, "WF"), (43, "PW"), (30, "DW"), (42, "WTF"), (9, "AM"), (17, "AP"), (56, "CHM"), (32, "FR"), (41, "SS"), (37, "ENG"),
        (11, "CF"), (31, "CHF"), (10, "DLF"), (40, "F9"), (19, "P"), (18, "TF"), (20, "CMF"));
    private static readonly Dictionary<long, string> Learnt = new();
    internal static string Short(double role) => !(role >= 1 && role < 9e18) ? null : Learnt.TryGetValue((long)role, out var s) || Letters.TryGetValue((long)role, out s) ? s : null;
    internal static void Learn(double role, string letters) { if (role >= 1 && role < 9e18 && letters is { Length: > 0 and < 5 }) Learnt[(long)role] = letters; }

    private static Dictionary<long, string> Bits(params (int Bit, string Name)[] all)
    {
        var o = new Dictionary<long, string>();
        foreach (var (bit, name) in all) o.Add(1L << bit, name);
        return o;
    }

    // FM's number of the role with this picture, nought where there is none
    internal static long Number(bool with, string picture) => (with ? With : Without).FirstOrDefault(r => r.Value == picture).Key;
    internal static IReadOnlyCollection<string> All(bool with) => (with ? With : Without).Values;

    // The picture of this role, or null: not known, or no role
    internal static string Of(bool with, double role) =>
        role >= 1 && role < 9e18 && (with ? With : Without).TryGetValue((long)role, out var name) ? name : null;

    // The same from words, for when the number can't be read: FM's name for the picture written another way, or else the role's own name, where
    // just one picture ends in it
    internal static string Like(bool with, string asked, string title)
    {
        static string Letters(string s) { var o = new System.Text.StringBuilder(); foreach (char c in s ?? "") if (char.IsLetter(c)) o.Append(char.ToLowerInvariant(c)); return o.ToString(); }
        string a = Letters(asked), t = Letters(title), found = null; int ends = 0;
        foreach (var n in All(with))
        {
            string l = Letters(n);
            if (a != "" && l == a) return n;
            if (t.Length > 5 && l.EndsWith(t, StringComparison.Ordinal)) { ends++; found = n; }
        }
        return ends == 1 ? found : null;
    }

    internal enum Do { Draw, Wait, Load, Nothing }

    internal const float Patience = 0.06f, Last = 1.5f;

    // What to do about the picture. role: Of(), what it should be. asked: the name FM's pitch was last given. loaded: the name of the
    // picture it holds, "" when it found none. before: the picture drawn for the role before. since: how long ago the role changed. FM's own
    // choice counts when it was made for this role and has come; else, once FM has had its time, ours; and never the picture of another role.
    internal static Do Next(string role, string asked, string loaded, string before, bool helped, float since)
    {
        asked ??= ""; loaded ??= "";
        bool come = asked != "" && asked == loaded;
        if (come && (asked == role || asked != (before ?? ""))) return Do.Draw;
        if (since < Patience) return Do.Wait;
        if (role == null) return since < Last ? Do.Wait : Do.Nothing;
        if (!helped) return Do.Load;
        return since < Last ? Do.Wait : Do.Nothing;
    }
}
