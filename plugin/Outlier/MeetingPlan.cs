using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// Talks with players in the design of the press conference (owner 28 Dec 2026, on 0.47.2, 04:40: "Player interactions could use an overhaul.", 04:46: "Agent window could
// also use some work."; 04:50: "Build all as drawn", Fm Skin/screens/player-interactions/v1). Since 14:43 of that day in the room (MatchGridStage.cs):
//
//  * One player, with or without his agent: who he is, his contract, statistics and happiness at the left; under the wall who is there, all that was said and his rivals.
//  * Several players or the whole squad: each as a face with his body language, how they take it summed up beside the answers, the league and your matches at the left.
//  * The window of an agent, or of a short talk with one of your players: the same wall, and beside the answers what he wants (or how he feels) and who the player is.
//  * Over, the middle says what came of it: FM's four pages (highlights, promises, targets, actions) one under the other.
//  * A line FM has no answer for is left out. Without the room for all (16:9): no statistics and rivals, no league and matches.
// MatchDayMeet.cs asks FM. No Unity or FM types (tests: MeetingTests.cs; pictures: tools/club-preview/Meetings.cs, "meeting-").

// Somebody in the meeting. Sort: what he is besides a player ("Agent"); Glad: how happy he is with his playing time
internal sealed class Sat { public Named P = new(); public string Sort = "", Standing = "", Mood = "", Plays = "", Nature = "", From = ""; public int Level = -1, Turn; public double Glad = double.NaN; public bool Speaks; }
internal sealed class Rival { public Named P = new(); public int Mask; public DealRule.Stars Now, May; public string Until = ""; public bool Him; }
internal sealed class MeetPromise { public string Said = ""; public double Days = double.NaN; }
internal sealed class MeetSeason { public string Year = "", Club = "", Games = "", Goals = "", Assists = "", Rating = ""; }

// The player it is about. "": not known
internal sealed class MeetMan
{
    public Named P = new(), Club = new(); public string Plays = "", Nation = "", Nature = "", Morale = "", Value = "", Wage = "", Left = "", Time = "", Clause = "", Status = "", Report = ""; public int Mask;
    public double Age = double.NaN, Suitors = double.NaN; public DealRule.Stars Now, May; public (int Year, int Month, int Day) From, Until; public uint? One, Two;      // One, Two: his club's colours
    public List<MeetSeason> Years = new(); public List<Named> Pleased = new(), Worried = new(); public List<MeetPromise> Promises = new(); public bool Felt, Promised;
}
internal enum MeetKind { Player, Team, Agent, Chat }
internal sealed class MeetFacts
{
    public MeetKind Kind; public readonly RoomFacts Room; public DayFacts Day => Room.Day;
    public MeetMan Man = new(); public (int Year, int Month, int Day) Today;
    public List<Sat> In = new(); public List<(Named By, string Said, bool Mine)> Past = new(); public List<Rival> Squad = new();
    public string Sort = "", Bond = "", Sum = ""; public List<Named> Wants = new(); public bool Wanted; public List<string> Fed = new();       // an agent's influence and what he thinks of you; Sum: FM's word on how a short talk went
    public readonly List<(string Head, List<(string Said, string Right)> L)> Ended = new();
    public MeetFacts() : this(new RoomFacts()) { }
    public MeetFacts(RoomFacts room) { Room = room; Day.Meets = Day.Room = true; }
    public bool Window => Kind is MeetKind.Agent or MeetKind.Chat;
}

internal static class MeetRule
{
    // "End Chat" was inside "Additional Actions", the only one in it (the runner, 28 Dec 2026): what ends a meeting has a button of its own. FM offers more than one way
    // out now and then; those stay in the list
    internal static void WayOut(DayFacts f)
    {
        f.Out = null; var outs = f.More.FindAll(s => s.Path.StartsWith("exit") && !s.Off); if (outs.Count != 1) return;
        f.Out = outs[0]; f.More.Remove(f.Out); if (f.More.Count == 0) f.Open = "";
    }

    // Whose talk FM's window for short talks holds: the player's it is about, his agent's, or somebody else's (staff, a journalist). Unknown: not enough has come yet.
    // An agent who comes by himself is the person it is with, so that one is no player (owner 1 Jan 2027, 14:03)
    internal enum Who { Unknown, Player, Agent, Else }
    internal static Who With(bool? plays, bool? agent, string speaks, string him) => plays == false ? agent switch { true => Who.Agent, false => Who.Else, _ => Who.Unknown } : plays == null ? Who.Unknown : agent == true ? Who.Agent : speaks == "" || him == "" ? Who.Unknown : speaks == him ? Who.Player : agent == false ? Who.Else : Who.Unknown;
    // A sum of money in a line of FM's
    internal static bool Sum(string s) => s != null && s.IndexOfAny(new[] { '\u00a3', '\u20ac', '$' }) >= 0 && s.Any(char.IsDigit);
    // FM says an agent asks for nothing, after an answer, for this long: so it is; and where he came with an offer himself
    internal const float Names = 0.6f, Offered = 0.3f;
    // Whether an agent may be answered: what he asks for is on the page (heard); before anything was said he may have asked for nothing yet (answered: FM says so); it is over; or
    // FM has said for long enough (since: seconds from his last words) that he asks for nothing. An offer names a player and seldom terms: it goes on sooner, once the player is
    // known (named), and doesn't wait for an answer FM may not have
    internal static bool Told(bool heard, bool answered, bool said, bool done, bool offer = false, bool named = true, float since = 0) =>
        heard || done || since >= Names && (answered || offer) || answered && named && (!said || offer && since >= Offered);
    // FM's words for somebody who isn't angry yet: amber, not red
    private static readonly string[] Doubts = { "pessimistic", "unhappy", "concerned" };
    internal static int Tone(string said, int level) => Doubts.Contains((said ?? "").Trim().ToLowerInvariant()) ? -2 : DayRule.Tone(said, level, false);

