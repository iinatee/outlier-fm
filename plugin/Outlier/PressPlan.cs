using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// The news after a match, FM's "Breaking News" (owner 24 Dec 2026 21:13, on 0.24.0: "Redesign this."; 21:17 "Build it as drawn": Fm Skin/screens/breaking-news/v1).
// On the match pages' grid and with their panels: the match and its story, the other stories, the day's other matches with everybody who scored, the table with
// what each team did today, where that leaves yours, and the next match. After a cup tie FM has the players' statistics where the table is: so has ours.
// The headings say what a panel holds (owner 21:18: "Just tell me what it is"). PressPage asks FM and presses its buttons. No Unity or FM types here
// (tests: PressTests.cs; pictures: tools/club-preview/Presses.cs, "press-").

internal sealed class PressStory
{
    public CompStory S = new(); public Named Club = new() { Kind = 1 };          // S: title, age and what its picture is made of
    public string Body = "", Tag = "", Day = ""; public double One = double.NaN, Two = double.NaN;
    public bool Is => S.Title != "";
}

// kind: FM's number for what happened (LastMatchPlan.Ended)
internal sealed class PressEvent { public string Who = "", When = ""; public int Kind = -1; }
internal sealed class PressGame
{
    public Named Home = new(), Away = new(); public double HomeN = double.NaN, AwayN = double.NaN; public string Time = "", Group = "", Agg = "";      // Agg: both legs of a tie added up
    public object Row;                           // FM's value for the match
    public Named Result = new();                 // the score as FM links it to its match
    public readonly List<PressEvent> HomeBy = new(), AwayBy = new();
    public bool Final; public bool? Ahead;       // FM: it has its result; it is still to come (for the log: no run has seen yet what these rows say to it)
    // FM gives a match that hasn't kicked off a score of 0 - 0 (0.48.0, 28 Dec: Aston Villa against Sunderland at 17:30, on the page after a match at 15:00). One that
    // is over has its result, and its score links to it; goals alone say that it has begun
    public bool Played => HomeN >= 0 && AwayN >= 0 && (Final || HomeN + AwayN > 0 || Result.Raw?.IndexOf('\x02') >= 0);
}

internal sealed class PressFacts
{
    public HomeSide Home = new(), Away = new(); public string Score = "", Pens = "", Day = "", Today = "";      // Day: of the match; Today: the game's
    public Named Comp = new() { Kind = 2 }, Us = new();
    public PressStory Lead = new(); public readonly List<PressStory> Stories = new();
    public readonly List<PressGame> Games = new();
    public readonly List<CompRow> Table = new(); public readonly List<CompZone> Zones = new();
    public bool Cup; public readonly List<CompList> Players = new();             // a cup's: who has the most goals, assists and so on
    public Game Next; public readonly HomeSide Then = new(); public bool Shut;         // FM opened nothing for a result: they are shown without a press
    public bool Settled;                                       // Settled: FM has said all it is going to say
}

internal static class PressRule
{
    internal static bool Same(Named a, Named b) => a.Is && a.Name == b.Name;

    // The day's other matches: not the one just played
    internal static List<PressGame> Others(PressFacts f) => f.Games.Where(g => g.Home.Is && g.Away.Is && !(Same(g.Home, f.Home.Team) && Same(g.Away, f.Away.Team))).ToList();
    internal static string Counted(List<PressGame> l)
    {
        if (l.Count == 0) return ""; int goals = (int)l.Where(g => g.Played).Sum(g => g.HomeN + g.AwayN);
        return $"{l.Count} {(l.Count == 1 ? "match" : "matches")}" + (l.Any(g => g.Played) ? $", {goals} {(goals == 1 ? "goal" : "goals")}" : "");
    }

    // Who scored for a side: a man once, with all his minutes. FM's list has red cards in it too. Where it doesn't say what anything was, all of it is shown
    internal static List<(string Who, string When)> Scorers(List<PressEvent> l)
    {
        bool kinds = l.Exists(e => e.Kind >= 0); var o = new List<(string, string)>();
        foreach (var g in l.Where(e => e.Who != "" && (!kinds || LastMatchPlan.Ended(e.Kind))).GroupBy(e => e.Who))
        {
            // more than one line's worth goes on under his name again
            string at = ""; foreach (string s in g.Select(e => Minute(e.When) + (e.Kind == 1 ? " (og)" : e.Kind == 2 ? " (pen)" : "")).Where(s => s.Trim() != "")) if (at != "" && at.Length + s.Length > 18) { o.Add((g.Key, at)); at = s; } else at += (at == "" ? "" : ", ") + s;
            o.Add((g.Key, at));
        }
        return o;
    }
    private static string Minute(string s) { s = (s ?? "").Trim(); return s != "" && char.IsDigit(s[^1]) ? s + "'" : s; }

    // What a team did today: its goals, the others', whom against
    internal static (double Own, double Their, Named Opp, bool Home)? Today(PressFacts f, Named team)
    {
        if (f.Score != "" && Figures(f.Score) is { } s) { if (Same(team, f.Home.Team)) return (s.A, s.B, f.Away.Team, true); if (Same(team, f.Away.Team)) return (s.B, s.A, f.Home.Team, false); }
        foreach (var g in f.Games) if (g.Played) { if (Same(team, g.Home)) return (g.HomeN, g.AwayN, g.Away, true); if (Same(team, g.Away)) return (g.AwayN, g.HomeN, g.Home, false); }
        return null;
    }
    private static (int A, int B)? Figures(string s) { var p = s.Split('\u2013', '-'); return p.Length == 2 && int.TryParse(p[0].Trim(), out int a) && int.TryParse(p[1].Trim(), out int b) ? (a, b) : null; }

