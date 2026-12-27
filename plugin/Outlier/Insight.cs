using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Outlier;

// 0.9.0 (Nathan 21 Dec 19:35: "assess the suitability of the current graphs in the data hub provided by FM, and set about
// replacing them with more contextually relevant statistical data graphs, in outlier's style").
//
// FM draws nearly every Data Hub tile as the same scatter of two measures, with no axis names on the tile. Until now
// Outlier drew that same scatter in its own style. This picks the graph that answers the tile's question instead, from
// the same figures (nothing is made up; a graph that lacks what it needs falls back to one that doesn't):
//  * Funnel: a success rate against how many tries it rests on, with the 95% limits around the league's rate. A rate
//    inside the limits is no different from the league's; one outside is a real strength or weakness.
//  * Mirror: for and against, a column up and a column down for every club, ordered by the difference.
//  * Columns: one figure worked out from the two (or joined from another tile), every club ranked.
//  * Map: two measures that say how a team plays, not how well: named corners, both axes named.
//  * Pairs: our players one a row, their two measures as percentiles of the players on the graph (or, for a measure and
//    its expected figure, both on one scale).
//  * Strips: one of ours among few (keepers): a strip of dots for each measure.
// Pure C# (no Unity or FM types): plugin/Outlier.Tests/InsightTests.cs.
internal static class Insight
{
    internal enum Kind { Funnel, Mirror, Columns, Map, Pairs, Strips }

    internal sealed class Pt
    {
        public float X, Y;
        public bool Own;
        public string Name;          // club (Team) or player; null until FM answers
        public float Played = float.NaN;   // games (a club's figures are per game) or minutes / 90 (a player's per 90)
        public float Joined = float.NaN;   // the other tile's measure asked for by Needs(), for this club
    }

    internal sealed class Bar { public string Name; public bool Own; public float V, Up, Down; public int Rank; }
    internal sealed class Dot { public string Name; public bool Own; public float X, Y; public float Z = float.NaN; }
    internal sealed class Pair { public string Name; public float A, B, Minutes = float.NaN; public int PctA, PctB; }

    internal sealed class Plan
    {
        public Kind Kind;
        public bool Players;           // the names are players (not clubs): FM's player card can be asked for them
        public string Head = "";       // what is drawn, on the graph's top line
        // the heading of a panel round the graph: what is compared, where the graph's own top line says how (0.34 had "Percentile among 83 players" twice)
        public string Heading => Kind == Kind.Pairs && !SameScale ? $"{AName} and {LowerFirst(BName)}" : Kind == Kind.Strips ? $"{YName} and {LowerFirst(XName)}" : Head;
        public string Value = "";      // ours, at the right of that line
        public string Chip = "";       // in place of FM's verdict
        public string Take = "";       // in place of FM's sentence
        public float Score = float.NaN;    // 0..1, the chip's band colour; NaN: a style, not a grade
        public string XName = "", YName = "";
        public bool LowerBetter;
        public List<Bar> Bars = new();
        public List<Dot> Dots = new();
        public List<Pair> Pairs = new();
        public Guards.Mids All;            // Columns: the clubs' figures; Mirror: their differences; Funnel: the rates (0..100), its limits drawn round their median
        public Guards.Mids AllX, AllY;     // Map, Strips: of each measure; Pairs: AllY of A, AllX of B. (Pairs stand on percentiles: the median is at 50)
        public bool Limits;                // Funnel: X is a count of tries, limits drawn
        public float Base;                 // Columns: where the columns start from (50 for a share: above and below an even game)
        public int Dp = 2;                  // Columns: decimals of the figures
        public string BaseName = "";       // Columns: what that start is, named under the graph
        public string[] Corners;           // Map: top left, top right, bottom left, bottom right
        public bool FlipX, FlipY;          // Map: drawn with less of the measure to the right / up
        public float Games = float.NaN;    // how many our club has played, where that is known
        public bool SameScale;             // Pairs: A and B on one raw scale (measure and expected)
        public string AName = "", BName = "";
        public string AUnit = "", BUnit = "";      // Pairs: after the raw figure ("per 90")
        public string ATip = "", BTip = "";        // Pairs: the measure as FM counts it, for the hover
        public string UpName = "", DownName = "";
        public uint Mark = ClubInk.None, Ink = ClubInk.None;   // 0.9.4: our club's colour for dots and columns, and for text
    }

    internal const double Z95 = 1.96;

    // ---- reading FM's labels ---------------------------------------------------------------------------------------

    private static readonly Regex RateRe = new(@"%|\bRatio\b|\bRate\b|\bPercentage\b", RegexOptions.IgnoreCase);
    private static readonly Regex TriesRe = new(@"Attempted|\bShots\b(?! On Target)", RegexOptions.IgnoreCase);
    private static readonly Regex DoneRe = new(@"Completed|\bWon\b|\bSaves\b", RegexOptions.IgnoreCase);
    private static readonly Regex LessRe = new(@"(?<!Fouls )\bAgainst\b|Conceded|Faced|\bLost\b|Error|Mistake|Opposition|\bFouls\b(?! (Against|Won|Drawn|Suffered))|\bOpp\b", RegexOptions.IgnoreCase);
    private static readonly Regex UnitRe = new(@"\s*(per (game|90( minutes)?|match)|/ ?(90( minutes)?|gm|game))\b\s*", RegexOptions.IgnoreCase);

