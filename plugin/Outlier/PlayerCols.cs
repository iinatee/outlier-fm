using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// The columns there are of any player, for every list of players of Outlier's (ColumnRule): FM's own figures by the names FM's tables ask them by, and Outlier's (the data score, the figures
// a game against the league's players of the position, time left, room to grow). A list has columns of its own besides
internal static class PlayerCols
{
    private static ListCol C(string group, string key, string name, string head, float want, ColAs how, string path, string also = "", float least = 0, bool low = false, string tells = "") =>
        new() { Key = key, Name = name, Head = head, Group = group, Want = Math.Max(want, Over(head == "" ? name : head)), Least = Math.Max(least > 0 ? least : want, Over(head == "" ? name : head)), As = how, Path = path, Also = also, Low = low, Tells = tells };
    private static float Over(string head) => Sheet.Wide(head, 12, true) + 2;       // a heading is never cut

    internal const string Player = "Player", Ability = "Ability", Form = "Form and fitness", Contract = "Contract", Training = "Training", Technical = "Technical", Mental = "Mental", Physical = "Physical", Keeping = "Goalkeeping",
        Attack = "Stats: attacking", Create = "Stats: creating", Defend = "Stats: defending", Keep = "Stats: goalkeeping", Other = "Stats: other";

    private static IEnumerable<ListCol> Facts()
    {
        yield return C(Player, "age", "Age", "", 34, ColAs.Number, "Age", low: true);
        yield return C(Player, "nation", "Nationality", "", 120, ColAs.Text, "Nation.Name", least: 92);
        yield return C(Player, "height", "Height", "", 56, ColAs.Height, "Height");
        yield return C(Player, "foot", "Preferred foot", "Foot", 76, ColAs.Text, "Footedness.PreferredFootString", least: 60);
        yield return C(Player, "personality", "Personality", "", 140, ColAs.Text, "Personality", least: 104);
        yield return C(Player, "number", "Squad number", "No.", 34, ColAs.Number, "SquadNumber", low: true);
        yield return C(Player, "homegrown", "Home-grown status", "Home-grown", 150, ColAs.Text, "HomeGrownStatusText", least: 104);
        yield return C(Player, "caps", "International caps", "Caps", 38, ColAs.Number, "PlayerNationalTeamAppearances");
        yield return C(Player, "capgoals", "International goals", "Int. goals", 60, ColAs.Number, "PlayerNationalTeamGoals");

        yield return C(Ability, "now", "Current ability", "Current", 80, ColAs.Stars, "CurrentAbilityStarRange", least: 76);
        yield return C(Ability, "then", "Potential ability", "Potential", 80, ColAs.Stars, "PotentialAbilityStarRange", least: 76);
        yield return C(Ability, "grow", "Room to grow", "", 88, ColAs.Grow, "CurrentAbilityStarRange", "PotentialAbilityStarRange", tells: "Potential less current ability");
        yield return C(Ability, "score", "Data score", "", 66, ColAs.Score, "", tells: "Outlier's score out of 100, in the player's best position");

        yield return C(Form, "average", "Average rating", "Av. rating", 64, ColAs.Two, "SeasonStatsCombinedRow.AverageRating");
        yield return C(Form, "apps", "Appearances", "Apps", 52, ColAs.Text, "SeasonStatsCombinedRow.Appearances");
        yield return C(Form, "goals", "Goals", "", 40, ColAs.Number, "SeasonStatsCombinedRow.Goals");
        yield return C(Form, "assists", "Assists", "", 46, ColAs.Number, "SeasonStatsCombinedRow.Assists");
        yield return C(Form, "best", "Player of the match", "PoM", 38, ColAs.Number, "SeasonStatsCombinedRow.PlayerOfTheMatchAwards");
        yield return C(Form, "condition", "Condition", "", 62, ColAs.Percent, "Condition");
        yield return C(Form, "sharp", "Match sharpness", "Sharpness", 66, ColAs.Sharp, "Sharpness");
        yield return C(Form, "risk", "Injury risk", "", 86, ColAs.Text, "InjuryRiskLevel", least: 74);
        yield return C(Form, "missed", "Season missed through injury", "Missed", 52, ColAs.Missed, "InjuriesPercentageMissedString", low: true);
        yield return C(Form, "morale", "Morale", "", 92, ColAs.Text, "MoraleString", least: 76);

        yield return C(Contract, "playing", "Agreed playing time", "Playing time", 156, ColAs.Text, "FullContract.AgreedPlayingTime.DisplayValue", least: 116);
        yield return C(Contract, "wage", "Wage", "", 104, ColAs.Money, "FullContract.Wage.DisplayValue", least: 84);
        yield return C(Contract, "expires", "Contract expires", "Expires", 86, ColAs.Date, "FullContract.EndDateShortText", least: 80, low: true);
        yield return C(Contract, "left", "Time left on contract", "Time left", 98, ColAs.Left, "FullContract.ContractTimeRemainingDecription", least: 90, low: true);
        yield return C(Contract, "value", "Transfer value", "Value", 132, ColAs.Range, "TransferValueRange.TransferValueRangeString", least: 112);
        yield return C(Contract, "release", "Minimum fee release clause", "Release clause", 96, ColAs.Money, "FullContract.MinimumFeeReleaseClauseValue.DisplayValue");
        yield return C(Contract, "clubs", "Clubs interested", "Interest", 56, ColAs.Clubs, "ActiveInterestedClubsCount");
        yield return C(Contract, "status", "Transfer status", "", 130, ColAs.Text, "TransferStatusDetails.TransferStatusDescription", least: 98);
    }

