using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// The team talk and the interviews on the match page's grid (owner 24 Dec 2026 18:44, on 0.23.0: "Interview and team talk menus need to flow smoother, and feel
// nicer to interact with"; 18:59: "Build all four as drawn", Fm Skin/screens/matchday-overhaul/breaks-v2, pictures 3 and 4). One frame for both: what is said
// stands in the middle, the facts to the left, your people to the right, each in its place from the first frame on; between the two only the middle changes.
//
//  * Nothing that is pressed makes a panel again: an answer is lit, the others step back and the reactions come on in their rows on the elements that are there
//    (Bx.Live). Only what says something else is drawn again, and comes on over what stood there (Bx.Fade).
//  * The facts: before the match the table, how both have done lately and against each other, and the other side; from a break on the match itself, as the report
//    just before had it (MatchBreak.Seen).
//  * A screen without the room for all three (16:9) has the talk with the people, or the interview with the facts.
// MatchDay.cs asks FM, presses its buttons and puts this on the screen. No Unity or FM types (pictures: tools/club-preview/MatchDays.cs, "day-t-", "day-i-").
internal static partial class MatchGrid
{
    internal const float SpeakW = 1676, SpeakH = 800;
    private const uint Rim = Olr.Rule, Laid = Olr.Bar, Blue = Olr.EdgeStrong, BlueRim = Olr.Accent, Hover = Olr.Picked, Faint = Olr.Dim, Badly = Olr.Bad, Uneasy = Olr.Amber;
    private static readonly uint[] Tones = { Olr.Good, Olr.Mute, Olr.Bad };

    // Where the three stand. Fx, Px, Mx: the left edge of the facts, the people and the middle; Col: one of the two columns of the facts and the people
    private readonly record struct Trio(float Col, float Fx, float Px, float Mx, float Mw, bool Facts, bool People);
    private static Trio Three(bool talk, float w)
    {
        bool all = w >= LeastW; float c = all ? Col(w) : 310, two = 2 * c + Gap, right = w - Side - two; return all ? new(c, Side, right, Side + two + Gap, right - 2 * Gap - Side - two, true, true) : new(c, right, right, Side, right - Gap - Side, !talk, talk);
    }
    private static (float X, float Y, float W, float H) Cell(Trio t, float from, float h, int col, int row, int cols, int rows)
    {
        var (_, y, _, b) = At(2258, h, 0, row, 1, rows, FullRows); float x = R(from + col * (t.Col + Gap)); return (x, y, R(from + (col + cols) * (t.Col + Gap) - Gap) - x, b);
    }

    // still: the page's first look, which stands there at once; what comes later comes on over it
    internal static Bx Speak(DayFacts f, bool talk, float w, float h, bool still = false)
    {
        var page = new Bx { W = w, H = h, Kids = new() }; var t = Three(talk, w); Middle(page, f, talk, Cell(t with { Col = t.Mw }, t.Mx, h, 0, 0, 1, 5));
        if (t.Facts && !f.Bare) { int n = page.Kids.Count; if (f.Report != null) Behind(page, f, talk, t, h); else Ahead(page, f, t, h); for (; n < page.Kids.Count; n++) Calm(page.Kids[n]); }
        if (t.People && !(f.Bare && f.Us.Eleven.Count == 0)) { People(page, f, talk, true, Cell(t, t.Px, h, 0, 0, 2, 3)); People(page, f, talk, false, Cell(t, t.Px, h, 0, 3, 2, 2)); }
        if (talk) foreach (var b in page.Kids) b.Fade = !still && b.Key != "ground"; else Calmly(page, still, f.Brisk); if (f.Open != "" && f.More.Count > 0) page.Add(Acts(f, w, h, t, Cell(t with { Col = t.Mw }, t.Mx, h, 0, 0, 1, 5))); return page;
    }
    // A player's page belongs to the match page and the reports: nothing here answers a press (the hover icons do their own)
    private static void Calm(Bx b) { b.Do = null; b.Lit = false; if (b.Kids != null) foreach (var k in b.Kids) Calm(k); }
    // One of the match page's panels under another heading

    // ---- the middle ---------------------------------------------------------------------------------------------------------------------------------------------

    private const float In = 16, TookH = 76, ActH = 30;
    private static void Middle(Bx page, DayFacts f, bool talk, (float X, float Y, float W, float H) at)
    {
        var (x, y, w, h) = at; if (!talk) { Asked(page, f, x, y, w, h); return; } Panel(page, "ground", x, y, w, h, "Team talk", Listens(f)); x += 1; y += 1; w -= 2; h -= 2; float foot = h - 14 - ActH;
        if (f.More.Count > 0) Action(page, f, x + w - In, y + foot);
        Talked(page, f, x, y, w, foot);
    }

    // Who listens, in a line
    internal static string Listens(DayFacts f)
    {
        string when = f.Score != "" ? f.Stage : f.Ready ? "Before the match" : ""; if (f.Groups.Length == 0) return when; int n = f.Us.Eleven.Concat(f.Us.Bench).Count(m => m.Picked); string g = f.Group >= 0 && f.Group < f.Groups.Length ? f.Groups[f.Group] : "";
        string to = f.Alone ? n == 0 ? "no players selected" : n == 1 ? "1 player selected" : $"{n} players selected" : g.ToLowerInvariant(); return to == "" ? when : when == "" ? char.ToUpperInvariant(to[0]) + to[1..] : $"{when}, {to}";
    }

    private static string Ended(DayFacts f)
    {
        string N(DaySide s) => s.H.Team.Brief != "" ? s.H.Team.Brief : s.H.Team.Name; return f.Score == "" ? "After the match" : f.Home.H.Team.Is && f.Away.H.Team.Is ? $"After the match, {N(f.Home)} {f.Score} {N(f.Away)}" : $"After the match, {f.Score}";
    }

