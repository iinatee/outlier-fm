using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;
using static Outlier.CompSitePlan;

namespace Outlier;

// For 0.18 (owner 23 Dec 18:29: "The continue menu is probably due an update and the stuttery load has to be fixed"; 18:38 on the two
// drawings, Fm Skin/screens/continue/v1: "I like all of them; can we have a few customisable options implemented?"): what is shown while the
// game continues, as one panel of Outlier's in place of FM's eight tiles. What it says (ContinueFacts) and what goes where (ContinuePlan):
// Full, and Strip, low on the screen with the page behind in view. ContinueCard asks FM and shows it. No Unity or FM types here (tests:
// ContinuePlanTests.cs; pictures: tools/club-preview).
//
// Every part is a tile of its own, and none lies over another but the ground: the clock moves, and nothing else is made again for it.

internal sealed class ContinueGame
{
    public Named Opp = new(), Comp = new() { Kind = 2 };
    public uint? Colour;                        // the competition's
    public string At = "", Time = "", Result = "", Team = "";   // At: H, A or N; Team: which of the club's teams, "" the one you manage
    public bool Ours => Team == "";
    public string Where => At switch { "H" => "Home", "A" => "Away", "N" => "Neutral", _ => "" };
}
internal sealed class ContinueDay
{
    public (int Year, int Month, int Day) Date;
    public readonly List<string> Sessions = new(), Other = new(); public readonly Dictionary<string, int> Types = new();   // a session's number at FM, by its name
    // FM's calendar has "Training" once a day, its own summary of the sessions (19_GENERAL_TRAINING_SUMMARY): told only where they aren't known
    public const int Summary = 19;
    public void Train(string name, int type) { Sessions.Add(name); if (type >= 0) Types[name] = type; }
    public int Type(string name) => Types.TryGetValue(name, out int n) ? n : -1;
    public readonly List<ContinueGame> Games = new();
    public bool Open;                           // FM has not said what training there is that day: nothing is said of it
}
internal sealed class ContinueNote { public string Title = "", From = "", Time = "", Age = ""; }
internal sealed class ContinueOut { public Named Who = new(); public string Back = "", Brief = ""; }   // how long they are out, in full and short

// One of the league's lists: who is first in what, ours among them
internal sealed class ContinueBoard { public string Key = ""; public readonly List<(Named Who, double Value, bool Ours)> Rows = new(); }

internal sealed class ContinueFacts
{
    public Named Club = new(), Comp = new() { Kind = 2 };
    public uint? Colour;
    public (int Year, int Month, int Day) Today;
    public int Minutes = -1;                    // since midnight; -1: FM has not said
    public readonly List<ContinueDay> Days = new();
    public ContinueGame Next; public (int Year, int Month, int Day) NextDay;
    public bool CanClose = true;                // FM offers its own way to close the pop-up
    public string NextForm = "", OurForm = "", Shape = "";       // W, D, L, the last one at the end
    public bool OutIn; public readonly List<ContinueOut> Out = new();
    public readonly List<CompRow> Table = new();
    public readonly List<CompStory> News = new();
    public readonly List<ContinueNote> Notes = new(); public int NotesN;
    public int Unread = -1;                      // as beside Messages in the page list; -1: not known
    // What is said of their number: the unread ones, so that the pop-up and the page list never differ
    public string Mail => Unread >= 0 ? Unread == 0 ? "No unread messages" : Unread == 1 ? "1 unread message" : $"{Unread} unread messages" : Math.Max(NotesN, Notes.Count) is var n && n == 0 ? "No new messages" : n == 1 ? "1 new message" : $"{n} new messages";
    // News as it is shown, FM's own stories, and your last results, which stand in where FM has nothing of the last two days (Tell)
    public readonly List<CompStory> Fm = new(); public readonly List<((int Year, int Month, int Day) On, CompStory Story)> Past = new();
    public (int Year, int Month, int Day) Of;    // the day the reading is of
    public readonly List<CompGame> Scores = new();               // today's other matches that have a score
    public readonly List<ContinueBoard> Boards = new();

    // The first match of yours from today on that has not been played. What was said of the opponent goes with another one
    public void Coming()
    {
        ContinueGame next = null; (int, int, int) day = default;
        foreach (var d in Known) if (d.Games.FirstOrDefault(g => g.Ours && g.Result == "") is { } g) { next = g; day = d.Date; break; }
        if (next == null || Next != null && next.Opp.Name != Next.Opp.Name) NextForm = Shape = "";
        Next = next; NextDay = day;
    }

    // The days read from today on: past the calendar's own only those with a match of yours
    public IEnumerable<ContinueDay> Known => Today.Year == 0 ? Days : Days.Where(d => ContinuePlan.Number(d.Date) >= ContinuePlan.Number(Today));

    // n days in a row from today on, whatever day the reading was made. One that was not read is there too, with nothing said of it
    public List<ContinueDay> From(int n)
    {
        if (Today.Year == 0) return Days.Take(n).ToList();
        var on = new DateTime(Today.Year, Today.Month, Today.Day);
        return Enumerable.Range(0, n).Select(i => on.AddDays(i)).Select(d => (d.Year, d.Month, d.Day)).Select(d => Days.FirstOrDefault(q => q.Date == d) ?? new ContinueDay { Date = d, Open = true }).ToList();
    }

    // "4h ago", "9d ago", "2w ago": how many hours. NaN: not in words known here
    internal static double Hours(string age)
    {
        string s = (age ?? "").Trim().ToLowerInvariant();
        if (s is "now" or "just now" or "today") return 0;
        if (s == "yesterday") return 24;
        var m = System.Text.RegularExpressions.Regex.Match(s, @"^(\d+)\s*([a-z]+)");
        if (!m.Success || !double.TryParse(m.Groups[1].Value, out double n)) return double.NaN;
        string u = m.Groups[2].Value;
        return u[0] switch { 'h' => n, 's' => 0, 'd' => n * 24, 'w' => n * 168, 'y' => n * 8760, 'm' => u.StartsWith("mo") ? n * 730 : n / 60, _ => double.NaN };
    }

    // FM keeps its top story for weeks. What is less than two days old goes first, as FM has it; then the rest, the newest first
    internal static List<CompStory> Fresh(IEnumerable<CompStory> all) =>
        all.Where(s => s.Title != "").GroupBy(s => s.Title).Select(g => g.First()).OrderBy(s => Hours(s.Age) is var h && double.IsNaN(h) ? 1e9 : h < 48 ? 0 : h).ToList();

