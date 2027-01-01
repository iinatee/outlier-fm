using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using static Outlier.Sheet;

namespace Outlier;

// For the build after 0.13 (owner 23 Dec 12:50: "Both league and cup competitions need an outlier overhaul, too."; 12:51 "Just needs to
// be a lot tidier."; 12:57 he chose "Build all as drawn": Fm Skin/screens/competitions/v1): a competition's own Overview as one page in
// the club overview's style. What it says (CompFacts) and what goes where (CompSitePlan); CompSite asks FM and shows it. No Unity or FM
// types here (tests: CompSitePlanTests.cs; pictures: tools/club-preview).
//
// Three pages: a league (or anything else decided in one table of up to 24), a cup with a table of more teams than that (two halves,
// nothing scrolls), and a cup of ties. The page takes the height it is given: the rows of every tile share what there is.

// A team's line in the table. Move: 1 up, -1 down since the last round; Zone: FM's number for what the place leads to, 0 none
internal sealed class CompRow
{
    public int Pos, Zone; public sbyte Move; public Named Team = new(); public bool Ours;
    public string Played = "", Won = "", Drawn = "", Lost = "", For = "", Against = "", Diff = "", Points = "";
    // the table's own page alone (CompTablePlan): the team's country and its three letters, FM's letter for what is decided, the last results, and the team's figures
    public Named Nation = new() { Kind = 3 }; public string Code = "", Fate = "", Form = ""; public double Xg = double.NaN, Xga = double.NaN, Ball = double.NaN, Clean = double.NaN, Yellow = double.NaN, Red = double.NaN;
}
internal sealed class CompZone { public int Id; public string Name = ""; }

// Somebody at the head of a list: a player or a team with one figure. Label: what the figure is, where every row has its own
internal sealed class CompLead { public Named Who = new(); public string Value = "", Label = ""; public double Rating = double.NaN; public bool Ours, Team; }
internal sealed class CompList { public string Title = "", Aside = ""; public bool In; public readonly List<CompLead> Rows = new(); }

internal sealed class CompGame { public Named Home = new(), Away = new(); public string Score = "", Time = "", Day = "", Round = ""; public bool Over; public int No; public Named Link = new(); }     // Link: the score as FM links it to its match

// A tie of a cup. Main and Under: what stands in the box between them (the score and what decided it, or the time and the day)
internal sealed class CompTie { public Named Home = new(), Away = new(); public Named HomeOf = new(), AwayOf = new(); public string Main = "", Under = "", Day = "", Time = ""; public bool Over, Ours, HomeIsOurs; public sbyte Won; public Named Link = new(); }
internal sealed class CompRound { public string Name = "", Said = ""; public int Count = -1; public bool In, Over; public readonly List<CompTie> Ties = new(); }

internal sealed class CompDeals { public Named Team = new(); public int In = -1, Out = -1; public double Net = double.NaN; public string NetSaid = ""; public bool Ours; }
internal sealed class CompBoss { public Named New = new(), Old = new(), Team = new(); public string Day = "", Why = ""; public bool Ours; }

// A story and what its picture is made of: somebody's face, or one or two badges, on a colour
internal sealed class CompStory { public string Title = "", Age = ""; public bool Opens; public Named Face = new(), One = new(), Two = new(); public uint? Colour; }

internal sealed class CompFacts
{
    public Named Comp = new() { Kind = 2 }, Place = new() { Kind = 3 }, Holder = new(), Us = new();
    public uint? Colour;
    public string Ranking = "", Teams = "", Reputation = "", Final = "", Hosts = "", Yours = "";
    public bool Settled;                       // FM has answered what it will: only then is anything said to be missing
    public bool Knockout;                      // decided by ties: rounds, no table
    public bool League;                        // a country's division
    public string TableTitle = "Table";
    public readonly List<CompRow> Table = new();
    public readonly List<CompZone> Zones = new();
    public readonly List<CompList> Players = new(), Clubs = new();   // five lists of three each
    public readonly List<CompList> Per90 = new();                    // with and without the ball, a row a measure: only your own division has them
    public CompList Best;                                            // the best team in each of some figures, under them
    public readonly List<CompGame> Games = new();
    public bool GamesIn, NewsIn, DealsIn, BossesIn;
    public readonly List<CompRound> Rounds = new(); public int Round;
    public string DealsN = "", Spent = "", Net = "", Window = "", WindowSaid = ""; public bool Shut, ShowBosses;
    public readonly List<CompDeals> Deals = new();
    public readonly List<CompBoss> Bosses = new();
    public readonly List<CompStory> News = new();
    public string Today = "";
    public readonly HashSet<string> Links = new();                  // FM's own ways on that are there: "stages", "awards", "stats", "fixtures", "news"
    public bool IsUs(Named n) => Us.Is && n.Is && n.Name == Us.Name;
}

internal static class CompSitePlan
{
    internal const float MinW = 1980, MinH = 760, Gap = 12, Side = 16, BannerH = 104, Foot = 8;
    private const uint Down = Olr.BadText;
    internal const int OneTable = 24;          // more teams than this stand in two halves
    internal static bool Fits(float w, float h) => w >= MinW && h >= MinH;
    // What Outlier's page can say: a table of up to 64, or ties
    internal static bool Can(CompFacts f) => f.Knockout ? f.Rounds.Count > 0 : f.Table.Count is > 1 and <= 64;

    // FM's groups of places in Outlier's colours (skin/outlier/styles/screens.uss, the table's own page)
    internal static uint? ZoneInk(int id) => id switch { 1 => 0x2F6BFF, 2 => 0xF68E1E, 3 => 0x2BB673, 4 => 0xE0B341, 5 => 0x4ED67E, 6 => 0x3FC1E8, 7 => 0x2EC4B6, 8 => 0xF2D04C, 9 => 0xE5484D, _ => null };