    internal static string[] Names(string group) => Attributes.First(g => g.Group == group).Of.Split('|').Select(s => s.Split(':')[0]).ToArray();
    private static readonly (string Group, string Of)[] Attributes =
    {
        (Technical, "Corners:Cor|Crossing:Cro|Dribbling:Dri|Finishing:Fin|First Touch:Fir|Free Kicks:Fre|Heading:Hea|Long Shots:Lon|Long Throws:L Th|Marking:Mar|Passing:Pas|Penalty Taking:Pen|Tackling:Tck|Technique:Tec"),
        (Mental, "Aggression:Agg|Anticipation:Ant|Bravery:Bra|Composure:Cmp|Concentration:Cnt|Decisions:Dec|Determination:Det|Flair:Fla|Leadership:Ldr|Off the Ball:OtB|Positioning:Pos|Teamwork:Tea|Vision:Vis|Work Rate:Wor"),
        (Physical, "Acceleration:Acc|Agility:Agi|Balance:Bal|Jumping Reach:Jum|Natural Fitness:Nat|Pace:Pac|Stamina:Sta|Strength:Str"),
        (Keeping, "Aerial Reach:Aer|Command of Area:Cmd|Communication:Com|Eccentricity:Ecc|Handling:Han|Kicking:Kic|One on Ones:1v1|Punching:Pun|Reflexes:Ref|Rushing Out:TRO|Throwing:Thr"),
    };
    // An attribute of ours by FM's name for it, which spells some of them another way ("Off The Ball"); null: none of them
    internal static string Foot(string fm) { int at = (fm ?? "").IndexOf("footed", StringComparison.OrdinalIgnoreCase); return at > 1 && at + 6 == fm.Length ? fm.Substring(0, at).TrimEnd(' ', '-') : fm ?? ""; }
    internal static string Like(string fm)
    {
        static string Bare(string x) => new string((x ?? "").Where(char.IsLetter).ToArray()).ToLowerInvariant();
        string b = Bare(fm); if (b == "") return null;
        _like ??= Attributes.SelectMany(g => g.Of.Split('|').Select(x => x.Split(':')[0])).ToDictionary(Bare);
        return _like.TryGetValue(b, out string n) ? n : b switch { "rushingouttendency" => "Rushing Out", "punchingtendency" => "Punching", "gkrushingout" => "Rushing Out", _ => null };
    }
    private static Dictionary<string, string> _like;
    internal static string Fm(string name) => "Attribute" + name switch { "Off the Ball" => "Movement", "Punching" => "TendencyToPunch", "One on Ones" => "OneOnOnes", "Command of Area" => "CommandOfArea", _ => name.Replace(" ", "") };

    private static string Of(string key) => key switch
    {
        "xG" or "npxG" or "Sh" or "SoT" or "G" or "Drb" => Attack,
        "xA" or "KP" or "OKP" or "CC" or "Ast" or "Cr" or "CrA" or "Prog" or "Pas" or "Pas%" => Create,
        "Press" or "PrsA" or "PossW" or "Tck" or "Tck%" or "KTck" or "Int" or "Hdr" or "Hdr%" or "KHdr" or "Clr" or "Blk" => Defend,
        "xGP" or "Sv%" or "xSv%" or "CS" or "Held%" or "Con" or "Sav" or "PenF" or "PenS" => Keep,
        _ => Other,
    };
    // totals of the season; the rest are for every 90 minutes, or a share
    private static readonly HashSet<string> Totals = new() { "Mis", "YC", "RC", "PenF", "PenS" };