    // FM's history of a talk put after what is known of it: where the two overlap nothing is said twice. FM may give all of it each time, or only what the one who speaks now
    // said, and with your own lines or without them; without them the line just pressed (owed) is yours.
    internal static void Join(List<(Named By, string Said, bool Mine)> past, IReadOnlyList<(Named By, string Said, bool Mine)> now, Named you, string owed)
    {
        bool mine = now.Any(l => l.Mine); var had = past.Where(l => mine || !l.Mine).Select(l => l.Said).ToList(); int skip = 0;
        for (int k = Math.Min(now.Count, had.Count); k > 0 && skip == 0; k--) for (int at = 0; at + k <= had.Count; at++) if (Enumerable.Range(0, k).All(i => had[at + i] == now[i].Said)) { skip = k; break; }
        if (!mine && owed != "") past.Add((you, owed, true)); past.AddRange(now.Skip(skip));
    }
    // FM opens an agent's window anew after an answer and says everything of the player once more, bit by bit: until it has, what it said in the one before
    internal static void Known(MeetFacts now, MeetFacts was)
    {
        var a = now.Man; var b = was.Man; static string S(string n, string w) => n == "" ? w : n;
        a.Plays = S(a.Plays, b.Plays); a.Nation = S(a.Nation, b.Nation); a.Nature = S(a.Nature, b.Nature); a.Morale = S(a.Morale, b.Morale); a.Value = S(a.Value, b.Value); a.Wage = S(a.Wage, b.Wage); a.Report = S(a.Report, b.Report); if (a.Mask == 0) a.Mask = b.Mask;
        if (double.IsNaN(a.Age)) a.Age = b.Age; if (!a.Now.Known) a.Now = b.Now; if (!a.May.Known) a.May = b.May; if (a.Until.Year < 1) a.Until = b.Until; if (a.From.Year < 1) a.From = b.From; a.One ??= b.One; a.Two ??= b.Two; if (!a.Club.Is && b.Club.Is) a.Club = b.Club;
        now.Sort = S(now.Sort, was.Sort); now.Bond = S(now.Bond, was.Bond);
    }
    // What was said before the line that stands in the middle now
    internal static List<(Named By, string Said, bool Mine)> Before(IReadOnlyList<(Named By, string Said, bool Mine)> all, string question, bool done)
    {
        var l = all.ToList(); if (!done && question != "" && l.FindLastIndex(q => !q.Mine && q.Said == question) is >= 0 and var at) l.RemoveAt(at); return l;
    }