    internal static bool IsRate(string l) => !string.IsNullOrEmpty(l) && RateRe.IsMatch(l);
    internal static bool Lower(string l) => !string.IsNullOrEmpty(l) && LessRe.IsMatch(l);
    // FM writes a measure long on one tile and short on another ("Non Penalty Expected Goals per 90", "Non Penalty xG/90
    // Minutes"): the long form is the one compared.
    private static string Long(string l) => Regex.Replace(Regex.Replace(Regex.Replace(l ?? "", @"\bnpxG\b", "Non Penalty Expected Goals", RegexOptions.IgnoreCase), @"\bxG\b", "Expected Goals", RegexOptions.IgnoreCase), @"\bxA\b", "Expected Assists", RegexOptions.IgnoreCase);
    private static string Per(string l) => l != null && Regex.IsMatch(l, @"(per|/) ?90", RegexOptions.IgnoreCase) ? " per 90" : "";
    private static bool Has(string l, string part) => l != null && l.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0;

    // "Tackles Won Ratio (%)" -> "Tackles won %"; "Expected Goals Against per Game" -> "xGA"
    internal static string Tidy(string l)
    {
        if (string.IsNullOrWhiteSpace(l)) return "";
        string s = UnitRe.Replace(l, " ").Trim();
        s = Regex.Replace(s, @"\([^)]*yards?[^)]*\)", "", RegexOptions.IgnoreCase);
        bool rate = IsRate(s);
        s = Regex.Replace(s, @"\(%\)|\b(Completion )?(Ratio|Rate|Percentage)\b|%", " ", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"Non[- ]Penalty Expected Goals", "npxG", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"Expected Goals Against", "xGA", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"Expected Goals", "xG", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"Expected Assists", "xA", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"\s+", " ").Trim();
        if (rate) s += " %";
        // sentence case, short forms and one-letter-lower names (xG, npxG) kept
        var w = s.Split(' ');
        for (int i = 0; i < w.Length; i++)
        {
            if (w[i].Length == 0 || w[i].Skip(1).Any(char.IsUpper)) continue;
            w[i] = i == 0 ? char.ToUpperInvariant(w[i][0]) + w[i].Substring(1) : w[i].ToLowerInvariant();
        }
        return string.Join(" ", w);
    }

    private static string Title(string t) => (t ?? "").ToLowerInvariant();

    // The measure another tile must give (its FM label), or null: what the best graph for this tile needs beyond its own.
    internal static string Needs(string title, string xl, string yl, bool team)
    {
        if (!team) return null;
        string a = xl ?? "", b = yl ?? "";
        if ((Has(a, "Blocks") && Has(b, "Clearances")) || (Has(b, "Blocks") && Has(a, "Clearances"))) return "Shots Faced per Game";
        if (Title(title).StartsWith("goalkeeping") && (Has(a, "Conceded") || Has(b, "Conceded"))) return "Expected Goals Against per Game";
        return null;
    }

    // ---- the choice ------------------------------------------------------------------------------------------------

    // one: a page about one player: where they stand among all the others, however many those are
    internal static Plan Choose(string title, string xl, string yl, bool team, IReadOnlyList<Pt> all, bool one = false)
    {
        var p = Pick(title, xl, yl, team, all, one);
        if (p != null) p.Players = !team;
        return p;
    }

    private static Plan Pick(string title, string xl, string yl, bool team, IReadOnlyList<Pt> all, bool one)
    {
        if (string.IsNullOrWhiteSpace(xl) || string.IsNullOrWhiteSpace(yl) || all == null) return null;
        xl = Long(xl); yl = Long(yl);
        var pts = all.Where(p => Ok(p.X) && Ok(p.Y)).ToList();
        if (pts.Count < 6) return null;
        int own = pts.Count(p => p.Own);
        if (own == 0 || (team && own != 1)) return null;   // nobody of ours: the plain scatter
        bool xr = IsRate(xl), yr = IsRate(yl);

        // a rate and the tries (or successes) behind it
        if (xr != yr)
        {
            string rate = xr ? xl : yl, vol = xr ? yl : xl;
            bool done = !TriesRe.IsMatch(vol) && DoneRe.IsMatch(vol) && SameThing(rate, vol);
            if (TriesRe.IsMatch(vol) && !Has(vol, "Expected") && TriesOf(rate, vol) || done) return FunnelOf(pts, rate, vol, xr, done, team);
        }
        if (team)
        {
            var t = TeamPlan(title, xl, yl, pts);
            if (t != null) return t;
            return MapOf(title, xl, yl, pts);
        }
        if (own == 1 && (one || pts.Count <= 30)) return StripsOf(xl, yl, pts);
        return PairsOf(xl, yl, pts);
    }