    internal static readonly ListCol[] All = Facts()
        .Concat(Attributes.SelectMany(g => g.Of.Split('|').Select(s => s.Split(':')).Select(p => C(g.Group, "a:" + p[0].Replace(" ", "").ToLowerInvariant(), p[0], p[1], 38, ColAs.Attribute, Fm(p[0])))))
        .Concat(new[] { C(Attack, "s:npxgxa", "npxG and xA together", "npxG+xA", 62, ColAs.Sum, "npxG", "xA", tells: "Every 90 minutes") })
        .Concat(ScoreRule.Raws.OrderBy(r => Array.IndexOf(new[] { Attack, Create, Defend, Keep, Other }, Of(r.Key))).Select(r =>
            r.Key is "G" or "Ast" ? C(Of(r.Key), "s:" + r.Key.ToLowerInvariant(), r.Label + " every 90 minutes", r.Label + "/90", 48, ColAs.Stat, r.Key) :      // (the season's goals and assists have the plain names)
            C(Of(r.Key), "s:" + r.Key.ToLowerInvariant(), r.Label, r.Label.Length <= 9 ? "" : r.Short.Length <= 9 ? r.Short : r.Key, 48, ColAs.Stat, r.Key, low: r.Low, tells: Totals.Contains(r.Key) ? "This season" : r.Key.EndsWith("%") ? "" : "Every 90 minutes")))
        .ToArray();

    // Figures stand at the right of their column in a list whose own do
    internal static readonly ListCol[] Right = All.Select(c => c.As is ColAs.Number or ColAs.Two or ColAs.Percent or ColAs.Attribute or ColAs.Money or ColAs.Range or ColAs.Sharp or ColAs.Score or ColAs.Stat or ColAs.Sum or ColAs.Height or ColAs.Date ? c.At(1) : c).ToArray();

    // The groups in the menu's order
    internal static readonly string[] Groups = { Player, Ability, Form, Contract, Training, Technical, Mental, Physical, Keeping, Attack, Create, Defend, Keep, Other };

    // ---- what a value says ------------------------------------------------------------------------------------------------------------------------------------------------

    private static uint? Ink(OwnRule.Tone t) => t switch { OwnRule.Tone.Soft => Sheet.Soft, OwnRule.Tone.Good => Olr.GoodText, OwnRule.Tone.Better => Olr.GoodText, OwnRule.Tone.Warn => Olr.Amber, OwnRule.Tone.Bad => Olr.BadText, _ => null };
    private static ColVal Say(OwnRule.Said s, double num) => new() { Text = s.Text, Ink = Ink(s.Tone), Num = num };
    private static double Months(string t) { double n = 0; bool any = false; foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(t ?? "", @"(\d+)\s*(y|m|w|d)", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) { any = true; int v = int.Parse(m.Groups[1].Value); n += char.ToLowerInvariant(m.Groups[2].Value[0]) switch { 'y' => 12 * v, 'm' => v, 'w' => v / 4.345, _ => v / 30.4 }; } return any ? n : double.NaN; }

    // FM's words (s) and figure (n, NaN where it gave none) for a column that is one value of FM's
    internal static ColVal Value(ListCol c, string s, double n)
    {
        s = (s ?? "").Trim(); if (s.ToUpperInvariant() is "N/A" or "-") s = ""; if (double.IsNaN(n)) n = OwnRule.Figure(s); string F(string how) => n.ToString(how, Sheet.Inv);
        switch (c.As)
        {
            case ColAs.Number: return double.IsNaN(n) || c.Key is "age" or "number" && n <= 0 ? new() { Text = s } : new() { Text = F("0"), Num = n };
            case ColAs.Two: return double.IsNaN(n) || n <= 0 ? new() : new() { Text = F("0.00"), Num = n, Ink = Sheet.RatingInk(n) };
            case ColAs.Percent: if (double.IsNaN(n) || n < 0) return new(); if (n <= 1.0001 && n > 0) n *= 100; return new() { Text = F("0") + "%", Num = n, Ink = Scale.Band((int)n) };
            case ColAs.Sharp: { double v = n is > 100 and <= 10000 ? n / 100 : n is > 0 and <= 100 ? n : double.NaN; if (double.IsNaN(v)) return new(); n = Math.Min(100, v); return new() { Text = F("0") + "%", Num = v, Ink = MatchGrid.SharpInk(v) }; }
            case ColAs.Money: return Say(OwnRule.Parse(s) is { Year: > 0 } ? new(s, OwnRule.Tone.Plain) : OwnRule.Amount(s), OwnRule.Parse(s) is { Known: true } m ? m.Value * (m.Year > 0 ? m.Year / 52 : 1) : double.NaN);
            case ColAs.Range: return new() { Text = s, Num = Middle(s) };
            case ColAs.Date: return new() { Text = s, Num = ColumnRule.Day(s) };
            case ColAs.Left: return Say(OwnRule.TimeLeft(s), Months(s));
            case ColAs.Clubs: return Say(OwnRule.Clubs(s == "" && !double.IsNaN(n) ? F("0") : s), n);
            case ColAs.Missed: { var q = OwnRule.Missed(s); return Say(q, OwnRule.Figure(q.Text.Replace("%", ""))); }
            case ColAs.Height: return n is >= 120 and <= 230 ? new() { Text = F("0") + " cm", Num = n } : new() { Text = s, Num = Tall(s) };
            case ColAs.Text when c.Key == "foot": return new() { Text = Foot(s) };      // (the heading says what it is of; "Right-Footed" was cut off under it)
            case ColAs.Text when c.Key == "risk": return double.IsNaN(n) ? new() { Text = s } : new() { Text = TrainingRule.Risk(n), Num = n < 0 ? double.NaN : n };
            case ColAs.Text when c.Key == "apps": { float g = ScoreRule.Games(s); return new() { Text = s, Num = float.IsNaN(g) ? double.NaN : g }; }
            default: return new() { Text = s };
        }
    }
    private static double Middle(string s) { var ends = (s ?? "").Replace('\u2013', '-').Split('-').Select(x => OwnRule.Parse(x)).Where(x => x.Known).Select(x => x.Value).ToArray(); return ends.Length == 0 ? double.NaN : ends.Average(); }
    // 6'1": the feet and the inches
    private static double Tall(string s) { var p = System.Text.RegularExpressions.Regex.Matches(s ?? "", @"\d+").Select(m => m.Value.Length > 4 ? 0 : int.Parse(m.Value)).ToArray(); return p.Length == 2 && p[0] < 9 ? p[0] * 12 + p[1] : p.Length > 0 ? p[0] * (p[0] < 9 ? 12 : 1) : double.NaN; }