    // FM's further actions: its own word for them, and a list that opens above it
    private static float ActW(DayFacts f) => Room(Or(f.MoreName, "Additional actions"), 14) + 44;
    private static float OutW(DayFacts f) => f.Out == null || f.Done ? 0 : Room(f.Out.Text, 14) + 34;
    private static void Action(Bx page, DayFacts f, float right, float y)
    {
        if (f.Out is { } end && !f.Done)
        {
            float ow = OutW(f); var o = page.Add(new Bx { Key = "out", X = right - ow, Y = y, W = ow, H = ActH, Fill = Olr.Bar, Edge = Olr.EdgeStrong, Round = 4, Do = "say:" + end.Path, Lit = true, Hot = Olr.Rule });
            T(o, 0, ActH / 2 - 10.8f, ow - 2, end.Text, 14, Ink, false, 0); if (f.More.Count == 0) return; right -= ow + 8;
        }
        float w = ActW(f); var b = page.Add(new Bx { Key = "more", X = right - w, Y = y, W = w, H = ActH, Fill = Olr.Bar, Edge = Olr.EdgeStrong, Round = 4, Do = "menu:more", Lit = true, Hot = Olr.Rule }); T(b, 13, ActH / 2 - 10.8f, w - 40, Or(f.MoreName, "Additional actions"), 14, Ink); Chevron(b, w - 25, ActH / 2 - 4);
    }
    // It is over (owner 29 Dec 2026, 01:21, on 0.51: "There needs to be a 'leave interview/meeting' button in the middle of the screen when the interaction has finished."): where the
    // answers were, under what came of it. Its room is kept from the moment it is over, so nothing moves as it comes
    private const float LeaveH = 42, LeaveRoom = LeaveH + 20;
    private static float Left(DayFacts f) => f.Done ? LeaveRoom : 0;
    private static void Leaves(Bx page, DayFacts f, string said, float x, float y, float w)
    {
        if (!f.Done || !f.Leave) return; float bw = Math.Min(w, Math.Max(220, Room(said, 17) + 64)); var b = page.Add(new Bx { Key = "leave", X = R(x + (w - bw) / 2), Y = R(y), W = bw, H = LeaveH, Fill = Olr.Main, Edge = Olr.MainEdge, Round = 5, Do = "leave", Lit = true }); T(b, 0, LeaveH / 2 - 17 * 0.76f, bw - 2, said, 17, White, false, 0);
    }
    // Nothing else stands there: in the middle of its height, but never far below where the first answer was
    private static float Alone(float room) => Math.Clamp((room - LeaveH) / 2, 0, 110);
    private static Bx Acts(DayFacts f, float w, float h, Trio t, (float X, float Y, float W, float H) at)
    {
        const float rh = 32; float lw = Math.Clamp(f.More.Max(s => Room(s.Text, 14)) + 32, ActW(f), at.W - 2 * In), most = at.H - 80, all = f.More.Count * rh + 10, high = Math.Min(all, most), x = Math.Max(at.X + In, at.X + at.W - 1 - In - (OutW(f) is > 0 and var ow ? ow + 8 : 0) - lw), y = at.Y + at.H - 1 - 14 - ActH - 5 - high;
        var page = new Bx { Key = "menu", W = w, H = h, Do = "menu:" }; var b = page.Add(new Bx { X = x, Y = y, W = lw, H = high, Fill = Olr.Bar, Edge = Olr.EdgeStrong, Round = 6, Do = "menu:stay" }); var into = all > most ? b.Add(new Bx { W = lw - 2, H = high - 2, Scrolls = true, Sig = "acts" }) : b;
        for (int i = 0; i < f.More.Count; i++)
        {
            var s = f.More[i]; var r = into.Add(new Bx { X = 4, Y = 4 + i * rh, W = lw - (all > most ? 20 : 10), H = rh, Round = 4, Do = s.Off ? "menu:stay" : "say:" + s.Path, Lit = !s.Off, Hot = s.Off ? null : Olr.Picked, TipTitle = s.Hint == "" ? null : s.Text, Tip = s.Hint == "" ? null : new() { ("", s.Hint) } }); ReportPlan.Fit(r, 10, rh / 2 - 9.8f, r.W - 20, s.Text, 14, s.Off ? Faint : Ink);
        }
        return page;
    }

    // One thing to say, as it was given: lit when it has been said, while the others step back, and out of reach from then on. Nothing of it is drawn again for that
    // (in an interview the next question comes in its place: lit is enough there, and its words have all of the room)
    private static void Saying(Bx into, Say s, string id, float x, float y, float w, float h, float z, bool said, bool past, bool shut, bool talk, bool lift = false, bool fresh = false)
    {
        bool dim = past && !said && !fresh, best = s.Best && !past; const float air = 16; string word = said && talk ? "Your team talk" : ""; float side = Aside(s, talk); uint lit = lift ? Hover : Blue; var tone = said ? Olr.Text : Title;
        var b = into.Add(new Bx { X = x, Y = y, W = w, H = h, Fill = said ? lit : dim ? Olr.Tile : Laid, FillA = said ? 1 : dim ? 0.6f : 0.75f, Edge = said ? BlueRim : dim ? Olr.Lifted : best ? Olr.MainEdge : Rim, Round = 6, Live = "o" + id }); float room = w - 2 * air - side - 8; int lines = ReportPlan.Lines(s.Text, z, room); float sub = s.Sub != "" ? 18 : 0, words = ReportPlan.High(lines, z), top = (h - 2 - words - sub) / 2;
        // under the words: lit over them it made them unreadable (run of 0.48.0)
        bool free = !shut && !past && !s.Off; b.Add(new Bx { W = free ? w - 2 : 0, H = free ? h - 2 : 0, Round = 6, Live = "p" + id, Do = "say:" + s.Path, Lit = true, Hot = Hover, HotA = 0.55f, HotEdge = BlueRim, TipTitle = s.Hint == "" ? null : s.Text, Tip = s.Hint == "" ? null : new() { ("", s.Hint) } });
        b.Add(new Bx { X = air, Y = top, W = room + 8, H = words, Text = s.Text, Size = z, Wrap = true, Mid = true, Ink = said ? White : dim || s.Off && !past ? Faint : Ink, Live = "t" + id }); if (sub > 0) T(b, air, top + words - 1, room, s.Sub, 12.5f, dim ? Faint : Grey).Live = "u" + id;
        T(b, w - 2 - air - side, (h - 2) / 2 - 9.1f, side, word, 13, tone, false, 1).Live = "y" + id; if (talk) { float tick = w - 2 - air - Room("Your team talk", 13) - 18; b.Add(new Bx { X = tick, Y = (h - 2) / 2 - 8, W = 16, H = 16, Live = "k" + id, Sig = said ? "said" : "", Draw = said ? p => p.Path(new[] { 2f, 8.5f, 6f, 12.5f, 14f, 3.5f }, Olr.Text, 1, 1.8f) : _ => { } }); }
        // the assistant's: a mark of its own at the right, there from the start so that nothing is made anew when FM says whose it is (owner 25 Dec 2026: "Assistant's
        // choice should be slightly clearer")
        float cw = ChoiceW; var c = b.Add(new Bx { X = w - 2 - air - cw, Y = (h - 2) / 2 - 12, W = best ? cw : 0, H = best ? 24 : 0, Fill = Olr.Action, Round = Olr.Chip, Live = "c" + id }); var mark = T(c, 0, best ? 12 - 9.1f : 0, best ? cw : 0, best ? Choice : "", 13, White, true, 0); mark.Live = "a" + id; if (!best) mark.H = 0;
    }
    private const float SayAir = 16;
    // What stands at the right of it has its room from the start: the words don't move when it comes
    private static float Aside(Say s, bool talk) => Math.Max(talk ? Room("Your team talk", 13) + 24 : 0, s.Best ? ChoiceW + 6 : 0);
    private const string Choice = "Assistant\u2019s choice"; private static float ChoiceW => Wide(Choice, 13, true) + 20;
    private static float High(Say s, float w, float z, float least, bool talk) => Math.Max(least, ReportPlan.High(ReportPlan.Lines(s.Text, z, w - 2 * SayAir - Aside(s, talk) - 8), z) + (s.Sub != "" ? 18 : 0) + 14);