    private static bool SameThing(string a, string b)
    {
        foreach (var w in new[] { "Tackle", "Header", "Cross", "Pass", "Dribble", "Save" }) if (Has(a, w) && Has(b, w)) return true;
        return false;
    }

    // the tries are the ones the rate is worked out from (a keeper's passing % says nothing about the shots faced)
    private static bool TriesOf(string rate, string vol)
    {
        if (Has(rate, "Conversion")) return Has(vol, "Shot") && Has(rate, "Opposition") == (Has(vol, "Faced") || Has(vol, "Opposition"));
        if (Has(rate, "Save")) return Has(vol, "Faced");
        if (Has(rate, "On Target")) return Has(vol, "Shot") && !Has(vol, "Faced");
        return SameThing(rate, vol);
    }

    private static Plan TeamPlan(string title, string xl, string yl, List<Pt> pts)
    {
        bool X(string s) => Has(xl, s);
        bool Y(string s) => Has(yl, s);

        // expected goals for and against
        if ((X("Expected Goals") && Y("Expected Goals")) && X("Against") != Y("Against"))
            return MirrorOf(pts, X("Against"), "Expected goals for and against", Tidy(X("Against") ? yl : xl), Tidy(X("Against") ? xl : yl), "a game", "expected goals", 2);
        if (X("Set piece goals") && Y("Set piece goals") && X("against") != Y("against"))
            return MirrorOf(pts, X("against"), "Set piece goals for and against", "Scored", "Conceded", "", "set piece goals", 0);

        // the same measure for us and for opponents: our share of the two (pitch tilt, the ball)
        bool xo = X("Opposition") || X("Against"), yo = Y("Opposition") || Y("Against");
        if (xo != yo && !IsRate(xl) && !X("Expected") && !X("Goals") && Side(xl) == Side(yl))
        {
            string what = LowerFirst(Tidy(Regex.Replace(xo ? yl : xl, @"\b(For|Opposition|Against)\b", " ", RegexOptions.IgnoreCase)));
            bool tilt = X("Final Third");
            string noun = X("Passes Completed") ? "completed passes" : what;
            var own = pts.First(p => p.Own);
            float us = xo ? own.Y : own.X, op = xo ? own.X : own.Y;
            var plan = ColumnsOf(pts, p => { float u = xo ? p.Y : p.X, o = xo ? p.X : p.Y; return u + o > 0 ? 100f * u / (u + o) : float.NaN; },
                "Share of the " + noun, "%", false, 1, (v, r) => $"{v} of all {noun}: {Fmt(us, 0)} for, {Fmt(op, 0)} against{(UnitRe.IsMatch(xl) ? " per game" : "")}. " +
                    (tilt ? "Above 50%: more final third passes than the opposition." : "Above 50%: more than the opposition."), 50f, "Even: 50%");
            // more of the ball is a way to play, not a grade; more of it near their goal is both
            if (plan != null && !tilt) plan.Score = float.NaN;
            return plan;
        }

        // the ball won against the ball given away
        if ((X("Possession Won") && Y("Possession Lost")) || (Y("Possession Won") && X("Possession Lost")))
        {
            bool xw = X("Possession Won");
            var own = pts.First(p => p.Own);
            float won = xw ? own.X : own.Y, lost = xw ? own.Y : own.X;
            int rw = 1 + pts.Count(p => (xw ? p.X : p.Y) > won), rl = 1 + pts.Count(p => (xw ? p.Y : p.X) > lost);
            return ColumnsOf(pts, p => xw ? p.X - p.Y : p.Y - p.X, "Possession won minus lost per game", "+", false, 1,
                (v, r) => $"Won {Fmt(won, 1)} per game ({High(rw, pts.Count)}), lost {Fmt(lost, 1)} ({High(rl, pts.Count)}).");
        }

        // goals against the chances they came from
        if ((X("Goals per") && !X("Expected") && Y("Expected Goals") && !Y("Against")) || (Y("Goals per") && !Y("Expected") && X("Expected Goals") && !X("Against")))
        {
            bool gx = X("Goals per") && !X("Expected");
            return ColumnsOf(pts, p => gx ? p.X - p.Y : p.Y - p.X, "Goals minus npxG per game", "+", false, 2,
                (v, r) => $"{v} goals per game compared with npxG. Goals include penalties.");
        }

        // chance quality per set piece delivery
        if ((X("Expected Set Piece Assists") && Y("Crosses from Set Pieces")) || (Y("Expected Set Piece Assists") && X("Crosses from Set Pieces")))
        {
            bool ex = X("Expected Set Piece Assists");
            bool opp = X("Opposition") || Y("Opposition");
            return ColumnsOf(pts, p => { float e = ex ? p.X : p.Y, c = ex ? p.Y : p.X; return c > 0 ? 100f * e / c : float.NaN; },
                opp ? "xA allowed per 100 set piece crosses" : "xA per 100 set piece crosses", "", opp, 1,
                (v, r) => !opp ? $"{v} expected assists per 100 set piece crosses."
                    : $"{v} expected assists conceded per 100 set piece crosses faced.");
        }

        // blocks and clearances count how much defending a side has to do: blocks for each shot faced say how well
        if ((X("Blocks") && Y("Clearances")) || (Y("Blocks") && X("Clearances")))
        {
            bool bx = X("Blocks");
            if (Joined(pts))
                return ColumnsOf(pts, p => p.Joined > 0 ? 100f * (bx ? p.X : p.Y) / p.Joined : float.NaN, "Blocks per 100 shots faced", "", false, 1,
                    (v, r) => $"{v} blocks per 100 shots faced.");
        }

        // conceded against the chances allowed
        if (Title(title).StartsWith("goalkeeping") && (X("Conceded") || Y("Conceded")))
        {
            bool cx = X("Conceded");
            if (Joined(pts))
                return ColumnsOf(pts, p => p.Joined - (cx ? p.X : p.Y), "Goals prevented per game (xGA minus conceded)", "+", false, 2,
                    (v, r) => $"{v} goals prevented per game. Above zero: fewer conceded than expected.");
            if (X("Shots Faced") || Y("Shots Faced"))
                return ColumnsOf(pts, p => { float c = cx ? p.X : p.Y, s = cx ? p.Y : p.X; return s > 0 ? 100f * c / s : float.NaN; }, "Goals conceded per 100 shots faced", "", true, 1,
                    (v, r) => $"{v} goals conceded per 100 shots faced.");
        }
        return null;
    }