    // Whether the match FM gives is the one just played: true, false, or null as long as that can't be told. Where FM has said all it says without a date, it is taken for it
    // (waited: since its last answer)
    internal static bool? OfToday(PressFacts f, float waited)
    {
        int day = ClubRead.DayNumber(f.Day), today = ClubRead.DayNumber(f.Today); if (day > 0 && today > 0) return day == today; return waited > 1.2f ? true : null;
    }
    internal static bool Ours(PressGame g, PressFacts f) => g.Home.Is && g.Away.Is && (Same(g.Home, f.Us) || Same(g.Away, f.Us));
    internal static bool Ours(Game g, PressFacts f) => g is { One: { Is: true }, Two: { Is: true } } && ClubRead.DayNumber(g.Day) is > 0 and var d && d == ClubRead.DayNumber(f.Today) && (Same(g.One, f.Us) || Same(g.Two, f.Us));

    // FM's scores can be from the minute Instant Result was pressed in, while its news has the result: goals only get more, so the higher of the two is the later.
    // lead: the match's own score too (not where it is known from full time)
    internal static void Raise(PressFacts f, bool lead)
    {
        var told = f.Stories.Prepend(f.Lead).Where(s => s.One >= 0 && s.Two >= 0 && s.S.One.Is && s.S.Two.Is && (s.Day == "" || f.Today == "" || ClubRead.DayNumber(s.Day) == ClubRead.DayNumber(f.Today))).ToList();
        foreach (var g in f.Games.Where(g => g.Played)) foreach (var s in told) if (Same(s.S.One, g.Home) && Same(s.S.Two, g.Away) && s.One + s.Two > g.HomeN + g.AwayN) (g.HomeN, g.AwayN) = (s.One, s.Two);
        // no score at all: before the kick-off FM's fixture has none, and one asked then never gets it (0.48.1, 28 Dec: Instant Result pressed before the match)
        if (!lead) return; var n = Figures(f.Score) ?? (A: -1, B: -1); double a = n.A, b = n.B;
        foreach (var s in told) if (Same(s.S.One, f.Home.Team) && Same(s.S.Two, f.Away.Team) && s.One + s.Two > a + b) (a, b) = (s.One, s.Two);
        foreach (var g in f.Games) if (g.Played && Same(g.Home, f.Home.Team) && Same(g.Away, f.Away.Team) && g.HomeN + g.AwayN > a + b) (a, b) = (g.HomeN, g.AwayN);
        foreach (var g in f.Games) if (g.Result.Raw?.IndexOf('\x02') >= 0 && Figures(g.Result.Name) is { } l && Same(g.Home, f.Home.Team) && Same(g.Away, f.Away.Team) && l.A + l.B > a + b) (a, b) = (l.A, l.B);
        if (a + b > n.A + n.B) f.Score = BreakRule.Score(a, b);
    }

    // What a page can't do without; the score is waited for a while. "": it can be drawn
    internal static string Lacks(PressFacts f, bool stories, bool patient) => string.Join(", ", new[] { f.Home.Team.Is && f.Away.Team.Is ? "" : "the two teams", f.Lead.Is || stories ? "" : "the news", f.Score != "" || !patient ? "" : "the score" }.Where(s => s != ""));

    // Whether a reading that isn't enough is let go, to ask again. With every answer in, soon. Else only when FM has fallen silent, and later each time: on a slow PC, or
    // with FM busy after full time, the answers take their time, and a new try starts from nothing
    internal const float Still = 1f;
    internal static bool LetGo(bool allIn, float waited, float quiet, int tries) => allIn ? waited >= 0.9f : quiet >= Still && waited >= (tries <= 0 ? 1.8f : tries == 1 ? 3.2f : 5f);

    // Why the day may not be as it ended: FM links a score to its match once it is over, and says who scored. "": nothing against it
    internal static string Doubt(PressFacts f)
    {
        if (f.Score == "") return "no score of the match yet";
        int open = f.Games.Count(g => g.Played && g.Result.Raw != "" && g.Result.Raw?.IndexOf('\x02') < 0); if (open > 0) return $"{open} of {f.Games.Count} matches of the day without a link to them";
        // no later than yours, and no result: FM hasn't got to it yet
        var mine = f.Games.Find(g => Same(g.Home, f.Home.Team) && Same(g.Away, f.Away.Team)); int late = f.Games.Count(g => g != mine && !g.Played && Clock(g.Time) is { } at && Clock(mine?.Time) is { } ours && at <= ours); if (late > 0) return $"{late} matches from no later than yours without a result";
        int Goals(PressGame g) => g.HomeBy.Concat(g.AwayBy).Count(e => e.Who != "" && e.Kind >= 0 && LastMatchPlan.Ended(e.Kind));
        int more = f.Games.Count(g => g.Played && Goals(g) > g.HomeN + g.AwayN); if (more > 0) return $"{more} matches with more scorers than goals";
        var own = mine; return own is { Played: true } && Figures(f.Score) is { } s && (s.A != own.HomeN || s.B != own.AwayN) ? $"the match is {f.Score}, among the results {own.HomeN:0} - {own.AwayN:0}" : "";
    }