    private static int Gone((int Year, int Month, int Day) a, (int Year, int Month, int Day) b) => a.Year <= 0 || b.Year <= 0 ? 0 : (new DateTime(b.Year, b.Month, b.Day) - new DateTime(a.Year, a.Month, a.Day)).Days;
    internal static string Ago(int days) => days <= 0 ? "Today" : days == 1 ? "Yesterday" : days < 14 ? $"{days}d ago" : $"{days / 7}w ago";

    // FM gives no new story while a holiday runs (0.53, 0.55: each of its lists stood still): then your own results are the news
    public void Tell()
    {
        if (Fm.Count + Past.Count == 0) return;
        int since = Math.Max(0, Gone(Of, Today));
        double Old(CompStory s) => Hours(s.Age) + since * 24;
        var l = Fresh(Fm);
        if (!l.Any(s => Old(s) < 48))
        {
            var all = l.Select(s => (Story: s, Old: Old(s) is var h && double.IsNaN(h) ? 1e9 : h)).ToList();
            foreach (var (on, s) in Past) if (Gone(on, Today) is >= 0 and <= 21 and var d) { s.Age = Ago(d); all.Add((s, d * 24)); }
            l = all.OrderBy(x => x.Old).Select(x => x.Story).ToList();
        }
        News.Clear(); News.AddRange(l.Take(6));
    }

    // One of your matches as a line of news
    internal static CompStory Report(Named us, Named opp, bool home, double ours, double theirs)
    {
        string a = us.Name, b = opp.Name;
        string said = ours > theirs ? $"{a} beat {b} {ours:0} - {theirs:0}" : ours < theirs ? $"{b} beat {a} {theirs:0} - {ours:0}" : $"{a} and {b} draw {ours:0} - {theirs:0}";
        return new CompStory { Title = said, One = home ? us : opp, Two = home ? opp : us };
    }

    // A message that has just come goes on top, the one before it under it
    internal bool Arrived(ContinueNote n)
    {
        if (n.Title == "" || Notes.Count > 0 && Notes[0].Title == n.Title && Notes[0].Time == n.Time) return false;
        Notes.Insert(0, n); if (Notes.Count > 2) Notes.RemoveRange(2, Notes.Count - 2);
        return true;
    }

    // Both ends of FM's list of messages: the two newest, whichever end they stand at
    internal static List<ContinueNote> Newest(IReadOnlyList<ContinueNote> ends)
    {
        var l = ends.Where(n => n.Title != "").ToList();
        if (l.Count > 1 && Hours(l[^1].Age) < Hours(l[0].Age)) l.Reverse();
        return l.Take(2).ToList();
    }

    public bool Filling;                         // the first reading after a load is still on its way: nothing is said to be missing
    public string None(string said) => Filling ? "" : said;

    // Continue pressed before anything was read: what Home knows already, until the reading is in (Fill)
    internal static ContinueFacts FromHome(HomeFacts h)
    {
        var f = new ContinueFacts { Filling = true };
        if (h == null) return f;
        f.Club = h.Us.Team; f.Comp = h.League; f.Colour = h.Colour; f.Today = f.Of = h.Today; f.Table.AddRange(h.Table);
        static string Form(List<int> l) => string.Concat(l.Select(r => r > 0 ? 'W' : r < 0 ? 'L' : 'D'));
        f.OurForm = Form(h.Us.Form);
        foreach (var g in h.Games)
        {
            var on = TransferPlan.DateOf(g.Day); if (on.Year <= 0 || ContinuePlan.Number(on) < ContinuePlan.Number(f.Today)) continue;
            var d = f.Days.FirstOrDefault(q => q.Date == on); if (d == null) f.Days.Add(d = new ContinueDay { Date = on, Open = true });
            d.Games.Add(new ContinueGame { Opp = g.Opp, Comp = g.Comp, At = g.Neutral ? "N" : g.Home ? "H" : "A", Time = g.Time, Result = g.Over ? g.Score : "" });
        }
        f.Coming();
        if (f.Next != null && f.Next.Opp.Name == h.Opp.Team.Name) f.NextForm = Form(h.Opp.Form);
        return f;
    }

    // The first reading, come while the panel was up
    public void Fill(ContinueFacts r)
    {
        if (r.Club.Is) Club = r.Club; if (r.Comp.Is) Comp = r.Comp;
        if (Today.Year == 0) Today = r.Today; if (Minutes < 0) Minutes = r.Minutes;
        Take(r); Filling = false;
    }

    // A reading made while the panel is up. The day, the time and what has come in since the press are heard on their own, and stay
    public void Take(ContinueFacts r)
    {
        static void Into<T>(List<T> mine, List<T> theirs) { if (theirs.Count == 0) return; var l = theirs.ToList(); mine.Clear(); mine.AddRange(l); }
        // a day FM left out this time keeps the training that was known of it
        foreach (var d in r.Days.Where(d => d.Open))
            if (Days.FirstOrDefault(q => q.Date == d.Date && !q.Open) is { } was) { d.Sessions.Clear(); d.Sessions.AddRange(was.Sessions); d.Types.Clear(); foreach (var (k, v) in was.Types) d.Types[k] = v; d.Open = false; }
        // and one the new reading begins after, with midnight just gone, isn't lost either
        if (r.Days.Count > 0) { int first = r.Days.Min(d => ContinuePlan.Number(d.Date)); r.Days.InsertRange(0, Days.Where(d => ContinuePlan.Number(d.Date) < first && ContinuePlan.Number(d.Date) >= ContinuePlan.Number(Today)).ToList()); }
        Into(Days, r.Days); Into(Table, r.Table); Into(Fm, r.Fm); Into(Past, r.Past); Of = r.Of; Into(Boards, r.Boards);
        if (r.OutIn) { OutIn = true; var l = r.Out.ToList(); Out.Clear(); Out.AddRange(l); }
        Next = r.Next; NextDay = r.NextDay; NextForm = r.NextForm; OurForm = r.OurForm; Shape = r.Shape;
    }
}

// Something worth knowing: a line, what it counts, and the five it is about
internal sealed class ContinueTell { public string Title = "", Sub = ""; public readonly List<(Named Who, string Said, double Value, bool Ours, bool Face)> Rows = new(); }

// The looks to choose from (LayoutRule.Continue names them in this order)
internal static class Look_
{
    internal const int Full = 0, Strip = 1, Side = 2, Bar = 3, Match = 4, Week = 5, News = 6, League = 7, Count = 8;
}

internal static partial class ContinuePlan
{
    internal const float FullW = 1967, FullH = 752, StripH = 334, Edge_ = 24, HeadH_ = 66, LineH = 10, DaysH = 168, Narrow = 1800, MinW = 1400, MinH = 640;
    internal const uint Sheet_ = Olr.Well, Quiet = Olr.Bar, Ours = Olr.Gold;