    internal static Bx Build(CompFacts f, float w, float h)
    {
        var page = new Bx { W = w, H = h };
        Banner(page, f, w);
        float y = BannerH + Gap, all = h - y - Foot, room = w - 2 * Side - 2 * Gap, k = room / 2005;
        float w1, w2;
        if (f.Knockout) (w1, w2) = (Whole(1040 * k), Whole(570 * k));
        else if (f.Table.Count > OneTable) (w1, w2) = (Whole(806 * k), Whole(490 * k));
        else (w1, w2) = (Whole(600 * k), Whole(642 * k));
        float w3 = room - w1 - w2, x2 = Side + w1 + Gap, x3 = x2 + w2 + Gap;
        if (f.Knockout) { Ties(page, f, Side, y, w1, all); Leaders(page, f, x2, y, w2, all); News(page, f, x3, y, w3, all); return page; }
        Table(page, f, Side, y, w1, all);
        Leaders(page, f, x2, y, w2, all);
        float mh = Whole(all * 0.4915f), y2 = y + mh + Gap, low = all - mh - Gap;
        Matches(page, f, x3, y, w3, mh);
        if (!f.League) { News(page, f, x3, y2, w3, low); return page; }
        float half = Whole((w3 - Gap) / 2);
        Deals(page, f, x3, y2, half, low);
        News(page, f, x3 + half + Gap, y2, w3 - half - Gap, low);
        return page;
    }
    // A way on to one of FM's pages, where FM's own link to it is there. Returns the right edge for the next
    private static float Go(Bx t, float right, CompFacts f, string text, string to) => f.Links.Contains(to) ? Tab(t, right, text, false, "go:" + to, Olr.Accent) : right;
    internal static float Whole(float v) => (float)Math.Round(v);

    // ---- words that are never cut --------------------------------------------------------------------------------------------------------

    // A club's name: whole; else as FM shortens it; else smaller. (owner 23 Dec 00:32: "names should never appear cut off")
    internal static (string Text, float Size) NameFor(Named n, float w, float size, bool bold)
    {
        w = w * 0.97f - 1;   // Wide is right to a pixel for names of broad letters ("Bayern München"): never to the last one
        float z = size;
        while (Wide(n.Name, z, bold) > w && z > size - 1.5f) z -= 0.5f;
        if (Wide(n.Name, z, bold) <= w) return (n.Name, z);
        string s = n.Brief != "" && Wide(n.Brief, size, bold) < Wide(n.Name, size, bold) ? n.Brief : n.Name;
        z = size;
        while (Wide(s, z, bold) > w && z > 7) z -= 0.5f;
        return (s, z);
    }
    internal static void Club(Bx p, float x, float mid, float w, Named n, float size, bool ours, sbyte align = -1, uint ink = Txt, bool bold = false)
    {
        if (!n.Is) return;
        var (s, z) = NameFor(n, w, size, ours || bold);
        T(p, x, mid - z * 0.7f, w, s, z, ours ? UsInk : ink, ours || bold, align, n);
    }
    internal static Bx At(Bx p, float x, float mid, float w, string s, float size, uint ink = Txt, bool bold = false, sbyte align = -1)
    {
        float z = size;
        while (Wide(s, z, bold) > w * 0.97f && z > 7) z -= 0.5f;
        return T(p, x, mid - z * 0.7f, w, s, z, ink, bold, align);
    }
    // Words that aren't a name of somebody: no smaller than can be read, then with dots, and whole in the tooltip
    internal static void Words(Bx p, float x, float mid, float w, string s, float size, uint ink, bool bold = false, sbyte align = -1)
    {
        float z = size;
        while (Wide(s, z, bold) > w && z > 10) z -= 0.5f;
        string said = s;
        if (Wide(s, z, bold) > w) { int n = s.Length; do said = s.Substring(0, --n).TrimEnd(' ', ',', '-') + "\u2026"; while (n > 1 && Wide(said, z, bold) > w); }
        var b = T(p, x, mid - z * 0.7f, w, said, z, ink, bold, align);
        if (said != s) { b.TipTitle = s; b.Tip = new(); }
    }
    internal static void Badge(Bx p, float x, float mid, float d, Named n) { if (n.Is) p.Add(new Bx { X = x, Y = mid - d / 2, W = d, H = d, Badge = n }); }
    internal static void None(Bx t, float w, float y, string s) => T(t, 16, y, w - 34, s, 14, Soft, false, 0);
    private static void Under(Bx p, float x, float y, float w, string s, string aside)
    {
        float r = aside == "" ? 0 : Math.Min(w * 0.6f, Wide(aside, 12) + 4);
        Words(p, x, y + 9, w - r - 8, s.ToUpperInvariant(), 12, Head, true);
        if (r > 0) Words(p, x + w - r, y + 9, r, aside, 12, Mute, false, 1);
    }

    // ---- the competition, over the page's whole width -------------------------------------------------------------------------------------

    private static void Banner(Bx page, CompFacts f, float w)
    {
        var b = page.Add(new Bx { Key = "banner", W = w, H = BannerH, Sig = $"{f.Colour}" });
        uint a = Tint(f.Colour, 0.62), m = Tint(f.Colour, 0.4);
        b.Draw = p => { Fade(p, w, BannerH - 1, (0, a), (0.45f, m), (0.92f, Tile), (1, Tile)); p.Rect(0, BannerH - 1, w, 1, f.Colour ?? Line, f.Colour == null ? 0.12f : 0.5f); };
        b.Add(new Bx { X = 22, Y = 12, W = 80, H = 80, Badge = f.Comp });
        float big = 26;
        while (Wide(f.Comp.Name, big, true) > 560 && big > 16) big -= 1;
        float place = f.Place.Is ? Wide(f.Place.Name, 13.5f) + 32 : 0, nw = Math.Max(Math.Max(120, place), Wide(f.Comp.Name, big, true) + 4);
        T(b, 120, 36 - big * 0.7f, nw, f.Comp.Name, big, White, true);
        if (f.Place.Is)
        {
            bool flag = f.Place.Ref != null && f.Place.Kind == 3;
            if (flag) b.Add(new Bx { X = 120, Y = 63, W = 20, H = 20, Badge = f.Place });
            At(b, flag ? 148 : 120, 73, nw - (flag ? 28 : 0), f.Place.Name, 13.5f, Olr.Second);
        }
        float at = 120 + nw + 32, free = w - 24 - at;
        var facts = new List<(string What, string Text, Named Badge, float W)>();
        void Fact(string what, string text, Named badge = null) { if (text != "") facts.Add((what, text, badge, Math.Max(Wide(what, 12.5f), Wide(text, 15, true) + (badge == null ? 0 : 30)) + 50)); }
        Fact("Current holders", f.Holder.Name, f.Holder);
        Fact("Your position", f.Yours);
        Fact("Ranking", f.Ranking); Fact("Teams", f.Teams); Fact("Reputation", f.Reputation);
        Fact("Final", f.Final); Fact("Host nation", f.Hosts);
        while (facts.Count > 1 && facts.Sum(q => q.W) > free) facts.RemoveAt(facts.Count - 1);
        // his place stands last where it has room
        int own = facts.FindIndex(q => q.What == "Your position");
        if (own >= 0) { var q = facts[own]; facts.RemoveAt(own); facts.Add(q); }
        foreach (var (what, text, badge, fw) in facts)
        {
            b.Add(new Bx { X = at, Y = 29, W = 1, H = 46, Fill = Line, FillA = 0.14f });
            T(b, at + 25, 28, fw - 28, what, 12.5f, Olr.Soft);
            float tx = at + 25;
            if (badge != null) { b.Add(new Bx { X = tx, Y = 50, W = 22, H = 22, Badge = badge }); tx += 30; }
            T(b, tx, 50, at + fw - 3 - tx, text, 15, f.IsUs(badge ?? new()) ? White : Txt, true, -1, badge);
            at += fw;
        }
    }

