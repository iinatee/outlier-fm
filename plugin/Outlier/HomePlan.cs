using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// For 0.18 (owner 23 Dec 18:29, on 0.17: "The home screen shouldn't feel so lifeless"; 18:38, on the two drawings: "I like all of them; can
// we have a few customisable options implemented?"): Portal > Overview in two layouts, picked in Preferences > Outlier > Layouts (Layouts.cs).
//   Matchday    your next match across the top in both clubs' colours, or the last one's score the day after it, or what comes next while
//               there is no match for a while; under it the messages, the news, the table, your players, the week and the club
//   Front page  the news large in the middle, your players in a row under it, the match and the table at the right
// Drawings: Fm Skin/screens/home/v1. What it says (HomeFacts) and what goes where (HomePlan); HomeSite asks FM and shows it. The messages
// and the news stay FM's own tiles, moved into their places (Cells). No Unity or FM types here (tests: HomePlanTests.cs; pictures:
// tools/club-preview).

// Team and Time: a match's
internal sealed class HomeSession { public string Name = "", Time = ""; public int Kind; public Named Team; }
internal sealed class HomeDay { public string Name = "", No = "", Date = ""; public bool Today, Passed; public readonly List<HomeSession> Sessions = new(); }

// One of your players who leads in something. Note: said of him where there is room (his injury)
internal sealed class HomeLead { public string What = "", Value = "", Note = ""; public Named P = new(); public uint? Ink; }

// Somebody at the match: what he did there, or where he came from
internal sealed class HomeMan { public Named P = new(); public string Said = ""; }

internal sealed class HomeSide
{
    public Named Team = new();
    public uint? One, Two;                     // the colours of the home shirt
    public string Place = "";                  // "2nd, 18 points", or FM's words where the league is another
    public List<int> Form = new();             // the last five, the latest last: 1, 0, -1
    public List<Absent> Out = new();
}

internal sealed class HomeFacts
{
    public HomeSide Us = new(), Opp = new();
    public Named League = new() { Kind = 2 };
    public uint? Colour;                       // your club's
    public bool Settled;                       // FM has answered what it will: only then is anything said to be missing
    public (int Y, int M, int D) Today;
    public readonly List<Game> Games = new();  // yours, by day
    public string Days = "";                   // "In 3 days", FM's words
    public Game Meeting;                       // the last between the two
    public Named KeyMan = new(); public string KeySaid = "";
    public readonly List<HomeMan> Made = new(), New = new();     // who made the last match; who joined
    public string Window = "";                 // "The transfer window closes in 61 days."
    public readonly List<CompRow> Table = new();
    public readonly List<HomeLead> Leads = new();                // the best rating first
    public readonly List<HomeDay> Week = new();
    public HomeExtra More = new();             // what the presets of 0.19 show besides (HomeMore.cs)
    public bool FmWeek;                        // FM gave no week: its own tile stands there
    public readonly List<Spoke> Wheel = new();
    public string Summary = "";
    public string Transfer = "", Spent = "", Wages = "", Paid = "";
    public double TransferLeft = double.NaN, WagesUsed = double.NaN;         // 0 to 1

    public Game Next => Games.FirstOrDefault(g => !g.Over);
    public Game Last => Games.LastOrDefault(g => g.Over && g.Score != "");
    internal int Until(Game g) => HomePlan.Between(Today, TransferPlan.DateOf(g?.Day));

    // 0 the next match, 1 the one just played, 2 no match for a while
    internal int Face
    {
        get
        {
            int next = Next == null ? int.MaxValue : Until(Next), last = Last == null ? int.MaxValue : -Until(Last);
            if (Today.Y == 0) return Next == null && Settled ? 2 : 0;
            if (last is >= 0 and <= 1 && next > 1) return 1;
            return next > HomePlan.Long ? 2 : 0;
        }
    }
}

internal static partial class HomePlan
{
    internal const float MinW = 1960, MinH = 840, Gap = 12, SideX = 14, Top = 12, Foot = 12;
    internal const int Long = 14, Matchday = 0, FrontPage = 1;
    internal static bool Fits(float w, float h) => w >= MinW && h >= MinH;
    internal const uint Ground = Olr.Well; private const uint Dark = Olr.Deep, Theirs = Olr.Lifted, Now = Olr.Picked;
    private static float R(float v) => (float)Math.Round(v);

    internal static int Between((int Y, int M, int D) a, (int Y, int M, int D) b)
    {
        if (a.Y == 0 || b.Y == 0) return int.MaxValue;
        try { return (int)(new DateTime(b.Y, b.M, b.D) - new DateTime(a.Y, a.M, a.D)).TotalDays; } catch { return int.MaxValue; }
    }

    // ---- the page's places ---------------------------------------------------------------------------------------------------------------

    internal readonly struct Cell
    {
        public readonly float X, Y, W, H;
        public Cell(float x, float y, float w, float h) { X = x; Y = y; W = w; H = h; }
    }

    private sealed class Places { public Cell Stage, Messages, News, Table, Players, Week, Club, A, B, C, D; public bool None; }     // None: without FM's news

    private static Places Lay(int design, float w, float h)
    {
        if (design >= SquadRoom) return LayMore(design, w, h);
        var p = new Places();
        float x0 = SideX, x1 = w - SideX, y1 = h - Foot;
        if (design == FrontPage)
        {
            float wide = x1 - x0, wm = R(Math.Clamp(wide * 0.235f, 470, 520)), wr = R(Math.Clamp(wide * 0.239f, 470, 540)), xc = x0 + wm + Gap, xr = x1 - wr, wc = xr - Gap - xc, all = y1 - Top;
            float hs = R(Math.Clamp(all * 0.312f, 250, 300)), hn = R(all * 0.40f), hp = R(Math.Clamp(all * 0.25f, 190, 236)), y2 = Top + hn + Gap, y3 = y2 + hp + Gap, ww = R(wc * 0.6f);
            p.Messages = new(x0, Top, wm, all);
            p.News = new(xc, Top, wc, hn);
            p.Players = new(xc, y2, wc, hp);
            p.Week = new(xc, y3, ww, y1 - y3);
            p.Club = new(xc + ww + Gap, y3, wc - ww - Gap, y1 - y3);
            p.Stage = new(xr, Top, wr, hs);
            p.Table = new(xr, Top + hs + Gap, wr, y1 - Top - hs - Gap);
        }
        else
        {
            float room = x1 - x0 - 3 * Gap, hs = R(Math.Clamp((h - Top - Foot) * 0.348f, 276, 350)), y = Top + hs + Gap, low = y1 - y;
            float a = R(Math.Clamp(room * 0.238f, 460, 520)), b = R(room * 0.215f), c = R(room * 0.235f), x = x0;
            p.Stage = new(x0, Top, x1 - x0, hs);
            p.Messages = new(x, y, a, low); x += a + Gap;
            p.News = new(x, y, b, low); x += b + Gap;
            p.Table = new(x, y, c, low); x += c + Gap;
            float d = x1 - x, h2 = R(Math.Max(158, low * 0.32f)), h1 = R(Math.Min(low * 0.43f, low - 2 * Gap - h2 - 128));
            p.Players = new(x, y, d, h1);
            p.Week = new(x, y + h1 + Gap, d, h2);
            p.Club = new(x, y + h1 + h2 + 2 * Gap, d, low - h1 - h2 - 2 * Gap);
        }
        return p;
    }

    // Where FM's own tiles go
    internal static (Cell Messages, Cell News, Cell Week) Cells(int design, float w, float h) { var p = Lay(design, w, h); return (p.Messages, p.News, p.Week); }

    // FM's news tile, one over the other: its heading, the picture, and three stories of the list (88 each; it scrolls)
    internal const float NewsDown = 14;                      // FM's picture goes this much lower than FM has it: under the bar of our heading
    internal static float Picture(float tile) => Math.Clamp(tile - 2 - 8 - 24 - NewsDown - 8 - 12 - 8 - 3 * 88, 170, 312);

    internal static bool HasNews(int design) => design < SquadRoom;