    // enough clubs have the other tile's figure, ours among them
    // The plan for a graph that is already seen: it goes on showing the measure it began with, also when another tile's figures come that would have made it another one
    // (blocks for each shot faced, goals prevented): the next time it is opened is soon enough (Nathan 25 Dec 2026: "Why do these graphs change?")
    internal static Plan Stay(string head, string title, string x, string y, bool team, List<Pt> pts, bool one = false)
    {
        var now = Choose(title, x, y, team, pts, one); if (now == null || now.Head == head || !pts.Exists(p => Ok(p.Joined))) return now;
        var kept = pts.Select(p => p.Joined).ToList(); foreach (var p in pts) p.Joined = float.NaN;
        try { var was = Choose(title, x, y, team, pts, one); return was != null && was.Head == head ? was : now; } finally { for (int i = 0; i < pts.Count; i++) pts[i].Joined = kept[i]; }
    }
    private static bool Joined(List<Pt> pts) => pts.Count(p => Ok(p.Joined)) >= Math.Max(6, pts.Count * 9 / 10) && pts.Where(p => p.Own).All(p => Ok(p.Joined));

    // ---- each graph ------------------------------------------------------------------------------------------------

    private static Plan FunnelOf(List<Pt> pts, string rate, string vol, bool rateX, bool volIsDone, bool team)
    {
        float R(Pt p) => rateX ? p.X : p.Y;
        float V(Pt p) => rateX ? p.Y : p.X;
        bool lower = Lower(rate);
        // tries in all: per game (or per 90) times games (or 90s) played
        float Tries(Pt p)
        {
            float per = volIsDone ? (R(p) > 0 ? V(p) * 100f / R(p) : float.NaN) : V(p);
            return Ok(p.Played) && p.Played > 0 ? per * p.Played : float.NaN;
        }
        var plan = new Plan { Kind = Kind.Funnel, LowerBetter = lower, YName = Tidy(rate) };
        var known = pts.Where(p => Ok(Tries(p)) && Tries(p) >= 1f).ToList();
        plan.Limits = known.Count >= Math.Max(6, pts.Count * 7 / 10) && pts.Where(p => p.Own).Any(p => known.Contains(p));
        // no spread to draw round a median of none or all
        if (plan.Limits && Guards.Middle(known.Select(p => R(p))) is not { Mid: > 0.0 and < 100.0 }) plan.Limits = false;
        string noun = volIsDone && Has(rate, "Save") ? "shots on target faced" : Noun(vol);
        if (plan.Limits)
        {
            plan.All = Guards.Middle(known.Select(p => R(p))).Value;
            plan.XName = char.ToUpperInvariant(noun[0]) + noun.Substring(1) + " this season";
            foreach (var p in known)
                plan.Dots.Add(new Dot { Name = p.Name, Own = p.Own, X = Tries(p), Y = R(p), Z = ZOf(R(p), (float)plan.All.Mid, Tries(p)) });
        }
        else
        {
            plan.All = Guards.Middle(pts.Select(p => R(p))).Value;
            plan.XName = Tidy(vol) + (team ? " per game" : " per 90");
            foreach (var p in pts) plan.Dots.Add(new Dot { Name = p.Name, Own = p.Own, X = V(p), Y = R(p) });
        }
        var ours = plan.Dots.Where(d => d.Own).ToList();
        bool one = team || ours.Count == 1;   // a lone keeper is judged as a club is, by name
        plan.Head = plan.YName + (one ? "" : " of our players");
        float Good(Dot d) => lower ? -d.Z : d.Z;
        int Rank(Dot d) => 1 + plan.Dots.Count(o => lower ? o.Y < d.Y : o.Y > d.Y);
        if (one)
        {
            var o = ours[0];
            string who = team ? "" : Short(o.Name) + " ";
            int rank = Rank(o);
            plan.Value = Fmt(o.Y, 1) + "%";
            plan.Score = Place(rank, plan.Dots.Count);
            if (plan.Limits)
            {
                double g = Good(o);
                bool real = Math.Abs(g) >= Z95;
                plan.Chip = !real ? (team ? "Near the median" : who + "near the median")
                    : team ? (g > 0 ? "Above the median" : "Below the median") : who + (g > 0 ? "above the median" : "below the median");
                plan.Score = real ? (g > 0 ? 0.95f : 0.1f) : 0.5f;
                plan.Take = $"{who}{Ord(rank)} of {plan.Dots.Count} at {plan.Value} from {(team ? "" : "about ")}{Fmt(o.X, 0)} {noun}. " +
                            (real ? "Outside the normal range." : "Within the normal range.");
            }
            else
            {
                plan.Chip = $"{who}{Ord(rank)} of {plan.Dots.Count}";
                plan.Take = $"{plan.Value}. Median: {Fmt((float)plan.All.Mid, 1)}%.";
            }
            return plan;
        }
        var best = ours.OrderByDescending(d => plan.Limits ? Good(d) : lower ? -d.Y : d.Y).First();
        plan.Value = "Median " + Fmt((float)plan.All.Mid, 0) + "%";
        if (plan.Limits)
        {
            int up = ours.Count(d => Good(d) >= Z95), down = ours.Count(d => Good(d) <= -Z95);
            var worst = ours.OrderBy(Good).First();
            var pick = up > 0 ? best : down > 0 ? worst : best;
            plan.Chip = up > 0 ? $"{Short(best.Name)} above the median" : down > 0 ? $"{Short(worst.Name)} below the median" : "All within normal range";
            plan.Score = up > 0 ? 0.95f : down > 0 ? 0.1f : 0.5f;
            plan.Take = $"{Short(pick.Name)} {Fmt(pick.Y, 0)}% from about {Fmt(pick.X, 0)} {noun}. " +
                        (up + down == 0 ? "All our players are within the normal range."
                            : up + down == 1 ? $"Others within the normal range: {ours.Count - 1}."
                            : up + down == ours.Count ? "All our players are outside the normal range."
                            : $"Outside the normal range: {up + down} of our {ours.Count} players.");
        }
        else
        {
            int rank = Rank(best);
            plan.Chip = $"{Short(best.Name)} {Ord(rank)} of {plan.Dots.Count}";
            plan.Score = Place(rank, plan.Dots.Count);
            plan.Take = $"Our best: {Short(best.Name)}, {Fmt(best.Y, 0)}%. Median: {Fmt((float)plan.All.Mid, 0)}%.";
        }
        return plan;
    }