    // ---- the team talk --------------------------------------------------------------------------------------------------------------------------------------------

    private static void Talked(Bx page, DayFacts f, float x, float y, float w, float foot)
    {
        float iw = w - 2 * In, top = HeadH + 6; bool past = f.Said != "";
        if (f.Groups.Length > 1)
        {
            var bar = page.Add(new Bx { Key = "groups", X = x + In, Y = y + top, W = iw, H = 34, Fill = Olr.Tile, Edge = Rim, Round = 6 }); float gw = (iw - 2) / f.Groups.Length, z = 14.5f; while (z > 10 && f.Groups.Any(g => Room(g, z) > gw - 10)) z -= 0.5f;
            for (int i = 0; i < f.Groups.Length; i++)
            {
                bool on = i == f.Group, shut = i < f.Closed.Length && f.Closed[i]; var b = bar.Add(new Bx { X = i * gw, W = gw, H = 32, Round = i == 0 || i == f.Groups.Length - 1 ? 5 : 0, Fill = Blue, FillA = on ? 1 : 0, Live = "g" + i }); T(b, 0, 16 - z * 0.7f, gw, f.Groups[i], z, on ? White : shut ? Nought : Olr.Soft, false, 0).Live = "n" + i;
                if (i > 0) bar.Add(new Bx { X = i * gw, W = 1, H = 32, Fill = Rim }); bool can = !on && !shut; b.Add(new Bx { W = can ? gw : 0, H = can ? 32 : 0, Do = "grp:" + i, Lit = true, Live = "h" + i });
            }
            top += 34 + 14;
        }
        const float gap = 8; float low = foot - 12 - TookH, room = low - 12 - top; var l = f.Says; float at = top;
        if (l.Count == 0) { string none = Unsaid(f); if (none != "") T(page.Add(new Bx { Key = "says", X = x + In, Y = y + top, W = iw, H = 62 }), 0, 20, iw, none, 15, Soft); at += 62; }
        else
        {
            float z = 15.5f, least = 62; float Sum() => l.Sum(s => High(s, iw, z, least, true)) + gap * (l.Count - 1); while (Sum() > room && (least > 42 || z > 13)) { if (least > 42) least -= 2; else z -= 0.5f; } bool over = Sum() > room;
            var t = page.Add(new Bx { Key = "says", X = x + In, Y = y + top, W = iw, H = over ? room : Sum(), Scrolls = over, Sig = over ? "says" : null }); float put = 0, rw = over ? iw - 14 : iw;
            for (int i = 0; i < l.Count; i++) { float sh = High(l[i], rw, z, least, true); Saying(t, l[i], i.ToString(Inv), 0, put, rw, sh, z, past && l[i].Text == f.Said, past, f.Done || f.Turning, true, fresh: f.Fresh); put += sh + gap; }
            at += over ? room : Sum();
        }
        Taken(page, f, x + In, y + Math.Min(low, at + 14), iw);
    }

    // Why there is nothing to say
    internal static string Unsaid(DayFacts f) =>
        f.Done ? "All team talks given" : f.Alone && !f.Us.Eleven.Concat(f.Us.Bench).Any(m => m.Picked) ? "Select players in the lists on the right" : !f.Ready || !f.Settled || f.Turning ? "" : f.Group < 0 && f.Groups.Length > 0 ? "Select a group to talk to" : f.Groups.Length > 1 ? "No team talk left for this group" : "All team talks given";

    // How all of them took it, in one bar
    private static readonly string[] Unmoved = { "", "-" };
    private static uint Toned(string said, int tone) => tone > 0 ? said.StartsWith("Fired", StringComparison.OrdinalIgnoreCase) ? Olr.Good : Scale.Attributes.At(5) : tone == -2 ? Uneasy : tone < 0 ? Badly : Olr.EdgeStrong;
    private static void Taken(Bx page, DayFacts f, float x, float y, float w)
    {
        var men = f.Us.Eleven.Concat(f.Us.Bench).Where(m => !Unmoved.Contains(m.Took)).ToList(); if (men.Count == 0) return; var t = page.Add(new Bx { Key = "taken", X = x, Y = y, W = w, H = TookH }); Hr(t, 0, 0, w); Head(t, 8, w + 24, "Player reactions", DayRule.Sum(men)); foreach (var b in t.Kids.Skip(1)) b.X -= 12;
        // each bar as long as its share, and never shorter than its words
        const float gap = 3; float Least(string said, int n) => Room($"{n} {said}", 13) + 8; var l = Kinds(men, Least, w, gap, 6); var ws = Shares(l.Select(g => (float)g.N).ToList(), l.Select(g => Least(g.Said, g.N)).ToList(), w - gap * (l.Count - 1));
        float at = 0; for (int i = 0; i < l.Count; i++) { t.Add(new Bx { X = at, Y = 42, W = ws[i], H = 8, Fill = Toned(l[i].Said, l[i].Tone), Round = 2 }); float nw = Room(l[i].N.ToString(Inv), 13); T(t, at, 55, nw, l[i].N.ToString(Inv), 13, White); T(t, at + nw + 3, 55, ws[i] - nw - 3, l[i].Said, 13, Soft); at += ws[i] + gap; }
    }
    // How many took it which way, the best first, in FM's words. Where those don't fit beside one another the rarest of a kind are counted together, never with
    // another kind: first those who showed nothing (0.45.1: "14 Others" in green, thirteen of whom had shown nothing, stood outside its box)
    internal static List<(string Said, int N, int Tone)> Kinds(IReadOnlyList<DayMan> men, Func<string, int, float> least, float w, float gap, int most)
    {
        var kinds = men.GroupBy(m => m.Took).Select(g => (Said: g.Key, N: g.Count(), Tone: g.First().Doubts ? -2 : DayRule.Tone(g.Key, g.First().TookLevel, true))).GroupBy(g => g.Tone).OrderBy(k => k.Key > 0 ? 0 : k.Key == 0 ? 1 : k.Key == -2 ? 2 : 3)
            .Select(k => (Tone: k.Key, All: k.OrderBy(g => g.Said.StartsWith("Fired", StringComparison.OrdinalIgnoreCase) ? 0 : 1).ThenByDescending(g => g.N).ThenBy(g => g.Said.Length).ToList())).ToList();
        var kept = kinds.Select(k => k.All.Count).ToArray();
        List<(string Said, int N, int Tone)> Now() => kinds.SelectMany((k, i) => { var o = k.All.Take(kept[i]).ToList(); if (kept[i] < k.All.Count) o.Add((Rest(k.Tone, k.All, kept[i]), k.All.Skip(kept[i]).Sum(g => g.N), k.Tone)); return o; }).ToList();
        while (true)
        {
            var l = Now(); if (l.Count <= most && l.Sum(g => least(g.Said, g.N)) + gap * (l.Count - 1) <= w) return l;
            int Parts(int i) => kept[i] + (kept[i] < kinds[i].All.Count ? 1 : 0); int none = kinds.FindIndex(k => k.Tone == 0), at = none >= 0 && Parts(none) > 1 ? none : Enumerable.Range(0, kept.Length).OrderByDescending(Parts).First(); if (Parts(at) < 2) return l;
            kept[at] = at == none ? 0 : kept[at] == kinds[at].All.Count ? kept[at] - 2 : kept[at] - 1;
        }
    }
    private static string Rest(int tone, List<(string Said, int N, int Tone)> all, int kept)
    {
        if (tone == 0) return all.All(g => g.Said.StartsWith("No ", StringComparison.Ordinal) || g.Said.StartsWith("Nothing", StringComparison.Ordinal)) ? "No reaction" : "Neutral"; string s = tone > 0 ? "positive" : tone == -2 ? "mixed" : "negative"; return kept > 0 ? "Other " + s : char.ToUpperInvariant(s[0]) + s[1..];
    }
    // A width shared out by number, none getting less than it needs
    internal static float[] Shares(IReadOnlyList<float> n, IReadOnlyList<float> least, float w)
    {
        var o = new float[n.Count]; var free = Enumerable.Range(0, n.Count).ToList(); float left = w;
        while (free.Count > 0) { float all = free.Sum(i => n[i]); var tight = free.Where(i => left * n[i] / all < least[i]).ToList(); if (tight.Count == 0) { foreach (int i in free) o[i] = left * n[i] / all; break; } foreach (int i in tight) { o[i] = least[i]; free.Remove(i); } left -= tight.Sum(i => least[i]); }
        return o;
    }