    // stories: shown in the place of FM's news tile, while a holiday runs
    internal static Bx Build(HomeFacts f, int design, float w, float h, IReadOnlyList<CompStory> stories = null)
    {
        var page = new Bx { W = w, H = h };
        var p = Lay(design, w, h);
        if (design >= SquadRoom) { More(page, f, design, p); return page; }
        if (design == FrontPage) { Card(page, f, p.Stage); Row(page, f, p.Players); }
        else { Stage(page, f, p.Stage); Players(page, f, p.Players); }
        // the heading of FM's news, over FM's tile
        var head = page.Add(new Bx { Key = "newshead", X = p.News.X + 1, Y = p.News.Y + 1, W = p.News.W - 2, H = HeadH }); Band(head, head.W, HeadH);
        head.Add(new Bx { X = 16, Y = 8, W = 60, H = 23, Text = "NEWS", Size = Olr.HeadSize, Ink = Head, Bold = true, Narrow = true, Do = "go:news", Lit = true });
        if (stories is { Count: > 0 })
        {
            float high = p.News.H - HeadH - 2; int n = Math.Clamp((int)(high / 84), 1, stories.Count); float row = Math.Min(110, high / n);
            var b = page.Add(new Bx { Key = "news", X = p.News.X + 1, Y = p.News.Y + HeadH + 1, W = p.News.W - 2, H = high, Fill = Tile });
            for (int i = 0; i < n; i++) { if (i > 0) Hair(b, 16, i * row, b.W - 32); ContinuePlan.Story(b, stories[i], 16, i * row, b.W - 32, row, Math.Min(72, row - 16)); }
        }
        Table(page, f, p.Table);
        if (!f.FmWeek) Week(page, f, p.Week);
        Club(page, f, p.Club, design == FrontPage);
        return page;
    }

    // ---- small parts ------------------------------------------------------------------------------------------------------------------------

    // The width of FM's condensed heading face: Sheet.Wide is of its text face, which is a good deal wider
    private const float Thin = 0.78f;
    internal static float Slim(string s, float size) => (float)Math.Ceiling(Wide(s, size, true) * Thin);
    internal static Bx Big(Bx p, float x, float y, float w, string s, float size, uint ink = White, sbyte align = -1) =>
        p.Add(new Bx { X = x, Y = y, W = w, H = (float)Math.Ceiling(size * 1.4f), Text = s ?? "", Size = size, Ink = ink, Bold = true, Narrow = true, Align = align });

    // A club's name in the large face: whole, smaller where it is long, on FM's short name before it gets small
    internal static (string Text, float Size) Name(Named n, float w, float size)
    {
        float Fit(string s, float least) { float z = size; while (z > least && Slim(s, z) > w) z -= 1; return z; }
        float a = Fit(n.Name, 12);
        if (a >= size * 0.6f || n.Brief == "") return (n.Name, a);
        float b = Fit(n.Brief, 12);
        return b > a ? (n.Brief, b) : (n.Name, a);
    }

    internal static void Press(Bx p, float x, float y, float w, float h, string s, string act, bool main)
    {
        var b = p.Add(new Bx { X = x, Y = y, W = w, H = h, Fill = main ? Olr.Main : Olr.Bar, Edge = main ? Olr.MainEdge : Olr.ActionEdge, Round = Olr.Chip });
        T(b, 0, (h - 2 - 20) / 2, w - 2, s, 14, main ? White : Txt, false, 0);
        b.Add(new Bx { W = w - 2, H = h - 2, Round = Olr.Chip, Do = act, Lit = true });
    }

    internal static Bx Plate(Bx p, float x, float y, float w, float h) => p.Add(new Bx { X = x, Y = y, W = w, H = h, Fill = Dark, FillA = 0.82f, Round = 6 });

    private static readonly uint[] Results = { Loss, Draw, Win };
    internal static void Form(Bx p, float x, float y, float d, List<int> form)
    {
        for (int i = 0; i < form.Count; i++)
            Result(p, x + i * (d + 4), y, d, Math.Clamp(form[i], -1, 1));
    }
    internal static float FormW(List<int> form, float d) => form.Count == 0 ? 0 : form.Count * (d + 4) - 4;