    // The club's colour for words: as clear as any text here
    private static uint Clear(uint accent) => ClubInk.Lift(accent, 4.5);

    internal static bool Fits(float w, float h) => w >= MinW && h >= MinH;
    // Where the panel stands on a screen of that size
    internal static (float X, float Y, float W, float H) Place(int look, float w, float h)
    {
        var (pw, ph) = look switch
        {
            Look_.Strip => (FullW, StripH), Look_.Side => (SideW, h - 60), Look_.Bar => (FullW, BarH), Look_.Match => (1560f, 700f), Look_.Week => (FullW, 574f),
            Look_.News or Look_.League => (1760f, FullH), _ => (FullW, FullH),
        };
        pw = Math.Min(pw, w - 60); ph = Math.Min(ph, h - (look == Look_.Side ? 60 : 90));
        return (look == Look_.Side ? w - pw - 30 : Whole((w - pw) / 2), look is Look_.Strip or Look_.Bar ? Whole(h - ph - 27) : Whole((h - ph) / 2), pw, ph);
    }
    // The page behind stays in view with these
    internal static bool Low(int look) => look is Look_.Strip or Look_.Side or Look_.Bar;

    internal static int Number((int Year, int Month, int Day) d) => d.Year * 10000 + d.Month * 100 + d.Day;
    private static readonly string[] Week = { "Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday" };
    private static readonly string[] MonthNames = { "", "January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December" };
    private static string DayName((int Year, int Month, int Day) d) => d.Year <= 0 ? "" : Week[(int)new DateTime(d.Year, d.Month, d.Day).DayOfWeek];
    internal static string Clock(int minutes) => minutes < 0 ? "" : $"{minutes / 60 % 24:00}:{minutes % 60:00}";
    // The time in FM's date, "GameDate { Data1 = 266541612, ... }": its lowest eight bits count quarters of an hour from 5:45 (13 is the 09:00
    // of the top bar on 6 October 2033, 44 the 16:45 of 9 October). game.GameTime is how long the save has been played. -1: not known
    internal static int TimeIn(string s)
    {
        var m = System.Text.RegularExpressions.Regex.Match(s ?? "", @"Data1\D+(\d+)");
        if (!m.Success || !long.TryParse(m.Groups[1].Value, out long v) || ContractPlan.GameDate(s).Year == 0) return -1;
        int at = ((int)(v & 0xFF) + 23) * 15;
        return at < 1440 ? at : -1;
    }

    internal static Bx Build(ContinueFacts f, int look, float w, float h)
    {
        if (look > Look_.Strip) return More(f, look, w, h);
        bool strip = look == Look_.Strip;
        var page = new Bx { W = w, H = h };
        int columns = w >= Narrow ? 10 : 8;
        uint accent = Accent(f.Colour);
        page.Add(new Bx { Key = "back", W = w, H = h, Fill = Sheet_, Edge = Edge, Round = 8 });
        Head(page, f, w, strip, accent);
        Line(page, f, w, (w - 2) / columns, accent);
        Days(page, f, w, columns, accent);
        float y = HeadH_ + LineH + DaysH, room = h - y;
        page.Add(new Bx { Key = "rule", X = 1, Y = y, W = w - 2, H = 1, Fill = Sheet.Line, FillA = 0.12f });
        y += 1; room -= 2;
        if (strip) { Low(page, f, w, y, room, accent); return page; }
        float all = w - 2 * Edge_, gap = 46;
        float[] part = w >= Narrow ? new[] { 0.315f, 0.258f, 0.222f, 0.205f } : new[] { 0.38f, 0.36f, 0f, 0.26f };
        int n = part.Count(p => p > 0); float free = all - (n - 1) * gap, x = Edge_;
        for (int i = 0; i < 4; i++)
        {
            if (part[i] == 0) continue;
            float cw = Whole(free * part[i]);
            if (i > 0) page.Add(new Bx { Key = "rule" + i, X = x - gap / 2, Y = y + 20, W = 1, H = room - 40, Fill = Sheet.Line, FillA = 0.12f });
            var t = page.Add(new Bx { Key = new[] { "next", "in", "know", "table" }[i], X = x, Y = y + 16, W = cw, H = room - 28 });
            switch (i) { case 0: Next(t, f); break; case 1: Coming(t, f, accent); break; case 2: Know(t, f, accent); break; default: Table(t, f, accent); break; }
            x += cw + gap;
        }
        return page;
    }

    private static void Title(Bx t, string s, string right = "")
    {
        t.Add(new Bx { W = t.W * 0.62f, H = 24, Text = s.ToUpperInvariant(), Size = Olr.HeadSize, Ink = Sheet.Head, Bold = true, Narrow = true });
        if (right == "") return;
        float x = Math.Min(t.W * 0.62f, Wide(s.ToUpperInvariant(), 15, true) + 12);
        Words(t, x, 12, t.W - x, right, 13, Mute, false, 1);
    }

    // ---- the top ------------------------------------------------------------------------------------------------------------------------------

