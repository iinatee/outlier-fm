using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Outlier;

// One break of a match, as MatchGridBreak.cs draws it
internal sealed class BreakFacts
{
    public StageFacts Stage = new();
    public bool Over, Settled = true;                                          // Over: full time; Settled: FM has said all it is going to say of it
    public string Score = "", When = "", Ground = "", Line = "";               // "0 – 2"; "Eredivisie at Euroborg, Sunday 9 October"; "Half-time at Euroborg, ..."
    public bool CanSwap; public int Tip = -1;                                  // CanSwap: a change can be made from here; Tip: which of Changes stands in the dugout, -1: what FM's staff say
    public readonly List<(float Minute, double Home, double Away)> Chances = new();      // expected goals added up, whenever they grow
    public NowMan Star; public double StarMark = double.NaN;                   // FM's player of the match; none: the best mark
    public readonly List<(NowMan M, string Why, bool Out)> After = new();      // who comes out of it hurt, suspended or tired
    public Named Next = new(); public string NextWhen = "", NextWhere = "";
    public readonly List<(Named Home, Named Away, string Score)> Others = new();
    public readonly List<(NowMan Off, NowMan On, string Why, string Offer, string State)> Changes = new();      // State: "", or what has become of it ("Set", "Waiting")
    public NowFacts Now => Stage.Now;
    // FM has the same report before extra time and in the middle of it
    // The shoot-out, where there was one: FM says 0 and 0 where there was none, and nobody has won one that way (0.47.1: "Penalties, 0-0" at full time, in the interview
    // and in Breaking News after a league match)
    public (int Home, int Away)? Pens { get => _pens; set => _pens = value is { } p && p.Home + p.Away > 0 ? p : null; }
    private (int Home, int Away)? _pens;
    private string Shot => Pens is { } p && p.Home != p.Away ? $", {(p.Home > p.Away ? Now.Home : Now.Away).Short} won {Math.Max(p.Home, p.Away)} - {Math.Min(p.Home, p.Away)} on penalties" : "";
    public string Called => Over ? (Now.Minute > 105 ? "After extra time" : "Full time") + Shot : Now.Minute > 100 ? "Half-time in extra time" : Now.Minute > 60 ? "Before extra time" : "Half-time";
    public bool Early => !Over && Now.Minute <= 60;
    public NowMan Best => Star ?? MatchStage.On(Now).Concat(Now.Home.Rest).Concat(Now.Away.Rest).Where(m => m.Rating > 0).OrderByDescending(m => m.Rating).FirstOrDefault();
}

// What the reports at half-time and at full time say, worked out from what FM gives (MatchBreak asks for it, MatchGridBreak.cs draws it). No Unity or FM
// types here (tests: MatchBreakTests.cs).
internal static class BreakRule
{
    // ---- the chances added up ---------------------------------------------------------------------------------------------------------------------------------

    // When the goals fell, in order
    internal static List<int> Scored(NowFacts n) => n.Events.Where(e => e.Kind is NowKind.Goal or NowKind.Own or NowKind.Pen && e.Minute >= 0).Select(e => e.Minute).OrderBy(x => x).ToList();

    // The two lines of FM's chart as one list of steps. X and Y: shares of the chart's width and height, which stand for minutes and expected goals. FM's
    // minutes run ahead of the clock (added time counts on): put right by the goals, where both know as many of them (LastMatchPlan.Clock)
    internal static List<(float Minute, double Home, double Away)> Chances(IReadOnlyList<(float X, float Y, bool Goal)> home, IReadOnlyList<(float X, float Y, bool Goal)> away, float wide, float high, IReadOnlyList<int> scored, int minute)
    {
        var l = new List<(float Minute, double Home, double Away)>(); if (!(wide > 1) || !(high > 0)) return l;
        var at = home.Concat(away).Where(p => p.Goal).Select(p => p.X * wide).OrderBy(x => x).ToList(); bool known = at.Count > 0 && at.Count == scored.Count; double h = 0, a = 0;
        foreach (var (x, y, ours) in home.Select(p => (p.X, p.Y, true)).Concat(away.Select(p => (p.X, p.Y, false))).Where(p => !float.IsNaN(p.X + p.Y)).OrderBy(p => p.X))
        {
            if (ours) h = Math.Max(h, y * high); else a = Math.Max(a, y * high);
            float m = known ? LastMatchPlan.Clock(x * wide, at, scored) : x * wide; if (minute > 0) m = Math.Min(m, minute); m = Math.Max(0, m);
            if (h + a < 0.0005) continue;
            var now = (m, Math.Round(h, 3), Math.Round(a, 3));
            if (l.Count > 0 && Math.Abs(l[^1].Minute - m) < 0.05f) l[^1] = now; else if (l.Count == 0 || l[^1].Home != now.Item2 || l[^1].Away != now.Item3) l.Add(now);
        }
        return l;
    }

    // The same as it was seen to grow while the match went on, for when FM's chart says nothing
    internal static void Grow(List<(float Minute, double Home, double Away)> l, int minute, double home, double away)
    {
        if (minute < 0 || double.IsNaN(home) || double.IsNaN(away) || home + away <= 0) return;
        if (l.Count > 0 && (minute < l[^1].Minute || home <= l[^1].Home && away <= l[^1].Away)) return;
        if (l.Count > 0 && l[^1].Minute == minute) l[^1] = (minute, home, away); else l.Add((minute, home, away));
    }
    // Only where it was followed from early on, a line that begins with half of it says nothing
    internal static bool Followed(IReadOnlyList<(float Minute, double Home, double Away)> l) => l.Count > 2 && l[0].Home + l[0].Away <= Math.Max(0.15, (l[^1].Home + l[^1].Away) * 0.25);

