using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// Every press conference in the design of the tunnel interview (owner 28 Dec 2026, 04:21, on 0.47.2: "Can this get designed similar to the pre-match interview.", "For all
// press conferences, not just the initial one."; 04:31: "Build it as drawn", Fm Skin/screens/press-conference/v1). The conversation stands in the middle as in an interview
// (MatchGridTalk.Asked), the journalists and all that has been said so far at the right, the league, your matches and you at the left.
//
//  * What FM shows twice stands once: the mood of the room in the heading, how far it has come beside the question.
//  * A group of answers has the colour of FM's word for it, not of its place: a press conference has other groups than an interview ("Convince"), and not always three.
//  * No match played yet: the next ones have the room of the last ones. A screen without the room for all three (16:9) leaves out the league and the matches.
// MatchDayRoom.cs asks FM. No Unity or FM types (pictures: tools/club-preview/PressRooms.cs, "press-").

// One of the journalists, and whether it is the one who asks
internal sealed class Writer { public Named P = new(); public string Paper = "", Mood = ""; public int Level = -1; public bool Asks; }
internal sealed class RoomFacts
{
    public DayFacts Day = new() { Room = true };               // what is asked and answered, the table, your last matches
    public string Mood = "", Born = ""; public Named Boss = new();
    public List<Writer> Writers = new(); public readonly List<(Named By, string Asked, string Said)> Past = new();
    public readonly List<Game> Next = new(); public readonly List<(string What, string Said)> Career = new();
    public bool NoTable;                                       // you have no league, or FM has no table for it

    // How old, and when born, as FM's own page has it
    internal static string Age(double age, string day) => !(age > 0) ? day : day == "" ? $"{age:0} years old" : $"{age:0} years old ({day})";
    internal static IEnumerable<(string, string)> Record(string fame, string badge, double clubs, double nations, string longest, string shortest)
    {
        static string N(double n) => double.IsNaN(n) ? "-" : n.ToString("0", Inv); static string S(string s) => s == "" ? "-" : s;
        yield return ("Reputation", S(fame)); yield return ("Coaching qualifications", S(badge)); yield return ("Club manager jobs", N(clubs)); yield return ("National manager jobs", N(nations)); yield return ("Longest time at a club", S(longest)); yield return ("Shortest time at a club", S(shortest));
    }
    // Those read once more take the place of the ones shown when all have a name; a mood not said yet is the one from before
    internal static List<Writer> Take(List<Writer> shown, List<Writer> read)
    {
        if (read.Count == 0 || shown.Count > 0 && read.Any(w => !w.P.Is)) return shown;
        foreach (var w in read) if (w.Mood == "" && shown.Find(q => q.P.Name == w.P.Name) is { } was && was != w) { w.Mood = was.Mood; w.Level = was.Level; if (w.Paper == "") w.Paper = was.Paper; }
        return read.Where(w => w.P.Is).ToList();
    }
    internal static (List<Game> Last, List<Game> Next) Split(IEnumerable<Game> all)
    {
        var l = all.Where(g => g.Opp.Is).ToList(); return (l.Where(g => g.Over && g.Score != "").OrderByDescending(g => ClubRead.DayNumber(g.Day)).ToList(), l.Where(g => !g.Over).OrderBy(g => ClubRead.DayNumber(g.Day)).ToList());
    }
}
internal static partial class MatchGrid
{
    private static readonly string[] Yes = { "Positive", "Agree", "Praise", "Confident", "Accept", "Very Interested", "Interested", "Slightly Interested" }, No = { "Negative", "Disagree", "Criticise", "Aggressive", "Threaten" };
    private static uint PressTone(string s) => Yes.Contains(s) ? Olr.Good : No.Contains(s) ? Olr.Bad : Olr.Mute;