    // How far apart two colours are, for the eye roughly: 0 the same
    internal static double Apart(uint a, uint b)
    {
        double q = 0; foreach (int s in new[] { 16, 8, 0 }) { double d = (int)((a >> s) & 255) - (int)((b >> s) & 255); q += d * d; }
        return Math.Sqrt(q);
    }
    // White, grey or black, or so near to it that it says nothing of the club
    internal static bool Dull(uint c) { int r = (int)(c >> 16 & 255), g = (int)(c >> 8 & 255), b = (int)(c & 255); return Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b)) < 40; }
    // The club's two colours, the one that says most of it first: of a white, grey or black shirt the other one, where that has a colour
    internal static (uint, uint) Colours(HomeSide s)
    {
        uint a = s.One ?? Olr.EdgeStrong, b = s.Two ?? Olr.Bar; if (s.One != null && s.Two != null && Dull(a) && !Dull(b)) (a, b) = (b, a);
        return Apart(a, b) < 60 ? (a, Mix(a, Olr.Deep, 0.65)) : (a, b);
    }

    // How a header shows its clubs (owner, 24 Dec 2026, 22:27, of the drawing "Club field": "That's the one I wanted"): a flat field in the club's
    // first colour, darkened, from the side WIDE units in, with its badge large and faint in it and a line in the colour itself where it ends. What
    // stands between two fields stands on the dark ground. mark: whose badge lies in it, where that isn't the side's club.
    internal const float Rim = 4;
    internal static uint FieldGround(uint ink) => Mix(Ground, ink, Dull(ink) ? 0.3 : 0.36);
    internal const uint OnField = Olr.Text;   // a small line on it
    internal static void Fields(Bx t, float w, float h, float wide, HomeSide left, HomeSide right, float round, bool foot)
    {
        if (Known(left)) Field(t, 0, wide, h, Colours(left).Item1, left.Team, false, round, foot);
        if (right != null && Known(right)) Field(t, w - wide - Rim, wide, h, Colours(right).Item1, right.Team, true, round, foot);
    }
    // The field over the whole of a heading (owner 25 Dec 2026, of 0.35: "Can the colour be expanded, and added to each analysis graph"): in the club's first colour,
    // darkened, with a line in the colour itself along its foot; mark: the badge large and faint in it, its middle there
    internal static void Across(Bx t, float w, float h, HomeSide side, float round, float mark = 0, float line = 3)
    {
        if (!Known(side)) return; uint ink = Colours(side).Item1, ground = FieldGround(ink);
        t.Add(new Bx { W = w, H = h, Sig = $"across,{ink},{round},{line}" }).Draw = p => { p.Area(Crown(w, h, round), ground, 1); p.Rect(0, h - line, w, line, ink, 1); };
        if (mark <= 0 || !side.Team.Is) return; float d = R(h * 2.1f);
        t.Add(new Bx { W = w, H = h - line, Clip = true }).Add(new Bx { X = R(mark - d / 2), Y = R((h - line - d) / 2), W = d, H = d, Badge = side.Team, Faint = 0.16f });
    }
    internal static void Field(Bx t, float x, float wide, float h, uint ink, Named mark, bool right, float round, bool foot)
    {
        float w = wide + Rim; uint ground = FieldGround(ink);
        t.Add(new Bx { X = x, W = w, H = h, Sig = $"field,{ink},{right},{round},{foot}" }).Draw = p =>
        {
            p.Area(Shape(w, h, round, right, foot), ground, 1);
            p.Rect(right ? 0 : wide, 0, Rim, h, ink, 1);
        };
        if (!mark.Is) return;
        // in a narrow field round its middle, in a wide one towards the end, past the badge and the name
        bool slim = wide < 1.8f * h; float d = R(h * (slim ? 1.5f : 1.9f)), at = R(slim ? (wide - d) / 2 : wide - 0.62f * d);
        t.Add(new Bx { X = right ? x + Rim : x, W = wide, H = h, Clip = true }).Add(new Bx { X = right ? wide - at - d : at, Y = R((h - d) / 2), W = d, H = d, Badge = mark, Faint = 0.16f });
    }

    // Breaking News still has the block (owner, 24 Dec 2026, 15:59: "Badge block, everywhere"): a block in the club's first colour at the
    // side, WIDE enough for the badge or the face on it, and Trim of the second along it. The rest stays dark, so words need no ground of their own.
    // round: the header's own corners inside its outline, 0 where the block doesn't reach them; foot: the lower ones too.
    internal const float Trim = 5;
    internal static void Blocks(Bx t, float w, float h, float wide, HomeSide left, HomeSide right, float round, bool foot)
    {
        if (Known(left)) Block(t, 0, wide, h, Colours(left), false, round, foot);
        if (right != null && Known(right)) Block(t, w - wide - Trim, wide, h, Colours(right), true, round, foot);
    }
    // nothing yet while FM hasn't said who it is: a grey block would turn into the club's a moment later
    private static bool Known(HomeSide s) => s.Team.Is || s.One != null;
    internal static void Block(Bx t, float x, float wide, float h, (uint, uint) ink, bool right, float round, bool foot)
    {
        var (a, b) = ink; float w = wide + Trim;
        t.Add(new Bx { X = x, W = w, H = h, Sig = $"block,{a},{b},{right},{round},{foot}" }).Draw = p =>
        {
            p.Area(Shape(w, h, round, right, foot), a, 1);
            p.Rect(right ? 0 : wide, 0, Trim, h, b, 1);
        };
    }
    // With both upper corners round
    internal static float[] Crown(float w, float h, float round)
    {
        var o = new List<float> { 0, h }; const int n = 5; if (round <= 0) { o.AddRange(new[] { 0f, 0, w, 0 }); } else for (int i = 0; i <= 2 * n + 1; i++) { bool right = i > n; double q = Math.PI / 2 * (right ? i - n - 1 : i) / n; float a = round * (float)(right ? Math.Sin(q) : Math.Cos(q)), b = round * (float)(right ? Math.Cos(q) : Math.Sin(q)); o.Add(right ? w - round + a : round - a); o.Add(round - b); }
        o.Add(w); o.Add(h); return o.ToArray();
    }
    // A block with its outer corners round
    internal static float[] Shape(float w, float h, float round, bool right, bool foot)
    {
        var o = new List<float>(); void At(float x, float y) { o.Add(right ? w - x : x); o.Add(y); }
        const int n = 5; float low = foot ? round : 0;
        if (low > 0) for (int i = 0; i <= n; i++) { double q = Math.PI / 2 * i / n; At(low - low * (float)Math.Sin(q), h - low + low * (float)Math.Cos(q)); } else At(0, h);
        if (round > 0) for (int i = 0; i <= n; i++) { double q = Math.PI / 2 * i / n; At(round - round * (float)Math.Cos(q), round - round * (float)Math.Sin(q)); } else At(0, 0);
        At(w, 0); At(w, h);
        return o.ToArray();
    }

    // ---- the stage ---------------------------------------------------------------------------------------------------------------------------

    private static void Stage(Bx page, HomeFacts f, Cell c)
    {
        const float rib = 74, mid = 270;
        var t = page.Add(new Bx { Key = "stage", X = c.X, Y = c.Y, W = c.W, H = c.H, Fill = Ground, Edge = Edge, Round = 8 });
        float w = c.W - 2, h = c.H - 2, band = h - rib;
        int face = f.Face;
        bool alone = face == 2 && f.New.Count > 0 || face != 1 && !f.Opp.Team.Is;
        var (left, right) = alone ? (f.Us, null) : Sides(f, face == 1 ? f.Last : f.Next);
        Fields(t, w, band, StageField(w), left, right, 7, false);
        Team(t, f, left, 0, StageField(w), band, false, face);
        if (!alone) Team(t, f, right, w - StageField(w), StageField(w), band, true, face);
        else if (face == 2) Newcomers(t, f, w, band);
        Middle(t, f, w / 2 - mid, 2 * mid, band, face);
        Ribbon(t, f, band, w, rib);
    }

    // The home side at the left, as FM writes a match and as its pop-up has it (0.48.0: 2 - 1 on the page, 1 - 2 in the pop-up)
    internal static (HomeSide Left, HomeSide Right) Sides(HomeFacts f, Game g) => g is { Away: true } ? (f.Opp, f.Us) : (f.Us, f.Opp);

    private const float StageEdge = 28;
    private static float StageBadge(float h) => Math.Min(170, h - 66);
    private static float StageField(float w) => R(w * 0.35f);

    private static void Team(Bx t, HomeFacts f, HomeSide s, float x, float w, float h, bool right, int face)
    {
        if (!s.Team.Is) return;
        const float edge = StageEdge; float d = StageBadge(h), tx = edge + d + 24, tw = w - tx - 14;
        float At(float from, float wide) => right ? x + w - from - wide : x + from;
        sbyte al = right ? (sbyte)1 : (sbyte)-1;
        t.Add(new Bx { X = At(edge, d), Y = R((h - d) / 2) + (right ? 8 : 0), W = d, H = d, Badge = s.Team });
        var (name, z) = Name(s.Team, tw, 46);
        bool form = s.Form.Count > 0 || s.Place != "", them = s == f.Opp, low = face == 0 && (s.Out.Count > 0 || them && f.KeyMan.Is);
        float high = 62 + (form ? 38 : 0) + (low ? 40 : 0), y = R((h - high) / 2);
        Big(t, At(tx, tw), y + (62 - z * 1.4f) / 2, tw, name, z, White, al);
        y += 64;
        if (form)
        {
            const float sq = 25; float fw = FormW(s.Form, sq), sw = s.Place == "" ? 0 : Wide(s.Place, 14.5f) + 6, pw = 12 + fw + (fw > 0 && sw > 0 ? 12 : 0) + sw + (sw > 0 ? 4 : 0);
            var p = Plate(t, At(tx, pw), y, pw, 34);
            Form(p, right ? pw - 6 - fw : 6, 4.5f, sq, s.Form);
            if (sw > 0) T(p, right ? 10 : pw - sw - 4, 6.5f, sw, s.Place, 14.5f);
            y += 40;
        }
        if (!low) return;
        float left = tx, room = tw;
        if (them && f.KeyMan.Is && f.KeySaid != "")
        {
            string said = $"{f.KeyMan.Name}, {f.KeySaid}";
            string shortly = $"{Family(f.KeyMan.Name)}, {f.KeySaid}";
            if (Wide(said, 14) > room * 0.62f) said = shortly;
            float pw = Math.Min(room, 5 + 28 + 9 + Wide(said, 14) + 12);
            var p = Plate(t, At(left, pw), y, pw, 34);
            p.Add(new Bx { X = 5, Y = 3, W = 28, H = 28, Face = f.KeyMan });
            T(p, 42, 7, pw - 48, said, 14);
            p.Add(new Bx { W = pw, H = 34, TipTitle = f.KeyMan.Name, Tip = new() { ("Top for", f.KeySaid) }, Card = () => ManCard(f.KeyMan, $"{f.KeySaid} for {Or(s.Team.Brief, s.Team.Name)}") });
            left += pw + 9; room -= pw + 9;
        }
        Missing(t, s, room, y, (w1) => At(left, w1));
    }

    // Who can't play: as many whole names as there is room for, then how many more
    internal static void Missing(Bx t, HomeSide s, float room, float y, Func<float, float> at)
    {
        var all = s.Out.Where(o => o.State != 2).Concat(s.Out.Where(o => o.State == 2)).ToList();
        if (all.Count == 0 || room < 90) return;
        const float z = 14; string said = "";
        for (int n = all.Count; n >= 0; n--)
        {
            said = string.Join(", ", all.Take(n).Select(o => Surname(o)));
            if (n < all.Count) said += n == 0 ? $"{all.Count} out" : $" and {all.Count - n} more";
            if (Wide(said, z) + 48 <= room) break;
        }
        float pw = Math.Min(room, Wide(said, z) + 48);
        var p = Plate(t, at(pw), y, pw, 34);
        ReportPlan.Cross(p, 9, 9, 16, Loss);
        T(p, 34, 7, pw - 40, said, z);
        p.Add(new Bx { W = pw, H = 34, TipTitle = "Unavailable", Tip = all.Select(o => (o.Name, o.Said)).ToList(), Card = () => OutCard(s) });
    }
    internal static string Surname(Absent a) => a.State == 0 ? a.Name : Family(a.Name);
    // "Sem van der Laan": van der Laan
    internal static string Family(string name) { int at = (name ?? "").IndexOf(' '); return at < 0 ? name ?? "" : name.Substring(at + 1); }

    // "2nd in the Eredivisie": no competition of FM's with "the" or a year in its name is given another
    private static string The(string comp) => comp.StartsWith("The ", StringComparison.OrdinalIgnoreCase) ? comp : "the " + comp;

    internal static string InDays(HomeFacts f)
    {
        var g = f.Next;
        if (g == null) return "";
        int n = f.Until(g);
        return n == 0 ? "Today" : n == 1 ? "Tomorrow" : n > 0 && n < 400 ? $"In {n} days" : f.Days;
    }

    // What is left of the transfer money, and how much of the wage money is in use, as parts of the whole
    internal static (double Left, double Used) Parts(double available, double spent, double room, double paid)
    {
        double Part(double a, double b) => double.IsNaN(a) || double.IsNaN(b) || Math.Max(a, 0) + b <= 0 ? double.NaN : b / (Math.Max(a, 0) + b);
        double s = Part(available, Math.Abs(spent));
        return (double.IsNaN(s) ? double.NaN : 1 - s, Part(room, Math.Abs(paid)));
    }

    private static readonly string[] Months = { "", "January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December" };
    // "Eredivisie at Euroborg. You won the last one 2 - 1, on 1 May."
    internal static (string Where, string Before) About(HomeFacts f)
    {
        var g = f.Next;
        if (g == null) return ("", "");
        string where = g.Comp.Name + (g.Ground != "" ? $" at {g.Ground}" : g.Home ? " at home" : g.Neutral ? " on neutral ground" : " away");
        string before = "";
        if (f.Meeting is { Score: not "" } m && m.Result != 2)
        {
            var (y, mo, d) = TransferPlan.DateOf(m.Day);
            string turned = string.Join(" - ", m.Score.Split(" - ").Reverse());
            before = (m.Result > 0 ? $"Last meeting: won {m.Score}" : m.Result < 0 ? $"Last meeting: lost {m.Score}" : $"Last meeting: {m.Score}")
                   + (y == 0 ? "" : y == f.Today.Y || f.Today.Y == 0 ? $", on {d} {Months[mo]}" : $", on {d} {Months[mo]} {y}");
        }
        return (where.Trim(), before);
    }

    private static void Middle(Bx t, HomeFacts f, float x, float w, float h, int face)
    {
        void Line(float y, string s, float size, uint ink, bool bold = false) => ReportPlan.Fit(t, x + 10, y, w - 20, s, size, ink, bold, 0);
        if (face == 1)
        {
            var g = f.Last;
            var men = Shown(f.Made, w - 10, out float wide);
            float y = R((h - (men.Count > 0 ? 186 : 118)) / 2);
            Big(t, x, y, w, DayRule.Score(g), 64, White, 0);
            Line(y + 88, $"{(f.Until(g) == 0 ? "Today" : "Yesterday")} in {The(g.Comp.Name)}", 15.5f, Soft);
            float px = x + (w - wide) / 2;
            foreach (var m in men) px += Person(t, m, px, y + 128, 56) + 10;
            return;
        }
        var next = f.Next;
        if (next == null)
        {
            if (f.Settled) { Big(t, x, h / 2 - 44, w, "No fixture scheduled", 40, White, 0); if (f.Window != "") Line(h / 2 + 22, f.Window, 15, Soft); }
            return;
        }
        var (where, before) = About(f);
        string day = ReportPlan.When(next);
        if (face == 2)
        {
            float y = R((h - 156) / 2);
            Big(t, x, y, w, InDays(f), 58, White, 0);
            bool first = f.Last == null || f.Until(f.Last) < -45;
            Line(y + 80, first ? "Your first match of the season" : $"Your next match, {(next.Home ? "at home to" : next.Neutral ? "against" : "away to")} {next.Opp.Name}", 19, White, true);
            Line(y + 108, first ? $"{day}, {(next.Home ? "at home to" : next.Neutral ? "against" : "away to")} {next.Opp.Name}" : day, 15, Soft);
            if (f.Window != "") Line(y + 132, f.Window, 15, Soft);
        }
        else
        {
            // one line where both fit, else two
            string one = before == "" ? where : $"{where}. {before}.";
            bool two = before != "" && Wide(one, 14) > w - 20;
            // a ground or a competition with a very long name: what fits whole
            if (two && Wide(where, 12.5f) > w - 20) where = Wide(next.Comp.Name, 12.5f) > w - 20 ? next.Ground : next.Comp.Name;
            float y = R((h - (two ? 200 : 178)) / 2);
            Big(t, x, y, w, InDays(f), 58, White, 0);
            Line(y + 78, day, 20, White, true);
            Line(y + 108, two ? where : one, 15, Soft);
            if (two) Line(y + 130, before, 15, Soft);
            float by = y + (two ? 164 : 142);
            const float a = 160, b = 88;
            Press(t, x + (w - a - b - 12) / 2, by, a, 34, "Opposition report", "go:report", true);
            Press(t, x + (w - a - b - 12) / 2 + a + 12, by, b, 34, "Tactics", "go:tactics", false);
        }
    }

    // As many as fit beside each other
    private static List<HomeMan> Shown(List<HomeMan> all, float room, out float wide)
    {
        var o = new List<HomeMan>(); wide = 0;
        foreach (var m in all.Where(m => m.P.Is))
        {
            float w = PersonW(m) + (o.Count > 0 ? 10 : 0);
            if (wide + w > room || o.Count == 3) break;
            o.Add(m); wide += w;
        }
        return o;
    }
    private static string Known(HomeMan m) => Wide(m.P.Name, 15, true) > 190 ? ManagerPlan.Short(m.P.Name, 1) : m.P.Name;
    private static float PersonW(HomeMan m) => 66 + Math.Max(Wide(Known(m), 15, true), Wide(m.Said, 14)) + 14;
    private static float Person(Bx t, HomeMan m, float x, float y, float h, float w = 0)
    {
        if (w == 0) w = PersonW(m);
        var p = Plate(t, x, y, w, h);
        p.Add(new Bx { X = 7, Y = (h - 44) / 2, W = 44, H = 44, Face = m.P });
        ReportPlan.Fit(p, 61, h / 2 - 22, w - 67, Known(m), 15, White, true, -1, m.P);
        ReportPlan.Fit(p, 61, h / 2, w - 67, m.Said, 14, Soft);
        return w;
    }

    private static void Newcomers(Bx t, HomeFacts f, float w, float h)
    {
        var men = f.New.Where(m => m.P.Is).Take(2).ToList();
        if (men.Count == 0) return;
        float pw = Math.Min(420, men.Max(PersonW)), y = R((h - 28 - men.Count * 66) / 2) + 8, x = w - 30 - pw;
        T(t, x, y, pw, "Recent signings", 14, Soft);
        for (int i = 0; i < men.Count; i++) Person(t, men[i], x, y + 28 + i * 66, 58, pw);
    }

    // The last three and the next seven
    internal static List<Game> Run(HomeFacts f)
    {
        var over = f.Games.Where(g => g.Over).TakeLast(3).ToList();
        return over.Concat(f.Games.Where(g => !g.Over).Take(10 - over.Count)).ToList();
    }

    // The match itself in FM's Fixture Schedule (FixtureOpen), by its day
    internal const string Fixture = "go:fixture:";
    internal static string ToFixture(Game g) => ClubRead.DayNumber(g.Day) is > 0 and var day ? Fixture + day.ToString(Inv) : "go:fixtures";

    // Which of FM's rows is of that day; null: one that hasn't said its day
    internal static int RowOn(IReadOnlyList<string> days, int day) { for (int i = 0; day > 0 && i < days.Count; i++) if (days[i] != null && ClubRead.DayNumber(days[i]) == day) return i; return -1; }

    private static void Ribbon(Bx t, HomeFacts f, float y, float w, float h)
    {
        var b = t.Add(new Bx { Y = y, W = w, H = h, Fill = Olr.Deep, FillA = 0.94f, Round = 7 });
        b.Add(new Bx { W = w, H = 8, Fill = Olr.Deep });
        Hair(b, 0, 0, w, 0.12f);
        var all = Run(f);
        if (all.Count == 0) { T(b, 0, h / 2 - 10, w, f.Settled ? "No matches arranged yet" : "", 14, Soft, false, 0); return; }
        float cw = w / Math.Max(8, all.Count);
        // how the played ones went, along the bottom, inside the row's round corners
        var strips = b.Add(new Bx { W = w, H = h, Round = 7, Clip = true });
        var next = f.Next;
        for (int i = 0; i < all.Count; i++)
        {
            var g = all[i];
            float x = R(i * cw), iw = R((i + 1) * cw) - x;
            var c = b.Add(new Bx { X = x, W = iw, H = h });
            if (g == next) c.Add(new Bx { Y = 1, W = iw, H = h - 2, Fill = Now });
            if (i > 0) c.Add(new Bx { W = 1, H = h, Fill = Line, FillA = 0.11f });
            if (g.Over && g.Result != 2) strips.Add(new Bx { X = x, Y = h - 3, W = iw, H = 3, Fill = Results[Math.Clamp(g.Result, -1, 1) + 1] });
            CompSitePlan.Badge(c, 13, h / 2, 34, g.Opp);
            CompSitePlan.Club(c, 57, h / 2 - 10, iw - 62, g.Opp, 14.5f, false, -1, White, true);
            string when = $"{(g == next ? ReportPlan.ShortWhen(g.Day) : ClubRead.ShortDay(g.Day))} {g.Place}", what = g.Over ? Or(DayRule.Score(g)) : g.Time;
            float ww = Wide(when, 13.5f) + 5;
            T(c, 57, h / 2 + 2, ww, when, 13.5f, Soft);
            ReportPlan.Fit(c, 57 + ww, h / 2 + 2, iw - 59 - ww, what, 13.5f, White, true);
            c.Add(new Bx { W = iw, H = h, Do = ToFixture(g), Lit = true, TipTitle = g.Opp.Name, Tip = Told(f, g), Card = () => MatchCard(f, g) });
        }
    }
    private static List<(string, string)> Told(HomeFacts f, Game g) => new[]
    {
        ("When", ReportPlan.When(g)), ("Where", g.Neutral ? "Neutral ground" : g.Home ? "Home" : "Away"), ("Competition", g.Comp.Name), ("Score", g.Over ? DayRule.Score(g) : ""), ("Ground", g.Ground),
    }.Concat(Known(f, g).Select(s => ("", s))).Where(q => q.Item2 != "").ToList();

    // ---- Front page: the match as a card ----------------------------------------------------------------------------------------------------

    private static void Card(Bx page, HomeFacts f, Cell c)
    {
        int face = f.Face; bool last = face == 1;
        var g = last ? f.Last : f.Next;
        var t = TileAt(page, "stage", c.X, c.Y, c.W, c.H, last ? "Last match" : "Next match");
        float w = c.W - 2, foot = 50, h = c.H - 2 - HeadH - foot;
        var b = t.Add(new Bx { Y = HeadH, W = w, H = h, Fill = Ground });
        bool two = f.Opp.Team.Is;
        const float sq = 21;
        float d = Math.Min(96, h - 58), y = R((h - d - 34) / 2), fw = 5 * (sq + 4) - 4;
        float cx = Math.Max(14, 14 + (fw + 12 - d) / 2), block = 2 * cx + d;
        var (left, right) = two ? Sides(f, g) : (f.Us, null);
        Fields(b, w, h, block, left, right, 0, false);
        if (left.Team.Is) b.Add(new Bx { X = cx, Y = y, W = d, H = d, Badge = left.Team });
        if (two && right.Team.Is) b.Add(new Bx { X = w - cx - d, Y = y, W = d, H = d, Badge = right.Team });
        void Five(HomeSide s, bool right)
        {
            if (s.Form.Count == 0) return;
            float pw = FormW(s.Form, sq) + 12, px = cx + (d - pw) / 2;
            Form(Plate(b, right ? w - px - pw : px, y + d + 8, pw, 31), 6, 5, sq, s.Form);
        }
        Five(left, false); if (two) Five(right, true);
        float mx = block + Trim + 6, mw = w - mx - (two ? mx : 14);
        if (g == null) { T(b, mx, h / 2 - 12, mw, f.Settled ? "No fixture scheduled" : "", 14, Soft, false, 0); return; }
        string big = last ? DayRule.Score(g) : InDays(f), under = last ? f.Until(g) == 0 ? "Today" : "Yesterday" : Brief(g);
        float z = 38; while (z > 20 && Slim(big, z) > mw) z--;
        Big(b, mx, y + 6 + (53 - z * 1.4f) / 2, mw, big, z, White, 0);
        ReportPlan.Fit(b, mx - 6, y + 60, mw + 12, under, 15, White, true, 0);
        const float bw = 158;
        float fy = HeadH + h;
        Hair(t, 0, fy, w, 0.12f);
        string where = string.Join(", ", new[] { g.Neutral ? "Neutral ground" : g.Home ? "Home" : "Away", g.Ground != "" && !last ? g.Ground : g.Comp.Name }.Where(s => s != ""));
        float lw = w - bw - 38;
        if (Wide(where, 12) > lw) where = g.Neutral ? "Neutral ground" : g.Home ? "Home" : "Away";
        ReportPlan.Fit(t, 16, fy + 15, last ? w - 32 : lw, where, 14.5f);
        t.Add(new Bx { X = 0, Y = HeadH, W = w, H = h, TipTitle = g.Away ? $"{g.Opp.Name} v {f.Us.Team.Name}" : $"{f.Us.Team.Name} v {g.Opp.Name}", Tip = Told(f, g), Card = () => MatchCard(f, g) });
        if (!last) Press(t, w - bw - 12, fy + 8, bw, 34, "Opposition report", "go:report", true);
    }
    // FM's list of a played match says that somebody scored, not how often: where that isn't known from the match itself, no number
    internal static string Scored(int? n) => n == null ? "Scored, " : n == 1 ? "1 goal, " : $"{n} goals, ";
    // "Sun 9 Oct, 16:45"
    internal static string Brief(Game g)
    {
        var (y, m, d) = TransferPlan.DateOf(g.Day);
        return y == 0 ? g.Day : $"{new DateTime(y, m, d).DayOfWeek.ToString().Substring(0, 3)} {d} {Months[m].Substring(0, 3)}{(g.Time == "" ? "" : ", " + g.Time)}";
    }

    // ---- the table ---------------------------------------------------------------------------------------------------------------------------

    // At most so many rows, the ones around yours in a longer table
    internal static List<CompRow> Near(List<CompRow> all, int most)
    {
        if (all.Count <= most) return all;
        int us = Math.Max(0, all.FindIndex(r => r.Ours)), from = Math.Clamp(us - most / 2, 0, all.Count - most);
        return all.GetRange(from, most);
    }

    internal static void Aside(Bx t, float w, string title, string s, string act = null)
    {
        if (s == "") return;
        float from = 16 + Wide(title, 16, true) + 20, room = w - 18 - from, z = 13;
        ReportPlan.Small(s, room, ref z);
        var b = T(t, from, (HeadH - z * 1.4f) / 2 - 0.5f, room, s, z, Soft, false, 1);
        if (act != null) { b.Do = act; b.Lit = true; }
    }

    private static void Table(Bx page, HomeFacts f, Cell c)
    {
        const string title = "League table";
        var t = TileAt(page, "table", c.X, c.Y, c.W, c.H, title, "go:table");
        float w = c.W - 2, h = c.H - 2;
        Aside(t, c.W, title, f.League.Name);
        if (f.Table.Count == 0) { T(t, 16, h / 2, w - 32, f.Settled ? "No table yet" : "", 14, Soft, false, 0); return; }
        const float head = 24, pad = 16;
        var rows = Near(f.Table, 24);
        float row = Math.Min(40, (h - HeadH - head - 6) / rows.Count), z = Math.Min(14.5f, row * 0.56f), badge = Math.Min(24, row - 4);
        float[] cols = { 38, 48, 46 }; string[] heads = { "Pld", "GD", "Pts" };
        float hx = w - pad, nx = 62 + badge + 9;
        T(t, 62, HeadH + 4, 80, "Team", 12.5f, Mute);
        for (int i = 2; i >= 0; i--) { hx -= cols[i]; T(t, hx, HeadH + 4, cols[i], heads[i], 12.5f, Mute, false, 1); }
        for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i]; bool opp = !r.Ours && f.Opp.Team.Is && r.Team.Name == f.Opp.Team.Name;
            var b = t.Add(new Bx { Y = HeadH + head + i * row, W = w, H = row });
            if (r.Ours) { b.Fill = UsMark; b.FillA = UsWash; } else if (opp) b.Fill = Theirs; else if (i % 2 == 1) { b.Fill = White; b.FillA = 0.02f; }
            if (CompSitePlan.ZoneInk(r.Zone) is { } zone) b.Add(new Bx { W = 3, H = row, Fill = zone });
            float mid = row / 2; bool strong = r.Ours || opp;
            CompSitePlan.At(b, 8, mid, 27, r.Pos > 0 ? r.Pos.ToString(Inv) : "", z, White, true, 1);
            CompSitePlan.Moved(b, 43, mid, r.Move);
            CompSitePlan.Badge(b, 62, mid, badge, r.Team);
            var (name, nz) = CompSitePlan.NameFor(r.Team, w - pad - cols.Sum() - nx - 4, z, strong);
            T(b, nx, mid - nz * 0.7f, w - pad - cols.Sum() - nx - 4, name, nz, r.Ours ? UsInk : strong ? White : Txt, strong, -1, r.Team);
            float at = w - pad;
            string[] v = { r.Played, r.Diff, r.Points };
            for (int k = 2; k >= 0; k--) { at -= cols[k]; CompSitePlan.At(b, at, mid, cols[k], v[k], z, k == 2 ? White : strong ? Txt : Soft, k == 2, 1); }
        }
    }

    // ---- your players --------------------------------------------------------------------------------------------------------------------------

    private const string Yours = "Your players";
    private static List<HomeLead> Led(HomeFacts f) => f.Leads.Where(l => l.P.Is && l.Value != "").Take(5).ToList();

    internal static void Ringed(Bx p, float x, float y, float d, Named who, uint ring, float rim)
    {
        p.Add(new Bx { X = x, Y = y, W = d, H = d, Fill = ring, Round = d / 2 });
        p.Add(new Bx { X = x + rim, Y = y + rim, W = d - 2 * rim, H = d - 2 * rim, Fill = Olr.Lifted, Round = d / 2 - rim });
        p.Add(new Bx { X = x + rim, Y = y + rim, W = d - 2 * rim, H = d - 2 * rim, Face = who });
    }

    private static void Players(Bx page, HomeFacts f, Cell c)
    {
        var t = TileAt(page, "players", c.X, c.Y, c.W, c.H, Yours, "go:squad");
        Aside(t, c.W, Yours, "This season");
        float w = c.W - 2, h = c.H - 2 - HeadH;
        var all = Led(f);
        if (all.Count == 0) { T(t, 16, HeadH + h / 2 - 10, w - 32, f.Settled ? "No appearances yet this season" : "", 14, Soft, false, 0); return; }
        float bw = all.Count == 1 ? w : R(w * 0.355f);
        var top = all[0];
        var b = t.Add(new Bx { Y = HeadH, W = bw, H = h, Fill = Tint(f.Colour, 0.2) });
        bool hurt = top.Note != ""; float under = hurt ? 74 : 54, d = Math.Min(86, h - under - 20), y = R((h - d - under) / 2);
        Ringed(b, (bw - d) / 2, y, d, top.P, Accent(f.Colour), 3);
        Who(b, 6, y + d + 5, bw - 12, top.P, 16);
        float vw = Slim(top.Value, 21) + 6, lw = Wide(top.What, 14) + 8, x = (bw - vw - lw) / 2;
        T(b, x, y + d + 31, lw, top.What, 14, Soft);
        Big(b, x + lw, y + d + 26, vw, top.Value, 21, top.Ink ?? White);
        if (hurt) OutFor(b, 6, y + d + 54, bw - 12, top, 0);
        float rh = h / (all.Count - 1);                    // as many as FM has leaders for: they share the room
        for (int i = 1; i < all.Count; i++)
        {
            var l = all[i];
            var r = t.Add(new Bx { X = bw, Y = HeadH + (i - 1) * rh, W = w - bw, H = rh });
            if (i > 1) Hair(r, 0, 0, r.W, 0.09f);
            float face = Math.Min(46, rh - 8), mid = rh / 2, big = Slim(l.Value, 29) + 6;
            r.Add(new Bx { X = 16, Y = mid - face / 2, W = face, H = face, Face = l.P });
            Player2(r, 16 + face + 12, mid - 20, r.W - face - 44 - big - 10, l.P, 15);
            float tx = 16 + face + 12, tw = r.W - face - 44 - big, said = l.Note == "" ? tw : Math.Min(tw, Wide(l.What, 13.5f) + 10);
            T(r, tx, mid, said, l.What, 13.5f, Soft);
            if (l.Note != "") OutFor(r, tx + said, mid, tw - said, l, -1);
            Big(r, r.W - 18 - big, mid - 20.5f, big, l.Value, 29, l.Ink ?? White, 1);
        }
    }
    // How long an injured player is out, in red; "Injured" where that doesn't fit, with the time in its hover. The hover is on these words
    // alone: over the whole player it would take the mouse from the name and its icon.
    private static void OutFor(Bx p, float x, float y, float w, HomeLead l, sbyte align)
    {
        string s = Wide(l.Note, 13.5f) <= w ? l.Note : Wide("Injured", 13.5f) <= w ? "Injured" : "Out";
        var b = T(p, x, y, w, s, 13.5f, Olr.BadText, false, align);
        b.TipTitle = l.P.Name; b.Tip = new() { (l.What, l.Value), ("Injury", l.Note) }; b.Card = () => ManCard(l.P, $"{l.What} {l.Value}", l.Note);
    }
    // A name with FM's hover icon before it, in the middle of its room or from its left
    private static void Who(Bx p, float x, float y, float w, Named n, float size)
    {
        bool icon = n.Ref != null; float lead = icon ? FaceIcon + 5 : 0;
        string s = Fitted(n.Name, w - lead, size, true, true);
        while (size > 9 && Full(s, size, true) > w - lead) size -= 0.5f;
        float ww = Math.Min(w - lead, Full(s, size, true)), at = x + (w - lead - ww) / 2;
        if (icon) p.Add(new Bx { X = at, Y = y + size * 0.7f - 11, W = FaceIcon, H = 22, Icon = n });
        T(p, at + lead, y, ww, s, size, White, true, -1, n);
    }
    private static void Player2(Bx p, float x, float y, float w, Named n, float size)
    {
        bool icon = n.Ref != null; float lead = icon ? FaceIcon + 5 : 0;
        if (icon) p.Add(new Bx { X = x, Y = y + size * 0.7f - 11, W = FaceIcon, H = 22, Icon = n });
        string s = Fitted(n.Name, w - lead, size, true, true); float was = size;
        while (size > 8 && Full(s, size, true) > w - lead) size -= 0.5f;
        T(p, x + lead, y + (was - size) * 0.7f, w - lead, s, size, White, true, -1, n);
    }

    private static void Row(Bx page, HomeFacts f, Cell c)
    {
        var t = TileAt(page, "players", c.X, c.Y, c.W, c.H, Yours, "go:squad");
        Aside(t, c.W, Yours, "This season");
        float w = c.W - 2, h = c.H - 2 - HeadH;
        var all = Led(f);
        if (all.Count == 0) { T(t, 16, HeadH + h / 2 - 10, w - 32, f.Settled ? "No appearances yet this season" : "", 14, Soft, false, 0); return; }
        float pw = w / Math.Max(3, all.Count);
        for (int i = 0; i < all.Count; i++)
        {
            var l = all[i]; float x = R(i * pw), iw = R((i + 1) * pw) - x;
            var b = t.Add(new Bx { X = x, Y = HeadH, W = iw, H = h, Fill = Tint(f.Colour, i == 0 ? 0.2 : 0.06) });
            if (i > 0) b.Add(new Bx { W = 1, H = h, Fill = Line, FillA = 0.11f });
            float d = Math.Min(82, h - 66), under = 28 + (l.Note != "" ? 20 : 0), y = R((h - d - 8 - under) / 2);
            float vw = Math.Max(Slim(l.Value, 40), Wide(l.What, 14)) + 4, gap = 14, at = Math.Max(6, (iw - d - gap - vw) / 2);
            Ringed(b, at, y, d, l.P, i == 0 ? Accent(f.Colour) : Olr.EdgeStrong, i == 0 ? 3 : 2);
            Big(b, at + d + gap, y + d / 2 - 44, Math.Min(vw, iw - at - d - gap), l.Value, 40, l.Ink ?? White);
            ReportPlan.Fit(b, at + d + gap, y + d / 2 + 10, Math.Min(vw, iw - at - d - gap), l.What, 14, Soft);
            Who(b, 6, y + d + 8, iw - 12, l.P, 15.5f);
            if (l.Note != "") ReportPlan.Fit(b, 6, y + d + 32, iw - 12, l.Note, 13.5f, Olr.BadText, false, 0);
        }
    }

    // ---- the week -----------------------------------------------------------------------------------------------------------------------------

    // The kind of a training session, by its name or FM's category: 0 other, 1 fitness, 2 tactics, 3 attack, 4 defence, 5 set pieces, 6 rest and
    // travel, 7 a match, 8 goalkeeping and technique
    internal static int KindOf(string name, string category = "")
    {
        string s = $"{name} {category}".ToLowerInvariant();
        bool Has(params string[] w) => w.Any(s.Contains);
        if (Has("set piece", "corner", "free kick", "penalt")) return 5;
        if (Has("rest", "recovery", "travel", "day off", "holiday", "community", "bonding")) return 6;
        if (Has("defen", "out of possession", "engagement", "pressing", "press ", "ground def", "aerial def")) return 4;
        if (Has("attack", "chance", "finish", "possession", "transition", "wings", "overlap", "build up", "build-up", "final third", "direct", "patient")) return 3;
        if (Has("tactic", "match prep", "teamwork", "shadow", "preview", "review", "practice")) return 2;
        if (Has("physical", "gym", "endurance", "resistance", "quickness", "fitness")) return 1;
        if (Has("goalkeep", "handling", "shot stopping", "technique", "ball ")) return 8;
        return 0;
    }
    private static readonly uint[] Kinds = { Olr.Dim, 0xC0566A, 0x9A5FC0, 0x2F9E6B, 0x2B8C9E, 0x3F7BD0, Olr.Dim, 0x3F6690, 0xB07A3A };

    // The name in the room, whole (the owner's picture of 0.18.0 had "Chance", "Out" and "In" for names of two and three words, which say
    // nothing): on one line, else on two, else smaller
    private static void Session(Bx b, float w, float h, HomeSession s, bool passed)
    {
        uint ink = passed ? Olr.Soft : White; float room = w - 4, most = Math.Min(13, h / 1.4f);
        float z = most; while (z > 11 && Wide(s.Name, z) > room) z -= 0.5f;
        if (Wide(s.Name, z) <= room) { T(b, 0, (h - z * 1.4f) / 2, w, s.Name, z, ink, false, 0); return; }
        var words = s.Name.Split(' ');
        for (z = Math.Min(12, h / 2.6f); words.Length > 1 && z >= 7.5f; z -= 0.5f)
            for (int n = words.Length - 1; n > 0; n--)
            {
                string one = string.Join(" ", words.Take(n)), two = string.Join(" ", words.Skip(n));
                if (Wide(one, z) > room || Wide(two, z) > room) continue;
                if (z < 9 && Three(b, w, h, words, room, z, ink)) return;
                float step = z * 1.2f, y = (h - step - z * 1.4f) / 2;
                T(b, 0, y, w, one, z, ink, false, 0); T(b, 0, y + step, w, two, z, ink, false, 0);
                return;
            }
        if (Three(b, w, h, words, room, 7, ink)) return;
        z = Math.Min(11, h / 1.4f); while (z > 7 && Wide(s.Name, z) > room) z -= 0.25f;
        T(b, 0, (h - z * 1.4f) / 2, w, s.Name, z, ink, false, 0);
    }

    // On three lines, where that has larger letters than `over`: at 16:9 "Out Of Possession Shape" was half as high as its neighbours, and a longer one cut
    private static bool Three(Bx b, float w, float h, string[] words, float room, float over, uint ink)
    {
        for (float z = Math.Min(11, h / 3.8f); words.Length > 2 && z > over; z -= 0.5f)
            for (int n = words.Length - 2; n > 0; n--)
                for (int m = words.Length - n - 1; m > 0; m--)
                {
                    var lines = new[] { string.Join(" ", words.Take(n)), string.Join(" ", words.Skip(n).Take(m)), string.Join(" ", words.Skip(n + m)) };
                    if (lines.Any(l => Wide(l, z) > room)) continue;
                    float step = z * 1.2f, y = (h - 2 * step - z * 1.4f) / 2;
                    for (int i = 0; i < 3; i++) T(b, 0, y + i * step, w, lines[i], z, ink, false, 0);
                    return true;
                }
        return false;
    }

    private static void Week(Bx page, HomeFacts f, Cell c)
    {
        var t = TileAt(page, "week", c.X, c.Y, c.W, c.H, "This week", "go:training");
        float w = c.W - 2, h = c.H - 2 - HeadH;
        if (f.Week.Count == 0) return;                      // FM's own stands here when nothing comes
        var days = f.Week.Take(7).ToList();
        float cw = w / days.Count, head = h > 150 ? 32 : 25;
        for (int i = 0; i < days.Count; i++)
        {
            var d = days[i]; float x = R(i * cw), iw = R((i + 1) * cw) - x;
            var b = t.Add(new Bx { X = x, Y = HeadH, W = iw, H = h });
            if (d.Today) b.Add(new Bx { W = iw, H = h, Fill = Now, Round = i is 0 or 6 ? 6 : 0 });
            ReportPlan.Fit(b, 2, (head - 19) / 2, iw - 4, d.Today ? "Today" : $"{d.Name} {d.No}".Trim(), 13.5f, d.Today ? White : Soft, true, 0);
            var all = d.Sessions.Take(4).ToList();
            float sh = (h - head - 6) / Math.Max(3, all.Count);
            for (int k = 0; k < all.Count; k++)
            {
                var s = all[k]; bool game = s.Kind == 7;
                var q = b.Add(new Bx { X = 2, Y = head + k * sh, W = iw - 4, H = sh - 3, Fill = game && f.Opp.One != null && !d.Passed ? Mix(Colours(f.Opp).Item1, Olr.Well, 0.35) : Kinds[Math.Clamp(s.Kind, 0, 8)], FillA = game ? 1 : d.Passed ? 0.2f : 0.42f, Round = 4, TipTitle = d.Date, Tip = d.Sessions.Select(n => (n.Time, n.Name)).ToList(), Card = () => DayCard(f, d) });
                if (game && s.Team is { Is: true } && s.Time != "")
                {
                    float bd = Math.Min(26, q.H - 3), tw = Wide(s.Time, 13, true) + 4, from = (q.W - bd - 5 - tw) / 2;
                    q.Add(new Bx { X = from, Y = (q.H - bd) / 2, W = bd, H = bd, Badge = s.Team });
                    T(q, from + bd + 5, (q.H - 18.2f) / 2, tw, s.Time, 13, White, true);
                }
                else Session(q, q.W, q.H, s, d.Passed);
            }
        }
    }

    // ---- the club ------------------------------------------------------------------------------------------------------------------------------

    // The Data Hub's wheel without its words
    // lit: its slices light up under the mouse, the words and rows of that name with them (Bx.Glow)
    internal static void Wheel(Bx t, List<Spoke> s, float x, float y, float d, string lit = null)
    {
        int n = s.Count; float half = 180f / n - 1.6f, r = d / 2, core = r * 0.1f;
        var len = s.Select(q => double.IsNaN(q.Low) || double.IsNaN(q.High) ? 0.5f : ReportPlan.Along(q)).ToArray();
        var ink = len.Select(l => Scale.Band(l)).ToArray();
        bool median = s.All(q => !float.IsNaN(q.At));      // on the clubs' scale: their median, the half in every slice
        t.Add(new Bx
        {
            X = x, Y = y, W = d, H = d, Sig = median + string.Join(";", len.Select((l, i) => $"{l:0.00},{ink[i]}")), Glow = lit,
            Pie = lit == null ? null : new Pie { X = r, Y = r, Core = core, R = r - 1.3f, First = -180f / n, Keys = s.Select(q => q.Label).ToArray(), Ink = ink, Reach = len.Select(l => core + (r - 1 - core) * Math.Max(l, 0.08f)).ToArray() },
            Draw = p =>
            {
                WheelGround.Draw(p, r, r, r - 1.3f, n, 180f / n, core);
                for (int i = 0; i < n; i++)
                {
                    float q = core + (r - 1 - core) * Math.Max(len[i], 0.08f), a = i * 360f / n;
                    var v = new List<float> { r, r };
                    for (int k = 0; k <= 8; k++) { double g = (a - half + k * half / 4) * Math.PI / 180; v.Add(r + q * (float)Math.Sin(g)); v.Add(r - q * (float)Math.Cos(g)); }
                    p.Area(v.ToArray(), ink[i], 1);
                }
                if (!median) return;
                float ring = core + (r - 1 - core) * 0.5f; int dots = (int)(2 * Math.PI * ring / 4.8);
                for (int k = 0; k < dots; k++) { double g = 2 * Math.PI * (k + 0.5) / dots; p.Disc(r + ring * (float)Math.Sin(g), r - ring * (float)Math.Cos(g), 1.1f, White, 0.95f); }
            },
        });
    }

    private static void Money(Bx t, float x, float y, float w, string what, string v, string under, double part)
    {
        T(t, x, y, w, what, 14, Soft);
        float z = 26; while (z > 15 && Slim(v, z) > w) z--;
        Big(t, x, y + 18 + (36 - z * 1.4f) / 2, w, v, z);
        float by = y + 58;
        if (!double.IsNaN(part))
        {
            t.Add(new Bx { X = x, Y = by, W = w, H = 6, Fill = Olr.Picked, Round = 4 });
            float q = R(w * (float)Math.Clamp(part, 0, 1));
            if (q >= 6) t.Add(new Bx { X = x, Y = by, W = q, H = 6, Fill = Olr.Accent, Round = 4 });
            by += 10;
        }
        if (under != "") ReportPlan.Fit(t, x, by, w, under, 13, Mute);
    }

    private static void Club(Bx page, HomeFacts f, Cell c, bool tall)
    {
        var t = TileAt(page, "club", c.X, c.Y, c.W, c.H, "Club");
        float w = c.W - 2, h = c.H - 2 - HeadH;
        var spokes = f.Wheel.Where(s => !double.IsNaN(s.Value)).ToList();
        var (head, good, points) = ReportPlan.Told(f.Summary, f.Us.Team.Name, f.Wheel);
        
        uint ink = good > 0 ? Olr.Good : good < 0 ? Loss : Txt;
        bool wheel = spokes.Count >= 3, data = wheel || head != "", money = f.Transfer != "" || f.Wages != "";
        if (!data && !money) { T(t, 16, HeadH + h / 2 - 10, w - 32, f.Settled ? "No figures yet" : "", 14, Soft, false, 0); return; }
        const float block = 87;
        if (tall)
        {
            float top = money ? h - block - 24 : h, d = Math.Min(92, top - 20), tx = 16 + (wheel ? d + 16 : 0);
            if (wheel) Wheel(t, spokes, 16, HeadH + (top - d) / 2, d);
            if (data)
            {
                string say = head != "" ? head : "Your figures compared with the league";
                int n = Math.Min(2, ReportPlan.Lines(say, 16, w - tx - 14, true));
                string more = points.Count > 0 ? ReportPlan.Within(points[0], 13.5f, w - tx - 14, 2) : "Data Hub";
                int m = ReportPlan.Lines(more, 13.5f, w - tx - 14);
                float hh = ReportPlan.High(n, 16) + ReportPlan.High(m, 13.5f), y = HeadH + (top - hh) / 2;
                t.Add(new Bx { X = tx, Y = y, W = w - tx - 14, H = ReportPlan.High(n, 16), Text = say, Size = 16, Bold = true, Wrap = true, Ink = ink });
                t.Add(new Bx { X = tx, Y = y + ReportPlan.High(n, 16), W = w - tx - 14, H = ReportPlan.High(m, 13.5f), Text = more, Size = 13.5f, Wrap = true, Ink = Soft });
                t.Add(new Bx { X = 6, Y = HeadH + 4, W = w - 12, H = top - 8, Round = 6, Do = "go:datahub", Lit = true, TipTitle = "Data Hub", Tip = Says(points), Card = () => FiguresCard(f) });
            }
            if (!money) return;
            if (data) Hair(t, 16, HeadH + top, w - 32, 0.11f);
            Both(t, f, 16, HeadH + top + 11, w - 32);
            t.Add(new Bx { X = 6, Y = HeadH + top + 5, W = w - 12, H = h - top - 9, Round = 6, Do = "go:finances", Lit = true });
            return;
        }
        float dw = data ? money ? R(w * 0.375f) : w : 0, my = HeadH + (h - block) / 2;
        if (data)
        {
            float d = Math.Min(70, h - 16), tx = 14 + (wheel ? d + 12 : 0), tw = dw - tx - 10;
            if (wheel) Wheel(t, spokes, 14, HeadH + (h - d) / 2, d);
            string say = head != "" ? head : "Your figures";
            float z = 14.5f; while (z > 9 && (ReportPlan.Lines(say, z, tw, true) is var l && l > 3 || ReportPlan.High(l, z) + 24 > h)) z -= 0.5f;
            int n = ReportPlan.Lines(say, z, tw, true); float hh = ReportPlan.High(n, z) + 20;
            t.Add(new Bx { X = tx, Y = HeadH + (h - hh) / 2, W = tw, H = ReportPlan.High(n, z), Text = say, Size = z, Bold = true, Wrap = true, Ink = ink });
            T(t, tx, HeadH + (h + hh) / 2 - 20, tw, "Data Hub", 13.5f, Soft);
            t.Add(new Bx { X = 5, Y = HeadH + 4, W = dw - 10, H = h - 8, Round = 6, Do = "go:datahub", Lit = true, TipTitle = "Data Hub", Tip = Says(points), Card = () => FiguresCard(f) });
        }
        if (!money) return;
        if (data) t.Add(new Bx { X = dw, Y = HeadH + 12, W = 1, H = h - 24, Fill = Line, FillA = 0.11f });
        Both(t, f, dw + 17, my, w - dw - 17 - 16);
        t.Add(new Bx { X = dw + 6, Y = HeadH + 4, W = w - dw - 12, H = h - 8, Round = 6, Do = "go:finances", Lit = true });
    }
    private static List<(string, string)> Says(List<string> points) => points.Count > 0 ? points.Select(p => ("", p)).ToList() : new() { ("", "Opens the Data Hub") };
    private static void Both(Bx t, HomeFacts f, float x, float y, float w)
    {
        float half = f.Transfer != "" && f.Wages != "" ? R((w - 22) / 2) : w;
        if (f.Transfer != "") { Money(t, x, y, half, "Transfer budget", f.Transfer, f.Spent, f.TransferLeft); x += half + 22; }
        if (f.Wages != "") Money(t, x, y, half, "Wage budget", f.Wages, f.Paid, f.WagesUsed);
    }
}