    private static void Head(Bx page, ContinueFacts f, float w, bool bare, uint accent, float size = 25)
    {
        uint a = f.Colour is { } c ? Mix(Bar, c, 0.34) : Mix(Bar, Sheet.Head, 0.1), b = Bar;
        float lit = Whole(w * 0.42f);        // the club's colour fades out here: the steps are finer than over the whole width
        page.Add(new Bx { Key = "ground", X = 1, Y = 1, W = w - 2, H = HeadH_ - 1, Fill = b, Round = 7, Sig = $"{a}", Draw = p => Fade(p, lit, HeadH_ - 1, (0, a), (0.28f, a), (1, b)) });
        page.Add(new Bx { Key = "badge", X = Edge_, Y = 9, W = 48, H = 48, Badge = f.Club });
        string date = f.Today.Year <= 0 ? "" : $"{DayName(f.Today)} {f.Today.Day} {MonthNames[f.Today.Month]}".ToUpperInvariant();
        const float x = Edge_ + 66;
        float dw = Wide(date, size, true) * 0.74f + 6;      // the condensed face is that much narrower than the plain one the figures are of
        var d = page.Add(new Bx { Key = "date", X = x, Y = 10, W = dw, H = 46 });
        d.Add(new Bx { W = dw, H = 46, Text = date, Size = size, Ink = White, Bold = true, Narrow = true });
        if (f.Minutes >= 0)
        {
            var k = page.Add(new Bx { Key = "clock", X = x + dw + 12, Y = 16, W = 86, H = 34, Fill = Olr.Text, Round = 6 });
            k.Add(new Bx { W = 86, H = 34, Text = Clock(f.Minutes), Size = 20, Ink = Olr.Well, Bold = true, Align = 0 });
        }
        string when = bare ? "" : Said(f);
        if (when != "")
        {
            var t = page.Add(new Bx { Key = "when", X = w - (f.CanClose ? 520 : 472), Y = 16, W = 448, H = 34 });
            At(t, 0, 17, 448, when, 15.5f, Txt, true, 1);
        }
        if (!f.CanClose) return;
        Shut(page, w - 24 - 32, 17);
    }
    private static void Shut(Bx page, float x, float y)
    {
        var shut = page.Add(new Bx { Key = "close", X = x, Y = y, W = 32, H = 32, Fill = Tile, Edge = Edge, Round = 6, Do = "close", Lit = true });
        shut.Add(new Bx { X = 10, Y = 10, W = 10, H = 10, Sig = "x", Draw = p => { p.Line(0, 0, 10, 10, Txt, 1, 1.8f); p.Line(10, 0, 0, 10, Txt, 1, 1.8f); } });
    }
    private static string Said(ContinueFacts f)
    {
        if (f.Next == null || f.Today.Year <= 0 || f.NextDay.Year <= 0) return "";
        int n = (Date(f.NextDay) - Date(f.Today)).Days;
        return n < 0 ? "" : n == 0 ? "Next match today" : n == 1 ? "Next match tomorrow" : $"Next match in {n} days";
    }
    private static DateTime Date((int Year, int Month, int Day) d) => new(d.Year, d.Month, d.Day);

    // Today's column fills from left to right as the day goes by
    private static void Line(Bx page, ContinueFacts f, float w, float dw, uint accent)
    {
        float done = f.Minutes < 0 ? 0 : Whole(dw * f.Minutes / 1440f);
        page.Add(new Bx { Key = "line", X = 1, Y = HeadH_, W = w - 2, H = LineH, Fill = Quiet, Sig = $"{done}/{accent}", Draw = p =>
        {
            p.Rect(0, 3, w - 2, 4, Olr.Rule, 1);
            if (done > 0) p.Rect(0, 3, done, 4, accent, 1);
            float at = Math.Clamp(done, 5, w - 8);
            p.Disc(at, LineH / 2, 5, Olr.Well, 1); p.Disc(at, LineH / 2, 3.8f, accent, 1);
        } });
    }

    // ---- the days ahead -------------------------------------------------------------------------------------------------------------------------

    private static void Days(Bx page, ContinueFacts f, float w, int columns, uint accent)
    {
        float dw = (w - 2) / columns; const float top = HeadH_ + LineH;
        var days = f.From(columns);
        for (int i = 0; i < columns; i++)
        {
            var t = page.Add(new Bx { Key = "day" + i, X = Whole(1 + i * dw), Y = top, W = Whole(1 + (i + 1) * dw) - Whole(1 + i * dw), H = DaysH });
            if (i > 0) t.Add(new Bx { W = 1, H = DaysH, Fill = Sheet.Line, FillA = 0.1f });
            if (i >= days.Count) continue;
            var d = days[i];
            bool today = f.Today.Year > 0 && Number(d.Date) == Number(f.Today);
            if (today) t.Fill = Olr.Lifted;
            Day(t, d, today, accent);
        }
    }

    private const float Pad = 12, Row_ = 21, Card = 80;
    private static void Day(Bx t, ContinueDay d, bool today, uint accent)
    {
        float w = t.W - 2 * Pad, y = 11;
        t.Add(new Bx { X = Pad, Y = y, W = w * 0.6f, H = 24, Text = $"{DayName(d.Date).Substring(0, Math.Min(3, DayName(d.Date).Length))} {d.Date.Day}", Size = 16, Ink = White, Bold = true, Narrow = true });
        if (today) T(t, Pad + w * 0.5f, y + 3, w * 0.5f, "Today", 12.5f, Clear(accent), true, 1);
        y += 26;
        float end = DaysH - 6;
        var ours = d.Games.Where(g => g.Ours).Take(1).ToList();
        // the day's three sessions stand at the same heights in every column, in the colours of the Training page; a match takes their place
        const float th = 26, step = 29;
        foreach (var g in ours) Match(t, g, Pad - 2, y + 2, w + 4, today);
        var said = d.Sessions.Where(s => s != "").Take(3).ToList(); uint ground = today ? Olr.Lifted : Sheet_;
        for (int i = 0; i < said.Count && ours.Count == 0; i++) Session(t, said[i], d.Type(said[i]), Pad - 4, y + 2 + i * step, w + 8, th, ground);
        y += 3 * step + 4;
        // under them, small: the other teams' matches, and what else FM's calendar has
        const float low = 19;
        var under = d.Games.Where(g => !g.Ours).Select(g => (S: $"{g.Team}{(g.Result != "" ? " " + g.Result : g.Where != "" ? ", " + g.Where.ToLowerInvariant() : "")}", G: g)).Concat(d.Other.Select(s => (S: s, G: (ContinueGame)null)));
        foreach (var (s, g) in under.Take((int)((end - y) / low)))
        {
            float at = Pad - 4; if (g != null) { t.Add(new Bx { X = at, Y = y + 1.5f, W = 16, H = 16, Badge = g.Opp }); at += 22; }
            Words(t, at, y + low / 2, t.W - Pad - at, s, 12.5f, Soft); y += low;
        }
    }
    // One session: its kind's colour, as on the Training page. Rest and travel are words alone
    private static void Session(Bx t, string name, int type, float x, float y, float w, float h, uint ground)
    {
        var k = TrainingRule.KindOf(type); bool quiet = k is TrainingRule.Kind.Rest or TrainingRule.Kind.None;
        if (!quiet) { var b = t.Add(new Bx { X = x, Y = y, W = w, H = h, Fill = Mix(ground, TrainingRule.Colour(k), 0.36), Round = 4 }); b.Add(new Bx { W = 3, H = h, Fill = TrainingRule.Colour(k), Round = 2 }); }
        Words(t, x + 11, y + h / 2, w - 13, name, 13, quiet ? Mute : Txt);
    }
    // "Roda JC Kerkrade Under-21s" is "Under-21s" beside your own club's matches
    internal static string Side(string team, string club) => club != "" && team.Length > club.Length + 1 && team.StartsWith(club + " ", StringComparison.OrdinalIgnoreCase) ? team.Substring(club.Length + 1) : team;