    // ---- the interview ----------------------------------------------------------------------------------------------------------------------------------------------

    // The one who asks before the wall in your club's colour, his question in a bubble that points at him and your last answer in one that points at you; under it, in a frame each, what
    // can be said and what was said before: as the talks with players and agents have it since 0.50 (owner 28 Dec 2026, 23:45: "Interviews need better framing too."). The three keep
    // their places from the first question to the last
    private const float PastH = 104, TunnelH = 240;
    private static void Asked(Bx page, DayFacts f, float x, float y, float w, float h)
    {
        const float air = 8; string words = f.Question != "" ? f.Question : f.Done ? "No more questions" : "", last = f.Said != "" ? f.Said : f.Past.Count > 0 ? f.Past[^1].Said : "";
        Panel(page, "ground", x, y, w, HeadH + TunnelH + air, "Tunnel interview", f.Over ? Ended(f) : "Before the match");
        Wall(page, f, new Stage { Club = f.Us.H.Team, Ink = Inked(f.Us), You = f.You, H = TunnelH, Cut = 176, Mine = 118, At = 10, Said = w > 1200 ? 330 : words.Length > 200 ? 214 : 264, Talk = true, Flat = true, Under = f.Paper, Words = words, Yours = last, Before = f.Past.AsEnumerable().Reverse().SelectMany(p => new[] { ("You", p.Said), (Or(f.Asker.Name, "Question"), p.Asked) }).ToList() }, x + 1, y + 1 + HeadH, w - 2);
        float top = y + HeadH + TunnelH + air + Gap, low = y + h - PastH, ih = low - Gap - top;
        Panel(page, "say", x, top, w, ih, "Your answers"); Questioned(page, f, x + 1 + In, top + HeadH + 4, w - 2 - 2 * In, ih - HeadH - 10 - Left(f), true);
        Leaves(page, f, "Leave Interview", x, f.Says.Count > 0 ? top + ih - 12 - LeaveH : top + HeadH + Alone(ih - HeadH), w);
        // all of it on hover, where there is more than these two lines say
        Panel(page, "before", x, low, w, PastH, "Previous answers", f.Past.Count > 1 ? $"{f.Past.Count} questions" : null); float side = f.More.Count > 0 ? ActW(f) + 20 : 0, iw = w - 2 - 2 * In - side, room = iw * 0.97f;
        if (f.Past.Count > 0)
        {
            var (q, a) = f.Past[^1]; bool more = f.Past.Count > 1 || Wide(q, 14.5f) > room || Wide(a, 14.5f) > room; var t = page.Add(new Bx { Key = "past", X = x + 1 + In, Y = low + HeadH + 4, W = iw, H = PastH - HeadH - 8, TipTitle = more ? "Previous answers" : null, Tip = more ? f.Past.Select(p => (p.Asked, p.Said)).ToList() : null });
            T(t, 0, 7, iw, ReportPlan.Within(q, 14.5f, room, 1), 14.5f, Soft); T(t, 0, 29, iw, ReportPlan.Within(a, 14.5f, room, 1), 14.5f, White);
        }
        else if (f.Settled) T(page.Add(new Bx { Key = "past", X = x + 1 + In, Y = low + HeadH + 4, W = iw, H = PastH - HeadH - 8 }), 0, 7, iw, "No questions answered yet", 14, Soft);
        if (f.More.Count > 0) Action(page, f, x + w - 1 - In, y + h - 15 - ActH);
    }