    // How far a rate (0..100) from n tries is from the median one, in standard errors.
    internal static float ZOf(float rate, float mid, float n)
    {
        double p = mid / 100.0, se = Math.Sqrt(Math.Max(1e-9, p * (1 - p)) / Math.Max(1f, n));
        return (float)((rate / 100.0 - p) / se);
    }

    // The 95% limits around the median rate (0..100) at n tries, kept within 0..100.
    internal static (float Lo, float Hi) LimitsAt(float mid, float n)
    {
        double p = mid / 100.0, w = Z95 * Math.Sqrt(Math.Max(0, p * (1 - p)) / Math.Max(1e-3f, n));
        return ((float)(100 * Math.Max(0, p - w)), (float)(100 * Math.Min(1, p + w)));
    }

    private static Plan MirrorOf(List<Pt> pts, bool xAgainst, string head, string up, string down, string unit, string what, int dp)
    {
        var plan = new Plan { Kind = Kind.Mirror, Head = head, UpName = up, DownName = down };
        foreach (var p in pts)
        {
            float f = xAgainst ? p.Y : p.X, a = xAgainst ? p.X : p.Y;
            plan.Bars.Add(new Bar { Name = p.Name, Own = p.Own, Up = f, Down = a, V = f - a });
        }
        plan.All = Guards.Middle(plan.Bars.Select(b => b.V)).Value;
        RankBars(plan);
        var o = plan.Bars.First(b => b.Own);
        plan.Value = Signed(o.V, dp);
        plan.Take = $"{Fmt(o.Up, dp)} {what} for and {Fmt(o.Down, dp)} against{(unit == "" ? "" : " " + unit)}: {Ord(plan.Bars.Count(b => b.Up > o.Up) + 1)} going forward, {Ord(plan.Bars.Count(b => b.Down < o.Down) + 1)} at the back.";
        return plan;
    }

    // unit: "%", "+" (signed) or "" (a plain figure)
    private static Plan ColumnsOf(List<Pt> pts, Func<Pt, float> f, string head, string unit, bool lower, int dp, Func<string, int, string> take, float from = 0f, string fromName = "")
    {
        var plan = new Plan { Kind = Kind.Columns, Head = head, LowerBetter = lower, Base = from, BaseName = fromName, Dp = dp };
        foreach (var p in pts) { float v = f(p); if (Ok(v)) plan.Bars.Add(new Bar { Name = p.Name, Own = p.Own, V = v }); }
        if (plan.Bars.Count < 6 || !plan.Bars.Any(b => b.Own)) return null;
        plan.All = Guards.Middle(plan.Bars.Select(b => b.V)).Value;
        RankBars(plan);
        var o = plan.Bars.First(b => b.Own);
        plan.Value = unit == "+" ? Signed(o.V, dp) : Fmt(o.V, dp) + unit;
        plan.Take = take(plan.Value, o.Rank);
        return plan;
    }