    internal static double Days((int Year, int Month, int Day) d) => d.Year < 1 ? double.NaN : new DateTime(d.Year, Math.Clamp(d.Month, 1, 12), Math.Clamp(d.Day, 1, 28)).Ticks / (double)TimeSpan.TicksPerDay;
    // How much of the contract is over, 0 to 1
    internal static float Gone((int, int, int) from, (int, int, int) until, (int, int, int) today) { double a = Days(from), b = Days(until), t = Days(today); return double.IsNaN(a + b + t) || b <= a ? float.NaN : (float)Math.Clamp((t - a) / (b - a), 0, 1); }
    private static readonly string[] Months = { "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };
    internal static string Date((int Year, int Month, int Day) d) => d.Year < 1 ? "" : $"{d.Day} {Months[Math.Clamp(d.Month, 1, 12) - 1]} {d.Year}";
    internal static string Left(double days) => double.IsNaN(days) ? "" : days < 0.5 ? "Ends today" : days < 1.5 ? "1 day left" : $"{days:0} days left";
    internal static string Promised(MeetMan m) => m.Promises.Count(p => p.Said != "") switch { 0 => m.Promised ? "None" : "", 1 when m.Promises.First(p => p.Said != "") is var p => p.Said + (Left(p.Days) is { Length: > 0 } d ? ", " + d : ""), var n => $"{n} active" };

    internal static List<(string What, string Said, DealRule.Stars Stars)> Profile(MeetMan m) => Lines(("Position", m.Plays, default), ("Age", double.IsNaN(m.Age) ? "" : m.Age.ToString("0", Inv), default), ("Nationality", m.Nation, default), ("Personality", m.Nature, default), ("Morale", m.Morale, default), ("Value", m.Value, default), ("Current ability", "", m.Now), ("Potential ability", "", m.May));
    internal static List<(string What, string Said, DealRule.Stars Stars)> Deal(MeetMan m) => Lines(("Time left", m.Left, default), ("Wage", m.Wage, default), ("Playing time", m.Time, default), ("Release clause", m.Clause, default), ("Interested clubs", double.IsNaN(m.Suitors) ? "" : m.Suitors > 0 ? m.Suitors.ToString("0", Inv) : "None", default), ("Transfer status", m.Status, default));
    internal static List<(string What, string Said, DealRule.Stars Stars)> Brief(MeetMan m, bool ours, bool all = true) => Lines((ours ? "Morale" : "Club", ours ? m.Morale : m.Club.Name, default), ("Value", m.Value, default), ("Wage", m.Wage, default), ("Contract until", Date(m.Until), default), ("Current ability", m.Now.Known || ours || !all ? "" : "Unknown", m.Now));
    private static List<(string, string, DealRule.Stars)> Lines(params (string What, string Said, DealRule.Stars Stars)[] l) => l.Where(q => q.Said != "" || q.Stars.Known).ToList();

    // Those of your squad who play where he does, the best first; he is always among them
    internal static List<Rival> Rivals(IEnumerable<Rival> all, MeetMan him, int most)
    {
        var l = all.Where(q => q.P.Is && (q.P.Name == him.P.Name || him.Mask != 0 && (q.Mask & him.Mask) != 0)).OrderByDescending(q => q.Now.Known ? q.Now.Value : -1).ThenByDescending(q => q.May.Known ? q.May.Value : -1).ToList(); foreach (var q in l) q.Him = q.P.Name == him.P.Name;
        var o = l.Take(most).ToList(); if (most > 0 && !o.Any(q => q.Him) && l.Find(q => q.Him) is { } he) o[^1] = he; return o;
    }
    // Those read once more take the place of the ones shown when all have a name; a word not said yet is the one from before. moods: whether FM shows how they take it
    internal static List<Sat> Take(List<Sat> shown, List<Sat> read, bool moods, int turn = 0)
    {
        if (read.Count == 0 || shown.Count > 0 && read.Any(q => !q.P.Is)) return shown;
        bool again = !ReferenceEquals(shown, read);
        foreach (var q in read)
        {
            if (shown.Find(s => s.P.Name == q.P.Name) is { } was && was != q) { q.From = StageRule.From(was.Mood, was.From, was.Turn, turn); if (q.Mood == "") { q.Mood = was.Mood; q.Level = was.Level; } if (q.Standing == "") q.Standing = was.Standing; if (q.Sort == "") q.Sort = was.Sort; if (q.Plays == "") q.Plays = was.Plays; if (q.Nature == "") q.Nature = was.Nature; if (double.IsNaN(q.Glad)) q.Glad = was.Glad; }
            if (again) q.Turn = turn; if (!moods) { q.Mood = q.From = ""; q.Level = -1; }
        }
        return read.Where(q => q.P.Is).ToList();
    }
    // The latest season first, those alone that have a year
    internal static List<MeetSeason> Latest(List<MeetSeason> l) => l.All(y => y.Year == "") ? l : l.OrderByDescending(y => { var m = System.Text.RegularExpressions.Regex.Match(y.Year, @"\d{2,4}"); return m.Success ? int.Parse(m.Value, Inv) % 100 + (m.Value.Length == 4 ? int.Parse(m.Value, Inv) / 100 * 100 : 2000) : 0; }).ToList();
    // A sum of money as FM says it, else in short from its figure; like: another sum of FM's, for the sign
    internal static string Fee(string said, double n, string like)
    {
        if (said.Any(char.IsDigit) && said.Any(c => !char.IsDigit(c) && c is not ('.' or ',' or ' '))) return said; if (!(n > 0)) return ""; string sign = like.Length > 0 && !char.IsLetterOrDigit(like[0]) ? like[..1] : "";
        return MoneyRule.Said(n, sign);
    }
    // Goalkeepers first, then up the field; who has no position (staff, an agent) last
    internal static List<Sat> Up(IEnumerable<Sat> l) => l.OrderBy(q => Posn.First(q.Plays) is > 0 and var m ? m & -m : int.MaxValue).ToList();
}

internal static partial class MatchGrid
{
    internal const float MeetW = 1080, MeetH = 810;

