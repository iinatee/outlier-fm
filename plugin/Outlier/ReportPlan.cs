using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using static Outlier.Sheet;

namespace Outlier;

// For the build after 0.11 (Nathan 23 Dec 03:22, on 0.11: "Opposition report could be cleaner"; 03:44 he chose "Build it as drawn":
// Fm Skin/screens/opposition/v5-report-cleaner.png): a team report's Overview as one page in the club overview's style. What it says
// (ReportFacts) and what goes where (ReportPlan); OppReport asks FM and shows it. No Unity or FM types here (tests: ReportPlanTests.cs;
// pictures: tools/club-preview).
//
// The page takes whatever height it is given: the pitch and the fixtures use what there is.

// One of the eleven they are expected to start with
internal sealed class Likely
{
    public Named P = new();
    public string Shown = "";                  // the name on his shirt
    public int Pos;
    public bool Key, Hurt;
    public string[] Said = Array.Empty<string>();   // the line under his name, from the fullest wording to the shortest
    public List<(string, string)> Tip = new();
}

// Somebody missing or doubtful. State: 1 out, 2 doubtful, 0 FM's own words in Name
internal sealed class Absent
{
    public string Name = "", Why = "", More = ""; public int State;
    // How it is with them and what is wrong, whole: "Doubtful, moderate calf muscle strain". Nothing is to be put before it (0.46.2: "Doubtful, doubt, ...")
    public string Said => Why == "" ? State == 2 ? "Doubtful" : "Out" : char.ToUpperInvariant(Why[0]) + Why.Substring(1);
}

// A figure of theirs beside the average. Low, High: the ends of its scale; Less: less of it is better. League: mean and ends are those of the league's clubs, with the
// team's place among them (ClubScale); otherwise FM's own
internal sealed class Spoke { public string Label = "", Whole = ""; public double Value = double.NaN, Mean = double.NaN, Median = double.NaN, Low = double.NaN, High = double.NaN; public float At = float.NaN; public bool Less, League; public int Rank, Of; }      // Median: only where the league's clubs are known; FM gives a mean alone. At: the value on their scale (ClubScaleRule.Score), where the median is the half

internal sealed class ReportFacts
{
    public Named Team = new(), Us = new();
    public bool Settled;                       // FM has answered what it will: only then is anything said to be missing
    public bool Next;                          // they are our next opponent
    public string Days = "";                   // "In 3 days"
    public readonly List<Game> Games = new();  // theirs, by day
    public Game Meeting;                       // the last between us
    public string Threat = "";
    public readonly List<Absent> Absent = new();
    public Kit Home, Away;
    public Named Boss = new();
    public string Nation = "", Won = "", Managed = "", Mentality = "", Pressing = "", Marking = "";
    public DealRule.Stars Fame;
    public string Shape = "";
    public readonly List<Likely> Men = new();
    public List<OppPlan.Shape> With = new(), Without = new();
    public readonly List<Spoke> Wheel = new();
    public string Summary = "", League = "";
    public readonly List<Story> Stories = new();
    public bool AllNews;                       // FM's link to the rest of the news is there

    // the match the page is about: theirs with us that is still to come, else their next
    public Game Match => Games.FirstOrDefault(g => !g.Over && IsUs(g.Opp)) ?? Games.FirstOrDefault(g => !g.Over);
    public bool IsUs(Named o) => Us.Is && o.Is && o.Name == Us.Name;
}

internal static class ReportPlan
{
    internal const float MinW = 1900, MinH = 620, Gap = 12, SideX = 17, Top = 12, Foot = 14;
    internal static bool Fits(float w, float h) => w >= MinW && h >= MinH;
    private const uint LineInk = Olr.Second, KeyInk = Olr.Gold, Ours = Olr.Rule, Amber = Olr.Amber;

    internal static Bx Build(ReportFacts f, float w, float h)
    {
        var page = new Bx { W = w, H = h };
        float room = w - 2 * SideX - 2 * Gap, w1 = Round(room * 0.282f), w3 = Round(room * 0.3565f), w2 = room - w1 - w3, x2 = SideX + w1 + Gap, x3 = x2 + w2 + Gap;
        float all = h - Top - Foot, top = Round(Math.Clamp(378 + (all - 707) * 0.35f, 352, 440)), low = all - top - Gap, y2 = Top + top + Gap;
        Match(page, f, SideX, Top, w1, top);
        Fixtures(page, f, SideX, y2, w1, low);
        LineUp(page, f, x2, Top, w2, all);
        Play(page, f, x3, Top, w3, top);
        float wp = Round(w3 * 0.68f);
        Performance(page, f, x3, y2, wp, low);
        News(page, f, x3 + wp + Gap, y2, w3 - wp - Gap, low);
        return page;
    }
    private static float Round(float v) => (float)Math.Round(v);

    // Words at the right of a tile's bar
    private static void Beside(Bx t, float w, string title, string s, uint ink = Soft, bool bold = false, float size = 12.5f)
    {
        float from = 16 + Wide(title, 16, true) + 20;
        T(t, from, (HeadH - size * 1.4f) / 2 - 0.5f, w - 2 - 16 - from, Small(s, w - 18 - from, ref size, bold), size, ink, bold, 1);
    }

    // A text at the largest size, down to three less, at which it fits: whole, or cut only past that (with a tooltip where it matters)
    internal static string Small(string s, float w, ref float size, bool bold = false)
    {
        float least = size - 3;
        while (Wide(s, size, bold) > w && size > least) size -= 0.5f;
        return s;
    }
    internal static Bx Fit(Bx p, float x, float y, float w, string s, float size, uint ink = Txt, bool bold = false, sbyte align = -1, Named link = null)
    {
        float z = size;
        Small(s, w, ref z, bold);
        // on the same line as the others in its row, whatever its size
        return T(p, x, y + (size - z) * 0.7f, w, s, z, ink, bold, align, link);
    }