    // best first; clubs level share a rank
    private static void RankBars(Plan plan)
    {
        plan.Bars = (plan.LowerBetter ? plan.Bars.OrderBy(b => b.V) : plan.Bars.OrderByDescending(b => b.V)).ThenBy(b => b.Name ?? "", StringComparer.Ordinal).ToList();
        foreach (var b in plan.Bars) b.Rank = 1 + plan.Bars.Count(o => plan.LowerBetter ? o.V < b.V : o.V > b.V);
        var own = plan.Bars.First(b => b.Own);
        int level = plan.Bars.Count(b => b.V == own.V);
        plan.Chip = $"{(level > 1 ? "Joint " : "")}{Ord(own.Rank)} of {plan.Bars.Count}";
        plan.Score = Place(own.Rank, plan.Bars.Count);
    }

    private static Plan MapOf(string title, string xl, string yl, List<Pt> pts)
    {
        var plan = new Plan
        {
            Kind = Kind.Map, Head = Tidy(yl) + " and " + LowerFirst(Tidy(xl)), XName = Tidy(xl), YName = Tidy(yl),
            AllX = Guards.Middle(pts.Select(p => p.X)).Value, AllY = Guards.Middle(pts.Select(p => p.Y)).Value,
        };
        bool X(string s) => Has(xl, s);
        bool Y(string s) => Has(yl, s);
        bool ppda = X("Passes Per Defensive Action") || Y("Passes Per Defensive Action"), line = X("Line Height") || Y("Line Height");
        if (ppda && line)
        {
            // fewer passes allowed = more pressing: drawn to the right (or up) so the top right corner is the high press
            bool px = X("Passes Per Defensive Action");
            plan.FlipX = px; plan.FlipY = !px;
            plan.Head = "Defensive line height and pressing";
            if (px) { plan.XName = "More pressing (PPDA)"; plan.YName = "Higher line"; plan.Corners = new[] { "High line, less pressing", "High line, more pressing", "Low line, less pressing", "Low line, more pressing" }; }
            else { plan.YName = "More pressing (PPDA)"; plan.XName = "Higher line"; plan.Corners = new[] { "Low line, more pressing", "High line, more pressing", "Low line, less pressing", "High line, less pressing" }; }
        }
        else if ((X("Dribbles") && Y("Possession Lost")) || (Y("Dribbles") && X("Possession Lost")))
        {
            bool lx = X("Possession Lost");
            plan.FlipX = lx; plan.FlipY = !lx;
            plan.Head = "Dribbles and possession lost";
            if (lx) { plan.XName = "Less possession lost"; plan.YName = "More dribbles"; plan.Corners = new[] { "Many dribbles, many losses", "Many dribbles, few losses", "Few dribbles, many losses", "Few dribbles, few losses" }; }
            else { plan.YName = "Less possession lost"; plan.XName = "More dribbles"; plan.Corners = new[] { "Few dribbles, few losses", "Many dribbles, few losses", "Few dribbles, many losses", "Many dribbles, many losses" }; }
        }
        else if ((X("Blocks") && Y("Clearances")) || (Y("Blocks") && X("Clearances")))
        {
            plan.Head = "Blocks and clearances";
            plan.Corners = X("Blocks") ? new[] { "Many clearances, few blocks", "Many clearances, many blocks", "Few clearances, few blocks", "Few clearances, many blocks" } : new[] { "Few clearances, many blocks", "Many clearances, many blocks", "Few clearances, few blocks", "Many clearances, few blocks" };
        }
        else if ((X("Shots on Target") && Y("per Shot")) || (Y("Shots on Target") && X("per Shot")))
        {
            plan.Head = "Shot volume and quality";
            plan.Corners = X("Shots on Target") ? new[] { "Few shots, high quality", "Many shots, high quality", "Few shots, low quality", "Many shots, low quality" } : new[] { "Many shots, low quality", "Many shots, high quality", "Few shots, low quality", "Few shots, high quality" };
        }
        foreach (var p in pts) plan.Dots.Add(new Dot { Name = p.Name, Own = p.Own, X = p.X, Y = p.Y });
        var o = plan.Dots.First(d => d.Own);
        bool right = plan.FlipX ? o.X <= plan.AllX.Mid : o.X >= plan.AllX.Mid, top = plan.FlipY ? o.Y <= plan.AllY.Mid : o.Y >= plan.AllY.Mid;
        int ry = 1 + plan.Dots.Count(d => d.Y > o.Y), rx = 1 + plan.Dots.Count(d => d.X > o.X);
        plan.Take = $"{Tidy(yl)} {Fmt(o.Y, Dp(o.Y))} ({High(ry, plan.Dots.Count)}), {LowerFirst(Tidy(xl))} {Fmt(o.X, Dp(o.X))} ({High(rx, plan.Dots.Count)}).";
        plan.Chip = plan.Corners != null ? plan.Corners[(top ? 0 : 2) + (right ? 1 : 0)] : "Compared with the league";
        // the one map with a good and a bad corner
        if (plan.Chip == "Many shots, high quality") plan.Score = (Place(rx, plan.Dots.Count) + Place(ry, plan.Dots.Count)) / 2f;
        else if (plan.Chip == "Few shots, low quality") plan.Score = 0.1f;
        return plan;
    }