    internal static Bx Meeting(MeetFacts r, float w, float h, bool still = false)
    {
        var f = r.Day; var page = new Bx { W = w, H = h, Kids = new() }; var t = Three(true, w); bool all = w >= LeastW, team = r.Kind == MeetKind.Team; float left = all ? t.Mx : team ? Side : Side + t.Col + Gap; var m = Cell(t with { Col = w - Side - left }, left, h, 0, 0, 1, 5);
        void Put(int col, int row, int cols, int rows, Action<Bx, MeetFacts, float, float, float, float> draw) { var (px, py, a, b) = Cell(t, t.Fx, h, col, row, cols, rows); draw(page, r, px, py, a, b); }
        if (team && all)
        {
            var (tx, ty, ta, _) = Cell(t, t.Fx, h, 0, 0, 1, 1); League(page, r.Room, tx, ty, ta, m.H); bool played = f.Last.Count > 0; float half = R((m.H - Gap) / 2), nx = tx + ta + Gap, na = m.X - Gap - nx;
            Coming(page, r.Room, nx, ty, na, played ? half : m.H); if (played) Lately(page, f, nx, ty + half + Gap, na, m.H - half - Gap);
        }
        else if (!team && all) { Put(0, 0, 1, 2, Profile); Put(1, 0, 1, 2, Deal); Put(0, 2, 2, 1, Seasons); Put(0, 3, 2, 2, Feels); }
        else if (!team) { float ph = R(m.H * 0.34f), dh = R(m.H * 0.33f); Profile(page, r, Side, m.Y, t.Col, ph); Deal(page, r, Side, m.Y + ph + Gap, t.Col, dh); Mind(Panel, page, r, Side, m.Y + ph + dh + 2 * Gap, t.Col, m.H - ph - dh - 2 * Gap); }

        float x = m.X + 1, y = m.Y + 1, iw = m.W - 2, ih = m.H - 2, wall = 236, fh = team ? FacesH(Math.Max(1, r.In.Count), iw) : 0; bool sums = f.Done && r.Ended.Count > 0; Panel(page, "ground", m.X, m.Y, m.W, m.H);
        Wall(page, f, new Stage { Club = f.Us.H.Team, Ink = Inked(f.Us), You = r.Room.Boss, H = wall, Cut = 206, Mine = 142, At = 38, Said = all ? 400 : 340, Under = f.Paper, Air = r.Room.Mood, Words = Asks(f), Yours = Yours(r), Before = Lines(r) }, x, y, iw);
        if (team) Crowd(page, r.In.Select(Face).ToList(), x, y + wall, iw, fh);
        var (ax, ay, aw, ah, sx, sw) = Below(page, x, y + wall + fh, iw, ih - wall - fh, team ? 0.29f : all ? 0.33f : 0.36f); if (f.Acts) Action(page, f, x + iw - In, y + ih - 14 - ActH);
        float under = ah - LeaveH; if (sums) under = Outcome(page, r, ax, ay, aw, ah - LeaveRoom) + 10; else { Questioned(page, f, ax, ay, aw, ah - Left(f), true); if (f.Says.Count == 0) under = Alone(ah); } Leaves(page, f, "Leave Meeting", ax, ay + under, aw); float at = ay - 4, low = ay + ah - (f.Acts ? ActH + 10 : 0);
        if (team)
        {
            var took = Reactions(r); if (took.Us.Eleven.Count > 0) at += Tally(page, took.Us.Eleven, sx, at, sw);
            var moved = StageRule.Changes(r.In.Select(q => (q.P.Name, q.From, q.Mood))); if (moved.Count > 0 && low - at > 90) at += Since(page, moved, sx, at, sw, Math.Min(140, low - at));
        }
        else { float who = HeadH + 26 + Math.Max(1, r.In.Count) * 46 + 6; Around(page, r, sx, at, sw, who); at += who + 4; float rivals = low - at > 330 ? HeadH + 26 + Math.Max(1, Math.Min(4, MeetRule.Rivals(r.Squad, r.Man, 4).Count)) * 38 + 6 : 0; if (rivals > 0) Rivals(page, r, sx, low - rivals, sw, rivals); low -= rivals; }
        if (low - at > 70) Told(page, "heard", sx, at, sw, low - at, "Conversation so far", r.Past.Count > 1 ? "Latest first" : null, f.Settled ? "Nothing said yet" : "", Lines(r).Select(q => (q.Item1, q.Item2)).ToList());
        Calmly(page, still, f.Brisk); if (f.Open != "" && f.More.Count > 0) page.Add(Acts(f, w, h, t, m)); return page;
    }
    private static string Asks(DayFacts f) => f.Question != "" ? f.Question : f.Done ? "The meeting has ended" : "";
    private static string Yours(MeetFacts r) => r.Past.FindLastIndex(q => q.Mine) is >= 0 and var i ? r.Room.Yours(r.Past[i].Said) : r.Room.Yours(null);
    // All that was said, the latest first
    private static List<(string, string)> Lines(MeetFacts r) => r.Past.AsEnumerable().Reverse().Where(q => !string.IsNullOrEmpty(q.Said)).Select(q => (q.Mine ? "You" : q.By.Name ?? "", q.Said)).ToList();
    private static Seen Face(Sat q) => new() { P = q.P, Under = q.Sort, Mood = q.Mood, From = q.From, Tone = MeetRule.Tone(q.Mood, q.Level), Speaks = q.Speaks, Tip = q.P.Name, Of = Known(("Position", q.Plays), ("Role", q.Sort), ("Influence", q.Standing), ("Playing time", DayRule.Mood(q.Glad)), ("Body language", q.Mood), ("Before your answer", StageRule.Moved(q.From, q.Mood) ? q.From : "")) };

    // How many take it which way, the most first of the best
    private static float Tally(Bx page, List<DayMan> men, float x, float y, float w)
    {
        const float rh = 26; var l = Kinds(men, (_, _) => 0, w, 0, 5); float h = HeadH + 4 + l.Count * rh + 6, most = l.Max(g => g.N), name = Math.Min(w * 0.46f, l.Max(g => Room(g.Said, 14)) + 6), bar = w - 24 - name - 44; var t = Plain(page, "taken", x, y, w, h, "Player reactions", DayRule.Sum(men));
        for (int i = 0; i < l.Count; i++) { float at = HeadH + 4 + i * rh; ReportPlan.Fit(t, 12, at + 3, name, l[i].Said, 14, Ink); t.Add(new Bx { X = 12 + name + 6, Y = at + 9, W = Math.Max(6, bar * l[i].N / most), H = 8, Fill = Toned(l[i].Said, l[i].Tone), Round = 4 }); T(t, w - 12 - 32, at + 3, 32, l[i].N.ToString(Inv), 14, White, true, 1); }
        return h;
    }
    private static float Since(Bx page, List<string> l, float x, float y, float w, float most)
    {
        float room = w - 24, at = HeadH + 2; var t = Plain(page, "since", x, y, w, 10, "Since your last answer");
        foreach (string s in l) { float sh = ReportPlan.High(ReportPlan.Lines(s, 14, room * 0.96f), 14); if (at + sh > most) break; t.Add(new Bx { X = 12, Y = at, W = room, H = sh, Text = s, Size = 14, Wrap = true, Ink = Ink }); at += sh + 3; }
        t.H = at + 6; if (at < HeadH + 5) page.Kids.Remove(t); return at < HeadH + 5 ? 0 : t.H;
    }
    // FM's words for those who have shown something, for the bar under the answers
    private static DayFacts Reactions(MeetFacts r) { var f = new DayFacts(); foreach (var q in r.In.Where(q => q.Mood != "")) f.Us.Eleven.Add(new DayMan { P = q.P, Took = q.Mood, TookLevel = q.Level, Doubts = MeetRule.Tone(q.Mood, q.Level) == -2 }); return f; }
    // Your club and what kind of talk it is, before FM's own line about it
    internal static Bx MeetBar(string club, string title)
    {
        float cw = club == "" ? 0 : Room(club, 17), at = club == "" ? 0 : cw + 28, tw = HomePlan.Slim(title, 24) + 6; var b = new Bx { W = at + tw + 18, H = 30, Kids = new() };
        if (club != "") { T(b, 0, 15 - 17 * 0.7f, cw, club, 17, Soft).Key = "club"; b.Add(new Bx { Key = "line", X = cw + 12, Y = 1, W = 1, H = 28, Fill = Olr.Edge }); }
        HomePlan.Big(b, at, 1, tw, title, 24, White, -1).Key = "title"; return b;
    }