    private static void Match(Bx t, ContinueGame g, float x, float y, float w, bool today)
    {
        var b = t.Add(new Bx { X = x, Y = y, W = w, H = Card, Fill = Ground(g, today), Round = 4 });
        b.Add(new Bx { W = 5, H = Card, Fill = Mark(g), Round = 2 });
        b.Add(new Bx { X = 14, Y = 9, W = 22, H = 22, Badge = g.Opp });
        Club(b, 43, 20, w - 49, g.Opp, 14.5f, false, -1, White, true);
        Words(b, 14, 43, w - 20, g.Result != "" ? $"{g.Where}, {g.Result}" : string.Join(", ", new[] { g.Where, g.Time }.Where(s => s != "")), 13, Txt);
        Words(b, 14, 63, w - 20, g.Comp.Name, 12.5f, CompInk(g, today));
    }
    // A match in its competition's colour: an edge that stands out on any ground, the card in a shade of it, the competition's name in a light one
    // (the owner on 0.55: "Competition colours are a little unclear", a dark purple edge on dark blue)
    private static uint Mark(ContinueGame g) => g.Colour is { } c ? ClubInk.Lift(c, 4.2) : Olr.ActionEdge;
    private static uint Ground(ContinueGame g, bool today) { uint on = today ? Olr.Action : Olr.Lifted; return g.Colour == null ? on : Mix(on, Mark(g), 0.24); }
    private static uint CompInk(ContinueGame g, bool today)
    {
        if (g.Colour == null) return Soft;
        double t = 0.45; uint on = Ground(g, today); while (t < 1 && ClubInk.Contrast(Mix(Mark(g), White, t), on) < 5.5) t += 0.05;
        return Mix(Mark(g), White, Math.Min(1, t));
    }

    // ---- the next match -------------------------------------------------------------------------------------------------------------------------

    private static string When(ContinueFacts f, bool where) => f.Next == null ? "" :
        string.Join(", ", new[] { DayName(f.NextDay), f.Next.Time, where ? f.Next.Where.ToLowerInvariant() : "", where ? f.Next.Comp.Name : "" }.Where(s => s != ""));
    private static CompRow RowOf(ContinueFacts f, Named team) => f.Table.FirstOrDefault(r => r.Team.Is && r.Team.Name == team.Name);
    private static string Standing(CompRow r) => r == null || r.Pos <= 0 || r.Played is "0" or "" ? "" : $"{OppPlan.Nth(r.Pos)}{(r.Points != "" ? $", {r.Points} points" : "")}";

    private static void Next(Bx t, ContinueFacts f)
    {
        Title(t, "Next match", When(f, true));
        float w = t.W, y = 36;
        if (f.Next == null) { T(t, 0, 40, w, f.None("No match in the days ahead"), 14, Mute); Out(t, f, 76, t.H); return; }
        bool away = f.Next.At == "A";
        float half = Whole(w * 0.46f);
        void Side(float x, Named n, string form)
        {
            t.Add(new Bx { X = x + (half - 82) / 2, Y = y, W = 82, H = 82, Badge = n });
            var (s, z) = NameFor(n, half / 0.92f, 21, true);
            t.Add(new Bx { X = x, Y = y + 88, W = half, H = 30, Text = s, Size = z, Ink = White, Bold = true, Narrow = true, Align = 0 });
            string at = Standing(n == f.Club ? f.Table.FirstOrDefault(q => q.Ours) ?? RowOf(f, n) : RowOf(f, n));
            if (at != "") T(t, x, y + 119, half, at, 13.5f, Soft, false, 0);
            Form(t, x + half / 2, y + 144, form, 0);
        }
        Side(0, away ? f.Next.Opp : f.Club, away ? f.NextForm : f.OurForm);
        Side(w - half, away ? f.Club : f.Next.Opp, away ? f.OurForm : f.NextForm);
        T(t, half, y + 32, w - 2 * half, "v", 17, Soft, true, 0);
        y += 182;
        float foot = f.Shape != "" ? t.H - 34 : t.H;
        Out(t, f, y, foot);
        if (f.Shape == "") return;
        Hair(t, 0, foot + 2, w, 0.12f);
        T(t, 0, foot + 12, w * 0.4f, "Usual formation", 13.5f, Soft);
        At(t, w * 0.4f, foot + 21, w * 0.6f, f.Shape, 14, Txt, true, 1);
    }

    // How long they are out: FM's short words where the full ones don't fit
    internal static string Away(ContinueOut o, float w) => o.Back == "" || o.Brief != "" && Wide(o.Back, 13) > w ? o.Brief : o.Back;

    // Who can't play
    private static void Out(Bx t, ContinueFacts f, float y, float foot, bool line = true)
    {
        float w = t.W;
        if (line) { Hair(t, 0, y, w, 0.12f); y += 10; }
        if (!f.OutIn) return;
        T(t, 0, y, w, f.Out.Count == 0 ? "No players unavailable" : f.Out.Count == 1 ? "1 player unavailable" : $"{f.Out.Count} players unavailable", 13.5f, Soft);
        y += 26;
        int n = Math.Min(f.Out.Count, (int)((foot - y) / 27));
        if (n < f.Out.Count && n > 0) n--;          // the last line says how many more there are
        for (int i = 0; i < n; i++, y += 27)
        {
            var o = f.Out[i];
            t.Add(new Bx { X = 0, Y = y + 1, W = 24, H = 24, Face = o.Who });
            string back = Away(o, w * 0.45f - 6); float bw = Math.Min(w * 0.45f, Wide(back, 13) + 6);
            At(t, 33, y + 13, w - 33 - bw - 8, Fitted(o.Who.Name, w - 33 - bw - 8, 14), 14);
            Words(t, w - bw, y + 13, bw, back, 13, Soft, false, 1);
        }
        if (n < f.Out.Count && foot - y >= 22) T(t, 33, y + 3, w - 33, $"and {f.Out.Count - n} more", 13, Mute);
    }

    private static void Form(Bx t, float mid, float y, string form, sbyte align)
    {
        const float d = 22, gap = 5;
        string s = form.Length > 5 ? form.Substring(form.Length - 5) : form;
        float x = align == 0 ? mid - (s.Length * (d + gap) - gap) / 2 : mid;
        foreach (char c in s)
        {
            Sheet.Result(t, x, y, d, c == 'W' ? 1 : c == 'L' ? -1 : 0);
            x += d + gap;
        }
    }

    // ---- as it comes in --------------------------------------------------------------------------------------------------------------------------

    private static string Many(int n, string one, string all) => n == 1 ? "1 " + one : $"{n} {all}";