    private static TimeSpan? Clock(string s) => DateTime.TryParse(s, Inv, DateTimeStyles.NoCurrentDateDefault, out var t) ? t.TimeOfDay : null;

    // All that is on the page and can change when it is read again
    internal static string Says(PressFacts f) => string.Join("\n", new[] { f.Home.Team.Name, f.Away.Team.Name, f.Score, f.Pens, f.Day, f.Comp.Name, f.Lead.S.Title, f.Lead.Body, f.Next == null ? "" : $"{f.Next.Day} {f.Next.One?.Name} {f.Next.Two?.Name}" }
        .Concat(f.Stories.Select(s => $"{s.S.Title} {s.One} {s.Two}")).Concat(f.Games.Select(Line)).Concat(f.Table.Select(r => $"{r.Pos} {r.Team.Name} {r.Played} {r.Diff} {r.Points}")).Concat(f.Players.SelectMany(l => l.Rows.Select(q => $"{l.Title} {q.Who.Name} {q.Value}"))));
    private static string Line(PressGame g) => $"{g.Home.Name} {(g.Played ? $"{g.HomeN} {g.AwayN}" : g.Time)} {g.Away.Name} {g.Agg} {g.Result.Raw?.IndexOf('\x02') >= 0} {string.Join(",", g.HomeBy.Concat(g.AwayBy).Select(e => $"{e.Who} {e.When} {e.Kind}"))}";
    // For the log
    internal static string Changed(PressFacts was, PressFacts now) => $"score {was.Score} {(was.Score == now.Score ? "as before" : "is now " + now.Score)}, {now.Games.Count(g => !was.Games.Exists(q => Line(q) == Line(g)))} of {now.Games.Count} matches changed, table {(now.Table.Select(r => r.Points).SequenceEqual(was.Table.Select(r => r.Points)) ? "as before" : "changed")}";

    internal static CompRow Ours(PressFacts f) => f.Table.Find(r => Same(r.Team, f.Us));
    internal static List<CompRow> Ranked(PressFacts f) => f.Table.Where(r => r.Team.Is).OrderBy(r => r.Pos <= 0 ? 999 : r.Pos).ToList();
    private static int? N(string s) => int.TryParse((s ?? "").Trim(), out int n) ? n : null;
    private static string Of(int n, string one) => $"{n} {one}{(n == 1 ? "" : "s")}";

    // FM answers with the number of the kind of news in place of its name (9 in 0.25.0): a number says nothing to anybody
    internal static string Kind(string tag) => double.TryParse(tag, out _) ? "" : tag ?? "";
    // How far the teams round yours are away: two above and one below, more on one side where the other has fewer; and the matches in hand on those
    internal static List<(string What, string Value, string Note)> Position(PressFacts f)
    {
        var o = new List<(string, string, string)>(); var all = Ranked(f); var us = Ours(f); int at = us == null ? -1 : all.IndexOf(us); if (at < 0 || N(us.Points) is not { } mine || all.Count < 2) return o;
        int from = Math.Clamp(at - 2, 0, Math.Max(0, all.Count - 4)); var near = all.Skip(from).Take(4).Where(r => r != us).ToList();
        foreach (var r in near)
        {
            string name = r.Team.Brief != "" ? r.Team.Brief : r.Team.Name; if (N(r.Points) is not { } n) continue; int d = Math.Abs(mine - n);
            o.Add(d == 0 ? ($"Level with {name}", "0 points", NowRule.Nth(r.Pos)) : ($"{(n > mine ? "Behind" : "Ahead of")} {name}", Of(d, "point"), NowRule.Nth(r.Pos)));
        }
        if (N(us.Played) is not { } played || near.Any(r => N(r.Played) == null)) return o;
        var hand = near.Select(r => (Name: r.Team.Brief != "" ? r.Team.Brief : r.Team.Name, By: N(r.Played).Value - played)).ToList(); var more = hand.Where(h => h.By > 0).ToList();
        o.Add(more.Count == 0 ? ("Matches in hand", "None", "") : ("Matches in hand", more.Max(h => h.By).ToString(Inv), more.Count == near.Count && more.All(h => h.By == more[0].By) ? (near.Count > 1 ? $"on all {near.Count}" : "") : "on " + more.OrderByDescending(h => h.By).First().Name));
        return o;
    }

    // "Home, in 3 days"
    internal static string When(PressFacts f)
    {
        if (f.Next == null) return ""; string day = BreakRule.In(f.Day, f.Next.Day); if (day.StartsWith("In ", StringComparison.Ordinal) || day == "Tomorrow") day = char.ToLowerInvariant(day[0]) + day[1..];
        return string.Join(", ", new[] { f.Next.Neutral ? "Neutral ground" : f.Next.Home ? "Home" : "Away", day }.Where(s => s != ""));
    }
    internal static string Dated(string raw) => BreakRule.Day(raw);
}

