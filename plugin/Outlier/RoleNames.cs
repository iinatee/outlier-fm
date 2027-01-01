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