    private static void Coming(Bx t, ContinueFacts f, uint accent, float least = 80)
    {
        float w = t.W, y = 34, end = t.H;
        var notes = f.Notes.Take(Math.Clamp((int)((end - 34) / 70), 0, 2)).ToList(); var scores = f.Scores.Take(Math.Min(5, Math.Max(0, (int)((end - 34 - notes.Count * 70 - 26) / 25)))).ToList();
        Title(t, "Messages", f.Mail);
        foreach (var n in notes) { Note(t, n, 0, y, w, 62, accent); y += 70; }
        if (scores.Count > 0)
        {
            T(t, 0, y + 2, w, "Today's results", 13, Mute); y += 26;
            foreach (var g in scores)
            {
                const float mid = 62; float side = (w - mid) / 2;
                Club(t, 0, y + 12, side - 30, g.Home, 13.5f, false, 1);
                t.Add(new Bx { X = side - 24, Y = y + 3, W = 18, H = 18, Badge = g.Home });
                T(t, side, y + 3, mid, g.Score, 13.5f, White, true, 0);
                t.Add(new Bx { X = side + mid + 6, Y = y + 3, W = 18, H = 18, Badge = g.Away });
                Club(t, side + mid + 30, y + 12, side - 30, g.Away, 13.5f, false);
                y += 25;
            }
            y += 6;
        }
        int rows = Math.Min(f.News.Count, (int)((end - y) / least));
        if (rows <= 0) { if (f.News.Count == 0 && notes.Count + scores.Count == 0) T(t, 0, y, w, f.None("Nothing yet"), 14, Mute); return; }
        float row = Math.Min(92, (end - y) / rows), pic = Math.Min(68, row - 12);
        for (int i = 0; i < rows; i++, y += row)
        {
            Hair(t, 0, y, w, 0.12f);
            Story(t, f.News[i], 0, y, w, row, pic);
        }
    }

    private static void Note(Bx t, ContinueNote n, float x, float y, float w, float h, uint accent)
    {
        var b = t.Add(new Bx { X = x, Y = y, W = w, H = h, Fill = Olr.Rule, Round = 4 });
        b.Add(new Bx { W = 4, H = h, Fill = accent, Round = 2 });
        Words(b, 18, 19, w - 90, n.From, 13, Soft);
        T(b, w - 70, 10, 56, n.Time, 13, Soft, false, 1);
        Words(b, 18, 42, w - 32, n.Title, 14.5f, White, true);
    }

    internal static void Story(Bx t, CompStory s, float x, float y, float w, float h, float pic)
    {
        float mid = y + h / 2, tx = x + pic + 14, tw = w - pic - 14;
        Picture(t, s, x, mid - pic / 2, pic, pic);
        const float z = 14.5f;
        int most = h >= 74 ? 2 : 1;
        string said = ReportPlan.Within(s.Title, z, tw, most, true); int lines = Math.Min(most, ReportPlan.Lines(said, z, tw, true));
        float th = ReportPlan.High(lines, z), ty = mid - (th + 19) / 2;
        t.Add(new Bx { X = tx, Y = ty, W = tw, H = th, Text = said, Size = z, Ink = White, Bold = true, Wrap = true });
        T(t, tx, ty + th, tw, s.Age, 13, Soft);
    }

    // ---- worth knowing ---------------------------------------------------------------------------------------------------------------------------

    private static readonly Dictionary<string, string> Counts = new() { ["xG"] = "expected goals", ["xA"] = "expected assists", ["KP"] = "key passes", ["Prog"] = "progressive passes", ["Drb"] = "dribbles",
        ["Tck"] = "tackles", ["Int"] = "interceptions", ["PossW"] = "possession won", ["Press"] = "pressures", ["Hdr"] = "headers won" };

    // All there is to tell, in an order that never changes: the day picks one
    internal static List<ContinueTell> Tells(ContinueFacts f)
    {
        var o = new List<ContinueTell>();
        string league = f.Comp.Is ? f.Comp.Name : "league";
        var us = f.Table.FirstOrDefault(r => r.Ours);
        static double N(string s) => double.TryParse((s ?? "").Replace("+", "").Replace('\u2212', '-'), System.Globalization.NumberStyles.AllowLeadingSign, Inv, out double v) ? v : double.NaN;
        if (us != null && N(us.Played) >= 3 && f.Table.Count >= 6)
        {
            void Of(Func<CompRow, string> get, bool low, string first, Func<string, string> nth, string sub)
            {
                double mine = N(get(us));
                if (double.IsNaN(mine) || f.Table.Any(r => double.IsNaN(N(get(r))))) return;
                int better = f.Table.Count(r => low ? N(get(r)) < mine : N(get(r)) > mine);
                if (better > 4) return;
                var t = new ContinueTell { Title = better == 0 ? first : nth(OppPlan.Nth(better + 1)), Sub = sub };
                foreach (var r in (low ? f.Table.OrderBy(r => N(get(r))) : f.Table.OrderByDescending(r => N(get(r)))).ThenBy(r => r.Ours ? 0 : 1).ThenBy(r => r.Pos).Take(5)) t.Rows.Add((r.Team, sub.StartsWith("Goal diff") ? Plus(get(r)) : get(r), Math.Max(0, N(get(r))), r.Ours, false));
                o.Add(t);
            }
            Of(r => r.For, false, $"Most goals scored in the {league}", n => $"{n} for goals scored in the {league}", "League goals this season");
            Of(r => r.Against, true, $"Fewest goals conceded in the {league}", n => $"{n} for goals conceded in the {league}", "League goals conceded this season");
            Of(r => r.Diff, false, $"Best goal difference in the {league}", n => $"{n} for goal difference in the {league}", "Goal difference this season");
        }
        foreach (var b in f.Boards)
        {
            int at = b.Rows.FindIndex(r => r.Ours);
            if (at is < 0 or > 4 || !Counts.TryGetValue(b.Key, out string what)) continue;
            string who = b.Rows[at].Who.Name;
            var t = new ContinueTell { Title = at == 0 ? $"{who} leads the {league} for {what}" : $"{who} is {OppPlan.Nth(at + 1)} in the {league} for {what}", Sub = $"{char.ToUpperInvariant(what[0])}{what.Substring(1)} per 90 minutes" };
            foreach (var r in b.Rows.Take(5)) t.Rows.Add((r.Who, r.Value.ToString("0.00", Inv), r.Value, r.Ours, true));
            o.Add(t);
        }
        return o;
    }
    internal static ContinueTell Pick(List<ContinueTell> all, (int Year, int Month, int Day) today) =>
        all.Count == 0 ? null : all[(int)((today.Year <= 0 ? 0 : new DateTime(today.Year, today.Month, today.Day).Ticks / TimeSpan.TicksPerDay) % all.Count)];