internal static class PressPlan
{
    internal const float LeastW = 2100, LeastH = 800; internal static bool Fits(float w, float h) => w >= LeastW && h >= LeastH;
    private static readonly float[] Rows = { 158, 158, 130, 190, 191 };
    private const uint Deep = Olr.Deep, Up = Olr.Good, Level = Draw, Down = Olr.Bad; private const float LineH = 20;
    internal static readonly string[] Parts = { "lead", "stories", "games", "table", "position", "next" };

    internal static Bx Build(PressFacts f, float w, float h)
    {
        var page = new Bx { W = w, H = h }; (float X, float Y, float W, float H) At(float c, int r, int cs, int rs) => MatchGrid.At(w, h, c, r, cs, rs, Rows);
        Lead(page, f, At(0, 0, 3, 3)); Stories(page, f, At(0, 3, 3, 2)); Games(page, f, At(3, 0, 2, 5));
        if (f.Cup) { Players(page, f, At(5, 0, 2, 4)); Next(page, f, At(5, 4, 2, 1)); }
        else { Table(page, f, At(5, 0, 2, 4)); Position(page, f, At(5, 4, 1, 1)); Next(page, f, At(6, 4, 1, 1)); }
        return page;
    }

    // A panel whose heading goes to FM's own page of it, as FM's heading does
    private static Bx Panel(Bx page, string key, (float X, float Y, float W, float H) at, string title, string aside = null, string act = null)
    {
        var t = MatchGrid.Panel(page, key, at.X, at.Y, at.W, at.H, title, aside); if (act != null) { t.Kids[0].Do = act; t.Kids[0].Lit = true; } return t;
    }
    private static Bx Club(Bx p, float x, float mid, float w, Named n, float size, uint ink, sbyte align = -1) { var b = MatchGrid.Club(p, x, mid, w, n, size, ink, align); b.Link = n; return b; }
    private static void Nothing(Bx t, float w, float h, PressFacts f, string s) { if (f.Settled) MatchGrid.Nothing(t, w, h, s); }

    // ---- the match and its story ---------------------------------------------------------------------------------------------------------------------------------

    private static void Lead(Bx page, PressFacts f, (float X, float Y, float W, float H) at)
    {
        string aside = string.Join(", ", new[] { f.Comp.Name, PressRule.Dated(f.Day) }.Where(s => s != "")); var t = Panel(page, "lead", at, "Match report", aside, "all:news"); float iw = at.W - 2, ih = at.H - 2, top = MatchGrid.HeadH; const float bh = 176, crest = 138, sw = 150;
        var b = t.Add(new Bx { Y = top, W = iw, H = bh, Fill = Deep }); HomePlan.Fields(b, iw, bh, iw / 2 - sw / 2 - 8 - HomePlan.Rim, f.Home, f.Away, 0, false);
        b.Add(new Bx { X = 26, Y = (bh - crest) / 2, W = crest, H = crest, Badge = f.Home.Team }); b.Add(new Bx { X = iw - 26 - crest, Y = (bh - crest) / 2, W = crest, H = crest, Badge = f.Away.Team });
        float mid = iw / 2, edge = 26, ends = mid - sw / 2 - 8 - HomePlan.Rim, nw = ends - edge - crest - 20 - 14; float cz = 62; while (cz > 30 && HomePlan.Slim(f.Score, cz) > sw) cz -= 1; HomePlan.Big(b, mid - sw / 2, bh / 2 - 3 - cz * 0.7f, sw, f.Score, cz, White, 0); if (f.Pens != "") T(b, mid - 110, bh / 2 + 44, 220, f.Pens, 13.5f, Soft, false, 0);
        foreach (bool home in new[] { true, false })
        {
            var s = home ? f.Home : f.Away; float x = home ? edge + crest + 20 : iw - edge - crest - 20 - nw; var (name, z) = HomePlan.Name(s.Team, nw, 28); sbyte al = (sbyte)(home ? -1 : 1);
            HomePlan.Big(b, x, bh / 2 - 11 - z * 0.7f, nw, name, z, White, al).Link = s.Team; T(b, x, bh / 2 + 7, nw, home ? "Home" : "Away", 13.5f, HomePlan.OnField, false, al);
        }
        var l = f.Lead; float y = top + bh + 14, foot = ih - 14 - 32; if (!l.Is) { if (f.Settled) T(t, 18, y, iw - 36, "No match report", 15, MatchGrid.Grey); return; }
        // the headline in one line where it can be, else in two, never cut before the smallest
        float hz = 40, tw = iw - 36; while (hz > 30 && HomePlan.Slim(l.S.Title, hz) > tw) hz -= 1; int rows = HomePlan.Slim(l.S.Title, hz) > tw ? 2 : 1; const float slim = 0.8f; string title = l.S.Title;
        if (rows == 2) { while (hz > 24 && ReportPlan.Lines(title, hz * slim, tw, true) > 2) hz -= 1; title = ReportPlan.Within(title, hz * slim, tw, 2, true); }
        float hh = (float)Math.Ceiling(hz * (rows == 2 ? 2.7f : 1.4f));
        t.Add(new Bx { X = 18, Y = y, W = tw, H = hh, Text = title, Size = hz, Ink = White, Bold = true, Narrow = true, Wrap = rows == 2 }); y += hh + 4;
        const float bz = 16.5f; int fit = (int)((foot - 8 - y) / (bz * 1.5f)); float pw = Math.Min(tw, 800);
        if (l.Body != "" && fit > 0) { string s = ReportPlan.Within(l.Body, bz, pw, fit); t.Add(new Bx { X = 18, Y = y, W = pw, H = ReportPlan.High(ReportPlan.Lines(s, bz, pw), bz), Text = s, Size = bz, Ink = Olr.Second, Wrap = true }); }
        const string go = "Read article"; float gw = Wide(go, 14) + 28; MatchGrid.Press(t, iw - 18 - gw, foot, go, "lead", false, 32, gw);
        float fx = 18, fm = foot + 16, right = iw - 18 - gw - 16; foreach (string s in new[] { l.S.Age, PressRule.Kind(l.Tag) }) if (s != "" && fx + MatchGrid.Room(s, 13.5f) < right) { T(t, fx, fm - 9.5f, MatchGrid.Room(s, 13.5f), s, 13.5f, Soft); fx += MatchGrid.Room(s, 13.5f) + 18; }
        if (l.Club.Is && right - fx > 80) { MatchGrid.Crest(t, fx, fm, 18, l.Club); MatchGrid.Club(t, fx + 25, fm, right - fx - 25, l.Club, 13.5f, White); }
    }