    // ---- the head ----------------------------------------------------------------------------------------------------------------------------------------------

    internal static string Score(double home, double away) => double.IsNaN(home) || double.IsNaN(away) ? "" : $"{home.ToString("0", Sheet.Inv)} - {away.ToString("0", Sheet.Inv)}";
    // FM's own, else the goals that are known
    internal static string Score(double home, double away, NowFacts n)
    {
        if (Score(home, away) is { Length: > 0 } s) return s;
        int G(bool h) => n.Events.Count(e => e.Home == h && e.Kind is NowKind.Goal or NowKind.Own or NowKind.Pen); return Score(G(true), G(false));
    }

    internal static DateTime? Date(string s) { var (y, m, d) = TransferPlan.DateOf(s ?? ""); try { return y > 0 ? new DateTime(y, m, d) : null; } catch { return null; } }
    internal static string Day(string s) => Date(s) is { } d ? d.ToString("dddd d MMMM", CultureInfo.InvariantCulture) : "";
    // "Half-time at Euroborg, Eredivisie, Sunday 9 October"
    internal static string Line(string called, string ground, string comp, string day) => string.Join(", ", new[] { ground != "" ? $"{called} at {ground}" : called, comp, Day(day) }.Where(s => s != ""));
    // "Eredivisie at Euroborg, Sunday 9 October"
    internal static string When(string comp, string ground, string day) => string.Join(", ", new[] { comp != "" && ground != "" ? $"{comp} at {ground}" : comp + ground, Day(day) }.Where(s => s != ""));

    // ---- the others, the next one --------------------------------------------------------------------------------------------------------------------------------

    internal sealed class Other { public Named Home = new(), Away = new(); public double HomeN = double.NaN, AwayN = double.NaN; public string Result = ""; public bool Final, Ahead; }

    // Those that have a score, without the one that has just been played
    internal static List<(Named Home, Named Away, string Score)> Others(IEnumerable<Other> all, Named home, Named away) =>
        all.Where(o => o.Home.Is && o.Away.Is && !NowRule.ToCome(o.Final, o.Ahead) && !(o.Home.Name == home.Name && o.Away.Name == away.Name)).Select(o => (o.Home, o.Away, Score(o.HomeN, o.AwayN) is { Length: > 0 } s ? s : Told(o.Result))).Where(o => o.Item3 != "").ToList();
    private static string Told(string s) { var p = (s ?? "").Split('-', '\u2013'); return p.Length == 2 && int.TryParse(p[0].Trim(), out int a) && int.TryParse(p[1].Trim(), out int b) ? Score(a, b) : ""; }

    // The next one after today's; FM may still call today's match the next
    internal static Game Next(IEnumerable<Game> all, string today, string us)
    {
        var now = Date(today); var l = new List<(DateTime At, Game G)>();
        foreach (var g in all) { if (g.Over || g.One is not { Is: true } || g.Two is not { Is: true } || Date(g.Day) is not { } d || now is { } n && d <= n) continue; g.Side(s => s == us); l.Add((d, g)); }
        return l.OrderBy(x => x.At).Select(x => x.G).FirstOrDefault();
    }
    internal static string In(string today, string day)
    {
        if (Date(day) is not { } d) return ""; if (Date(today) is not { } n) return Day(day); int days = (int)(d - n).TotalDays;
        return days <= 0 ? "" : days == 1 ? "Tomorrow" : $"In {days} days";
    }
    internal static string Where(Game g) => string.Join(", ", new[] { g.Comp.Name, g.Neutral ? "neutral ground" : g.Home ? "at home" : "away" }.Where(s => !string.IsNullOrEmpty(s)));

    // ---- who comes out of it with something -------------------------------------------------------------------------------------------------------------------------

    internal const double Spent = 66;                                          // as the lists of Tactics call a man tiring
    // Yours who are hurt or were sent off, and after them those who are spent, the emptiest first. injury: what FM calls it, "" where it doesn't say
    internal static List<(NowMan M, string Why, bool Out)> After(IEnumerable<NowMan> ours, Func<NowMan, string> injury)
    {
        var all = ours.ToList(); var l = new List<(NowMan, string, bool)>();
        foreach (var m in all.Where(m => m.Hurt)) { string what = injury(m) ?? ""; if (what.Length > 1 && !char.IsUpper(what[1])) what = char.ToLowerInvariant(what[0]) + what[1..]; l.Add((m, (m.Off > 0 ? $"Injured {m.Off}'" : "Injured") + (what == "" ? "" : ", " + what), true)); }
        foreach (var m in all.Where(m => m.Red && !m.Hurt)) l.Add((m, "Sent off", true));
        foreach (var m in all.Where(m => m.Off < 0 && !m.Hurt && !m.Red && m.Fit < Spent).OrderBy(m => m.Fit)) l.Add((m, $"Tired, {m.Fit:0}% condition", false));
        return l.Take(3).ToList();
    }

    // ---- at half-time: who could come on ------------------------------------------------------------------------------------------------------------------------------

    internal static List<(NowMan Off, NowMan On, string Why, string Offer, string State)> Changes(ShapeFacts f) =>
        ShapeRule.Worth(f, 3).Where(s => s.Off != null && s.On != null).Select(s => (s.Off.M, s.On.M, ShapeRule.Why(s.Off), ShapeRule.Offer(s.On, s.Off), !s.Waits ? "" : f.Waits ? "Waiting" : "Set")).ToList();
}