    // The question, and under it what can be said, in FM's groups
    private static void Questioned(Bx page, DayFacts f, float x, float y, float w, float room, bool bare = false)
    {
        var groups = f.Says.Where(s => s.Head && s.In.Count > 0).Select(s => (Name: s.Text, s.In)).ToList(); int named = groups.Count; var plain = f.Says.Where(s => !s.Head).ToList(); if (plain.Count > 0) groups.Add(("", plain)); bool past = f.Said != "";
        float qz = 21; while (qz > 16 && ReportPlan.Lines(f.Question, qz, w * 0.98f) > 3) qz -= 0.5f; float qh = ReportPlan.High(ReportPlan.Lines(f.Question, qz, w * 0.98f), qz), top = bare ? 0 : f.Question == "" ? 8 : 2 + qh + 18; const float gap = 8, air = 10; float lw = named > 0 ? Math.Clamp(groups.Max(g => Room(g.Name, 14.5f)) + 13 + 12, 92, 150) : 0, aw = w - lw;
        float z = 15.5f, least = bare ? 50 : 62; float Sum() => groups.Sum(g => 2 * air + g.In.Sum(s => High(s, aw, z, least, false)) + gap * (g.In.Count - 1)); while (top + Sum() > room && (least > 42 || z > 13)) { if (least > 42) least -= 2; else z -= 0.5f; } bool over = top + Sum() > room;
        if (bare && groups.Count == 0) return;
        var t = page.Add(new Bx { Key = "asks", X = x, Y = y, W = w, H = over ? room : top + Sum() }); if (!bare) t.Add(new Bx { Y = 2, W = w, H = qh, Text = f.Question, Size = qz, Ink = White, Wrap = true, Mid = true }); if (groups.Count == 0) return; float from = top; var into = t; if (over) { into = t.Add(new Bx { Y = top, W = w, H = room - top, Scrolls = true, Sig = "asks" }); aw -= 14; from = 0; }
        for (int i = 0; i < groups.Count; i++)
        {
            var (name, l) = groups[i]; if (i > 0 || !bare) Hr(into, 0, from, w); from += air; uint c = f.Room ? PressTone(name) : named == 3 && i < 3 ? Tones[i] : Olr.Mute; if (name != "") { float mid = from + High(l[0], aw, z, least, false) / 2; into.Add(new Bx { Y = mid - 10, W = 4, H = 20, Fill = c, Round = 2 }); ReportPlan.Fit(into, 13, mid - 10.2f, lw - 17, name, 14.5f, Ink); }
            for (int j = 0; j < l.Count; j++) { float sh = High(l[j], aw, z, least, false); Saying(into, l[j], $"{i}-{j}", lw, from, aw, sh, z, past && l[j].Text == f.Said, past, f.Done || f.Turning, false, bare, f.Fresh); from += sh + (j < l.Count - 1 ? gap : air); }
        }
    }

    // ---- your people -------------------------------------------------------------------------------------------------------------------------------------------------

    // How somebody takes it: a face and FM's words on a light ground, or the words alone where it moved him neither way. They come on where they stand: a text of another
    // size would have the whole list made again (ClubView's Sign), so one line and two have a size each, and what doesn't fit on one goes on two (high: the room for them;
    // 0.45.1: "Appeared more confi...")
    private const float TwoZ = 10.5f;
    // lit: on a row in the highlight's colour, which can be red or green itself (Rose): white, the face says which
    private static void Mooded(Bx b, string id, float x, float mid, string said, int tone, bool right, float room, float z = 12.5f, float high = 0, bool lit = false)
    {
        said = Unmoved.Contains(said ?? "") ? "" : said; bool mark = said != "" && tone != 0, face = mark, two = false; float Pad() => face ? 30 : mark ? 16 : 0; string over = "", under = ""; float wide = Room(said, z), pz = TwoZ;
        if (wide + Pad() > room)
        {
            face = false; two = high > 0 && said.Contains(' ') && wide + Pad() > room;
            if (two) { (over, under) = Halves(said); float Two() => Math.Max(Wide(over, pz), Wide(under, pz)); face = mark; if (Two() + Pad() > room) face = false; while (pz > 8 && Two() + Pad() > room) pz -= 0.5f; wide = Two(); }
            else while (z > 10 && wide + Pad() > room) wide = Room(said, z -= 0.5f);
        }
        uint c = lit ? White : tone > 0 ? Good : tone == -1 ? Olr.BadText : tone < 0 ? Uneasy : Grey; float w = Math.Min(room, wide + Pad()), left = right ? x + room - w : x, h = two ? Math.Min(27, high - 1) : 20, step = Math.Min(12.4f, h / 2 - 0.6f), tx = right ? x : left + (face ? 23 : mark ? 8 : 0), tw = right ? room - (mark ? 8 : 0) : w - (face ? 23 : mark ? 8 : 0) + 2;
        b.Add(new Bx { X = left, Y = mid - h / 2, W = w, H = h, Round = 10, Fill = c, FillA = mark ? lit ? 0.2f : 0.14f : 0, Live = id + "g" });
        b.Add(new Bx { X = left + 7, Y = mid - 6.5f, W = face ? 13 : 0, H = 13, Live = id + "f", Sig = face ? $"{tone}" : "", Draw = !face ? _ => { } : p => Smile(p, tone, c) });
        void Line(string part, string s, float at, float size) => T(b, tx, at - size * 0.7f, tw, s, size, c, false, (sbyte)(right ? 1 : -1)).Live = id + part;
        Line("t", two ? "" : said, mid, z); if (high > 0) { Line("u", over, mid - step / 2, pz); Line("v", under, mid + step / 2, pz); }
    }
    private static void Smile(IPen p, int tone, uint c)
    {
        p.Ring(6.5f, 6.5f, 5.6f, c, 1, 1.3f); p.Disc(4.6f, 5.2f, 0.9f, c, 1); p.Disc(8.4f, 5.2f, 0.9f, c, 1);
        p.Path(tone > 0 ? new[] { 3.9f, 7.8f, 5.1f, 9.1f, 6.5f, 9.5f, 7.9f, 9.1f, 9.1f, 7.8f } : new[] { 3.9f, 9.6f, 5.1f, 8.4f, 6.5f, 8, 7.9f, 8.4f, 9.1f, 9.6f }, c, 1, 1.3f);
    }
    // Words on two lines, broken where the longer of them is the shortest
    internal static (string, string) Halves(string s)
    {
        var w = s.Split(' ', StringSplitOptions.RemoveEmptyEntries); return Enumerable.Range(1, Math.Max(1, w.Length - 1)).Select(i => (string.Join(' ', w.Take(i)), string.Join(' ', w.Skip(i)))).OrderBy(q => Math.Max(Wide(q.Item1, TwoZ), Wide(q.Item2, TwoZ))).First();
    }