    internal static Bx PressRoom(RoomFacts r, float w, float h, bool still = false)
    {
        var f = r.Day; var page = new Bx { W = w, H = h, Kids = new() }; var t = Three(true, w); bool all = w >= LeastW; var m = Cell(t with { Col = t.Mw }, t.Mx, h, 0, 0, 1, 5);
        Panel(page, "ground", m.X, m.Y, m.W, m.H, "Press conference", r.Mood == "" ? null : "Atmosphere: " + r.Mood); if (f.More.Count > 0) Action(page, f, m.X + m.W - 1 - In, m.Y + m.H - 1 - 14 - ActH);
        Asked(page, f, m.X + 1, m.Y + 1, m.W - 2, m.H - 2);
        void Put(int col, int row, int cols, int rows, Action<Bx, float, float, float, float> draw) { var (x, y, a, b) = Cell(t, t.Fx, h, col, row, cols, rows); draw(page, x, y, a, b); }
        if (all)
        {
            Put(0, 0, 1, 4, (p, x, y, a, b) => League(p, r, x, y, a, b));
            bool played = f.Last.Count > 0; Put(1, 0, 1, played ? 2 : 4, (p, x, y, a, b) => Coming(p, r, x, y, a, b)); if (played) Put(1, 2, 1, 2, (p, x, y, a, b) => Lately(p, f, x, y, a, b));
            Put(0, 4, 2, 1, (p, x, y, a, b) => Boss(p, r, x, y, a, b));
        }
        var j = Cell(t, t.Px, h, 0, 0, 2, 3); Writers(page, r, j.X, j.Y, j.W, j.H); var q = Cell(t, t.Px, h, 0, 3, 2, all ? 2 : 1); Answers(page, r, q.X, q.Y, q.W, q.H); if (!all) { var z = Cell(t, t.Px, h, 0, 4, 2, 1); Boss(page, r, z.X, z.Y, z.W, z.H); }
        foreach (var k in page.Kids) k.Fade = !still && k.Key != "ground"; if (f.Open != "" && f.More.Count > 0) page.Add(Acts(f, w, h, t, m)); return page;
    }
    // The league as it stands, your next opponent marked in it
    private static void League(Bx p, RoomFacts r, float x, float y, float a, float b)
    {
        var f = r.Day; if (!f.Settled && f.Table.Count == 0) { Panel(p, "table", x, y, a, b, "League table"); return; }       // (nothing is said of it until it is known)
        static double N(string v) => double.TryParse(v, System.Globalization.NumberStyles.Any, Inv, out double n) ? n : double.NaN;
        var s = new StageFacts { League = f.League }; s.Now.NoTable = r.NoTable || f.Settled; if (r.Next.Count > 0 && f.Last.Count > 0) s.Now.Home.Team = r.Next[0].Opp;
        s.Now.Table.AddRange(f.Table.Select(q => new NowRow { Team = q.Team, Place = q.Pos, Zone = q.Zone, Ours = q.Ours, Played = N(q.Played), Won = N(q.Won), Drawn = N(q.Drawn), Lost = N(q.Lost), Diff = N(q.Diff), Points = N(q.Points) })); Table(p, s, x, y, a, b, "League table");
    }
    private static void Lately(Bx p, DayFacts f, float x, float y, float a, float b)
    {
        var l = f.Last.Take(Shown(b - 2 - HeadH - 4)).ToList(); var q = Panel(p, "last", x, y, a, b, "Your last matches", Went(l, 90)); Games(q, l, HeadH, a - 2, b - 2 - HeadH - 4, 37);
    }
    // Your club's name, for FM's bar: its title follows
    internal static Bx PressBar(string club)
    {
        float w = Room(club, 17); var b = new Bx { W = w + 14, H = 28, Kids = new() }; T(b, 0, 14 - 17 * 0.7f, w, club, 17, Soft).Key = "club"; b.Add(new Bx { Key = "line", X = w + 12, W = 1, H = 28, Fill = Olr.Edge }); return b;
    }
    private static void Coming(Bx page, RoomFacts of, float x, float y, float a, float b)
    {
        var l = of.Next;
        var t = Panel(page, "next", x, y, a, b, "Next matches"); float ih = b - 2 - HeadH - 4, w = a - 2; int n = Math.Min(l.Count, (int)(ih / 30)); if (n == 0) { if (of.Day.Settled) Nothing(t, a, b, "No matches scheduled"); return; } float dw = l.Take(n).Max(g => Room(DayRule.When(g.Day, false), 12.5f)) + 4; float rh = Math.Min(41, ih / n);
        for (int i = 0; i < n; i++) { var g = l[i]; var r = t.Add(new Bx { Y = HeadH + i * rh, W = w, H = rh }); if (i > 0) Hr(r, 12, 0, w - 24); float mid = rh / 2, hw = g.Neutral ? 48 : 42; Crest(r, 12, mid, 18, g.Opp); T(r, w - 12 - dw, mid - 9, dw, DayRule.When(g.Day, false), 12.5f, Grey, false, 1); T(r, w - 12 - dw - hw, mid - 9, hw, g.Neutral ? "Neutral" : g.Home ? "Home" : "Away", 12.5f, Grey); Club(r, 38, mid, w - 12 - dw - hw - 44, g.Opp, Body, i == 0 ? White : Ink); }
    }
    private static void Writers(Bx page, RoomFacts r, float x, float y, float a, float b)
    {
        var t = Panel(page, "writers", x, y, a, b, "Journalists", r.Writers.Count == 0 ? "" : $"{r.Writers.Count} in attendance"); if (r.Writers.Count == 0) return; float w = a - 2, top = HeadH + 24, ih = b - 2 - top - 4, rh = Math.Min(46, ih / r.Writers.Count), pw = w * 0.42f, from = top; var into = t;
        T(t, 58, HeadH + 4, 150, "Journalist", 12.5f, Grey); T(t, pw, HeadH + 4, 150, "Media", 12.5f, Grey); T(t, w - 212, HeadH + 4, 200, "Body language", 12.5f, Grey, false, 1);
        if (rh < 24) { rh = 28; into = t.Add(new Bx { Y = top, W = w, H = ih, Scrolls = true, Sig = "writers" }); from = 0; }
        for (int i = 0; i < r.Writers.Count; i++)
        {
            var q = r.Writers[i]; var k = into.Add(new Bx { Y = from + i * rh, W = w, H = rh, Fill = Olr.Picked, FillA = q.Asks ? 1 : 0 }); float mid = rh / 2, d = Math.Min(34, rh - 6); if (i > 0) Hr(k, 12, 0, w - 24); if (q.Asks) k.Add(new Bx { W = 3, H = rh, Fill = Olr.Accent });
            Portrait(k, 14, mid, d, q.P); ReportPlan.Fit(k, 58, mid - 10.2f, pw - 66, q.P.Name, 14.5f, q.Asks ? White : Ink); ReportPlan.Fit(k, pw, mid - 9.5f, w - pw - 190, q.Paper, Body, q.Asks ? Ink : Soft); Mooded(k, "w" + i, w - 12 - 170, mid, q.Mood, DayRule.Tone(q.Mood, q.Level, false), true, 170, 13, lit: q.Asks);
        }
    }
    private static void Answers(Bx page, RoomFacts r, float x, float y, float a, float b)
    {
        var t = Panel(page, "answers", x, y, a, b, "Previous answers", r.Past.Count == 0 ? "" : r.Past.Count == 1 ? "1 question" : $"{r.Past.Count} questions"); if (r.Past.Count == 0) { if (r.Day.Settled) Nothing(t, a, b, "No questions answered yet"); return; }
        var into = t.Add(new Bx { Y = HeadH, W = a - 2, H = b - 2 - HeadH - 6, Scrolls = true, Sig = "answers" }); float at = 0, room = a - 2 - 58 - 26;
        foreach (var (by, q, said) in r.Past.AsEnumerable().Reverse())
        {
            float qh = ReportPlan.High(ReportPlan.Lines(q, Body, room * 1.03f), Body), sh = ReportPlan.High(ReportPlan.Lines(said, 14, room * 1.03f), 14), rh = 9 + qh + 2 + sh + 9; var k = into.Add(new Bx { Y = at, W = a - 2, H = rh }); if (at > 0) Hr(k, 12, 0, a - 26); Portrait(k, 14, 9 + 15, 30, by);
            k.Add(new Bx { X = 58, Y = 9, W = room, H = qh + 1, Text = q, Size = Body, Wrap = true, Ink = Soft }); k.Add(new Bx { X = 58, Y = 9 + qh + 2, W = room, H = sh, Text = said, Size = 14, Wrap = true, Ink = White }); at += rh;
        }
    }
    private static void Boss(Bx page, RoomFacts r, float x, float y, float a, float b)
    {
        var t = Panel(page, "boss", x, y, a, b, "Manager profile"); float ih = b - 2 - HeadH - 4, w = a - 2, left = 206, mid = HeadH + ih / 2, rh = ih / Math.Max(1, r.Career.Count); HomePlan.Ringed(t, (left - 72) / 2, mid - 66, 72, r.Boss, Olr.Rule, 1); if (!r.Boss.Is) return; float nz = 16; while (nz > 11 && Room(r.Boss.Name, nz) > left - 16) nz -= 0.5f; T(t, 8, mid + 14, left - 16, r.Boss.Name, nz, White, false, 0); T(t, 8, mid + 37, left - 16, r.Born, 13, Soft, false, 0); t.Add(new Bx { X = left, Y = HeadH + 10, W = 1, H = ih - 16, Fill = Rule });
        for (int i = 0; i < r.Career.Count; i++) { var (what, said) = r.Career[i]; var k = t.Add(new Bx { X = left + 1, Y = HeadH + 2 + i * rh, W = w - left - 1, H = rh }); if (i > 0) Hr(k, 14, 0, w - left - 27); T(k, 14, rh / 2 - 9.5f, 200, what, Body, Soft); ReportPlan.Fit(k, 190, rh / 2 - 9.5f, w - left - 1 - 202, said, Body, White, false, 1); }
    }
}