    // ---- the other stories ---------------------------------------------------------------------------------------------------------------------------------------

    private static void Stories(Bx page, PressFacts f, (float X, float Y, float W, float H) at)
    {
        var l = f.Stories.Where(s => s.Is && s.S.Title != f.Lead.S.Title).ToList(); var t = Panel(page, "stories", at, "Other news", l.Count == 0 ? null : l.Count == 1 ? "1 article" : $"{l.Count} articles", "all:news"); float iw = at.W - 2, top = MatchGrid.HeadH, room = at.H - 2 - top - 2;
        if (l.Count == 0) { Nothing(t, at.W, at.H, f, "No other news"); return; }
        // FM gives ten at the most: the first column is filled first, each row as high as four of them leave it, less where there are more
        int rows = Math.Max(4, (l.Count + 1) / 2); float cw = iw / 2, rh = room / rows;
        for (int i = 0; i < l.Count; i++) Story(t, l[i], f.Stories.IndexOf(l[i]), i / rows * cw, top + i % rows * rh, cw, rh);
    }
    private static void Story(Bx t, PressStory s, int no, float x, float y, float w, float h)
    {
        var b = t.Add(new Bx { X = x, Y = y, W = w, H = h, Do = "story:" + no, Lit = true }); b.Add(new Bx { W = w, H = 1, Fill = MatchGrid.Rule }); float ph = Math.Min(62, h - 12), pw = 104, tx = 12 + pw + 13, tw = w - tx - 34, mid = h / 2; Picture(b, s, 12, mid - ph / 2, pw, ph);
        // six stories in a column leave a low row: both lines of a headline stand closer there, in smaller letters
        bool low = h < 64; float z = h < 57 ? 13 : low ? 14 : 15; while (z > 13 && ReportPlan.Lines(s.S.Title, z, tw) > 2) z -= 0.5f; string said = ReportPlan.Within(s.S.Title, z, tw, 2); int lines = Wide(said, z) <= tw ? 1 : 2; float th = lines == 1 ? z * 1.4f : low ? z * 2.5f : ReportPlan.High(lines, z) - 2; bool foot = s.S.Age != "" || s.Club.Is; float ty = mid - (th + (foot ? low && lines > 1 ? 17 : 20 : 0)) / 2;
        b.Add(new Bx { X = tx, Y = ty, W = tw, H = th + 2, Text = said, Size = z, Ink = White, Wrap = lines > 1 }); if (said != s.S.Title) { b.TipTitle = "News"; b.Tip = new() { ("", s.S.Title) }; }
        float fx = tx, fm = ty + th + (low && lines > 1 ? 9 : 11); if (s.S.Age != "") { float aw = Math.Min(MatchGrid.Room(s.S.Age, 12.5f), tw); T(b, fx, fm - 9, aw, s.S.Age, 12.5f, MatchGrid.Grey); fx += aw + 14; }
        if (s.Club.Is && tx + tw - fx > 70) { MatchGrid.Crest(b, fx, fm, 15, s.Club); MatchGrid.Club(b, fx + 21, fm, tx + tw - fx - 21, s.Club, 12.5f, Soft); }
        float cx = w - 22; b.Add(new Bx { X = cx, Y = mid - 6, W = 8, H = 12, Sig = ">", Draw = p => p.Path(new[] { 1.5f, 1.5f, 6, 6, 1.5f, 10.5f }, MatchGrid.Nought, 1, 1.6f) });
    }
    // Two sides with their score, somebody's face, else what FM's own picture is about
    private static void Picture(Bx b, PressStory s, float x, float y, float w, float h)
    {
        if (s.S.Face.Is || !s.S.One.Is || !s.S.Two.Is || double.IsNaN(s.One) || double.IsNaN(s.Two) || s.One < 0 || s.Two < 0) { CompSitePlan.Picture(b, s.S, x, y, w, h); return; }
        var p = b.Add(new Bx { X = x, Y = y, W = w, H = h, Fill = Deep, Round = 4 }); float d = Math.Min(26, h * 0.42f), up = h * 0.12f; p.Add(new Bx { X = w / 4 - d / 2, Y = up, W = d, H = d, Badge = s.S.One }); p.Add(new Bx { X = w * 3 / 4 - d / 2, Y = up, W = d, H = d, Badge = s.S.Two });
        float z = Math.Min(20, h * 0.33f); HomePlan.Big(p, 0, h - z * 1.4f - 1, w, $"{s.One:0} - {s.Two:0}", z, White, 0);
    }