    // Sheet.Wide is an upper bound, 4 to 13 in a hundred over FM's own widths (measured on ten texts with its font); a line's end is reckoned
    // with the least of it, or many a text would be given a line it doesn't use
    private const float Real = 1 / 1.04f;
    // A text in so many lines at the most, words left off its end with dots where it is longer (the tooltip has it whole)
    internal static string Within(string s, float size, float w, int lines, bool bold = false)
    {
        if (Lines(s, size, w, bold) <= lines) return s;
        var words = s.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
        while (words.Count > 1) { words.RemoveAt(words.Count - 1); string t = string.Join(" ", words).TrimEnd(',', '.', ':', ';') + "\u2026"; if (Lines(t, size, w, bold) <= lines) return t; }
        return words.Count > 0 ? words[0] : "";
    }

    // How many lines a text takes in a width, broken between words
    internal static int Lines(string s, float size, float w, bool bold = false)
    {
        int n = 1; float at = 0, gap = size * 0.4f;
        foreach (string word in (s ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            float ww = Wide(word, size, bold) * Real;
            if (at > 0 && at + gap + ww > w) { n++; at = 0; }
            at += (at > 0 ? gap : 0) + ww;
        }
        return n;
    }
    // FM's lines of text are half as high again as its letters
    internal static float High(int lines, float size) => (float)Math.Ceiling(lines * size * 1.5f + 1);

    private static void Dot(Bx p, float x, float mid, uint c, float d = 9) => p.Add(new Bx { X = x, Y = mid - d / 2, W = d, H = d, Fill = c, Round = d / 2 });

    // FM's sign for an injury: a white cross on a disc
    internal static void Cross(Bx p, float x, float y, float s, uint c)
    {
        var b = p.Add(new Bx { X = x, Y = y, W = s, H = s, Sig = $"x{c}" });
        b.Draw = q => { q.Disc(s / 2, s / 2, s / 2, c, 1); q.Rect(s / 2 - s * 0.07f, s * 0.24f, s * 0.14f, s * 0.52f, White, 1); q.Rect(s * 0.24f, s / 2 - s * 0.07f, s * 0.52f, s * 0.14f, White, 1); };
    }

    private static uint Of(int result) => result == 1 ? Win : result == -1 ? Loss : Draw;

    // ---- the next match --------------------------------------------------------------------------------------------------------------

    private static readonly string[] Months = { "", "January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December" };

    // "Sunday 9 October, 16:45"
    internal static string When(Game g)
    {
        var (y, m, d) = TransferPlan.DateOf(g?.Day);
        if (y == 0) return g?.Day ?? "";
        return $"{new DateTime(y, m, d).DayOfWeek} {d} {Months[m]}{(g.Time == "" ? "" : ", " + g.Time)}";
    }
    // "Sun 9/10"
    internal static string ShortWhen(string day)
    {
        var (y, m, d) = TransferPlan.DateOf(day);
        return y == 0 ? day ?? "" : $"{new DateTime(y, m, d).DayOfWeek.ToString().Substring(0, 3)} {d}/{m}";
    }
    // The last meeting in words, so it is plain who won it
    internal static string Ended(Game g) => g.Result switch
    {
        1 => $"They won {g.Score}", 0 => $"Drew {g.Score}", -1 => $"You won {Turned(g.Score)}", _ => g.Score,
    };
    private static string Turned(string s) { var p = (s ?? "").Split(" - "); return p.Length == 2 ? $"{p[1]} - {p[0]}" : s; }

    private static void Match(Bx page, ReportFacts f, float x, float y, float w, float h)
    {
        var t = TileAt(page, "match", x, y, w, h, "Next match");
        float iw = w - 2, give = (h - 352) / 4;
        var m = f.Match;
        if (f.Days != "") Beside(t, w, "Next match", f.Days);
        const float lx = 146;
        float lw = iw - lx - 14, ty = HeadH + 10 + give * 0.6f;
        if (m == null) T(t, 16, ty + 40, iw - 32, f.Settled ? "No fixture scheduled" : "", 14, Soft, false, 0);
        else
        {
            var kit = m.Home || m.Neutral && f.Away == null ? f.Home ?? f.Away : f.Away ?? f.Home;
            if (kit != null) t.Add(new Bx { X = 18, Y = ty, W = 108, H = 108, Shirt = kit });
            Fit(t, lx, ty, lw, When(m), 18, White, true);
            string where = string.Join("  \u00b7  ", new[] { m.Ground, m.Comp.Name }.Where(s => s != ""));
            // both where they fit; else the ground, or the competition where only that does
            if (Wide(where, 11) > lw) where = m.Ground != "" && Wide(m.Ground, 11) <= lw ? m.Ground : m.Comp.Name;
            Fit(t, lx, ty + 28, lw, where, 13, Soft);
            t.Add(new Bx { X = lx, Y = ty, W = lw, H = 48, TipTitle = When(m), Tip = new[] { ("Ground", m.Ground), ("Competition", m.Comp.Name) }.Where(q => q.Item2 != "").ToList() });
            if (!f.IsUs(m.Opp) && m.Opp.Is) Fit(t, lx, ty + 52, lw, (m.Home ? "At home to " : m.Neutral ? "Against " : "Away to ") + m.Opp.Name, 13.5f);
            else if (f.Meeting is { Score: not "" } p)
            {
                float a = Wide("Last meeting", 13) + 10; string day = ClubRead.Day(p.Day); float b = Wide(day, 13) + 12;
                T(t, lx, ty + 52, a, "Last meeting", 13, Soft);
                T(t, lx + a, ty + 52, b, day, 13);
                Dot(t, lx + a + b, ty + 61.5f, Of(p.Result));
                Fit(t, lx + a + b + 17, ty + 51, lw - a - b - 17, Ended(p), 14, White, true);
            }
            else if (f.Settled && f.Us.Is) T(t, lx, ty + 52, lw, "You have not met before", 13, Soft);
            if (f.Threat != "")
            {
                // on one line where it fits, else on two
                float z = 13;
                if (Wide(f.Threat, 12) <= lw) { while (Wide(f.Threat, z) > lw) z -= 0.5f; T(t, lx, ty + 78, lw, f.Threat, z); }
                else t.Add(new Bx { X = lx, Y = ty + 74, W = lw, H = High(2, 12), Text = Within(f.Threat, 12, lw, 2), Size = 12, Wrap = true, TipTitle = "FM's view", Tip = Lines(f.Threat, 12, lw) > 2 ? new() { ("", f.Threat) } : null });
            }
        }
        float fy = ty + 116 + give;
        T(t, 16, fy, 200, "Last five", 12, Mute, true);
        var last = f.Games.Where(g => g.Over).TakeLast(5).ToList();
        const float gap = 10, ch = 88; float cw = (iw - 32 - 4 * gap) / 5;
        if (last.Count == 0) T(t, 16, fy + 50, iw - 32, f.Settled ? "No match played yet" : "", 14, Soft, false, 0);
        for (int i = 0; i < last.Count; i++)
        {
            var g = last[i]; uint c = Of(g.Result);
            var b = t.Add(new Bx { X = 16 + i * (cw + gap), Y = fy + 21, W = cw, H = ch, Fill = Mix(Tile, c, 0.15), Round = 6, TipTitle = g.Opp.Name, Tip = About(g) });
            b.Add(new Bx { W = cw, H = 3, Fill = c });
            b.Add(new Bx { X = (cw - 27) / 2, Y = 9, W = 27, H = 27, Badge = g.Opp });
            T(b, 0, 38, cw, Or(g.Score), 14.5f, White, true, 0);
            b.Add(new Bx { X = cw / 2 - 19, Y = 62, W = 15, H = 19, Text = g.Place, Size = 12, Ink = Soft, Align = 1 });
            b.Add(new Bx { X = cw / 2 + 2, Y = 63.5f, W = 16, H = 16, Badge = g.Comp });
        }
        News(t, f, fy + 21 + ch + 9 + give, iw);
    }

    private static List<(string, string)> About(Game g) => new()
    {
        ("Score", Or(g.Score)), ("Played", (g.Neutral ? "Neutral ground" : g.Home ? "Home" : "Away") + (g.Day == "" ? "" : ", " + g.Day)), ("Competition", Or(g.Comp.Name)),
    };

    // "Nahuel L\u00f3pez out (foot stress fracture)", "Elmo van de Beld doubtful (partially torn groin)"; "7 Players Suspended" with their names in the hint
    private static readonly Regex Who = new(@"^(?<who>\S.*?)\s+(?:is\s+)?(?<how>out|doubtful|a doubt|injured|suspended|unavailable|ill)\s*(?:\((?<why>[^()]*)\))?\.?$", RegexOptions.IgnoreCase);
    // FM's line where it has none, "No team news": it stood on Home behind a red cross as if it were a player (0.46.1)
    private static readonly Regex Nothing = new(@"^no\s+(?:team\s+)?news\b[^()]*$", RegexOptions.IgnoreCase);
    // The injured whom the team news leaves out: FM's news for a match is silent about one who may be back for it, and the Continue panel lists them.
    // The news may have a shorter name than the list, or several players on one line with their names in its hint ("3 Players Injured")
    internal static void Add(List<Absent> news, IEnumerable<Absent> hurt)
    {
        foreach (var h in hurt) if (h.Name != "" && !news.Any(n => n.Name == h.Name || h.Name.EndsWith(" " + n.Name, StringComparison.Ordinal) || n.Name.EndsWith(" " + h.Name, StringComparison.Ordinal) || n.State == 0 && n.More.Contains(h.Name, StringComparison.Ordinal))) news.Add(h);
    }
    internal static Absent Read(string text, string hint)
    {
        text = (text ?? "").Trim(); hint = (hint ?? "").Trim();
        if (text == "" || Nothing.IsMatch(text)) return null;
        var m = Who.Match(text);
        // a number of players is not a name
        if (!m.Success || char.IsDigit(text[0])) return new Absent { Name = text, More = hint == text ? "" : hint };
        string how = m.Groups["how"].Value.ToLowerInvariant(), why = m.Groups["why"].Value.Trim();
        bool doubt = how.Contains("doubt");
        string state = doubt ? "Doubtful" : how is "suspended" ? "Suspended" : how is "ill" ? "Ill" : "Out";
        return new Absent { Name = m.Groups["who"].Value, State = doubt ? 2 : 1, Why = why == "" ? state : $"{state}, {why}", More = hint == text ? "" : hint };
    }

    private static void News(Bx t, ReportFacts f, float y, float iw)
    {
        T(t, 16, y, 200, "Team news", 12, Mute, true);
        float cw = (iw - 32 - 12) / 2, ry = y + 20;
        if (f.Absent.Count == 0) { T(t, 16, ry + 3, iw - 32, f.Settled ? "Nobody out or doubtful" : "", 13, Soft); return; }
        bool two = f.Absent.Count > 2;       // four on two lines, what is wrong in the tooltip; else what is wrong under the name
        for (int i = 0; i < Math.Min(4, f.Absent.Count); i++)
        {
            var a = f.Absent[i];
            bool rest = i == 3 && f.Absent.Count > 4;
            float cx = 16 + i % 2 * (cw + 12), cy = ry + i / 2 * 19;
            var b = t.Add(new Bx { X = cx, Y = cy, W = cw, H = two ? 19 : 38 });
            if (rest)
            {
                b.Tip = f.Absent.Skip(3).Select(q => (q.Name, q.State == 0 ? q.More : q.Why)).ToList(); b.TipTitle = "Also";
                T(b, 21, 0, cw - 21, $"and {f.Absent.Count - 3} more", 13, Soft);
                continue;
            }
            if (a.State > 0) Cross(b, 0, 2, 14, a.State == 1 ? Loss : Amber); else Dot(b, 3, 9, Steel, 8);
            string brief = a.State == 0 ? "" : a.Why.Split(',')[0];
            if (two)
            {
                string tail = brief == "" ? "" : ", " + brief.ToLowerInvariant();
                string who = a.State == 0 ? a.Name : Fitted(a.Name, cw - 21 - Wide(tail, 13), 13);
                Fit(b, 21, 0, cw - 21, who + tail, 13);
            }
            else
            {
                Fit(b, 21, 0, cw - 21, Fitted(a.Name, cw - 21, 11, true), 13, Txt, true);
                Fit(b, 21, 18, cw - 21, a.State == 0 ? a.More : a.Why, 12, Soft);
            }
            b.TipTitle = a.Name; b.Tip = new() { ("", a.State == 0 ? a.More == "" ? a.Name : a.More : a.Why) };
        }
    }

    // ---- their matches ------------------------------------------------------------------------------------------------------------------

    // About three played, then those to come, as many as there are rows for; where one side has few the other takes its room
    internal static List<Game> Listed(IReadOnlyList<Game> all, int rows)
    {
        int past = all.Count(g => g.Over), next = all.Count - past, before = Math.Min(past, Math.Max(3, rows - next));
        return all.Skip(past - before).Take(rows).ToList();
    }

    private static void Fixtures(Bx page, ReportFacts f, float x, float y, float w, float h)
    {
        var t = TileAt(page, "fixtures", x, y, w, h, "Fixtures");
        float iw = w - 2, room = h - 2 - HeadH - 12;
        var all = f.Games.Where(g => g.Opp.Is).OrderBy(g => g.Over ? 0 : 1).ToList();
        if (all.Count == 0) { T(t, 16, HeadH + room / 2 - 10, iw - 32, f.Settled ? "No matches known" : "", 14, Soft, false, 0); return; }
        var rows = Listed(all, Math.Max(1, (int)(room / 27.5f)));
        float row = Math.Min(33, room / rows.Count);
        for (int i = 0; i < rows.Count; i++)
        {
            var g = rows[i]; bool us = !g.Over && f.IsUs(g.Opp);
            var b = t.Add(new Bx { X = 8, Y = HeadH + 6 + i * row, W = iw - 16, H = row - 1, TipTitle = g.Opp.Name, Round = 4 });
            if (us) b.Fill = Ours;
            float mid = (row - 1) / 2;
            b.Tip = g.Over ? About(g) : new() { ("Kick-off", When(g)), ("Played", g.Neutral ? "Neutral ground" : g.Home ? "Home" : "Away"), ("Competition", Or(g.Comp.Name)) };
            T(b, 9, mid - 9, 80, ShortWhen(g.Day), 12.5f, Soft);
            b.Add(new Bx { X = 94, Y = mid - 10, W = 20, H = 20, Badge = g.Opp });
            float nw = iw - 16 - 124 - 126;
            T(b, 124, mid - 10, nw, Fitted(g.Opp.Name, nw, 13.5f, us), Wide(g.Opp.Name, 13.5f, us) > nw ? 12 : 13.5f, us ? White : Txt, us, -1, g.Opp);
            T(b, iw - 16 - 122, mid - 9, 20, g.Place, 12.5f, Mute, false, 0);
            if (g.Over) Dot(b, iw - 16 - 9 - Wide(Or(g.Score), 13.5f) - 14, mid, Of(g.Result), 8);
            T(b, iw - 16 - 9 - 78, mid - 10, 78, g.Over ? Or(g.Score) : g.Time, 13.5f, us ? White : Soft, us, 1);
        }
    }

    // ---- the eleven ----------------------------------------------------------------------------------------------------------------------

    internal const float NameZ = 13.5f, LineZ = 12, IconRoom = 24;
    private static readonly float[] Discs = { 47, 42, 37, 32 }, Backs = { 10, 36, 20 };

    internal static (float Disc, ClubPlan.Stood[] At, string[] Said) Stand(IReadOnlyList<Likely> men, float w, float h)
    {
        // each with his fullest line; where they don't all fit side by side the longest gives way first, then the pictures, then the names
        var spots = men.Select(m => m.Pos).ToList(); var names = men.Select(m => m.Shown).ToList();
        var at = men.Select(_ => 0).ToArray();
        string Said(int i) => men[i].Said.Length == 0 ? "" : men[i].Said[Math.Min(at[i], men[i].Said.Length - 1)];
        (float Disc, ClubPlan.Stood[] At, float Fit) Try(float[] discs) => ClubPlan.Lay(spots, names, w, h, Enumerable.Range(0, men.Count).Select(i => Said(i) == "" ? 0 : Wide(Said(i), LineZ) + 8).ToList(), IconRoom, NameZ, discs, Backs, 18);
        var o = Try(Discs.Take(1).ToArray());
        while (o.Fit < 0.999f)
        {
            int k = Enumerable.Range(0, men.Count).Where(i => at[i] < men[i].Said.Length - 1).OrderByDescending(i => Wide(Said(i), LineZ)).DefaultIfEmpty(-1).First();
            if (k < 0) { o = Try(Discs); break; }
            at[k]++;
            o = Try(Discs.Take(1).ToArray());
        }
        // and back to the fuller wording for those who have the room after all
        for (int i = 0; i < men.Count; i++)
            while (at[i] > 0)
            {
                at[i]--;
                var n = Try(new[] { o.Disc });
                if (n.Fit < o.Fit - 0.001f) { at[i]++; break; }
                o = n;
            }
        return (o.Disc, o.At, Enumerable.Range(0, men.Count).Select(Said).ToArray());
    }

    private static void LineUp(Bx page, ReportFacts f, float x, float y, float w, float h)
    {
        const string title = "Expected line-up";
        var t = TileAt(page, "eleven", x, y, w, h, title);
        if (f.Shape != "") Beside(t, w, title, f.Shape, Txt, true, 13.5f);
        float pw = w - 2 - 30, ph = h - 2 - HeadH - 30;
        var b = t.Add(new Bx { X = 15, Y = HeadH + 15, W = pw, H = ph, Fill = Olr.Pitch, Edge = White, EdgeA = 0.14f, Round = 6 });
        float iw = pw - 2, ih = ph - 2, half = Round(ih * 0.31f);
        b.Draw = p =>
        {
            const float e = 8, a = 0.17f, th = 1.3f;
            p.Path(new[] { e, e, iw - e, e, iw - e, ih - e, e, ih - e }, White, a, th, true);
            p.Line(e, half, iw - e, half, White, a, th);
            p.Ring(iw / 2, half, 60, White, a, th);
            p.Path(new[] { iw / 2 - 135, ih - e, iw / 2 - 135, ih - e - 100, iw / 2 + 135, ih - e - 100, iw / 2 + 135, ih - e }, White, a, th);
        };
        var men = f.Men;
        if (men.Count == 0) { T(b, 0, ih / 2 + 40, iw, f.Settled ? "FM has no expected team for them yet" : "Reading their expected team\u2026", 14, LineInk, false, 0); return; }
        const float inset = 9;     // of the lines' own margin
        var (d, at, said) = Stand(men, iw, ih - 2 * inset);
        for (int i = 0; i < men.Count; i++)
        {
            var m = men[i]; var (cx, ty, tx, fit) = at[i]; ty += inset;
            float rim = m.Key ? 3 : 1.5f, z = NameZ * fit;
            // the words on a ground of their own, so the pitch's lines don't run through them
            float words = Math.Max((Wide(m.Shown, NameZ, true) + 3) * fit, said[i] == "" ? 0 : Wide(said[i], LineZ) + 8), wy = ty + d + 2, wh = said[i] == "" ? 19 : 35;
            b.Add(new Bx { X = tx - words / 2, Y = wy, W = words, H = wh, Fill = Olr.Deep, FillA = 0.62f, Round = 6 });
            T(b, tx - words / 2, wy + (19 - z * 1.4f) / 2, words, m.Shown, z, White, true, 0);
            if (said[i] != "") T(b, tx - words / 2, wy + 17, words, said[i], LineZ, m.Key ? KeyInk : LineInk, m.Key, 0);
            b.Add(new Bx { X = cx - d / 2, Y = ty, W = d, H = d, Fill = m.Key ? Gold : Olr.Second, FillA = m.Key ? 1 : 0.8f, Round = d / 2 });
            b.Add(new Bx { X = cx - d / 2 + rim, Y = ty + rim, W = d - 2 * rim, H = d - 2 * rim, Fill = Olr.Rule, Round = d / 2 - rim });
            b.Add(new Bx { X = cx - d / 2 + rim, Y = ty + rim, W = d - 2 * rim, H = d - 2 * rim, Face = m.P });
            if (m.Hurt) Cross(b, cx - d / 2 - 3, ty - 1, 15, Loss);
            // what is known of him, over his picture and his words
            b.Add(new Bx { X = cx - d / 2, Y = ty, W = d, H = d, TipTitle = m.P.Is ? m.P.Name : m.Shown, Tip = m.Tip });
            b.Add(new Bx { X = tx - words / 2, Y = wy, W = words, H = wh, TipTitle = m.P.Is ? m.P.Name : m.Shown, Tip = m.Tip });
            if (m.P.Ref != null) b.Add(new Bx { X = cx + d / 2 + 5, Y = ty + d / 2 - 11, W = FaceIcon, H = 22, Icon = m.P });
        }
    }

    // ---- how they play -------------------------------------------------------------------------------------------------------------------

    // "40% - Pld 254"
    internal static (string Won, string Games) Ratio(string s)
    {
        var a = Regex.Match(s ?? "", @"(\d+(?:[.,]\d+)?)\s*%"); var b = Regex.Match(s ?? "", @"%\D*(\d[\d.,]*)");
        return (a.Success ? a.Groups[1].Value + "%" : "", b.Success ? b.Groups[1].Value : "");
    }

    private static void Play(Bx page, ReportFacts f, float x, float y, float w, float h)
    {
        const string title = "Playing style";
        var t = TileAt(page, "play", x, y, w, h, title);
        if (f.With.Count + f.Without.Count > 0) Beside(t, w, title, "This season");
        float iw = w - 2, give = Math.Max(0, (h - 312) / 7), my = HeadH + 14 + give, mid = my + 26;
        const float col = 112;
        if (f.Boss.Is) t.Add(new Bx { X = 16, Y = my, W = 52, H = 52, Face = f.Boss });
        else t.Add(new Bx { X = 16, Y = my, W = 52, H = 52, Fill = Bar, Round = 26 });
        float nw = iw - 82 - 3 * col - 10;
        T(t, 82, mid - 23, nw, f.Boss.Is ? Fitted(f.Boss.Name, nw, 15, true) : f.Settled ? "No manager" : "", 15, Txt, true, -1, f.Boss);
        if (f.Boss.Is) Fit(t, 82, mid + 1, nw, "Manager" + (f.Nation == "" ? "" : "  \u00b7  " + f.Nation), 12.5f, Soft);
        float cx = iw - 3 * col + 6;
        void Cell(float at, string what, string v, DealRule.Stars stars = default)
        {
            T(t, at, mid - 21, col - 8, what, 12.5f, Mute);
            if (stars.Known) t.Add(new Bx { X = at, Y = mid + 3, W = 72, H = 16, Stars = stars });
            else Fit(t, at, mid + 1, col - 8, v, 14.5f, Txt, true);
        }
        if (f.Boss.Is) { Cell(cx, "Reputation", "-", f.Fame); Cell(cx + col + 6, "Win rate", Or(f.Won)); Cell(cx + 2 * col, "Games", Or(f.Managed)); }
        float sy = my + 52 + 12 + give, cw = (iw - 32) / 3;
        Hair(t, 16, sy, iw - 32, 0.1f);
        var ways = new[] { ("Mentality", f.Mentality), ("Pressing", f.Pressing), ("Marking", f.Marking) };
        for (int i = 0; i < 3; i++)
        {
            T(t, 16 + i * cw, sy + 8 + give / 2, cw - 12, ways[i].Item1, 12.5f, Mute);
            Fit(t, 16 + i * cw, sy + 26 + give / 2, cw - 12, ways[i].Item2 == "" && !f.Settled ? "" : Or(ways[i].Item2), 14.5f, Txt, true);
        }
        float ry = sy + 57 + give;
        Hair(t, 16, ry, iw - 32, 0.1f);
        float tw = (iw - 32 - 32) / 2, ty = ry + 8 + give / 2, room = h - 2 - ty - 8;
        Shapes(t, "In possession", "Chances /90", f.With, true, f.Settled, 16, ty, tw, room);
        Shapes(t, "Out of possession", "Against /90", f.Without, false, f.Settled, 16 + tw + 32, ty, tw, room);
    }

    private static void Shapes(Bx t, string name, string last, List<OppPlan.Shape> all, bool ball, bool settled, float x, float y, float w, float h)
    {
        const float mins = 58, rate = 94, head = 26;
        T(t, x, y + 3, w - mins - rate, name, 13, Olr.Second, true);
        T(t, x + w - mins - rate, y + 4, mins, "Minutes", 12, Mute, false, 1);
        T(t, x + w - rate, y + 4, rate, last, 12, Mute, false, 1);
        if (all.Count == 0) { T(t, x, y + head + 8, w, settled ? "None yet this season" : "", 13, Mute); return; }
        int n = Math.Min(all.Count, Math.Clamp((int)((h - head) / 28), 1, 3));
        float row = Math.Min(35, (h - head) / Math.Max(3, n));
        var rated = all.Where(s => s.Rated).ToList();
        var most = rated.Count >= 2 ? OppPlan.Most(rated) : null;
        for (int i = 0; i < n; i++)
        {
            var s = all[i]; bool top = i == 0; uint ink = top ? White : Soft;
            var b = t.Add(new Bx { X = x, Y = y + head + i * row, W = w, H = row - 1, TipTitle = s.Name + (ball ? " in possession" : " out of possession"), Tip = About(s, ball, s == most) });
            float mid = (row - 1) / 2;
            float nw = w - mins - rate + 8;
            // "4-2-3-1 DM AM Wide Asymmetric (R)": on two lines, not cut
            if (Wide(s.Name, 11, top) <= nw || row < 33) Fit(b, 0, mid - 9.5f, nw, s.Name, 13, ink, top);
            else b.Add(new Bx { X = 0, Y = 0, W = nw, H = row - 1, Text = Within(s.Name, 11, nw, 2, top), Size = 11, Ink = ink, Bold = top, Wrap = true });
            T(b, w - mins - rate + 8, mid - 9.5f, mins - 8, Math.Round(s.Share * 100).ToString("0", Inv) + "%", 13, ink, top, 1);
            T(b, w - rate, mid - 9.5f, rate, s.Rated ? OppPlan.Rate(s.Per90) : "-", 13, ink, top, 1);
        }
    }

    private static List<(string, string)> About(OppPlan.Shape s, bool ball, bool most)
    {
        var o = new List<(string, string)> { ("Minutes used", float.IsNaN(s.Min) ? "-" : $"{s.Min.ToString("0", Inv)}  ({Math.Round(s.Share * 100):0}%)") };
        if (ball && !float.IsNaN(s.Starts)) o.Add(("Matches started in it", s.Starts.ToString("0", Inv)));
        o.Add((ball ? "Clear-cut chances created" : "Clear-cut chances against them", float.IsNaN(s.Ccc) ? "-" : s.Ccc.ToString("0", Inv)));
        o.Add(("A 90", s.Rated ? OppPlan.Rate(s.Per90) : $"under {OppPlan.MinMinutes:0} minutes: not rated"));
        if (most) o.Add((ball ? "Most chances created per 90" : "Most chances conceded per 90", "of their shapes with 90+ minutes"));
        return o;
    }

    // ---- performance ----------------------------------------------------------------------------------------------------------------------

    // FM's names for the figures of its wheel, as they stand round it (all are a game; the bar says so)
    internal static string Called(string shortly, string whole)
    {
        string s = $"{shortly}|{whole}".ToLowerInvariant();
        bool Has(params string[] w) => w.All(s.Contains);
        if (Has("pas", "%") && !Has("tck")) return "Pass %";
        if (s.Contains("tck %") || Has("tackle", "%")) return "Tackles won %";
        if (Has("target") && s.Contains('%') || Has("sh", "tar", "%")) return "On target %";
        if (s.Contains("np-xg") || Has("non", "penalty") || Has("non-penalty")) return "xG, no pens";
        if (s.Contains("xga") || Has("expected", "against") || Has("xg", "conceded") || Has("expected", "conceded")) return "xG against";
        if (Has("expected goals") || s.StartsWith("xg")) return "xG";
        if (Has("conc")) return "Conceded";
        if (s.StartsWith("gl") || s.Contains("|goals per") || s.Contains("|goals scored")) return "Goals";
        if (s.StartsWith("sh/") || s.Contains("|shots per")) return "Shots";
        string w = shortly != "" ? shortly : whole;
        return Regex.Replace(w, @"\s*(/\s*(gm|game|90)|per (game|90( minutes)?))$", "", RegexOptions.IgnoreCase);
    }
    internal static string Figure(double v) => double.IsNaN(v) ? "-" : v >= 100 ? v.ToString("0", Inv) : Math.Abs(v) < 0.95 ? v.ToString("0.00", Inv) : v.ToString("0.0", Inv);

    // where a spoke's figure, and the median, stand on its scale: 1 the best
    internal static float Along(Spoke s) => float.IsNaN(s.At) ? Along(s.Value, s) : s.At;
    internal static float MidOf(Spoke s) => double.IsNaN(s.Median) ? float.NaN : float.IsNaN(s.At) ? Along(s.Median, s) : 0.5f;
    // between the ends of FM's scale
    private static float Along(double v, Spoke s)
    {
        double lo = Math.Min(s.Low, s.High), hi = Math.Max(s.Low, s.High);
        double t = hi - lo > 1e-6 ? Math.Clamp((v - lo) / (hi - lo), 0, 1) : 0.5;
        return (float)(s.Less ? 1 - t : t);
    }

    // FM's summary in short: "FC Groningen are performing above average statistically. FC Groningen: Takes a high number of shots per 90
    // minutes compared to average. Has a higher xG conceded per 90 minutes than average."
    // on the league's own scale the figures speak for themselves: FM's words compare them with FM's average
    internal static (string Head, int Good, List<string> Points) Told(string s, string team, IReadOnlyCollection<Spoke> wheel)
    {
        var l = wheel.Where(q => !double.IsNaN(q.Value)).ToList();
        if (l.Count < 3 || !l.All(q => q.League)) return Told(s, team);
        var said = l.ConvertAll(q => new ClubScaleRule.Said(q.Label, Along(q), MidOf(q), q.Rank, q.Of));
        var (good, words) = ClubScaleRule.Verdict(said);
        return (words, Math.Sign(good), ClubScaleRule.Points(said));
    }
    internal static (string Head, int Good, List<string> Points) Told(string s, string team)
    {
        var o = new List<string>(); string head = ""; int good = 0;
        s = Regex.Replace((s ?? "").Replace("\n", " ").Replace("\u2022", ". "), @"\s+", " ").Trim();
        // a club's own full stop ("N.E.C. Nijmegen") ends no sentence
        if (!string.IsNullOrEmpty(team)) s = s.Replace(team, "\x03");
        foreach (string part in Regex.Split(s, @"(?<=[.!?])\s+"))
        {
            string p = Regex.Replace(part, @"^\W*\x03\s*:\s*", "").Trim(' ', '.', '-', ':');
            if (p == "" || p == "\x03") continue;
            if (head == "" && Regex.Match(p, @"performing (?<how>.*?)(?: statistically)?$", RegexOptions.IgnoreCase) is { Success: true } m)
            {
                string how = m.Groups["how"].Value.Trim();
                good = Regex.IsMatch(how, @"\b(above|better|well|strong)", RegexOptions.IgnoreCase) ? 1 : Regex.IsMatch(how, @"\b(below|worse|poor|bad)", RegexOptions.IgnoreCase) ? -1 : 0;
                head = Capital(how.Replace("\x03", team));
                continue;
            }
            p = Regex.Replace(p, @"\s*\(?\bper (90( minutes)?|game|match)\)?", "", RegexOptions.IgnoreCase);
            p = Regex.Replace(p, @"\s*,?\s*(when )?(as )?compared (to|with) (the )?(league )?average$", "", RegexOptions.IgnoreCase);
            p = Regex.Replace(p, @"^has a (higher|lower) xG conceded than( the)?( league)? average$", q => q.Groups[1].Value == "higher" ? "Concedes more xG than average" : "Concedes less xG than average", RegexOptions.IgnoreCase);
            o.Add(Capital(p.Replace("\x03", team ?? "").Trim()));
        }
        return (head, good, o);
    }
    private static string Capital(string s) => s.Length > 0 ? char.ToUpperInvariant(s[0]) + s.Substring(1) : s;

    private static void Performance(Bx page, ReportFacts f, float x, float y, float w, float h)
    {
        const string title = "Performance";
        var t = TileAt(page, "performance", x, y, w, h, title);
        float iw = w - 2;
        var spokes = f.Wheel.Where(s => !double.IsNaN(s.Value)).ToList();
        var (head, good, points) = Told(f.Summary, f.Team.Name, f.Wheel);
        bool wheel = spokes.Count >= 3;
        if (wheel) Beside(t, w, title, spokes.Any(q => !double.IsNaN(q.Median)) ? "Per game, dotted line: median" : "Per game");
        if (!wheel && head == "" && points.Count == 0) { T(t, 16, h / 2, iw - 32, f.Settled ? "No figures yet this season" : "", 14, Soft, false, 0); return; }
        float left = wheel ? Round(iw * 0.72f) : 0;
        if (wheel) Wheel(t, spokes, 0, HeadH, left, h - 2 - HeadH);
        // what FM says of it, as many of its points as there is room for
        float px = left + (wheel ? 2 : 16), pw = iw - px - 12, py = HeadH + 16, end = h - 2 - 8;
        if (head != "")
        {
            int n = Lines(head, 13.5f, pw, true); float ph = High(n, 13.5f);
            t.Add(new Bx { X = px, Y = py, W = pw, H = ph, Text = head, Size = 13.5f, Bold = true, Wrap = true, Ink = good > 0 ? Olr.GoodText : good < 0 ? Loss : Txt });
            py += ph + 10;
        }
        for (int i = 0; i < points.Count; i++)
        {
            float z = 12.5f, ph = High(Lines(points[i], z, pw), z);
            if (py + 10 + ph > end) break;
            if (i > 0 || head != "") { Hair(t, px, py, pw, 0.1f); py += 9; }
            t.Add(new Bx { X = px, Y = py, W = pw, H = ph, Text = points[i], Size = z, Wrap = true });
            py += ph + 9;
        }
        if (points.Count > 0) t.Add(new Bx { X = left, Y = HeadH, W = iw - left, H = h - 2 - HeadH, TipTitle = head != "" ? head : title, Tip = points.Select(p => ("", p)).ToList() });
    }

    private const uint Hollow = WheelGround.Ground;
    private static void Wheel(Bx t, List<Spoke> s, float x, float y, float w, float h)
    {
        int n = s.Count;
        const float value = 13, label = 11.5f, block = 34;       // a figure over its name
        float cx = Round(w / 2), cy = Round(h / 2), R = Math.Min(96, h / 2 - block - 12), step = 360f / n, half = step / 2 - 1.4f, core = R * 0.1f;
        float Sin(float a) => (float)Math.Sin(a * Math.PI / 180); float Cos(float a) => (float)Math.Cos(a * Math.PI / 180);
        // names either side of the wheel need room too
        float side = s.Max(q => Wide(q.Label, label));
        R = Math.Max(48, Math.Min(R, (w / 2 - 8 - Math.Min(side, w * 0.27f)) / 0.76f - 10));
        float[] Slice(int i, float r)
        {
            var v = new List<float>();
            for (int k = 0; k <= 10; k++) { float a = i * step - half + k * half / 5; v.Add(cx + r * Sin(a)); v.Add(cy - r * Cos(a)); }
            return v.ToArray();
        }
        var len = s.Select(q => double.IsNaN(q.Low) || double.IsNaN(q.High) ? 0.5f : Along(q)).ToArray();
        var mid = s.Select(q => double.IsNaN(q.Median) || double.IsNaN(q.Low) || double.IsNaN(q.High) ? float.NaN : MidOf(q)).ToArray();
        var ink = len.Select(l => Scale.Band(l)).ToArray();
        float At(float l) => core + (R - core) * Math.Max(l, 0.05f);
        const string lit = "performance";
        var b = t.Add(new Bx { X = x, Y = y, W = w, H = h, Sig = string.Join(";", len.Select((l, i) => $"{l:0.000},{mid[i]:0.000},{ink[i]}")), Glow = lit,
            Pie = new Pie { X = cx, Y = cy, Core = core, R = R, First = -step / 2, Keys = s.Select(q => q.Label).ToArray(), Ink = ink, Reach = len.Select(At).ToArray(), Says = i => (s[i].Whole != "" ? s[i].Whole : s[i].Label, Of(s[i])) } });
        b.Draw = p =>
        {
            WheelGround.Draw(p, cx, cy, R, n, step / 2, core);
            for (int i = 0; i < n; i++)
            {
                var v = Slice(i, At(len[i]));
                p.Area(new[] { cx, cy }.Concat(v).ToArray(), ink[i], 1);
                if (float.IsNaN(mid[i])) continue;
                float r = At(mid[i]); int dots = Math.Max(2, (int)Math.Round(r * 2 * half * Math.PI / 180 / 4.8));
                for (int k = 0; k < dots; k++) { float a = i * step - half + (k + 0.5f) * 2 * half / dots; p.Disc(cx + r * Sin(a), cy - r * Cos(a), 1.15f, White, 0.95f); }
            }
            p.Disc(cx, cy, core, Hollow, 1);
        };
        for (int i = 0; i < n; i++)
        {
            var q = s[i]; float a = i * step, sin = Sin(a), cos = Cos(a);
            sbyte al = (sbyte)(Math.Abs(sin) < 0.1f ? 0 : sin > 0 ? -1 : 1);
            float px = cx + (R + 12) * sin, room = al == 0 ? 130 : al < 0 ? w - 4 - px : px - 8, py = cos > 0.9f ? cy - R - 8 - block : cos < -0.9f ? cy + R + 7 : cy - (R + 16) * cos - block / 2;
            room = Math.Max(30, Math.Min(room, 150));
            float bx = al == 0 ? px - room / 2 : al < 0 ? px : px - room;
            var l = b.Add(new Bx { X = bx, Y = py, W = room, H = block, Glow = lit, From = q.Label, TipTitle = q.Whole != "" ? q.Whole : q.Label, Tip = Of(q) });
            T(l, 0, 0, room, Figure(q.Value), value, ink[i], true, al);
            var name = Fit(l, 0, 16, room, q.Label, label, Soft, false, al); name.Glow = lit; name.Of = q.Label;
        }
    }
    private static List<(string, string)> Of(Spoke q)
    {
        var o = new List<(string, string)> { ("Theirs", Figure(q.Value)) };
        if (!double.IsNaN(q.Median)) o.Add(("Median", Figure(q.Median)));
        if (!double.IsNaN(q.Mean)) o.Add(("Mean", Figure(q.Mean)));
        if (q.League) { o.Add(("League best", Figure(q.Less ? q.Low : q.High))); o.Add(("League worst", Figure(q.Less ? q.High : q.Low))); o.Add(("League rank", $"{OppLeague.Ordinal(q.Rank)} of {q.Of}")); }
        if (q.Less) o.Add(("", "Lower is better"));
        return o;
    }

    // ---- the news about them ---------------------------------------------------------------------------------------------------------------

    private static void News(Bx page, ReportFacts f, float x, float y, float w, float h)
    {
        var t = TileAt(page, "news", x, y, w, h, "News");
        float iw = w - 2;
        if (f.AllNews)
        {
            float sw = Wide("See all", 12.5f) + 6;
            var go = T(t, iw - 14 - sw, 9, sw, "See all", 12.5f, Olr.Second, false, 1);
            go.Do = "news:all"; go.Lit = true;
        }
        if (f.Stories.Count == 0) { t.Add(new Bx { X = 14, Y = h / 2 - 10, W = iw - 28, H = 44, Text = f.Settled ? "No news about them" : "", Size = 13, Ink = Soft, Wrap = true, Align = 0 }); return; }
        float at = HeadH + 5, end = h - 2 - 6;
        for (int i = 0; i < f.Stories.Count; i++)
        {
            var s = f.Stories[i];
            const float z = 13;
            int n = Lines(s.Title, z, iw - 28, true), most = Math.Max(2, (int)((end - at - 38) / (z * 1.5f)));
            if (i > 0 && n > most) break;
            string told = Within(s.Title, z, iw - 28, most, true);
            float th = High(Math.Min(n, most), z), bh = 9 + th + 19 + 8;
            if (i > 0 && at + bh > end) break;
            if (i > 0) Hair(t, 14, at, iw - 28, 0.1f);
            var b = t.Add(new Bx { X = 6, Y = at + 1, W = iw - 12, H = bh - 2, Round = 6 });
            if (told != s.Title) { b.TipTitle = "News"; b.Tip = new() { ("", s.Title) }; }
            if (s.Opens) { b.Do = $"news:{i}"; b.Lit = true; }
            b.Add(new Bx { X = 8, Y = 8, W = iw - 28, H = th, Text = told, Size = z, Bold = true, Wrap = true });
            T(b, 8, 8 + th, iw - 28, s.Age, 12, Mute);
            at += bh;
        }
    }
}