    private static void People(Bx page, DayFacts f, bool talk, bool eleven, (float X, float Y, float W, float H) at)
    {
        var (x, y, w, h) = at; var men = f.Ready ? eleven ? f.Us.Eleven : f.Us.Bench : new(); string key = eleven ? "people" : "others", aside = !eleven ? men.Count > 0 ? $"{men.Count} players" : "" : f.Over ? "At full time" : f.Score != "" ? "On the pitch" : "Starting eleven"; float iw = w - 2, top = HeadH; Bx t; var everybody = f.Us.Eleven.Concat(f.Us.Bench).ToList();
        if (!eleven) t = Panel(page, key, x, y, w, h, f.Score != "" ? "Substitutes and players off" : "Substitutes", aside);
        else
        {
            t = Panel(page, key, x, y, w, h); t.Add(new Bx { X = 2, W = iw - 4, H = 3, Fill = ClubInk.Lift(f.Us.H.One ?? Olr.Mute, ClubInk.MarkRatio), Round = 1.5f }); if (f.Us.H.Team.Is) { t.Add(new Bx { X = 12, Y = 8, W = 22, H = 22, Badge = f.Us.H.Team }); var (name, z) = HomePlan.Name(f.Us.H.Team, iw - 44 - 150, 18); HomePlan.Big(t, 43, 19 - z * 0.7f, iw - 44 - 150, name, z); } T(t, iw - 152, 9.9f, 140, aside, 13, Grey, false, 1); top = 56;
        }
        if (men.Count == 0) { if (f.Ready && f.Settled) Nothing(t, w, h, "No line-up yet"); return; }
        // from the right: how he took it, how happy he is with his time on the pitch, his mark, his last five; the names have the rest
        bool took = talk || everybody.Any(m => !Unmoved.Contains(m.Took)), happy = everybody.Any(m => DayRule.Mood(m.Mood) != ""), form = everybody.Any(m => m.Last.Count > 0); const float pad = 10, spot = 52; float tick = f.Alone ? 24 : 0, hw = happy ? 104 : 0, right = iw - pad, tw = took ? TookW(everybody, right - (happy ? 8 + hw + 12 : 8) - 42 - (form ? 47 : 0) - 10 - (pad + tick + spot + 8 + 30 + 8)) : 0, xt = right - tw, xh = xt - (took ? 8 : 0) - hw, xm = xh - (happy ? 12 : 0) - 42, xf = xm - (form ? 10 + 37 : 0), xp = pad + tick, d = eleven ? 30 : 25, fx = xp + spot + 8, xn = fx + 30 + 8, nw = xf - 10 - xn;
        if (eleven) { T(t, xn, 35, nw, "Player", 12.5f, Grey); if (form) T(t, xf, 35, 44, "Form", 12.5f, Grey); T(t, xm - 6, 35, 54, "Rating", 12.5f, Grey, false, 0); if (happy) T(t, xh, 35, hw + 6, "Playing time", 12.5f, Grey); if (took) T(t, xt - 6, 35, tw + 6, talk ? "Reaction" : "Talk reaction", 12.5f, Grey, false, 1); }
        float room = h - 2 - top - 3, rh = Math.Min(eleven ? 44 : 38, room / Math.Max(eleven ? 11 : 1, men.Count)); var into = t; float from = top; if (rh < 21) { rh = 24; into = t.Add(new Bx { Y = top, W = iw, H = room, Scrolls = true, Sig = key }); from = 0; }
        for (int i = 0; i < men.Count; i++)
        {
            var m = men[i]; int tone = DayRule.Tone(m.Took, m.TookLevel, true); float mid = rh / 2, face = Math.Min(d, rh - 3); string id = i.ToString(Inv); bool pick = f.Alone && !m.Off && m.Row >= 0;
            var b = into.Add(new Bx { Y = from + i * rh, W = iw, H = rh, Live = "w" + id, Fill = m.Picked ? BlueRim : tone > 0 ? Good : tone == -1 ? Badly : tone < 0 ? Uneasy : White, FillA = m.Picked ? 0.2f : tone != 0 ? 0.055f : i % 2 == 0 ? 0.022f : 0, Do = pick ? "pick:" + m.Row : null, Lit = pick });
            if (f.Alone) b.Add(new Bx { X = pad, Y = mid - 8, W = 16, H = 16, Fill = m.Picked ? Blue : Olr.Tile, Edge = m.Picked ? BlueRim : pick ? Olr.Dim : Olr.Rule, Round = 4, Live = "x" + id, Sig = m.Picked ? "on" : "", Draw = m.Picked ? p => p.Path(new[] { 3f, 7.2f, 6f, 10.2f, 11f, 4f }, White, 1, 1.7f) : _ => { } });
            string plays = m.Plays != "" ? Plays(m.Plays) : m.Pos != 0 ? NowRule.Place(m.Pos) : ""; if (plays != "") { var s = b.Add(new Bx { X = xp, Y = mid - Math.Min(20, rh - 4) / 2, W = spot, H = Math.Min(20, rh - 4), Fill = eleven && m.Pos != 0 ? Tone(m.Pos) : Olr.Rule, Round = 4 }); float z = 12.5f; while (z > 9 && Room(plays, z) > spot - 4) z -= 0.5f; if (Room(plays, z) > spot - 1) plays = plays.Replace(" (", " ").Replace(")", ""); T(s, 0, s.H / 2 - z * 0.7f, spot, plays, z, eleven && m.Pos != 0 ? White : Olr.Second, false, 0); }
            HomePlan.Ringed(b, fx + (30 - face) / 2, mid - face / 2, face, m.P, Ring, 1); bool two = eleven && m.Weight > 0 && m.Standing != "" && rh >= 33; float up = two ? mid - 7.5f : mid, hurt = m.Hurt ? InjW + 5 : 0, wide = nw - FaceIcon - 5 - hurt; Icon(b, xn, up, m.P); string says = m.Shirt != "" ? m.Shirt : OfferFigures.Surname(m.P.Name); float need = Math.Min(wide, Room(says, Body)); Called(b, xn + FaceIcon + 5, up, need, says, Body, White);
            if (m.Hurt) { var j = Inj(); j.X = xn + FaceIcon + 5 + need + 4; j.Y = up - InjW / 2; j.TipTitle = "Injured"; j.Tip = m.Injury != "" ? new() { ("", m.Injury) } : new(); b.Add(j); } if (two) ReportPlan.Fit(b, xn, mid + 0.5f, nw, Stood(m.Standing), 12, Grey);
            if (form) Lately(b, xf, mid, m.Last); if (m.Rating > 0) Rating(b, xm + 42, mid, m.Rating, null); else T(b, xm, mid - 9.5f, 42, "-", 13, Nought, false, 0);
            if (happy && DayRule.Mood(m.Mood) is { Length: > 0 } feels) { b.Add(new Bx { X = xh, Y = mid - 3.5f, W = 7, H = 7, Fill = DayRule.MoodInk(m.Mood), Round = 4 }); ReportPlan.Fit(b, xh + 14, mid - 9.3f, hw - 14, feels, 13, Ink); } if (took) Mooded(b, "m" + id, xt, mid, m.Took, tone, true, tw, 12, rh);
        }
    }
    // How wide the words for how they took it may be: what the longest name leaves, whatever the words are, so that nothing moves when they come. Both lists have one width
    private static float TookW(List<DayMan> men, float room)
    {
        const float least = 124, most = 200; float name = men.Count == 0 ? room : men.Max(m => Math.Max(FaceIcon + 5 + Room(m.Shirt != "" ? m.Shirt : OfferFigures.Surname(m.P.Name), Body) + (m.Hurt ? InjW + 5 : 0), m.Weight > 0 && m.Standing != "" ? Room(Stood(m.Standing), 12) : 0)); return Math.Clamp(room - name, least, most);
    }
    // Your people as the match left them, where they weren't spoken to just before
    internal static void Played(DayFacts f, BreakFacts k)
    {
        static DayMan Of(NowMan m) => new() { P = m.P, Shirt = m.Shirt, No = m.No, Pos = m.Off > 0 ? 0 : m.Pos, Plays = m.Plays, Rating = m.Rating, Live = true, Hurt = m.Hurt };
        var side = k.Now.Of(k.Now.OursHome); f.Us.Eleven.AddRange(side.Men.Select(Of)); f.Us.Bench.AddRange(side.Rest.Select(Of));
    }
    // "Highly Influential Player" as FM has it: "Highly influential"
    private static string Stood(string s) { s = s.Replace(" Player", ""); return s.Length < 2 ? s : s[0] + s[1..].ToLowerInvariant(); }
    // of all he can play the first, as short as it is written on the pitch: "D/WB (R), M (C)" is "D/WB (R)"
    private static string Plays(string s) => s.Split(',')[0].Trim();
    // His last five marks, the latest at the right
    private static void Lately(Bx b, float x, float mid, List<double> last)
    {
        if (last.Count == 0) return; var v = last.Skip(Math.Max(0, last.Count - 5)).ToArray(); b.Add(new Bx { X = x, Y = mid - 8, W = 37, H = 16, Sig = string.Join(",", v.Select(r => r.ToString("0.0", Inv))), Draw = p => { for (int i = 0; i < v.Length; i++) { bool on = v[i] > 0; float h = on ? Math.Clamp((float)(v[i] - 5.7) / 2.4f * 16, 4, 16) : 2; p.Rect(i * 7.4f, 16 - h, 5.4f, h, on ? MarkInk(v[i]) : Nought, 1); } } });
        b.Add(new Bx { X = x, W = 38, H = b.H, TipTitle = "Last five matches", Tip = v.Select((r, i) => (i == v.Length - 1 ? "Last" : $"{v.Length - i} matches ago", r > 0 ? r.ToString("0.0", Inv) : "Didn't play")).Reverse().ToList() });
    }