    // ---- the day's other matches ------------------------------------------------------------------------------------------------------------------------------------

    private static void Games(Bx page, PressFacts f, (float X, float Y, float W, float H) at)
    {
        var l = PressRule.Others(f); var t = Panel(page, "games", at, "Results", PressRule.Counted(l), "all:games"); float iw = at.W - 2, top = MatchGrid.HeadH, room = at.H - 2 - top - 2; if (l.Count == 0) { Nothing(t, at.W, at.H, f, "No other matches"); return; }
        var by = l.Select(g => (H: PressRule.Scorers(g.HomeBy), A: PressRule.Scorers(g.AwayBy))).ToList(); bool parts = l.Select(g => g.Group).Distinct().Count(g => g != "") > 1; int High(int i) => (l[i].Agg != "" ? 1 : 0) + Math.Max(by[i].H.Count, by[i].A.Count); bool Named(int i) => parts && l[i].Group != "" && (i == 0 || l[i - 1].Group != l[i].Group); const float nh = 25;
        int lines = Enumerable.Range(0, l.Count).Sum(High); float each = (room - lines * LineH - nh * Enumerable.Range(0, l.Count).Count(Named)) / l.Count;
        // as high as they need to be to fill the panel; a long day's are scrolled
        const float least = 36, most = 74; bool over = each < least; each = Math.Clamp(each, least, most); var into = over ? t.Add(new Bx { Y = top, W = iw, H = room, Scrolls = true }) : t; float y = over ? 0 : top, w = over ? iw - 12 : iw;
        for (int i = 0; i < l.Count; i++)
        {
            var g = l[i]; var (hs, aw) = by[i]; int k = High(i); if (Named(i)) { T(into, 12, y + 4, w - 24, g.Group, 13, MatchGrid.Title); y += nh; } float h = each + k * LineH; var b = into.Add(new Bx { Y = y, W = w, H = h }); y += h; b.Add(new Bx { W = w, H = 1, Fill = MatchGrid.Rule });
            const float box = 66, crest = 22, gap = 9; float mid = (h - k * LineH - (k > 0 ? 4 : 0)) / 2 + 1, cx = w / 2, name = cx - box / 2 - gap - crest - gap - 12;
            bool won = !g.Played || g.HomeN >= g.AwayN, lost = !g.Played || g.AwayN >= g.HomeN; Club(b, 12, mid, name, g.Home, 15.5f, won ? White : Soft, 1); Club(b, cx + box / 2 + 2 * gap + crest, mid, name, g.Away, 15.5f, lost ? White : Soft);
            MatchGrid.Crest(b, cx - box / 2 - gap - crest, mid, crest, g.Home); MatchGrid.Crest(b, cx + box / 2 + gap, mid, crest, g.Away);
            var s = b.Add(new Bx { X = cx - box / 2, Y = mid - 13.5f, W = box, H = 27, Fill = Deep, Edge = Olr.Action, Round = 4, Do = g.Played && !f.Shut ? "game:" + f.Games.IndexOf(g) : null, Lit = g.Played && !f.Shut }); string said = g.Played ? $"{g.HomeN:0} - {g.AwayN:0}" : g.Time != "" ? g.Time : "v"; HomePlan.Big(s, 0, 0, box - 2, said, 17.5f, White, 0).Link = g.Played && !f.Shut && g.Result.Is ? g.Result : null;
            if (g.Agg != "") T(b, cx - 55, mid + 16, 110, "Agg. " + g.Agg, 12, MatchGrid.Grey, false, 0); float sy = mid + 17 + (g.Agg != "" ? LineH : 0); for (int n = 0; n < k; n++, sy += LineH) { if (n < hs.Count) Scorer(b, 12, sy, name + gap + crest, hs[n], true); if (n < aw.Count) Scorer(b, cx + box / 2 + gap, sy, name + gap + crest, aw[n], false); }
        }
    }
    private static void Scorer(Bx b, float x, float y, float w, (string Who, string When) s, bool right)
    {
        float z = 13, ww = s.When == "" ? 0 : MatchGrid.Room(s.When, z), room = w - ww - 5; string who = s.Who; if (MatchGrid.Room(who, z) > room) who = MatchStage.Brief(who); while (z > 9 && MatchGrid.Room(who, z) > room) { z -= 0.5f; ww = s.When == "" ? 0 : MatchGrid.Room(s.When, z); room = w - ww - 5; } float nw = Math.Min(room, MatchGrid.Room(who, z));
        float at = right ? x + w - ww - 5 - nw : x; T(b, at, y, nw, who, z, Olr.Second); if (ww > 0) T(b, at + nw + 5, y, ww, s.When, z, MatchGrid.Grey);
    }