    // A percentile is always the good way up, so a measure where less is better is named for the good end of it
    private static string Good(string l) => !Lower(l) ? Tidy(l) : Has(l, "Possession Lost") ? "Possession lost (fewest)" : Tidy(l) + " (fewest)";

    private static Plan PairsOf(string xl, string yl, List<Pt> pts)
    {
        // a measure and its expected figure: "Assists per 90" and "Expected Assists per 90"
        bool same = Has(xl, "Expected") != Has(yl, "Expected") && ExpectedOf(xl) == ExpectedOf(yl);
        bool swap = same && Has(yl, "Expected");   // A is the measure itself, B its expected figure
        var plan = new Plan
        {
            Kind = Kind.Pairs, SameScale = same,
            AName = Good(swap ? xl : yl), BName = Good(swap ? yl : xl),
            ATip = Tidy(swap ? xl : yl), BTip = Tidy(swap ? yl : xl), AUnit = Per(swap ? xl : yl), BUnit = Per(swap ? yl : xl),
        };
        bool la = Lower(swap ? xl : yl), lb = Lower(swap ? yl : xl);
        float A(Pt p) => swap ? p.X : p.Y;
        float B(Pt p) => swap ? p.Y : p.X;
        var aa = pts.Select(A).ToArray();
        var bb = pts.Select(B).ToArray();
        (plan.AllY, plan.AllX) = (Guards.Middle(aa).Value, Guards.Middle(bb).Value);
        foreach (var p in pts.Where(q => q.Own))
            plan.Pairs.Add(new Pair { Name = p.Name, A = A(p), B = B(p), PctA = Pct(aa, A(p), la), PctB = Pct(bb, B(p), lb), Minutes = p.Played * 90f });
        plan.Pairs = (same ? plan.Pairs.OrderByDescending(p => p.A - p.B) : plan.Pairs.OrderByDescending(p => p.PctA + p.PctB)).ThenBy(p => p.Name ?? "", StringComparer.Ordinal).ToList();
        var best = plan.Pairs[0];
        if (same)
        {
            plan.Head = $"{plan.AName} and {plan.BName} per 90";
            plan.Chip = $"{Short(best.Name)} {Signed(best.A - best.B, 2)}";
            plan.Score = Pct(pts.Select(p => A(p) - B(p)).ToArray(), best.A - best.B, false) / 100f;
            plan.Take = $"{Short(best.Name)}: {Fmt(best.A, 2)} per 90, {Fmt(best.B, 2)} expected.";
        }
        else
        {
            plan.Head = "Percentile among " + pts.Count + " players";
            plan.Score = (best.PctA + best.PctB) / 200f;
            bool any = plan.Pairs.Any(q => q.PctA + q.PctB >= 100);
            plan.Chip = any ? $"Our highest: {Short(best.Name)}" : "All our players below the median";
            plan.Take = $"{Short(best.Name)}: {LowerFirst(plan.AName)} {Ord(best.PctA)} percentile, {LowerFirst(plan.BName)} {Ord(best.PctB)}{(best.Minutes > 0f ? $" ({best.Minutes:0} minutes)" : "")}.";
        }
        return plan;
    }

    private static Plan StripsOf(string xl, string yl, List<Pt> pts)
    {
        var plan = new Plan { Kind = Kind.Strips, YName = Tidy(yl), XName = Tidy(xl), AllX = Guards.Middle(pts.Select(p => p.X)).Value, AllY = Guards.Middle(pts.Select(p => p.Y)).Value };
        foreach (var p in pts) plan.Dots.Add(new Dot { Name = p.Name, Own = p.Own, X = p.X, Y = p.Y });
        var o = plan.Dots.First(d => d.Own);
        bool lx = Lower(xl), ly = Lower(yl);
        plan.FlipX = lx; plan.FlipY = ly;   // the better end is always on the right
        int rx = 1 + plan.Dots.Count(d => lx ? d.X < o.X : d.X > o.X), ry = 1 + plan.Dots.Count(d => ly ? d.Y < o.Y : d.Y > o.Y);
        plan.Head = $"{Short(o.Name)} compared with {pts.Count} players";
        plan.Chip = $"{Ord(ry)} and {Ord(rx)} of {pts.Count}";
        plan.Score = (Place(rx, pts.Count) + Place(ry, pts.Count)) / 2f;
        plan.Take = $"{plan.YName} {Fmt(o.Y, Dp(o.Y))} ({Ord(ry)}), {LowerFirst(plan.XName)} {Fmt(o.X, Dp(o.X))} ({Ord(rx)}).";
        return plan;
    }