    // ---- the facts, from a break on: the match as the report had it ----------------------------------------------------------------------------------------------------

    // (after it they are asked about what comes next, too: the table as it is now, and who can't play then, have the place of the two maps of shots)
    private static void Behind(Bx page, DayFacts f, bool talk, Trio t, float h)
    {
        var r = f.Report; var s = r.Stage; var n = s.Now; int to = NowRule.Length(Math.Max(n.Minute, 48), n.Extra, n.Momentum.Count); bool race = Raced(r);
        void Put(string key, int col, int row, int cols, int rows, Action<float, float, float, float> draw) { var (x, y, a, b) = Cell(t, t.Fx, h, col, row, cols, rows); draw(x, y, a, b); page.Kids[^1].Key = key; }
        Put("mom", 0, 0, 2, race ? 1 : 2, (x, y, a, b) => Momentum(page, s, x, y, a, b, to, r.Over ? "Full time" : null, Mostly(n, a - 2 - 12 - 90 - 26))); Put("stats", 0, race ? 1 : 2, 2, 1, (x, y, a, b) => Stats(page, s, x, y, a, b)); if (race) Put("race", 0, 2, 2, 1, (x, y, a, b) => Added(page, r, x, y, a, b, to));
        Put("events", 0, 3, 1, 1, (x, y, a, b) => Happened(page, r, x, y, a, b)); Put("stand", 1, 3, 1, 1, (x, y, a, b) => Best(page, s, x, y, a, b, true, null, r.Over));
        bool table = !talk && n.Table.Count > 0, next = !talk && Ahead(r); if (table) Put("table", 0, 4, 1, 1, (x, y, a, b) => Table(page, s, x, y, a, b, "Live table")); if (next) Put("next", 1, 4, 1, 1, (x, y, a, b) => Ahead(page, r, x, y, a, b));
        foreach (bool home in new[] { true, false }) if (!(home ? table : next)) Put(home ? "hshots" : "ashots", home ? 0 : 1, 4, 1, 1, (x, y, a, b) => { string key = home ? "hshots" : "ashots", name = n.Of(home).Short; Shots(page, s, key, home, x, y, a, b, HomePlan.Slim(("Shots, " + name).ToUpperInvariant(), 14.5f) < a - 26 - 90 ? "Shots, " + name : "Shots"); });
    }

    // ---- the facts before a match: the table, against each other, lately, the other side -----------------------------------------------------------------------------------