    // ---- the table --------------------------------------------------------------------------------------------------------------------------------------------------

    private static void Table(Bx page, PressFacts f, (float X, float Y, float W, float H) at)
    {
        var l = PressRule.Ranked(f); var t = Panel(page, "table", at, "League table", null, "all:table"); float iw = at.W - 2, top = MatchGrid.HeadH; if (l.Count == 0) { Nothing(t, at.W, at.H, f, "No table yet"); return; }
        // what the colours at the edge stand for, from the right; those there is no room for are left out
        float right = iw - 12, left = 12 + t.Kids[0].W + 20; foreach (var z in f.Zones.Where(z => z.Name != "" && CompSitePlan.ZoneInk(z.Id) != null && l.Any(r => r.Zone == z.Id)).Reverse()) { float zw = MatchGrid.Room(z.Name, 12.5f); if (right - zw - 9 < left) break; T(t, right - zw, 8, zw, z.Name, 12.5f, MatchGrid.Grey); t.Add(new Bx { X = right - zw - 9, Y = 11, W = 3, H = 12, Fill = CompSitePlan.ZoneInk(z.Id) }); right -= zw + 9 + 12; }
        string[] heads = { "Pld", "W", "D", "L", "GD", "Pts" }; float[] ws = { 34, 28, 28, 28, 42, 40 }; float end = iw - 12, from = end - ws.Sum(), today = from - 114; const float hh = 24;
        T(t, 88, top + 3, 80, "Team", 12.5f, MatchGrid.Grey); T(t, today, top + 3, 70, "Today", 12.5f, MatchGrid.Grey); float x = from; for (int i = 0; i < ws.Length; i++) { T(t, x, top + 3, ws[i], heads[i], 12.5f, MatchGrid.Grey, false, 1); x += ws[i]; }
        float rh = Math.Min(36, (at.H - 2 - top - hh - 2) / l.Count), sz = rh >= 24 ? 14 : 13;
        for (int i = 0; i < l.Count; i++)
        {
            var r = l[i]; bool us = PressRule.Same(r.Team, f.Us); var b = t.Add(new Bx { Y = top + hh + i * rh, W = iw, H = rh }); if (us) b.Add(new Bx { W = iw, H = rh, Fill = UsMark, FillA = UsWash }); b.Add(new Bx { W = iw, H = 1, Fill = Olr.Bar }); if (CompSitePlan.ZoneInk(r.Zone) is { } zone) b.Add(new Bx { W = 3, H = rh, Fill = zone }); float mid = rh / 2;
            T(b, 8, mid - sz * 0.7f, 28, r.Pos > 0 ? r.Pos.ToString(Inv) : "", sz, White, false, 0); int move = r.Move; b.Add(new Bx { X = 42, Y = mid - 5, W = 11, H = 10, Sig = "move" + move, Draw = p => { if (move == 0) p.Rect(2, 4, 7, 2, Olr.EdgeStrong, 1); else p.Path(move > 0 ? new[] { 1.5f, 7, 5.5f, 3, 9.5f, 7 } : new[] { 1.5f, 3, 5.5f, 7, 9.5f, 3 }, move > 0 ? Up : Down, 1, 2); } });
            MatchGrid.Crest(b, 61, mid, Math.Min(19, rh - 3), r.Team); Club(b, 88, mid, today - 88 - 8, r.Team, sz + 0.5f, us ? UsInk : White).Bold = us; if (us) { var n = b.Kids[^1]; while (n.Size > 10 && Wide(n.Text, n.Size, true) > n.W) n.Size -= 0.5f; }
            if (PressRule.Today(f, r.Team) is { } d)
            {
                float ch = Math.Min(18, rh - 3); Result(b, today, mid - ch / 2, 20, d.Own.CompareTo(d.Their), ch);
                { string score = $"{d.Own:0} - {d.Their:0}"; float cz = 13; while (cz > 10 && Wide(score, cz) > 42) cz -= 0.5f; T(b, today + 25, mid - cz * 0.7f, 42, score, cz, White); } MatchGrid.Crest(b, today + 75, mid, Math.Min(16, rh - 4), d.Opp);
            }
            else T(b, today, mid - 9, 19, "-", 13, MatchGrid.Nought, false, 0);
            string[] v = { r.Played, r.Won, r.Drawn, r.Lost, r.Diff, r.Points }; x = from; for (int k = 0; k < v.Length; k++) { T(b, x, mid - sz * 0.7f, ws[k], v[k], sz, k == 5 ? White : Soft, k == 5, 1); x += ws[k]; }
        }
    }

    // ---- where it leaves yours, and the next match ----------------------------------------------------------------------------------------------------------------------