    // ---- the panels -----------------------------------------------------------------------------------------------------------------------------------------------------

    private static void Said(Bx q, List<(string What, string Said, DealRule.Stars Stars)> l, float top, float w, float room, float most = 38)
    {
        float rh = Math.Min(most, room / Math.Max(1, l.Count));
        for (int i = 0; i < l.Count; i++)
        {
            var (what, said, stars) = l[i]; var k = q.Add(new Bx { Y = top + i * rh, W = w, H = rh }); if (i > 0) Hr(k, 12, 0, w - 24); float ww = Room(what, Body); T(k, 12, rh / 2 - 9.5f, ww, what, Body, Soft);
            if (stars.Known) k.Add(new Bx { X = w - 12 - 72, Y = rh / 2 - 8, W = 72, H = 16, Stars = stars }); else ReportPlan.Fit(k, 12 + ww + 8, rh / 2 - 9.5f, w - 32 - ww, said, Body, White, false, 1);
        }
    }
    private static void Profile(Bx page, MeetFacts r, float x, float y, float a, float b) => Said(Panel(page, "profile", x, y, a, b, "Player profile"), MeetRule.Profile(r.Man), HeadH + 2, a - 2, b - 2 - HeadH - 6);
    private static void Deal(Bx page, MeetFacts r, float x, float y, float a, float b)
    {
        var m = r.Man; var q = Panel(page, "deal", x, y, a, b, "Contract"); float w = a - 2, top = HeadH + 2, gone = MeetRule.Gone(m.From, m.Until, r.Today);
        if (m.Until.Year > 0) { T(q, 12, HeadH + 10, 110, MeetRule.Date(m.From), Body, Soft); T(q, w - 122, HeadH + 10, 110, MeetRule.Date(m.Until), Body, White, false, 1); top = HeadH + 34; }
        if (!float.IsNaN(gone)) { q.Add(new Bx { X = 12, Y = HeadH + 36, W = w - 24, H = 6, Fill = Olr.Rule, Round = 3 }); q.Add(new Bx { X = 12, Y = HeadH + 36, W = (w - 24) * gone, H = 6, Fill = BlueRim, Round = 3 }); top = HeadH + 52; }
        Said(q, MeetRule.Deal(m), top, w, b - 2 - top - 4);
    }
    // Who is there and how each takes it
    private static void Around(Bx page, MeetFacts r, float x, float y, float a, float b)
    {
        var t = Plain(page, "around", x, y, a, b, "In the meeting"); if (r.In.Count == 0) return; const float nx = 58; float w = a - 2, top = HeadH + 24, ih = b - 2 - top - 4, rh = Math.Min(46, ih / r.In.Count), px = w * 0.5f, from = top; var into = t;
        bool nature = w - px - 190 >= 70 && r.In.Any(q => q.Nature != ""); float nw = (nature ? px : w - 178) - nx - 8; T(t, nx, HeadH + 4, 100, "Name", 12.5f, Grey); if (nature) T(t, px, HeadH + 4, 90, "Personality", 12.5f, Grey); T(t, w - 112, HeadH + 4, 100, "Body language", 12.5f, Grey, false, 1);
        if (rh < 26) { rh = 34; into = t.Add(new Bx { Y = top, W = w, H = ih, Scrolls = true, Sig = "around" }); from = 0; }
        for (int i = 0; i < r.In.Count; i++)
        {
            var q = r.In[i]; var k = into.Add(new Bx { Y = from + i * rh, W = w, H = rh, Fill = Olr.Picked, FillA = q.Speaks ? 1 : 0 }); float mid = rh / 2, d = Math.Min(34, rh - 6); if (i > 0) Hr(k, 12, 0, w - 24); if (q.Speaks) k.Add(new Bx { W = 3, H = rh, Fill = Olr.Accent });
            string under = q.Standing != "" ? q.Standing : q.Sort; bool two = under != "" && rh > 34; Portrait(k, 14, mid, d, q.P); ReportPlan.Fit(k, nx, two ? mid - 17 : mid - 10, nw, q.P.Name, 14, q.Speaks ? White : Ink); if (two) ReportPlan.Fit(k, nx, mid + 1, nw, under, 12, q.Speaks ? Soft : Grey);
            if (nature) ReportPlan.Fit(k, px, mid - 9.5f, w - px - 190, q.Nature, Body, Soft); Mooded(k, "w" + i, w - 12 - 150, mid, q.Mood, MeetRule.Tone(q.Mood, q.Level), true, 150, 13, lit: q.Speaks);
        }
    }
    private static void Seasons(Bx page, MeetFacts r, float x, float y, float a, float b)
    {
        var t = Panel(page, "years", x, y, a, b, "League stats"); var l = r.Man.Years; float w = a - 2, top = HeadH + 24, ih = b - 2 - top - 4; int n = Math.Min(l.Count, Math.Max(1, (int)(ih / 20))); if (n == 0) { if (r.Day.Settled) Nothing(t, a, b, "No league matches yet"); return; }
        float rh = Math.Min(36, ih / n); string[] heads = { "Season", "Club", "Appearances", "Goals", "Assists", "Rating" }; float[] at = { 12, 100, w - 330, w - 215, w - 135, w - 65 };
        void Row(Bx k, float mid, int j, string s, float z, uint c) { if (j == 1) ReportPlan.Fit(k, at[j], mid, at[2] - at[1] - 50, s, z, c); else T(k, j < 2 ? at[j] : at[j] - (j == 2 ? 25 : 15), mid, j < 2 ? 84 : j == 2 ? 100 : 80, s, z, c, false, (sbyte)(j < 2 ? -1 : 0)); }
        for (int j = 0; j < 6; j++) Row(t, HeadH + 4, j, heads[j], 12.5f, Grey);
        for (int i = 0; i < n; i++) { var s = l[i]; var k = t.Add(new Bx { Y = top + i * rh, W = w, H = rh }); if (i > 0) Hr(k, 12, 0, w - 24); string[] all = { s.Year, s.Club, s.Games, s.Goals, s.Assists, s.Rating }; for (int j = 0; j < 6; j++) Row(k, rh / 2 - 9.5f, j, all[j], Body, j < 2 ? Soft : White); }
    }
    // What he is pleased with and what not, beside each other
    private static void Feels(Bx page, MeetFacts r, float x, float y, float a, float b)
    {
        var m = r.Man; var t = Panel(page, "feels", x, y, a, b, "Happiness"); string vow = MeetRule.Promised(m); float w = a - 2, half = w / 2; int rows = vow == "" ? 0 : ReportPlan.Lines(vow, Body, (w - 124) * 0.97f); float foot = rows == 0 ? 0 : rows == 1 ? 34 : ReportPlan.High(rows, Body) + 14, top = HeadH + 28, room = b - 2 - top - foot; if (m.Felt || m.Pleased.Count + m.Worried.Count > 0)
        {
            t.Add(new Bx { X = half, Y = HeadH + 8, W = 1, H = b - 2 - HeadH - foot - 14, Fill = Rule }); T(t, 12, HeadH + 6, half - 24, "Pleased with", 12.5f, Grey); T(t, half + 12, HeadH + 6, half - 24, "Concerned about", 12.5f, Grey);
            Reasons(t, "pleased", m.Pleased, 0, top, half, room, Olr.Good); Reasons(t, "worried", m.Worried, half, top, half, room, Olr.Bad);
        }
        if (vow != "") { Hr(t, 12, b - 2 - foot, w - 24); T(t, 12, rows == 1 ? b - 2 - foot / 2 - 9.5f : b - 2 - foot + 7, 100, "Promises", Body, Soft); if (rows == 1) ReportPlan.Fit(t, 112, b - 2 - foot / 2 - 9.5f, w - 124, vow, Body, White, false, 1); else t.Add(new Bx { X = 112, Y = b - 2 - foot + 7, W = w - 124, H = foot - 14, Text = vow, Size = Body, Wrap = true, Ink = White }); }
    }
    // The same in a narrow window: one under the other
    private delegate Bx OnGround(Bx page, string key, float x, float y, float w, float h, string title, string aside, string act = null);
    private static void Mind(OnGround on, Bx page, MeetFacts r, float x, float y, float a, float b)
    {
        var m = r.Man; var t = on(page, "feels", x, y, a, b, "Happiness", null); if (!m.Felt && m.Pleased.Count + m.Worried.Count == 0) return; const float hh = 24; float w = a - 2, ih = b - 2 - HeadH - 6, at = 0; var parts = new[] { ("Concerned about", m.Worried, Olr.Bad), ("Pleased with", m.Pleased, Olr.Good) }.Select(p => (Head: p.Item1, L: p.Item2.Where(q => q.Is).ToList(), Ink: p.Item3)).ToList();
        float All(List<Named> l) => l.Count == 0 ? 26 : l.Sum(q => Reason(q.Name, w - 14)); var into = t.Add(new Bx { Y = HeadH + 2, W = w, H = ih, Scrolls = parts.Sum(p => hh + All(p.L) + 6) > ih, Sig = "mind" });
        foreach (var (head, l, ink) in parts) { T(into, 12, at + 4, w - 24, head, 12.5f, Grey); at += hh; float room = All(l); Reasons(into, head, l, 0, at, w - 14, room, ink); at += room + 6; }
    }
    // FM's reasons are sentences ("Hopes he does a good job of representing the dressing room ..."): a second line where one is too short
    private static float Reason(string s, float w) => ReportPlan.High(ReportPlan.Lines(s, Body, w - 36), Body) + 5;
    private static void Reasons(Bx t, string key, List<Named> all, float x, float y, float w, float room, uint ink)
    {
        var l = all.Where(q => q.Is).ToList(); if (l.Count == 0) { T(t, x + 12, y + 6, w - 24, "None", Body, Soft); return; } var into = t; float at = y, sum = l.Sum(q => Reason(q.Name, w)), air = Math.Clamp((room - sum) / l.Count, 0, 12);
        if (sum > room + 0.5f) { into = t.Add(new Bx { X = x, Y = y, W = w, H = room, Scrolls = true, Sig = key }); at = 0; x = 0; }
        for (int i = 0; i < l.Count; i++) { float rh = Reason(l[i].Name, w) + air; var k = into.Add(new Bx { X = x, Y = at, W = w, H = rh }); if (i > 0) Hr(k, 12, 0, w - 24); k.Add(new Bx { X = 12, Y = rh / 2 - 8, W = 4, H = 16, Fill = ink, Round = 2 }); k.Add(new Bx { X = 24, Y = 2, W = w - 36, H = rh - 2, Text = l[i].Name, Size = Body, Ink = White, Wrap = true, Mid = true }); at += rh; }
    }
    private static void Rivals(Bx page, MeetFacts r, float x, float y, float a, float b)
    {
        float w = a - 2, top = HeadH + 24, ih = b - 2 - top - 4; var l = MeetRule.Rivals(r.Squad, r.Man, (int)(ih / 34)); var t = Plain(page, "rivals", x, y, a, b, "In your squad", l.Count == 0 ? null : r.Man.Plays); if (l.Count == 0) return; float rh = Math.Min(42, ih / l.Count), c1 = w - 290, c2 = w - 195, c3 = w - 112;
        T(t, 14, HeadH + 4, 150, "Player", 12.5f, Grey); T(t, c1, HeadH + 4, 80, "Current", 12.5f, Grey); T(t, c2, HeadH + 4, 80, "Potential", 12.5f, Grey); T(t, c3, HeadH + 4, 100, "Contract until", 12.5f, Grey, false, 1);
        for (int i = 0; i < l.Count; i++)
        {
            var q = l[i]; var k = t.Add(new Bx { Y = top + i * rh, W = w, H = rh, Fill = Olr.Picked, FillA = q.Him ? 1 : 0 }); if (i > 0) Hr(k, 12, 0, w - 24); if (q.Him) k.Add(new Bx { W = 3, H = rh, Fill = Olr.Accent }); ReportPlan.Fit(k, 14, rh / 2 - 9.5f, c1 - 24, q.P.Name, 14, q.Him ? White : Ink);
            if (q.Now.Known) k.Add(new Bx { X = c1, Y = rh / 2 - 8, W = 72, H = 16, Stars = q.Now }); if (q.May.Known) k.Add(new Bx { X = c2, Y = rh / 2 - 8, W = 72, H = 16, Stars = q.May }); T(k, c3, rh / 2 - 9.5f, 100, q.Until, Body, Soft, false, 1);
        }
    }
    // After it: what came of it, one part under the other
    private static float Outcome(Bx page, MeetFacts r, float x, float y, float w, float h)
    {
        const float head = 38, gap = 6; float High(string s, float a) => Math.Max(38, ReportPlan.High(ReportPlan.Lines(s, 14.5f, a), 14.5f) + 16); float Beside(string s) => s == "" ? 28 : Math.Min(260, Room(s, Body)) + 44; float all = r.Ended.Sum(e => head + 10 + e.L.Sum(q => High(q.Said, w - Beside(q.Right)) + gap));
        var t = page.Add(new Bx { Key = "outcome", X = x, Y = y, W = w, H = Math.Min(h, all), Scrolls = all > h, Sig = "outcome" }); float at = 0, iw = all > h ? w - 14 : w;
        foreach (var (title, l) in r.Ended)
        {
            Hr(t, 0, at, iw); var part = t.Add(new Bx { Y = at, W = iw, H = head }); Head(part, 8, iw + 24, title); part.Kids[0].X = 0; at += head;
            foreach (var (said, right) in l) { float sh = High(said, iw - Beside(right)); var k = t.Add(new Bx { Y = at, W = iw, H = sh, Fill = Laid, FillA = 0.75f, Edge = Rim, Round = 6 }); k.Add(new Bx { X = 14, Y = 8, W = iw - Beside(right), H = sh - 16, Text = said, Size = 14.5f, Ink = Ink, Wrap = true, Mid = true }); if (right != "") ReportPlan.Fit(k, iw - Beside(right) + 24, sh / 2 - 10.5f, Beside(right) - 40, right, Body, Soft, false, 1); at += sh + gap; } at += 10;
        }
        return t.H;
    }