    // ---- the table -----------------------------------------------------------------------------------------------------------------------------

    private static void Table(Bx page, CompFacts f, float x, float y, float w, float h)
    {
        var t = TileAt(page, "table", x, y, w, h, f.TableTitle);
        Go(t, w - 8, f, "Stages", "stages");
        float iw = w - 2, key = 46, top = HeadH, body = h - 2 - top - key;
        if (f.Table.Count == 0) { None(t, w, HeadH + body / 2, f.Settled ? "No table yet" : ""); return; }
        bool two = f.Table.Count > OneTable;
        int rows = two ? (f.Table.Count + 1) / 2 : f.Table.Count;
        float row = Math.Min(44, (body - 26) / rows), hw = two ? iw / 2 : iw;
        for (int half = 0; half < (two ? 2 : 1); half++)
        {
            float x0 = half * hw;
            if (half == 1) t.Add(new Bx { X = x0, Y = top, W = 1, H = body, Fill = Line, FillA = 0.12f });
            Half(t, f, f.Table.Skip(half * rows).Take(rows).ToList(), x0, top, hw, row, two);
        }
        Legend(t, f, h - 2 - key, iw, key);
    }

    private static void Half(Bx t, CompFacts f, List<CompRow> rows, float x0, float y, float w, float row, bool brief)
    {
        string[] heads = brief ? new[] { "Pld", "W", "D", "L", "GD", "Pts" } : new[] { "Pld", "W", "D", "L", "For", "Ag", "GD", "Pts" };
        float[] cols = brief ? new float[] { 28, 26, 26, 26, 34, 36 } : new float[] { 38, 38, 38, 38, 40, 40, 42, 42 };
        float pad = brief ? 12 : 16, z = Math.Min(13.5f, row * 0.46f), badge = Math.Min(23, row - 6), nx = 84 + (brief ? 0 : 6), nw = w - nx - pad - cols.Sum();
        T(t, x0 + 12, y + 4, 40, "Pos", 12, Mute); T(t, x0 + nx - badge - 8, y + 4, 60, "Team", 12, Mute);
        float hx = x0 + w - pad;
        for (int c = cols.Length - 1; c >= 0; hx -= cols[c--]) T(t, hx - cols[c], y + 4, cols[c], heads[c], 12, Mute, false, 1);
        for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            var b = t.Add(new Bx { X = x0 + (x0 > 0 ? 1 : 0), Y = y + 26 + i * row, W = w - (x0 > 0 ? 1 : 0), H = row });
            if (r.Ours) { b.Fill = UsMark; b.FillA = UsWash; }
            if (i > 0) Hair(b, 0, 0, b.W, 0.06f);
            if (ZoneInk(r.Zone) is { } zone) b.Add(new Bx { W = 4, H = row, Fill = zone });
            float mid = row / 2;
            At(b, 12, mid, 27, r.Pos > 0 ? r.Pos.ToString(Inv) : "", z, White, true);
            Moved(b, brief ? 37 : 44, mid, r.Move);
            Badge(b, nx - badge - 8, mid, badge, r.Team);
            Club(b, nx, mid, nw - 4, r.Team, z, r.Ours);
            string[] v = brief ? new[] { r.Played, r.Won, r.Drawn, r.Lost, r.Diff, r.Points } : new[] { r.Played, r.Won, r.Drawn, r.Lost, r.For, r.Against, r.Diff, r.Points };
            float at = w - pad - (x0 > 0 ? 1 : 0);
            for (int c = cols.Length - 1; c >= 0; at -= cols[c--]) { bool last = c == cols.Length - 1; if (v[c] != "") At(b, at - cols[c], mid, cols[c], v[c], z, last ? White : Olr.Second, last, 1); }
        }
    }

    // up, down or where it was
    internal static void Moved(Bx b, float x, float mid, sbyte move)
    {
        if (move == 0) { b.Add(new Bx { X = x, Y = mid - 1, W = 8, H = 2, Fill = Mute }); return; }
        b.Add(new Bx { X = x, Y = mid - 3, W = 8, H = 6, Sig = $"m{move}", Draw = p => p.Area(move > 0 ? new[] { 0f, 6, 4, 0, 8, 6 } : new[] { 0f, 0, 8, 0, 4, 6 }, move > 0 ? Win : Loss, 1) });
    }

    // What the colours at the left edge mean: those the table has, on one line, or two where there are many
    internal static void Legend(Bx t, CompFacts f, float y, float iw, float h)
    {
        Hair(t, 0, y, iw, 0.12f);
        var has = f.Zones.Where(q => q.Name != "" && ZoneInk(q.Id) != null && f.Table.Any(r => r.Zone == q.Id)).ToList();
        if (has.Count == 0) return;
        float z = 12.5f; List<List<CompZone>> lines;
        for (; ; z -= 0.5f)
        {
            lines = new() { new() }; float at = 0;
            foreach (var q in has)
            {
                float ww = Wide(q.Name, z) + 34;
                if (at > 0 && at + ww > iw - 32) { lines.Add(new()); at = 0; }
                lines[^1].Add(q); at += ww;
            }
            if (lines.Count <= 2 || z <= 9) break;
        }
        float lh = lines.Count == 1 ? h : (h - 4) / 2;
        for (int l = 0; l < Math.Min(2, lines.Count); l++)
        {
            float at = 16, mid = y + (lines.Count == 1 ? 0 : 2) + lh * (l + 0.5f);
            foreach (var q in lines[l])
            {
                float ww = Math.Min(Wide(q.Name, z), iw - 60);
                t.Add(new Bx { X = at, Y = mid - Math.Min(8, lh / 2 - 2), W = 4, H = Math.Min(16, lh - 4), Fill = ZoneInk(q.Id), Round = 2 });
                At(t, at + 12, mid, ww + 8, q.Name, z, Soft);
                at += ww + 34;
            }
        }
    }

    // ---- who leads in what -------------------------------------------------------------------------------------------------------------------------

    private static void Leaders(Bx page, CompFacts f, float x, float y, float w, float h)
    {
        var t = TileAt(page, "leaders", x, y, w, h, "Leaders");
        float right = Go(t, w - 8, f, "All stats", "stats");
        Go(t, right, f, "Awards", "awards");
        float iw = w - 2, body = h - 2 - HeadH - 20, top = HeadH + 11;
        bool own = f.Per90.Count > 0;
        float lw = Whole(iw * (own ? 0.46f : 0.5f));
        t.Add(new Bx { X = lw, Y = HeadH + 10, W = 1, H = h - 2 - HeadH - 20, Fill = Line, FillA = 0.12f });
        Column(t, f, f.Players, 14, top, lw - 28, body, false);
        var side = own ? f.Per90.ToList() : f.Clubs.ToList();
        if (own && f.Best != null) side.Add(f.Best);
        Column(t, f, side, lw + 14, top, iw - lw - 28, body, own);
    }

    // Lists under each other over the whole height; labels: each row says what its figure is
    private static void Column(Bx t, CompFacts f, List<CompList> lists, float x, float y, float w, float h, bool labels)
    {
        if (lists.Count == 0) return;
        int per = labels ? 5 : 3, rows = labels ? 5 * lists.Count : 3 * lists.Count;
        const float head = 24;
        float least = 6, row = Math.Min(38, (h - lists.Count * head - (lists.Count - 1) * least) / rows);
        float gap = lists.Count < 2 ? 0 : Math.Min(60, (h - lists.Count * head - rows * row) / (lists.Count - 1)), ly = y;
        foreach (var l in lists)
        {
            Under(t, x, ly, w, l.Title, l.Aside);
            var shown = l.Rows.Where(r => r.Who.Is).Take(per).ToList();
            if (shown.Count == 0 && l.In && f.Settled) T(t, x, ly + head + row / 2 - 9, w, "None yet", 13, Mute);
            for (int i = 0; i < shown.Count; i++) Lead(t, shown[i], x, ly + head + i * row, w, row, labels, i > 0);
            ly += head + per * row + gap;
        }
    }

    private static void Lead(Bx t, CompLead l, float x, float y, float w, float row, bool labels, bool hair)
    {
        var b = t.Add(new Bx { X = x, Y = y, W = w, H = row });
        if (hair) Hair(b, 0, 0, w, 0.06f);
        float mid = row / 2, at = 0, vw = Math.Max(labels ? 44 : 40, Wide(l.Value, 13.5f, true) + 2);
        if (labels) { At(b, 0, mid, 90, l.Label, 12.5f, Soft); at = 94; }
        At(b, w - vw, mid, vw, l.Value, 13.5f, double.IsNaN(l.Rating) ? White : RatingInk(l.Rating), true, 1);
        float nw = w - at - vw - 6;
        if (l.Team) { Badge(b, at + 1, mid, 22, l.Who); Club(b, at + 31, mid, nw - 31, l.Who, 13.5f, l.Ours); }
        else
        {
            // his name at the size it fits at, an initial for the first name where even that is too long
            float z = 13.5f, room = nw - 24 - 8 - FaceIcon - 5;
            while (z > 11.5f && Wide(l.Who.Name, z, l.Ours) > room - 6) z -= 0.5f;
            string s = Fitted(l.Who.Name, room, z, l.Ours);
            while (z > 8 && Wide(s, z, l.Ours) > room - 6) z -= 0.5f;
            Player(b, at, mid, nw, l.Who, 24, z, l.Ours, l.Ours ? UsInk : Txt);
        }
    }

    // ---- results and fixtures ----------------------------------------------------------------------------------------------------------------------------

    // The latest played and the next to come, so many of each at the most, by day and time; yours is always among them
    internal static List<CompGame> Some(CompFacts f, bool over, int most)
    {
        var all = f.Games.Where(g => g.Over == over && g.Home.Is && g.Away.Is).OrderBy(g => ClubRead.DayNumber(g.Day)).ThenBy(g => g.Time, StringComparer.Ordinal).ToList();
        if (!over && all.Count > 0)
        {
            // the next round alone: what comes after it belongs to the fixtures' own page
            int no = all[0].No; string round = all[0].Round;
            all = all.Where(g => no > 0 ? g.No == no : g.Round == round).ToList();
        }
        var some = over ? all.Skip(Math.Max(0, all.Count - most)).ToList() : all.Take(most).ToList();
        var mine = over ? all.LastOrDefault(g => f.IsUs(g.Home) || f.IsUs(g.Away)) : all.FirstOrDefault(g => f.IsUs(g.Home) || f.IsUs(g.Away));
        if (mine != null && !some.Contains(mine)) { some[over ? 0 : some.Count - 1] = mine; }
        return some;
    }

    private static readonly string[] Months = { "", "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };
    internal static string Date(string day) { var (y, m, d) = TransferPlan.DateOf(day); return y == 0 ? day ?? "" : $"{d} {Months[m]}"; }
    // "18 Sep to 7 Oct", "Today, 9 Oct"
    internal static string Span(IReadOnlyList<CompGame> g, string today)
    {
        if (g.Count == 0) return "";
        string a = Date(g[0].Day), b = Date(g[^1].Day);
        if (a == "") return b;
        return (g[0].Day == today && today != "" ? "Today, " : "") + (a == b || b == "" ? a : $"{a} to {b}");
    }

    private static void Matches(Bx page, CompFacts f, float x, float y, float w, float h)
    {
        var t = TileAt(page, "matches", x, y, w, h, "Matches");
        Go(t, w - 8, f, "All fixtures", "fixtures");
        float iw = w - 2, cw = Whole(iw / 2), room = h - 2 - HeadH - 9 - 24 - 8;
        t.Add(new Bx { X = cw, Y = HeadH + 10, W = 1, H = h - 2 - HeadH - 20, Fill = Line, FillA = 0.12f });
        int most = Math.Max(1, (int)(room / 30));
        for (int c = 0; c < 2; c++)
        {
            bool over = c == 0; var games = Some(f, over, most);
            float cx = c * cw + 12, w0 = (c == 0 ? cw : iw - cw) - 24;
            var one = games.Count > 0 ? games[0] : null;
            string title = over ? "Latest results" : one == null ? "Next matches" : one.No > 0 ? $"Matchday {one.No}" : one.Round != "" ? one.Round : "Next matches";
            Under(t, cx, HeadH + 11, w0, title, Span(games, f.Today));
            if (games.Count == 0) { if (f.Settled) T(t, cx, HeadH + 35 + room / 2 - 10, w0, over ? "No match played yet" : "No fixture scheduled", 13.5f, Soft, false, 0); continue; }
            float row = Math.Min(36, room / Math.Max(games.Count, 6));
            for (int i = 0; i < games.Count; i++) Game(t, f, games[i], cx, HeadH + 35 + i * row, w0, row, i > 0);
        }
    }

    private static void Game(Bx t, CompFacts f, CompGame g, float x, float y, float w, float row, bool hair)
    {
        var b = t.Add(new Bx { X = x, Y = y, W = w, H = row, TipTitle = $"{g.Home.Name} v {g.Away.Name}", Tip = new() { (g.Over ? "Played" : "Kick-off", string.Join(", ", new[] { Date(g.Day), g.Over ? "" : g.Time }.Where(s => s != ""))) } });
        if (hair) Hair(b, 0, 0, w, 0.06f);
        float mid = row / 2, sw = Math.Max(48, Wide(g.Over ? g.Score : g.Time, 13, true) + 4), side = (w - sw) / 2, nw = side - 28;
        Club(b, 0, mid, nw, g.Home, 12.5f, f.IsUs(g.Home), 1);
        Badge(b, side - 22, mid, 20, g.Home);
        MatchLinkRule.Score(b, side, mid, sw, Math.Min(26, row - 2), g.Over ? Or(g.Score) : g.Time, g.Link, g.Over ? 13 : 12.5f, g.Over ? White : Soft, g.Over);
        Badge(b, side + sw + 2, mid, 20, g.Away);
        Club(b, side + sw + 28, mid, nw, g.Away, 12.5f, f.IsUs(g.Away));
    }

    // ---- a cup's ties ----------------------------------------------------------------------------------------------------------------------------------------

    internal const int Strip = 7;              // rounds on the strip at the most
    // Which rounds stand on the strip: those round the chosen one
    internal static (int From, int N) OnStrip(int all, int chosen)
    {
        int n = Math.Min(all, Strip);
        return (Math.Clamp(chosen - n / 2, 0, all - n), n);
    }
    // "27 ties, played", "16 ties, 30 Nov", "8 Feb"
    internal static string About(CompRound r)
    {
        string n = r.Count > 0 ? r.Count == 1 ? "1 tie" : $"{r.Count} ties" : "", s = r.Over ? "played" : r.Said;
        return n != "" && s != "" ? $"{n}, {s}" : n == "" && r.Over ? "Played" : n + s;
    }

    private static void Ties(Bx page, CompFacts f, float x, float y, float w, float h)
    {
        var t = TileAt(page, "ties", x, y, w, h, "Ties");
        Go(t, w - 8, f, "Stages", "stages");
        float iw = w - 2, strip = 58, top = HeadH + strip + 4, body = h - 2 - top - 4;
        if (f.Rounds.Count == 0) { None(t, w, h / 2, f.Settled ? "No rounds yet" : ""); return; }
        int on = Math.Clamp(f.Round, 0, f.Rounds.Count - 1);
        var (from, n) = OnStrip(f.Rounds.Count, on);
        float rw = (iw - 12) / n;
        for (int i = 0; i < n; i++)
        {
            var r = f.Rounds[from + i]; bool me = from + i == on;
            var b = t.Add(new Bx { X = 6 + i * rw, Y = HeadH, W = rw, H = strip, Do = me ? null : $"round:{from + i}", Lit = !me });
            if (me) { b.Fill = Head; b.FillA = 0.07f; b.Add(new Bx { Y = strip - 3, W = rw, H = 3, Fill = 0xE9C31B }); }
            Words(b, 14, 20, rw - 20, r.Name, 13.5f, me ? White : Soft, true);
            Words(b, 14, 40, rw - 20, About(r), 12, me ? Olr.Second : Mute);
        }
        Hair(t, 0, HeadH + strip, iw, 0.12f);
        var now = f.Rounds[on];
        if (now.Ties.Count == 0)
        {
            None(t, w, top + 60, !now.In ? f.Settled ? "Reading the ties\u2026" : "" : now.Said != "" ? $"Teams not decided yet: {now.Said}" : "Teams not decided yet");
            top += 130; body -= 130;
        }
        else { float used = Grid(t, now.Ties, 0, top, iw, body); top += used; body -= used; }
        // where a late round leaves room, the rounds before it, as far as they fit whole
        for (int i = on - 1; i >= 0 && body > 150; i--)
        {
            var r = f.Rounds[i];
            if (r.Ties.Count == 0 || Needs(r.Ties.Count) + 40 > body) break;
            Hair(t, 0, top + 4, iw, 0.12f);
            Under(t, 16, top + 14, iw - 32, r.Name, r.Over ? "Played" : r.Said);
            float used = Grid(t, r.Ties, 0, top + 36, iw, Math.Min(body - 36, Needs(r.Ties.Count) + 200)) + 36;
            top += used; body -= used;
        }
    }
    private static int Across(int n) => n <= 16 ? 2 : 3;
    private const float TieH = 82, TieLeast = 40;
    private static float Needs(int n) => (float)Math.Ceiling(n / (float)Across(n)) * 62;

    // Ties in columns, down the first and then the next; yours first. Returns the height used
    private static float Grid(Bx t, List<CompTie> ties, float x, float y, float w, float h)
    {
        int cols = Across(ties.Count), rows = Math.Min((ties.Count + cols - 1) / cols, Math.Max(1, (int)(h / TieLeast)));
        var all = ties.OrderBy(q => q.Ours ? 0 : 1).ToList();
        bool more = all.Count > rows * cols;
        float row = Math.Min(TieH, h / rows), cw = w / cols;
        for (int i = 0; i < Math.Min(all.Count, rows * cols); i++)
        {
            int c = i / rows, r = i % rows;
            var b = t.Add(new Bx { X = x + c * cw, Y = y + r * row, W = cw, H = row });
            if (more && i == rows * cols - 1) { T(b, 0, row / 2 - 10, cw, $"and {all.Count - i} more under Stages", 13, Soft, false, 0); break; }
            if (r > 0) Hair(b, 0, 0, cw, 0.06f);
            Tie(b, all[i], cw, row, cols > 2);
        }
        for (int c = 1; c < cols; c++) t.Add(new Bx { X = x + c * cw, Y = y, W = 1, H = rows * row, Fill = Line, FillA = 0.12f });
        return rows * row;
    }

    private static void Tie(Bx b, CompTie q, float w, float h, bool tight)
    {
        if (q.Ours) { b.Fill = UsMark; b.FillA = UsWash; }
        float mid = h / 2, bw = tight ? 62 : 78, bh = Math.Min(46, h - 8), crest = tight ? Math.Min(24, h - 10) : Math.Min(34, h - 12), gap = tight ? 6 : 10, pad = tight ? 8 : 12;
        float side = (w - bw) / 2 - crest - 2 * gap - pad, z = tight ? 12.5f : 14;
        var m = b.Add(new Bx { X = (w - bw) / 2, Y = mid - bh / 2, W = bw, H = bh, Fill = Bar, Edge = Edge, Round = 6 });
        bool under = q.Under != "" && bh >= 34;
        MatchLinkRule.Opens(m, q.Link);
        At(m, 2, under ? bh / 2 - 9 : bh / 2 - 1, bw - 6, Or(q.Main), 14, White, true, 0).Link = q.Link.Is ? q.Link : null;
        if (under) At(m, 2, bh / 2 + 9, bw - 6, q.Under, 11, Soft, false, 0);
        void Team(Named n, Named of, bool home, bool ours)
        {
            bool sub = of.Is && h >= 44, lost = q.Over && q.Won != 0 && (q.Won > 0) != home;
            float bx = home ? (w - bw) / 2 - gap - crest : (w + bw) / 2 + gap, tx = home ? pad : bx + crest + gap;
            Badge(b, bx, mid, crest, n);
            sbyte al = home ? (sbyte)1 : (sbyte)-1;
            Club(b, tx, sub ? mid - 9 : mid, side, n, z, ours, al, lost ? Soft : Txt, !lost);
            if (sub) Words(b, tx, mid + 10, side, of.Brief != "" && Wide(of.Name, 10.5f) > side ? of.Brief : of.Name, 12, Mute, false, al);
        }
        Team(q.Home, q.HomeOf, true, q.Ours && q.HomeIsOurs); Team(q.Away, q.AwayOf, false, q.Ours && !q.HomeIsOurs);
    }

    // ---- who bought and sold, and who was sacked ----------------------------------------------------------------------------------------------------------------

    private static void Deals(Bx page, CompFacts f, float x, float y, float w, float h)
    {
        var t = TileAt(page, "deals", x, y, w, h, "Transfers");
        float right = Tab(t, w - 8, "Managers", f.ShowBosses, "tab:bosses", Olr.Accent);
        Tab(t, right, "Clubs", !f.ShowBosses, "tab:clubs", Olr.Accent);
        float iw = w - 2;
        if (f.ShowBosses) { Bosses(t, f, w, h); return; }
        // the window in four figures
        const float sum = 56;
        var four = new[] { (f.DealsN, "Deals", White), (f.Spent, "Spent", White), (f.Net, "Net", White), (f.Window, f.WindowSaid, f.Shut ? Down : Win) };
        float[] ws = four.Select(q => Math.Max(Wide(q.Item1, 14, true), Wide(q.Item2, 11.5f)) + 6).ToArray();
        float gap = Math.Max(4, (iw - 28 - ws.Sum()) / 3), k = Math.Min(1, (iw - 28 - 12) / ws.Sum()), at = 14;
        for (int i = 0; i < 4; i++)
        {
            float cw = ws[i] * k;
            At(t, at, HeadH + 18, cw, four[i].Item1, 14, four[i].Item3, true);
            At(t, at, HeadH + 38, cw, four[i].Item2, 11.5f, Soft);
            at += cw + gap;
        }
        Hair(t, 0, HeadH + sum, iw, 0.12f);
        float top = HeadH + sum + 4, room = h - 2 - top - 24 - 6;
        var rows = Bought(f, Math.Max(1, (int)(room / 28)));
        if (rows.Count == 0) { if (f.Settled) None(t, w, top + room / 2, f.DealsIn && f.Deals.Count == 0 ? "No transfers yet" : "Transfers not known"); return; }
        const float net = 74, num = 46;
        T(t, 14, top + 3, 100, "Team", 12, Mute);
        T(t, iw - 14 - net - 2 * num, top + 3, num, "In", 12, Mute, false, 1); T(t, iw - 14 - net - num, top + 3, num, "Out", 12, Mute, false, 1); T(t, iw - 14 - net, top + 3, net, "Net", 12, Mute, false, 1);
        float row = Math.Min(34, room / rows.Count);
        for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i]; var b = t.Add(new Bx { X = 14, Y = top + 24 + i * row, W = iw - 28, H = row });
            Hair(b, 0, 0, iw - 28, 0.06f);
            float mid = row / 2, ew = iw - 28;
            Badge(b, 0, mid, 20, r.Team);
            Club(b, 28, mid, ew - 28 - net - 2 * num, r.Team, 13, r.Ours);
            At(b, ew - net - 2 * num, mid, num, r.In < 0 ? "-" : r.In.ToString(Inv), 13, Olr.Second, false, 1);
            At(b, ew - net - num, mid, num, r.Out < 0 ? "-" : r.Out.ToString(Inv), 13, Olr.Second, false, 1);
            At(b, ew - net, mid, net, Or(r.NetSaid), 13, r.Net < 0 ? Down : Txt, true, 1);
        }
    }
    // As FM orders them, yours always among them
    internal static List<CompDeals> Bought(CompFacts f, int most)
    {
        var all = f.Deals.Where(d => d.Team.Is).ToList(); var some = all.Take(most).ToList();
        if (all.FirstOrDefault(d => d.Ours) is { } mine && !some.Contains(mine)) some[^1] = mine;
        return some;
    }

    private static void Bosses(Bx t, CompFacts f, float w, float h)
    {
        float iw = w - 2, top = HeadH + 6, room = h - 2 - top - 6;
        var rows = f.Bosses.Where(b => b.New.Is || b.Old.Is).Take(Math.Max(1, (int)(room / 50))).ToList();
        if (rows.Count == 0) { if (f.Settled) None(t, w, top + room / 2, f.BossesIn ? "No manager changes" : "Reading\u2026"); return; }
        float row = Math.Min(62, room / rows.Count);
        for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i]; var b = t.Add(new Bx { X = 14, Y = top + i * row, W = iw - 28, H = row });
            if (i > 0) Hair(b, 0, 0, iw - 28, 0.06f);
            float mid = row / 2, ew = iw - 28, day = Math.Max(60, Wide(r.Day, 12) + 10);
            Badge(b, 0, mid, 28, r.Team);
            var who = r.New.Is ? r.New : r.Old;
            float nw = ew - 38 - day, z = 13.5f;
            string s = Fitted(who.Name, nw, z, true);
            while (z > 8 && Wide(s, z, true) > nw) z -= 0.5f;
            T(b, 38, mid - 10 - z * 0.7f, nw, s, z, Txt, true, -1, who);
            string more = r.New.Is ? r.Old.Is ? $"{Short(r.Team)}, in place of {ManagerPlan.Short(r.Old.Name, 1)}" : $"to {Short(r.Team)}" : $"left {Short(r.Team)}";
            At(b, 38, mid + 10, nw + day, more, 12, r.Ours ? UsInk : Soft);
            At(b, ew - day, mid - 10, day, r.Day, 12, Mute, false, 1);
        }
    }
    private static string Short(Named n) => n.Brief != "" ? n.Brief : n.Name;

    // ---- the news --------------------------------------------------------------------------------------------------------------------------------------------------------

    private static void News(Bx page, CompFacts f, float x, float y, float w, float h)
    {
        var t = TileAt(page, "news", x, y, w, h, "News");
        Go(t, w - 8, f, "All news", "news");
        float iw = w - 2, room = h - 2 - HeadH - 12, top = HeadH + 6;
        var all = f.News.Where(s => s.Title != "").ToList();
        if (all.Count == 0) { if (f.Settled) None(t, w, HeadH + room / 2, f.NewsIn ? "No news yet" : "News not known"); return; }
        bool tall = h > 600, wide = !tall && w > 600;
        if (tall)
        {
            float ph = Whole(room * 0.21f);
            Lead(t, all[0], f.News.IndexOf(all[0]), 14, top + 8, iw - 28, ph);
            float from = top + 8 + ph + 96;
            Stories(t, f, all.Skip(1).Take(4).ToList(), 8, from, iw - 16, top + room - from, 4, 96);
        }
        else if (wide)
        {
            float lw = Whole(iw * 0.485f);
            Lead(t, all[0], f.News.IndexOf(all[0]), 14, top + 8, lw - 24, Whole(room * 0.45f));
            Stories(t, f, all.Skip(1).Take(3).ToList(), lw, top, iw - lw - 8, room, 3, 94);
        }
        else
        {
            int rows = Math.Clamp((int)(room / 67), 2, 4);   // room for a title of two lines
            Stories(t, f, all.Take(rows).ToList(), 8, top, iw - 16, room, rows, 68);
        }
    }

    private static void Lead(Bx t, CompStory s, int no, float x, float y, float w, float ph)
    {
        const float wrap = 16;
        var b = t.Add(new Bx { X = x, Y = y, W = w, H = ph + 88, Round = 6 });
        if (s.Opens) { b.Do = $"news:{no}"; b.Lit = true; }
        Picture(b, s, 0, 0, w, ph);
        string said = ReportPlan.Within(s.Title, wrap, w - 8, 2, true);
        b.Add(new Bx { X = 2, Y = ph + 6, W = w - 4, H = ReportPlan.High(2, wrap), Text = said, Size = wrap, Ink = White, Bold = true, Wrap = true });
        T(b, 2, ph + 6 + ReportPlan.High(2, wrap), w - 4, s.Age, 12, Soft);
        if (said != s.Title) { b.TipTitle = "News"; b.Tip = new() { ("", s.Title) }; }
    }

    private static void Stories(Bx t, CompFacts f, List<CompStory> l, float x, float y, float w, float h, int rows, float big)
    {
        float row = h / rows, pic = Math.Min(big, row - 14);
        for (int i = 0; i < l.Count; i++)
        {
            var s = l[i];
            var b = t.Add(new Bx { X = x, Y = y + i * row, W = w, H = row - 1, Round = 6 });
            if (s.Opens) { b.Do = $"news:{f.News.IndexOf(s)}"; b.Lit = true; }
            if (i > 0) Hair(b, 6, 0, w - 12, 0.07f);
            float mid = row / 2, tx = 6 + pic + 14, tw = w - tx - 8;
            Picture(b, s, 6, mid - pic / 2, pic, pic);
            float z = 13.5f;
            int lines = ReportPlan.Lines(s.Title, z, tw, true);
            if (lines > 2) { z = 12.5f; lines = ReportPlan.Lines(s.Title, z, tw, true); }
            int most = Math.Max(1, Math.Min(3, (int)((row - 26) / (z * 1.5f))));
            string said = ReportPlan.Within(s.Title, z, tw, most, true); lines = Math.Min(lines, most);
            float th = ReportPlan.High(lines, z), ty = mid - (th + 18) / 2;
            b.Add(new Bx { X = tx, Y = ty, W = tw, H = th, Text = said, Size = z, Ink = White, Bold = true, Wrap = true });
            T(b, tx, ty + th, tw, s.Age, 12, Soft);
            if (said != s.Title) { b.TipTitle = "News"; b.Tip = new() { ("", s.Title) }; }
        }
    }

    // Who the story is about, on their colour
    internal static void Picture(Bx b, CompStory s, float x, float y, float w, float h)
    {
        var p = b.Add(new Bx { X = x, Y = y, W = w, H = h, Fill = s.Colour is { } c ? Mix(Tile, c, 0.62) : Olr.Rule, Round = 6 });
        float d = Math.Min(w, h);
        if (s.Face.Is) { float q = d * 0.84f; p.Add(new Bx { X = (w - q) / 2, Y = (h - q) / 2, W = q, H = q, Face = s.Face }); }
        else if (s.Two.Is && s.One.Is)
        {
            float q = d * 0.4f, m = d * 0.08f;
            if (w > h * 1.5f) { p.Add(new Bx { X = w / 2 - q * 1.35f, Y = (h - q) / 2, W = q, H = q, Badge = s.One }); p.Add(new Bx { X = w / 2 + q * 0.35f, Y = (h - q) / 2, W = q, H = q, Badge = s.Two }); }
            else { p.Add(new Bx { X = m, Y = m, W = q, H = q, Badge = s.One }); p.Add(new Bx { X = w - m - q, Y = h - m - q, W = q, H = q, Badge = s.Two }); }
        }
        else if (s.One.Is) { float q = d * 0.68f; p.Add(new Bx { X = (w - q) / 2, Y = (h - q) / 2, W = q, H = q, Badge = s.One }); }
    }

    // ---- from FM's words ------------------------------------------------------------------------------------------------------------------------------------------------

    // "Roda JC Kerkrade enter the Second Round on 30/11/2033": "Enter in the Second Round, 30 Nov". Anything else as it is
    private static readonly Regex Enters = new(@"\benters?\s+(?:in\s+|at\s+)?(?<what>\S.*?)(?:\s+on\s+(?<day>\d[\d/.\-]*\d)[^\d]*)?$", RegexOptions.IgnoreCase);
    internal static string Entry(string s)
    {
        s = (s ?? "").Trim().TrimEnd('.');
        var m = Enters.Match(s);
        if (!m.Success) return s;
        string day = m.Groups["day"].Value;
        string what = m.Groups["what"].Value;
        if (!what.StartsWith("the ", StringComparison.OrdinalIgnoreCase)) what = "the " + what;
        return $"Enter in {what}{(day == "" ? "" : ", " + Date(day))}";
    }

    // What a figure of a team's is, by FM's heading for it: its place among the lists and what it is called; -1: none the page has
    internal static (int Place, string Title, string Label) TeamFigure(string head)
    {
        string h = (head ?? "").ToLowerInvariant();
        bool goals = h.Contains("goal"), against = h.Contains("against") || h.Contains("conced"), x = h.Contains("expected") || h.Contains("xg");
        if (x && against) return (3, "Expected goals against", "xG against");
        if (x) return (2, "Expected goals for", "xG for");
        if (h.Contains("possession")) return (1, "Average possession", "Possession");
        if (h.Contains("yellow")) return (4, "Yellow cards", "Yellow cards");
        if (against && (goals || h.StartsWith("conced"))) return (5, "Goals conceded", "Conceded");
        return goals && !h.Contains("differ") ? (0, "Goals", "Goals") : (-1, "", "");
    }

    // The matches FM gives in more than one list, each once
    internal static List<CompGame> Once(IEnumerable<CompGame> all)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal); var o = new List<CompGame>();
        foreach (var g in all) if (g.Home.Is && g.Away.Is && seen.Add($"{g.Home.Name}|{g.Away.Name}|{g.Day}")) o.Add(g);
        return o;
    }

    // The day and time of a tie not played yet, from the match between the two among the competition's fixtures
    internal static void Dated(CompTie q, IEnumerable<CompGame> games)
    {
        var g = games.Where(x => !x.Over && x.Day != "" && x.Home.Name == q.Home.Name && x.Away.Name == q.Away.Name).OrderBy(x => ClubRead.DayNumber(x.Day)).FirstOrDefault();
        if (g != null) { q.Day = g.Day; q.Time = g.Time; }
    }

    // The name of a round, by the matches between its sides; "": none of them is known
    internal static string Called(IEnumerable<CompTie> ties, IEnumerable<CompGame> games)
    {
        var pairs = ties.Select(q => (q.Home.Name, q.Away.Name)).ToHashSet();
        return games.Where(g => g.Round != "" && pairs.Contains((g.Home.Name, g.Away.Name))).GroupBy(g => g.Round).OrderByDescending(g => g.Count()).FirstOrDefault()?.Key ?? "";
    }

    // The box between two sides of a tie, and who went through: 1 the home side, -1 the away side, 0 not known
    internal static (string Main, string Under, sbyte Won) Decided(double home, double away, bool agg, double aggHome, double aggAway, bool pensHome, bool pensAway)
    {
        string main = double.IsNaN(home) || double.IsNaN(away) ? "" : $"{home:0} - {away:0}";
        bool two = agg && !double.IsNaN(aggHome) && !double.IsNaN(aggAway), pens = pensHome || pensAway;
        double d = two ? aggHome - aggAway : home - away;
        sbyte won = pensHome != pensAway ? (sbyte)(pensHome ? 1 : -1) : double.IsNaN(d) ? (sbyte)0 : (sbyte)Math.Sign(d);
        return (main, two ? $"{aggHome:0} - {aggAway:0} agg{(pens ? ", p" : "")}" : pens ? "on pens" : "", won);
    }

    // How many rows of ties the chosen round and those before it fill: the rounds before are read while there is room for them
    internal static bool Room(IEnumerable<int> ties) => ties.Sum(n => (n + Across(n) - 1) / Across(n) + 0.6f) < 6;

    // An element FM puts between the table's block and its column: only one without a name of its own
    internal static bool Between(string name) => string.IsNullOrEmpty(name) || name == "VisualElement";

    // FM writes a loss in brackets where the page has a minus
    internal static string Minus(string s) => s.Length > 2 && s[0] == '(' && s[^1] == ')' ? "-" + s.Substring(1, s.Length - 2) : s;

    // The club with the lowest figure, from FM's whole list; null while a club of the league is missing in it: the lowest may be that one's
    internal static CompLead Least(List<CompLead> rows, int teams)
    {
        CompLead least = null; double low = double.MaxValue; int n = 0;
        foreach (var q in rows)
        {
            if (!q.Who.Is || !double.TryParse(q.Value.Replace(',', '.'), System.Globalization.NumberStyles.Float, Inv, out double v)) continue;
            n++;
            if (v < low) { low = v; least = q; }
        }
        return teams > 0 && n >= teams ? least : null;
    }
}
