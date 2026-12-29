using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// Every press conference (owner 28 Dec 2026, 04:21, on 0.47.2: "Can this get designed similar to the pre-match interview.", "For all press conferences, not just the initial
// one."; since 14:43 in the room: MatchGridStage.cs). The one who asks and you before the club's wall, all the journalists under it as faces, the answers, and what was
// said so far; the league and your matches at the left. You stand in the room: the profile of yours that 0.48 had is gone.
//
//  * A group of answers has the colour of FM's word for it, not of its place: a press conference has other groups than an interview ("Convince"), and not always three.
//  * No match played yet: the next ones have the room of the last ones. A screen without the room for all (16:9) leaves out the league and the matches.
// MatchDayRoom.cs asks FM. No Unity or FM types (pictures: tools/club-preview/PressRooms.cs, "press-").

// One of the journalists, and whether it is the one who asks
internal sealed class Writer { public Named P = new(); public string Paper = "", Mood = "", From = ""; public int Level = -1, Turn; public bool Asks; }
internal sealed class RoomFacts
{
    public DayFacts Day = new() { Room = true };               // what is asked and answered, the table, your last matches
    public string Mood = ""; public Named Boss = new(); public int Turn; public readonly HashSet<string> Acts = new();      // Turn: how often you have answered; Acts: what was pressed where there was nothing else to say ("Start Press Conference")
    public List<Writer> Writers = new(); public readonly List<(Named By, string Asked, string Said)> Past = new();
    public readonly List<Game> Next = new();
    public bool NoTable;                                       // you have no league, or FM has no table for it