    // A line on a team's last matches; "" where they say nothing much
    internal static string Run(string name, bool us, string form)
    {
        string s = form.Length > 5 ? form.Substring(form.Length - 5) : form;
        if (s.Length < 4) return "";
        int won = s.Count(c => c == 'W'), lost = s.Count(c => c == 'L'); string have = us ? "You have" : name + " have", their = us ? "your" : "their", n = Word(s.Length);
        if (won == s.Length) return $"{have} won {their} last {n}";
        if (lost == s.Length) return $"{have} lost {their} last {n}";
        if (lost == 0) return $"{have} not lost in {their} last {n}";
        if (won == 0) return $"{have} not won in {their} last {n}";
        return won >= lost ? $"{have} won {Word(won)} of {their} last {n}" : $"{have} lost {Word(lost)} of {their} last {n}";
    }
    private static string Word(int n) => n switch { 1 => "one", 2 => "two", 3 => "three", 4 => "four", 5 => "five", _ => n.ToString(Inv) };
    internal static string Gap(ContinueFacts f)
    {
        var us = f.Table.FirstOrDefault(r => r.Ours);
        if (us == null || f.Table.Count < 2 || us.Played is "0" or "" || !int.TryParse(us.Points, out int mine)) return "";
        var other = f.Table.Where(r => !r.Ours).OrderBy(r => r.Pos).FirstOrDefault();
        if (us.Pos != 1) other = f.Table.FirstOrDefault(r => r.Pos == 1) ?? other;
        if (other == null || !int.TryParse(other.Points, out int theirs)) return "";
        int d = Math.Abs(mine - theirs); string said = d == 1 ? "1 point" : d + " points";
        return d == 0 ? $"Level on points with {other.Team.Name}" : us.Pos == 1 ? $"{said} ahead of {other.Team.Name}" : $"{said} behind {other.Team.Name}";
    }

    private static void Know(Bx t, ContinueFacts f, uint accent, bool two = false)
    {
        float w = t.W, y = 34;
        var all = Tells(f); var k = Pick(all, f.Today);
        Title(t, "Statistics", k == null ? "" : two && all.Count > 1 ? "Updated daily" : "Updated daily");
        if (k != null) y = Tell(t, k, y, accent);
        if (k != null && two && all.Count > 1) y = Tell(t, all[(all.IndexOf(k) + 1) % all.Count], y, accent);
        if (Notes(t, f, y) == 0 && k == null) T(t, 0, y, w, "No data yet", 14, Mute);
    }
    private static float Tell(Bx t, ContinueTell k, float y, uint accent)
    {
        const float z = 21; float w = t.W, cw = w / 0.92f;
        int lines = Math.Min(3, ReportPlan.Lines(k.Title, z, cw, true));
        t.Add(new Bx { Y = y, W = w, H = ReportPlan.High(lines, z), Text = ReportPlan.Within(k.Title, z, cw, 3, true), Size = z, Ink = White, Bold = true, Narrow = true, Wrap = true });
        y += ReportPlan.High(lines, z) + 6;
        T(t, 0, y, w, k.Sub, 13, Soft); y += 30;
        double most = Math.Max(1e-6, k.Rows.Max(r => r.Value));
        float name = Whole(w * 0.46f), value = 46, bar = w - 30 - name - value - 12;
        foreach (var r in k.Rows)
        {
            t.Add(new Bx { X = 0, Y = y + 3, W = 22, H = 22, Face = r.Face ? r.Who : null, Badge = r.Face ? null : r.Who });
            if (r.Face) At(t, 30, y + 14, name, Fitted(r.Who.Name, name, 14, r.Ours), 14, r.Ours ? UsInk : Txt, r.Ours);
            else Club(t, 30, y + 14, name, r.Who, 14, false, -1, r.Ours ? UsInk : Txt, r.Ours);
            t.Add(new Bx { X = 30 + name + 6, Y = y + 9, W = Math.Max(3, Whole((float)(bar * r.Value / most))), H = 10, Fill = r.Ours ? accent : Olr.ActionEdge, Round = 2 });
            T(t, w - value, y + 4, value, r.Said, 14, White, true, 1);
            y += 30;
        }
        y += 10; Hair(t, 0, y, w, 0.12f);
        return y + 14;
    }
    // Lines on the table and on form; how many there were to tell
    private static int Notes(Bx t, ContinueFacts f, float y)
    {
        float w = t.W;
        var notes = new List<(Named Who, string Said)> { (f.Club, Gap(f)) };
        if (f.Next != null) notes.Add((f.Next.Opp, Run(f.Next.Opp.Brief != "" ? f.Next.Opp.Brief : f.Next.Opp.Name, false, f.NextForm)));
        notes.Add((f.Club, Run("", true, f.OurForm)));
        notes.RemoveAll(n => n.Said == "");
        foreach (var (who, said) in notes)
        {
            if (y + 40 > t.H) break;
            t.Add(new Bx { Y = y, W = 36, H = 36, Badge = who });
            string s = ReportPlan.Within(said, 14, w - 50, 2);
            t.Add(new Bx { X = 50, Y = y - 2, W = w - 50, H = 40, Text = s, Size = 14, Ink = Txt, Wrap = true, Mid = true });
            y += 52;
        }
        return notes.Count;
    }

    // ---- the table -------------------------------------------------------------------------------------------------------------------------------