    private static void Line(Bx t, float w, float y, float h, string what, string value, string note)
    {
        MatchGrid.Hr(t, 0, y, w); float mid = y + h / 2, right = w - 12; const float z = 13.5f; if (note != "") { float nw = MatchGrid.Room(note, 13); T(t, right - nw, mid - 9, nw, note, 13, MatchGrid.Grey, false, 1); right -= nw + 7; }
        float vw = Wide(value, z, true) + 4; T(t, right - vw, mid - z * 0.7f, vw, value, z, White, true, 1); right -= vw + 10; float room = right - 12, s = z; while (s > 11 && MatchGrid.Room(what, s) > room) s -= 0.5f; if (MatchGrid.Room(what, s) > room) what = ReportPlan.Within(what, s, room * 0.96f, 1); T(t, 12, mid - s * 0.7f, room, what, s, Soft);
    }
    private static void Position(Bx page, PressFacts f, (float X, float Y, float W, float H) at)
    {
        var us = PressRule.Ours(f); var l = PressRule.Position(f); var t = Panel(page, "position", at, "League position", us is { Pos: > 0 } ? $"{NowRule.Nth(us.Pos)} of {f.Table.Count}" : null); if (l.Count == 0) { Nothing(t, at.W, at.H, f, "No data yet"); return; }
        float top = MatchGrid.HeadH, rh = Math.Min(44, (at.H - 2 - top - 2) / l.Count); for (int i = 0; i < l.Count; i++) Line(t, at.W - 2, top + i * rh, rh, l[i].What, l[i].Value, l[i].Note);
    }
    private static void Next(Bx page, PressFacts f, (float X, float Y, float W, float H) at)
    {
        var g = f.Next; var t = Panel(page, "next", at, "Next match", g is { Comp.Is: true } ? g.Comp.Name : null); if (g is not { Opp.Is: true }) { Nothing(t, at.W, at.H, f, "No match scheduled"); return; }
        float iw = at.W - 2, top = MatchGrid.HeadH, rh = 37, bh = at.H - 2 - top - 2 - 2 * rh, mid = top + bh / 2, d = Math.Min(52, bh - 14); MatchGrid.Hr(t, 0, top, iw);
        // on a field of their colour, as everywhere; on plain ground until those are known
        var b = t.Add(new Bx { Y = top + 1, W = iw, H = bh }); bool known = f.Then.One != null; if (known) HomePlan.Field(b, 0, iw - HomePlan.Rim, bh, HomePlan.Colours(f.Then).Item1, g.Opp, false, 0, false); b.Add(new Bx { X = 14, Y = (bh - d) / 2, W = d, H = d, Badge = g.Opp }); float tx = 14 + d + 14, tw = iw - tx - 12;
        Club(t, tx, mid - 11, tw, g.Opp, 16.5f, White); string when = PressRule.When(f); float z = 13.5f; while (z > 11 && MatchGrid.Room(when, z) > tw) z -= 0.5f; T(t, tx, mid + 1, tw, when, z, known ? HomePlan.OnField : Soft);
        var row = f.Table.Find(r => PressRule.Same(r.Team, g.Opp)); float y = at.H - 2 - 2 - 2 * rh; var lines = new List<(string, string, string)>();
        if (row is { Pos: > 0 }) lines.Add(("League position", NowRule.Nth(row.Pos), row.Points == "" ? "" : row.Points == "1" ? "1 point" : row.Points + " points"));
        if (PressRule.Today(f, g.Opp) is { } today) lines.Add(("Result today", $"{today.Own:0} - {today.Their:0}", $"{(today.Home ? "v" : "at")} {(today.Opp.Brief != "" ? today.Opp.Brief : today.Opp.Name)}"));
        if (lines.Count < 2 && PressRule.Dated(g.Day) is { Length: > 0 } day) lines.Add(("Date", day, "")); if (lines.Count < 2 && g.Time != "") lines.Add(("Kick-off", g.Time, ""));
        foreach (var (what, value, note) in lines) { Line(t, iw, y, rh, what, value, note); y += rh; }
    }

    // ---- a cup's ------------------------------------------------------------------------------------------------------------------------------------------------------

    private static void Players(Bx page, PressFacts f, (float X, float Y, float W, float H) at)
    {
        var l = f.Players.Where(q => q.Rows.Any(r => r.Who.Is)).ToList(); var t = Panel(page, "table", at, "Player statistics", "Team of the week", "all:players"); { var a = t.Kids[1]; float aw = Wide(a.Text, a.Size) + 4; a.X = at.W - 2 - 12 - aw; a.W = aw; a.Ink = MatchGrid.Title; a.Do = "all:players"; a.Lit = true; a.Live = null; t.Kids[0].Do = null; t.Kids[0].Lit = false; }
        float iw = at.W - 2, top = MatchGrid.HeadH, room = at.H - 2 - top - 4; if (l.Count == 0) { Nothing(t, at.W, at.H, f, "No data yet"); return; }
        const float hh = 28; float high = room / Math.Max(5, l.Count);
        for (int i = 0; i < l.Count; i++)
        {
            float y = top + i * high, rh = Math.Min(38, (high - hh) / 3); MatchGrid.Hr(t, 0, y, iw); ReportPlan.Fit(t, 12, y + 6, iw - 24, l[i].Title, 13.5f, MatchGrid.Title, true); y += hh;
            foreach (var r in l[i].Rows.Where(r => r.Who.Is).Take(3)) { float mid = y + rh / 2, d = Math.Min(24, rh - 2); MatchGrid.Portrait(t, 14, mid, d, r.Who); MatchGrid.Icon(t, 46, mid, r.Who); MatchGrid.Called(t, 68, mid, iw - 68 - 90, r.Who.Name, 14, White).Link = r.Who; T(t, iw - 82, mid - 10, 70, r.Value, 14, White, true, 1); y += rh; }
        }
    }
}