    // What you said last, as it stands beside you
    internal string Yours(string last) => Day.Said != "" ? Acts.Contains(Day.Said) ? "" : Day.Said : last == null || Acts.Contains(last) ? "" : last;
    // Those read once more take the place of the ones shown when all have a name; a mood not said yet is the one from before
    internal static List<Writer> Take(List<Writer> shown, List<Writer> read, int turn = 0)
    {
        if (read.Count == 0 || shown.Count > 0 && read.Any(w => !w.P.Is)) return shown;
        foreach (var w in read) if (!ReferenceEquals(shown, read) && shown.Find(q => q.P.Name == w.P.Name) is { } had && had != w) w.From = StageRule.From(had.Mood, had.From, had.Turn, turn);
        if (!ReferenceEquals(shown, read)) foreach (var w in read) w.Turn = turn;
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
        var f = r.Day; var page = new Bx { W = w, H = h, Kids = new() }; var t = Three(true, w); bool all = w >= LeastW; var m = Cell(t with { Col = w - Side - (all ? t.Mx : Side) }, all ? t.Mx : Side, h, 0, 0, 1, 5);
        if (all)
        {
            void Put(int col, int row, int rows, Action<Bx, float, float, float, float> draw) { var (x, y, a, b) = Cell(t, t.Fx, h, col, row, 1, rows); draw(page, x, y, a, b); }
            var (tx, ty, ta, _) = Cell(t, t.Fx, h, 0, 0, 1, 1); League(page, r, tx, ty, ta, m.H); bool played = f.Last.Count > 0; float half = R((m.H - Gap) / 2), nx = tx + ta + Gap, na = m.X - Gap - nx;
            Coming(page, r, nx, ty, na, played ? half : m.H); if (played) Lately(page, f, nx, ty + half + Gap, na, m.H - half - Gap);
        }
        float x = m.X + 1, y = m.Y + 1, iw = m.W - 2, ih = m.H - 2, fh = FacesH(Math.Max(1, r.Writers.Count), iw), wall = fh > 160 ? 236 : 316; Panel(page, "ground", m.X, m.Y, m.W, m.H);
        Wall(page, f, new Stage { Club = f.Us.H.Team, Ink = Inked(f.Us), You = r.Boss, Many = true, H = wall, Cut = wall - 112 > 124 ? 204 : 190, Mine = wall > 300 ? 168 : 142, At = 44, Said = 380, Under = f.Paper, Air = r.Mood, Words = f.Question != "" ? f.Question : f.Done ? "No more questions" : "", Yours = r.Yours(r.Past.Count > 0 ? r.Past[^1].Said : null) }, x, y, iw);
        Crowd(page, r.Writers.Select(q => { int tone = DayRule.Tone(q.Mood, q.Level, false); return new Seen { P = q.P, Under = q.Paper, Mood = q.Mood, From = q.From, Tone = tone, Speaks = q.Asks, Tip = q.P.Name, Of = Known(("Media", q.Paper), ("Body language", q.Mood), ("Before your answer", StageRule.Moved(q.From, q.Mood) ? q.From : "")) }; }).ToList(), x, y + wall, iw, fh);
        var (ax, ay, aw, ah, sx, sw) = Below(page, x, y + wall + fh, iw, ih - wall - fh); Questioned(page, f, ax, ay, aw, ah - Left(f), true); Leaves(page, f, "Leave Press Conference", ax, f.Says.Count > 0 ? ay + ah - LeaveH : ay + Alone(ah), aw); if (f.More.Count > 0) Action(page, f, x + iw - In, y + ih - 14 - ActH);
        Told(page, "answers", sx, ay - 4, sw, ah + 4 - (f.More.Count > 0 ? ActH + 10 : 0), "Previous answers", r.Past.Count == 0 ? "" : r.Past.Count == 1 ? "1 question" : $"{r.Past.Count} questions", f.Settled ? "No questions answered yet" : "", r.Past.AsEnumerable().Reverse().Select(p => (p.Asked, p.Said)).ToList());
        Calmly(page, still, f.Brisk); if (f.Open != "" && f.More.Count > 0) page.Add(Acts(f, w, h, t, m)); return page;
    }
    private static List<(string, string)> Known(params (string, string)[] l) => l.Where(q => !string.IsNullOrEmpty(q.Item2)).ToList();
    private static uint? Inked(DaySide s) => s.H.One == null ? null : HomePlan.Colours(s.H).Item1;
    // Under the faces: what can be said at the left, what there is to know at the right
    private static (float X, float Y, float W, float H, float Sx, float Sw) Below(Bx page, float x, float y, float w, float h, float share = 0.29f)
    {
        float sw = R(w * share), sx = x + w - sw - 4; page.Add(new Bx { Key = "rule", X = sx - 8, Y = y + 10, W = 1, H = h - 22, Fill = Rule }); return (x + In, y + 10, sx - 8 - 14 - x - In, h - 22, sx, sw);
    }
    // The league as it stands, your next opponent marked in it
    private static void League(Bx p, RoomFacts r, float x, float y, float a, float b)
    {
        var f = r.Day; if (!f.Settled && f.Table.Count == 0) { Panel(p, "table", x, y, a, b, "League table"); return; }       // (nothing is said of it until it is known)
        static double N(string v) => double.TryParse(v, System.Globalization.NumberStyles.Any, Inv, out double n) ? n : double.NaN;
        var s = new StageFacts { League = f.League }; s.Now.NoTable = r.NoTable || f.Settled; if (r.Next.Count > 0 && f.Last.Count > 0) s.Now.Home.Team = r.Next[0].Opp;
        s.Now.Table.AddRange(f.Table.Select(q => new NowRow { Team = q.Team, Place = q.Pos, Zone = q.Zone, Ours = q.Ours, Played = N(q.Played), Won = N(q.Won), Drawn = N(q.Drawn), Lost = N(q.Lost), Diff = N(q.Diff), Points = N(q.Points) })); Table(p, s, x, y, a, b, "League table", 40);
    }
    private static void Lately(Bx p, DayFacts f, float x, float y, float a, float b)
    {
        var l = f.Last.Take(Shown(b - 2 - HeadH - 4)).ToList(); var q = Panel(p, "last", x, y, a, b, "Your last matches", Went(l, 90)); Games(q, l, HeadH, a - 2, b - 2 - HeadH - 4, 47);
    }
    // Your club's name, for FM's bar: its title follows
    internal static Bx PressBar(string club)
    {
        float w = Room(club, 17); var b = new Bx { W = w + 14, H = 28, Kids = new() }; T(b, 0, 14 - 17 * 0.7f, w, club, 17, Soft).Key = "club"; b.Add(new Bx { Key = "line", X = w + 12, W = 1, H = 28, Fill = Olr.Edge }); return b;
    }
    private static void Coming(Bx page, RoomFacts of, float x, float y, float a, float b)
    {
        var l = of.Next;
        var t = Panel(page, "next", x, y, a, b, "Next matches"); float ih = b - 2 - HeadH - 4, w = a - 2; int n = Math.Min(l.Count, (int)(ih / 30)); if (n == 0) { if (of.Day.Settled) Nothing(t, a, b, "No matches scheduled"); return; } float dw = l.Take(n).Max(g => Room(DayRule.When(g.Day, false), 12.5f)) + 4; float rh = Math.Min(47, ih / n);
        for (int i = 0; i < n; i++) { var g = l[i]; var r = t.Add(new Bx { Y = HeadH + i * rh, W = w, H = rh }); if (i > 0) Hr(r, 12, 0, w - 24); float mid = rh / 2, hw = g.Neutral ? 48 : 42; Crest(r, 12, mid, 18, g.Opp); T(r, w - 12 - dw, mid - 9, dw, DayRule.When(g.Day, false), 12.5f, Grey, false, 1); T(r, w - 12 - dw - hw, mid - 9, hw, g.Neutral ? "Neutral" : g.Home ? "Home" : "Away", 12.5f, Grey); Club(r, 38, mid, w - 12 - dw - hw - 44, g.Opp, Body, i == 0 ? White : Ink); }
    }
}