    private static void Ahead(Bx page, DayFacts f, Trio t, float h)
    {
        // neither a table nor a match against them before: how they line up has that room
        bool league = f.Table.Count > 0 || !(f.Ready && f.Settled); var them = f.Them; bool big = !league && f.Meetings.Count == 0 && them.Eleven.Any(m => m.Pos != 0); string theirs = them.H.Team.Brief != "" ? them.H.Team.Brief : them.H.Team.Name;
        if (league)
        {
            var (x, y, a, b) = Cell(t, t.Fx, h, 0, 0, 1, 3); if (!f.Ready) Panel(page, "table", x, y, a, b, "League table", f.League.Name);
            else
            {
                var s = new StageFacts { League = f.League }; s.Now.Home.Team = f.Home.H.Team; s.Now.Away.Team = f.Away.H.Team; static double N(string v) => double.TryParse((v ?? "").Replace('\u2212', '-'), System.Globalization.NumberStyles.Any, Inv, out double n) ? n : double.NaN;
                s.Now.Table.AddRange(f.Table.Select(q => new NowRow { Team = q.Team, Place = q.Pos, Zone = q.Zone, Ours = q.Ours, Played = N(q.Played), Won = N(q.Won), Drawn = N(q.Drawn), Lost = N(q.Lost), Diff = N(q.Diff), Points = N(q.Points) })); Table(page, s, x, y, a, b, "League table");
            }
        }
        if (!big)
        {
            var (x, y, a, b) = Cell(t, t.Fx, h, league ? 1 : 0, 0, league ? 1 : 2, 3); string title = theirs != "" && HomePlan.Slim(("Against " + theirs).ToUpperInvariant(), 17) < a - 26 - 80 ? "Against " + theirs : "Last meetings"; float room = a - 26 - HomePlan.Slim(title.ToUpperInvariant(), 17) - 20; var p = Panel(page, "met", x, y, a, b, title, f.Ready ? Went(f.Meetings.Take(Shown(b - 2 - HeadH - 4)).ToList(), room) : "");
            if (f.Ready) { if (f.Meetings.Count == 0) { if (f.Settled) Nothing(p, a, b, "No previous meetings"); } else Games(p, f.Meetings, HeadH, a - 2, b - 2 - HeadH - 4, 37, true); }
        }
        foreach (bool ours in new[] { true, false })
        {
            // who of yours can't play: nowhere else on the page. They take the room of a match, and the run over the list is of the matches in it (0.45.1: "Won all 5" over four)
            var (x, y, a, b) = Cell(t, t.Fx, h, ours ? 0 : 1, 3, 1, 1); var gone = ours ? f.Us.H.Out.Where(o => o.State is 1 or 0).Select(o => HomePlan.Family(o.Name)).ToList() : new(); float foot = gone.Count > 0 ? 29 : 0, top = HeadH, ih = b - 2 - HeadH - 4 - foot; var l = (ours ? f.Last : f.Theirs).Take(Math.Min(5, Shown(ih))).ToList();
            string title = ours ? "Your last matches" : "Their last matches"; var p = Panel(page, ours ? "last" : "theirs", x, y, a, b, title, f.Ready ? Went(l, a - 26 - HomePlan.Slim(title.ToUpperInvariant(), 17) - 20) : ""); if (!f.Ready) continue;
            if (l.Count == 0) { if (f.Settled) T(p, 12, HeadH + ih / 2 - 10, a - 26, "No matches yet", Body, Grey, false, 0); } else Games(p, l, top, a - 2, ih, 37);
            if (gone.Count > 0) { float ry = b - 2 - 4 - foot; Hr(p, 12, ry, a - 26); T(p, 12, ry + foot / 2 - 9.5f, 60, "Missing", Body, Soft); T(p, 74, ry + foot / 2 - 9.5f, a - 2 - 86, DayRule.Names(gone, s => Room(s, Body) < a - 88), Body, White, false, 1); }
        }
        {
            var (x, y, a, b) = Cell(t, t.Fx, h, 0, big ? 0 : 4, big ? 2 : 1, big ? 3 : 1); if (!f.Ready || them.Eleven.All(m => m.Pos == 0)) { var p = Graph(page, "shape", x, y, a, b, "Opposition formation", them.Shape); if (f.Ready && f.Settled) Nothing(p, a, b, "No line-up yet"); }
            else
            {
                var s = new StageFacts(); bool home = !f.OursHome; var side = s.Now.Of(home); side.Team = them.H.Team; side.One = them.Back ?? them.H.One ?? side.One; side.Two = them.Fore ?? them.H.Two ?? side.Two; side.Men.AddRange(them.Eleven.Where(m => m.Pos != 0).Select(m => new NowMan { P = m.P, Shirt = m.Shirt, No = m.No, Pos = m.Pos, Home = home, Rating = m.Rating })); Shape(page, s, "shape", home, x, y, a, b, "Opposition formation");
            }
        }
        {
            var (x, y, a, b) = Cell(t, t.Fx, h, big ? 0 : 1, 4, big ? 2 : 1, 1); var p = Panel(page, "them", x, y, a, b, "Opposition", f.Ready ? them.H.Place : ""); if (!f.Ready) return; var men = them.Eleven.Concat(them.Bench).ToList(); string Of(int state) => DayRule.Names(them.H.Out.Where(o => o.State == state).Select(o => HomePlan.Family(o.Name)).ToList(), s => Room(s, Body) < a - 2 - 24 - 80);
            var l = new List<(string What, string Said, bool Man)> { ("Manager", them.Boss, false), ("Captain", them.Captain, true), ("Top scorer", them.Scorer, true), ("Best rated", them.Best, true), ("Missing", Of(1), false), ("Doubtful", Of(2), false) }.Where(q => q.Said != "").ToList(); if (l.Count == 0) { if (f.Settled) Nothing(p, a, b, "No data on this team"); return; } float rh = Math.Min(38, (b - 2 - HeadH - 4) / l.Count);
            for (int i = 0; i < l.Count; i++)
            {
                var (what, said, man) = l[i]; var r = p.Add(new Bx { Y = HeadH + i * rh, W = a - 2, H = rh }); Hr(r, 12, 0, a - 26); float mid = rh / 2, right = a - 2 - 12, lw = Room(what, Body); T(r, 12, mid - 9.5f, lw, what, Body, Soft); int cut = said.LastIndexOf(", ", StringComparison.Ordinal); string name = man && cut > 0 ? said[..cut] : said, more = man && cut > 0 ? said[cut..] : "";
                var who = man ? men.FirstOrDefault(m => m.P.Name == name) : null; float lead = who != null ? 24 + 8 + (who.P.Ref != null ? FaceIcon + 5 : 0) : 0, room = right - 12 - lw - 10 - lead; string says = man ? (who is { Shirt: not "" } ? who.Shirt : OfferFigures.Surname(name)) + more : name; float z = Body; while (z > 10 && Room(says, z) > room) z -= 0.5f; float nw = Math.Min(room, Room(says, z)); T(r, right - nw, mid - z * 0.7f, nw, says, z, White, false, 1);
                if (who == null) continue; float ix = right - nw; if (who.P.Ref != null) { ix -= FaceIcon + 5; Icon(r, ix, mid, who.P); } float fd = Math.Min(24, rh - 4); HomePlan.Ringed(r, ix - 8 - fd, mid - fd / 2, fd, who.P, Ring, 1);
            }
        }
    }
    // How a row of matches went, the newest first: "Won the last 6", "Won 3 of 5"
    internal static string Went(IReadOnlyList<Game> l, float room = 999)
    {
        var known = l.Where(g => g.Result != 2).ToList(); if (known.Count == 0) return ""; var (n, r) = DayRule.Run(known); int won = known.Count(g => g.Result > 0), lost = known.Count(g => g.Result < 0); string did = r > 0 ? "Won" : r < 0 ? "Lost" : "Drew"; var says = new List<string>();
        if (n >= 3 && n == known.Count && n <= 5) says.Add($"{did} all {n}"); if (n >= 3 || n == 2 && known.Count == 2) says.Add($"{did} the last {n}"); if (lost == 0 && known.Count >= 3) says.Add($"Unbeaten in {known.Count}"); says.Add($"Won {won} of {known.Count}"); says.Add(""); return says.First(s => Wide(s, 13) <= room || s == "");
    }
}