    // ---- the window of an agent, or of a short talk ----------------------------------------------------------------------------------------------------------------------

    // Framed as FM's other windows of ours are (TeamGapsPlan): a heading bar with the cross, the room and what is to be known of him in one box, under it what can be said and what he wants or
    // feels in a panel each, and at the foot how to end it. The height stays through a talk: a window that grows with each answer would jump
    internal const float ChatH = 748, FrameH = 46, FrameFoot = 56, FactsH = 58;
    internal static float MeetTall(MeetKind k) => k == MeetKind.Agent ? MeetH : ChatH;
    internal static Bx MeetWindow(MeetFacts r, bool still = false)
    {
        var f = r.Day; var m = r.Man; bool agent = r.Kind == MeetKind.Agent; float tall = MeetTall(r.Kind); var page = new Bx { W = MeetW, H = tall, Fill = Olr.Well, Edge = Olr.EdgeStrong, Round = Olr.Panel, Kids = new() };
        const float wall = 214, pad = 14, gap = 10; float w = MeetW - 2, h = tall - 2; string who = string.Join("  \u00b7  ", (agent ? new[] { f.Paper, r.Sort, r.Bond } : new[] { m.Plays, double.IsNaN(m.Age) ? "" : m.Age.ToString("0", Inv), m.Nation }).Where(s => s != ""));
        var bar = page.Add(new Bx { Key = "ground", W = MeetW, H = tall, Fill = Olr.Well, Edge = Olr.EdgeStrong, Round = Olr.Panel }); Band(bar, w, FrameH); string name = agent ? "Agent talk" : "Player talk"; bar.Add(new Bx { X = pad + 2, Y = 9, W = HomePlan.Slim(name.ToUpperInvariant(), 18) + 4, H = 27, Text = name.ToUpperInvariant(), Size = 18, Ink = Title, Bold = true, Narrow = true });
        var x = page.Add(new Bx { Key = "close", X = w - 8 - 30, Y = 9, W = 30, H = 30, Round = 4, Do = "close", Lit = true, Hot = Olr.Rule }); x.Add(new Bx { X = 1, Y = 1, W = 28, H = 28, Draw = p => { p.Path(new[] { 9f, 9f, 19f, 19f }, White, 1, 1.8f); p.Path(new[] { 19f, 9f, 9f, 19f }, White, 1, 1.8f); } });
        // the room, and in one row under it what is to be known of him
        float bw = w - 2 * pad, left = 1 + pad, top = 1 + FrameH + pad; var facts = MeetRule.Brief(m, !agent, f.Settled); const float fh = FactsH;      // (its room is there before they are: nothing moves when they come)
        page.Add(new Bx { Key = "stage", X = left, Y = top, W = bw, H = wall + fh + 2, Fill = Olr.Tile, Edge = Olr.Edge, Round = Olr.Panel }); var side = agent ? new DaySide() : f.Us; if (agent) { side.H.Team = m.Club; side.H.One = m.One; side.H.Two = m.Two; }
        Wall(page, f, new Stage { Club = side.H.Team, Ink = Inked(side), You = r.Room.Boss, Beside = agent ? m.P : new(), H = wall, Cut = agent ? 166 : 190, Mine = 118, At = 18, Said = agent ? 270 : 290, Cross = 0, Talk = true, Under = who, Words = f.Question != "" ? f.Question : f.Done ? r.Sum != "" ? r.Sum : "The meeting has ended" : "", Yours = f.Says.Count == 0 && r.Past.Count > 1 ? "" : Yours(r), Before = Lines(r) }, left + 1, top + 1, bw - 2);
        if (facts.Count > 0)
        {
            var row = page.Add(new Bx { Key = "man", X = left + 1, Y = top + 1 + wall, W = bw - 2, H = fh }); float cw = (bw - 2) / facts.Count;
            for (int i = 0; i < facts.Count; i++) { var (what, much, stars) = facts[i]; if (i > 0) row.Add(new Bx { X = i * cw, Y = 11, W = 1, H = fh - 22, Fill = Rule }); T(row, i * cw + 16, 8, cw - 24, what, 12.5f, Grey); if (stars is { Known: true } q) row.Add(new Bx { X = i * cw + 16, Y = 31, W = 80, H = 16, Stars = q }); else ReportPlan.Fit(row, i * cw + 16, 28, cw - 24, much, 15, White); }
        }
        // what can be said at the left, what he wants or feels at the right; what was said takes the place of the first when the talk is over
        float foot = f.Acts ? FrameFoot : pad - 1, y = top + wall + fh + 2 + gap, ih = 1 + h - foot - y; const float rw = 384; float lw = bw - rw - gap, rx = left + lw + gap;
        if (f.Says.Count == 0 && r.Past.Count > 1) { var all = r.Past.ToList(); if (f.Question != "" && all[^1].Said != f.Question) all.Add((f.Asker, f.Question, false)); Spoken(Panel(page, "past", left, y, lw, ih, "Conversation so far"), all, r.Room.Boss, lw - 2, ih - 2 - Left(f)); }
        else { Panel(page, "say", left, y, lw, ih, "Your answers"); Questioned(page, f, left + 1 + pad, y + HeadH + 4, lw - 2 - 2 * pad, ih - HeadH - 10 - Left(f), true); }
        Leaves(page, f, "Leave Talk", left, f.Says.Count == 0 && r.Past.Count <= 1 ? y + HeadH + Alone(ih - HeadH) : y + ih - 12 - LeaveH, lw);
        if (agent)
        {
            bool report = m.Report != "" && !r.Wants.Any(q => q.Is); float dh = ih; if (report) { dh = ih - 120; var t = Panel(page, "report", rx, y + dh + gap, rw, 120 - gap, "Scouting report"); t.Add(new Bx { X = 12, Y = HeadH + 5, W = rw - 26, H = 66, Text = m.Report, Size = ReportPlan.Lines(m.Report, 13, rw - 26) > 3 ? 11 : 13, Wrap = true, Ink = Ink }); }
            Demands(page, r, rx, y, rw, dh);
        }
        else Mind(Panel, page, r, rx, y, rw, ih);
        if (f.Acts) Action(page, f, left + bw, 1 + h - FrameFoot + (FrameFoot - ActH) / 2);
        Calmly(page, still, f.Brisk); if (f.Open != "" && f.More.Count > 0) page.Add(Acts(f, MeetW, tall, default, (0, 0, MeetW - 1, tall + 1))); return page;
    }
    // The room all of the demands need
    private static float Asked(MeetFacts r, float w) => HeadH + 12 + r.Wants.Where(q => q.Is).Sum(q => ReportPlan.High(ReportPlan.Lines(q.Name, Body, w - 38), Body) + 14);
    private static void Demands(Bx page, MeetFacts r, float x, float y, float a, float b)
    {
        // he asks for nothing, and FM has said what a club would pay: that, under FM's own name for it
        var l = r.Wants.Where(q => q.Is).ToList(); bool fed = l.Count == 0 && r.Fed.Any(MeetRule.Sum); if (fed) l = r.Fed.Where(s => s != "").Select(s => new Named { Name = s, Raw = s }).ToList();
        var t = Panel(page, "wants", x, y, a, b, fed ? "Agent feedback" : "Player demands", l.Count > 0 && !fed ? l.Count.ToString(Inv) : null); if (l.Count == 0) { if (r.Wanted || r.Day.Settled) Nothing(t, a, b, "No demands are currently available"); return; }
        float w = a - 2, ih = b - 2 - HeadH - 6; float High(string s) => ReportPlan.High(ReportPlan.Lines(s, Body, w - 38), Body) + 12; float all = l.Sum(q => High(q.Name)), air = Math.Clamp((ih - all) / l.Count, 0, 8), at = 0; var into = t.Add(new Bx { Y = HeadH + 2, W = w, H = ih, Scrolls = all > ih, Sig = "wants" });
        foreach (var q in l) { float rh = High(q.Name) + air; if (at > 0) Hr(into, 12, at, w - 24); into.Add(new Bx { X = 12, Y = at, W = w - 26, H = rh, Text = q.Name, Size = Body, Wrap = true, Mid = true, Ink = White }); at += rh; }
    }
}