    // Every kind of graph once on made-up figures, laid out: Warm runs this at FM's start screen on a thread of its own, so the
    // code .NET compiles on first use is not compiled in the frame that draws the first tile (0.9.0's run: 7.9 ms there).
    internal static int Exercise()
    {
        int n = 0;
        foreach (var (t, x, y, team) in new[]
        {
            ("Tackling", "Tackles Attempted per Game", "Tackles Won Ratio (%)", true), ("Goal Output", "Expected Goals Against per Game", "Non Penalty Expected Goals per 90", true),
            ("Defending", "Blocks per Game", "Clearances per Game", true), ("Pitch Tilt", "Final Third Passes For per game", "Final Third Passes Against per game", true),
            ("Pressing Intensity", "Opposition Passes Per Defensive Action", "Average Defensive Line Height per game (Yards)", true),
            ("Aerial", "Headers Attempted/90 Minutes", "Headers Won Ratio (%)", false), ("Assisting", "Key Passes/90 Minutes", "Open Play Expected Assists/90 Minutes", false), ("Goalkeeping", "Expected Goals Prevented", "Save Percentage (%)", false),
        })
        {
            var pts = Enumerable.Range(0, team || t == "Goalkeeping" ? 18 : 80).Select(i => new Pt { X = 5 + i % 7 + i * .1f, Y = 40 + i % 9 + i * .2f, Own = i == 3 || !team && t != "Goalkeeping" && i % 20 == 5, Name = "Some Name" + i, Played = 6 + i % 2, Joined = 9 + i % 5 }).ToList();
            foreach (var (w, h) in new[] { (328f, 163f), (560f, 560f) }) { var sc = InsightScene.Build(Choose(t, x, y, team, pts), w, h, opened: w > 500f); n += sc?.Shapes.Count ?? 0; if (sc != null) InsightScene.At(sc, 90, 90); }
        }
        return n;
    }

    // ---- small things ----------------------------------------------------------------------------------------------

    internal static bool Ok(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
    internal static float Place(int rank, int n) => n <= 1 ? 1f : 1f - (rank - 1f) / (n - 1f);

    // percentile among the values; the better end is 100 when lower is better too
    internal static int Pct(float[] all, float v, bool lower) => Scale.Percentile(all, v, lower);

    internal static string Fmt(float v, int dp) => v.ToString(dp == 0 ? "0" : dp == 1 ? "0.0" : "0.00", CultureInfo.InvariantCulture);
    internal static string Signed(float v, int dp) { string s = Fmt(Math.Abs(v), dp); return s.Trim('0', '.') == "" ? s : (v < 0 ? "\u2212" : "+") + s; }
    internal static int Dp(float v) => Math.Abs(v) >= 100 ? 0 : Math.Abs(v) >= 10 ? 1 : 2;

    internal static string Ord(int n)
    {
        int h = n % 100, t = n % 10;
        return n + (h >= 11 && h <= 13 ? "th" : t == 1 ? "st" : t == 2 ? "nd" : t == 3 ? "rd" : "th");
    }

    private static string High(int rank, int n) => rank == 1 ? "highest" : rank == n ? "lowest" : rank <= (n + 1) / 2 ? Ord(rank) + " highest" : Ord(n + 1 - rank) + " lowest";

    private static string Count(int n) => n switch { 1 => "One", 2 => "Two", 3 => "Three", 4 => "Four", 5 => "Five", _ => n.ToString(CultureInfo.InvariantCulture) };

    // a player's last name, as the plot's own labels use
    internal static string Short(string n) => string.IsNullOrWhiteSpace(n) ? "Ours" : n.Trim().Split(' ').Last();

    internal static string LowerFirst(string s) => string.IsNullOrEmpty(s) || (s.Length > 1 && (char.IsUpper(s[1]) || char.IsLower(s[0]))) ? s : char.ToLowerInvariant(s[0]) + s.Substring(1);

    private static string Noun(string vol)
    {
        foreach (var (k, n) in new[] { ("Tackle", "tackles"), ("Header", "headers"), ("Cross", "crosses"), ("Pass", "passes"), ("Dribble", "dribbles"), ("Shots Faced", "shots faced"), ("Shot", "shots"), ("Save", "saves") })
            if (Has(vol, k)) return n;
        return "attempts";
    }

    // a measure without its side ("Final Third Passes For per game" and "... Against per game" are one)
    private static string Side(string l) => Key(UnitRe.Replace(Regex.Replace(l ?? "", @"\b(For|Opposition|Against)\b", " ", RegexOptions.IgnoreCase), " "));
    private static string Strip(string l, string w) => Regex.Replace(l ?? "", w, "", RegexOptions.IgnoreCase);
    internal static string Key(string l) => new((l ?? "").Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
    private static string ExpectedOf(string l) => Key(UnitRe.Replace(Strip(Strip(Strip(l, "Non[- ]Penalty"), "Expected"), "Open[- ]Play"), " "));
}