    private static string Plus(string s) => s.Length > 0 && s != "0" && char.IsDigit(s[0]) ? "+" + s : s;
    private static void Table(Bx t, ContinueFacts f, uint accent, float tall = 26, bool all = false)
    {
        float w = t.W, top = 28 + 22;
        Title(t, f.Comp.Is ? f.Comp.Name : "Table");
        if (f.Table.Count == 0) { T(t, 0, 40, w, f.None("No table yet"), 14, Mute); return; }
        float pts = w - 40, gd = pts - 48, lost = gd - 40, drawn = lost - 36, won = drawn - 36, pld = (all ? won : gd) - 40;
        var heads = new List<(float X, string S)> { (pld, "Pld"), (gd, "GD"), (pts, "Pts") };
        if (all) heads.AddRange(new[] { (won, "W"), (drawn, "D"), (lost, "L") });
        foreach (var (x, s) in heads) T(t, x, 29, 38, s, 12, Mute, false, 1);
        int n = Math.Min(f.Table.Count, (int)((t.H - top) / (tall < 26 ? tall : 19)));
        int ours = f.Table.FindIndex(r => r.Ours), from = Math.Clamp(ours - n / 2, 0, f.Table.Count - n);
        float row = Math.Min(tall, (float)Math.Floor((t.H - top) / n * 2) / 2), z = row >= 21 ? 13.5f : 12.5f;
        for (int i = 0; i < n; i++)
        {
            var r = f.Table[from + i]; float mid = row / 2;
            bool next = f.Next != null && r.Team.Name == f.Next.Opp.Name;
            var b = t.Add(new Bx { Y = top + i * row, W = w, H = row });
            if (r.Ours) { b.Fill = UsMark; b.FillA = UsWash; b.Round = 3; } else if (next) { b.Fill = Olr.Lifted; b.Round = 3; }
            if (ZoneInk(r.Zone) is { } ink) b.Add(new Bx { Y = 1, W = 3, H = row - 2, Fill = ink });
            uint c = r.Ours ? UsInk : Txt;
            At(b, 5, mid, 22, r.Pos.ToString(Inv), z, White, true, 1);
            b.Add(new Bx { X = 34, Y = mid - 8, W = 16, H = 16, Badge = r.Team });
            Club(b, 57, mid, pld - 57, r.Team, z, false, -1, c, r.Ours || next);
            At(b, pld, mid, 38, r.Played, z, Txt, false, 1);
            if (all) { At(b, won, mid, 38, r.Won, z, Soft, false, 1); At(b, drawn, mid, 38, r.Drawn, z, Soft, false, 1); At(b, lost, mid, 38, r.Lost, z, Soft, false, 1); }
             At(b, gd, mid, 38, Plus(r.Diff), z, Txt, false, 1); At(b, pts, mid, 36, r.Points, z, White, true, 1);
        }
    }

    // ---- the strip's lower line ------------------------------------------------------------------------------------------------------------------

    private static void Low(Bx page, ContinueFacts f, float w, float y, float h, uint accent)
    {
        float[] part = { 0.33f, 0.33f, 0.34f }; float x = Edge_, gap = 40, free = w - 2 * Edge_ - 2 * gap;
        for (int i = 0; i < 3; i++)
        {
            float cw = Whole(free * part[i]), mid = h / 2;
            if (i > 0) page.Add(new Bx { Key = "rule" + i, X = x - gap / 2, Y = y + 14, W = 1, H = h - 28, Fill = Sheet.Line, FillA = 0.12f });
            var t = page.Add(new Bx { Key = new[] { "next", "news", "in" }[i], X = x, Y = y, W = cw, H = h });
            if (i == 0)
            {
                if (f.Next == null) T(t, 0, mid - 10, cw, f.None("No match in the days ahead"), 14, Mute);
                else
                {
                    t.Add(new Bx { Y = mid - 30, W = 60, H = 60, Badge = f.Next.Opp });
                    string last = f.NextForm == "" ? "" : "Their last five"; float fw = last == "" ? 0 : 140, tw = cw - 76 - fw - 8;
                    string at = f.Next.Where.ToLowerInvariant(); var (name, z) = NameFor(f.Next.Opp, tw / 0.92f - Wide(", " + at, 20, true), 20, true);
                    t.Add(new Bx { X = 76, Y = mid - 30, W = tw, H = 30, Text = at == "" ? name : $"{name}, {at}", Size = z, Ink = White, Bold = true, Narrow = true });
                    string them = RowOf(f, f.Next.Opp) is { Pos: > 0 } r ? OppPlan.Nth(r.Pos) : "", us = f.Table.FirstOrDefault(q => q.Ours) is { Pos: > 0 } u ? OppPlan.Nth(u.Pos) : "";
                    Words(t, 76, mid + 14, tw, When(f, false) + (them != "" && us != "" ? $". {them} against your {us}" : ""), 14, Soft);
                    if (last != "") { Form(t, cw - fw, mid - 26, f.NextForm, 1); T(t, cw - fw, mid + 4, fw, last, 12.5f, Soft); }
                }
            }
            else if (i == 1)
            {
                if (f.News.Count > 0) Story(t, f.News[0], 0, 0, cw, h, 62);
                else T(t, 0, mid - 10, cw, f.None("No news yet"), 14, Mute);
            }
            else
            {
                if (f.Notes.Count == 0) T(t, 0, mid - 10, cw, f.Mail, 14, Mute);
                else
                {
                    var n = f.Notes[0]; const float right = 158;
                    t.Add(new Bx { Y = mid - 30, W = 4, H = 60, Fill = accent, Round = 2 });
                    Words(t, 18, mid - 15, cw - right - 26, string.Join(", ", new[] { n.From, n.Time }.Where(s => s != "")), 13, Soft);
                    Words(t, 18, mid + 11, cw - right - 26, n.Title, 15.5f, White, true);
                    T(t, cw - right, mid - 10, right, f.Mail, 13, Soft, false, 1);
                }
            }
            x += cw + gap;
        }
    }

    // Run once at the start screen on a thread of its own (Warm), so that the first Continue finds the code compiled
    internal static int Exercise()
    {
        var f = new ContinueFacts { Club = new Named("Us"), Comp = new Named("-") { Kind = 2 }, Colour = 0xE9C31B, Today = (2030, 1, 1), Minutes = 600, OutIn = true, OurForm = "WDLWW", NextForm = "LLDWW", Shape = "4-3-3" };
        for (int i = 0; i < 10; i++)
        {
            var d = new ContinueDay { Date = (2030, 1, 1 + i) }; d.Sessions.AddRange(new[] { "A", "B", "A" }); f.Days.Add(d);
            if (i % 3 == 2) d.Games.Add(new ContinueGame { Opp = new Named("Team 2"), Comp = f.Comp, At = "H", Time = "20:00", Team = i == 5 ? "Under-19s" : "" });
            f.Table.Add(new CompRow { Pos = i + 1, Team = new Named("Team " + i), Ours = i == 1, Played = "5", For = "7", Against = "5", Diff = "2", Points = $"{20 - i}", Zone = i });
        }
        f.Notes.Add(new ContinueNote { Title = "A", From = "B", Time = "09:00" }); f.News.Add(new CompStory { Title = "A longer line of news", Age = "1d ago", One = new Named("Team 1") });
        f.Out.Add(new ContinueOut { Who = new Named("Player One"), Back = "3 days" });
        var x = new ContinueBoard { Key = "xG" }; for (int i = 0; i < 5; i++) x.Rows.Add((new Named("Player " + i), 0.5 - i * 0.1, i == 0)); f.Boards.Add(x);
        f.Coming();
        int n = 0; for (int i = 0; i < Look_.Count; i++) { var p = Place(i, 2257, 945); n += Build(f, i, p.W, p.H).Kids.Count; }
        return n;
    }
}