    // From the least to the most a player's attribute may be, where FM isn't sure
    internal static ColVal Attribute(double lo, double hi)
    {
        if (double.IsNaN(hi) || hi <= 0) hi = lo; if (double.IsNaN(lo) || lo <= 0) lo = hi; if (double.IsNaN(hi) || hi <= 0) return new(); if (hi - lo > 18) return new(); double mid = (lo + hi) / 2;      // (1 to 20: nobody knows)
        return new() { Text = Math.Abs(hi - lo) < 0.5 ? hi.ToString("0", Sheet.Inv) : $"{lo:0}-{hi:0}", Num = mid, Ink = Scale.Attr((float)Math.Round(mid)) };
    }
    internal static ColVal Star(double lo, double hi) { var s = RecruitRule.Sure(lo, hi); return s.Known ? new() { Stars = s, Num = s.Value + (s.Youth ? 0 : 100) } : new(); }
    internal static ColVal Grow(double a, double b, double c, double d) { string R(double x, double y) => $"{x.ToString(Sheet.Inv)}|{y.ToString(Sheet.Inv)}"; var s = OwnRule.Grow(R(a, b), R(c, d)); return Say(s, s.Text == "-" ? double.NaN : s.Text[0] == '+' ? OwnRule.Figure(s.Text.Substring(1).Split(' ')[0]) : 0); }
    // pct: where it stands among the league's players of the position; none where there were too few minutes
    internal static ColVal Stat(string key, float v, int? pct) => float.IsNaN(v) || float.IsInfinity(v) ? new() : new() { Text = key.EndsWith("%") && v is > 0 and <= 1 ? RecruitPlan.Figure(key, v * 100) + "%" : RecruitPlan.Figure(key, v) + (key.EndsWith("%") ? "%" : ""), Num = key.EndsWith("%") && v is > 0 and <= 1 ? v * 100 : v, Ink = pct is { } p ? Scale.Band(p) : null };

    // ---- a value in its row -------------------------------------------------------------------------------------------------------------------------------------------------

    // in: FM has been asked and has had its time: a dash then, and nothing before
    internal static void Cell(Bx row, ListCol c, float x, float mid, float w, ColVal v, bool known, float at = 13)
    {
        if (v is not { Any: true }) { if (known) Sheet.T(row, x, mid - 9.5f, w, "-", at, Sheet.Mute, false, c.Stands); return; }
        if (v.Stars.Known) { row.Add(new Bx { X = x + Math.Max(0, (w - 72) / 2), Y = mid - 8, W = 72, H = 16, Stars = v.Stars }); return; }
        float size = at; while (size > 11 && Sheet.Wide(v.Text, size) > w) size--; string s = TrainingPlan.Fitted(v.Text, w, size); var t = Sheet.T(row, x, (float)Math.Round(mid - size * 0.72f), w, s, size, v.Ink ?? Sheet.Txt, false, c.Stands);
        if (s != v.Text) { t.TipTitle = c.Name; t.Tip = new() { ("", v.Text) }; }
    }
}
