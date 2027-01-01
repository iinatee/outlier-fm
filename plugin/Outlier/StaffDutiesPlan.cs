using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// One responsibility, as FM says it, and who has it. Tag: FM's own value
internal sealed class Duty
{
    public string Name = "", About = "", Id = "", No = "", Slot = ""; public Named Who = new(); public bool You; public bool? Can; public object Tag;
    public string Key => StaffDutiesPlan.KeyOf(Who.Name, Id);
}
internal sealed class DutyGroup { public string Name = ""; public List<Duty> All = new(); }
internal sealed class DutyArea { public string Name = ""; public List<DutyGroup> Groups = new(); public IEnumerable<Duty> All => Groups.SelectMany(g => g.All); }
internal sealed class DutyPerson { public Named P = new(); public string Job = "", Id = "", No = ""; public List<Duty> Rows; public int Count; public bool You; public object Tag; public string Key => StaffDutiesPlan.KeyOf(P.Name, Id); }

// Staff > Responsibilities > Overview (drawings screens/staff-responsibilities/v1, "Build it as drawn", 25 Dec 2026): the staff at the left; at
// the right every area with who has what in it, or all that one person has, by area. No Unity or FM types here (StaffDutiesTests.cs)
internal static class StaffDutiesPlan
{
    internal const float Gap = 12, Left = 344, Foot = 44, RowH = 46, HeadH = 64, GroupH = 41, Side = 14, ChangeW = 98, ChangeH = 30;
    internal const string Everyone = "all", Padlock = "ui-concepts-padlock-closed_small", StaffIcon = "staff";      // drawn here (People): FM's own for the area is the person of its hover icons, and its class for staff has no picture (0.38)

    // FM's icons for the areas, in the order of its list (ResponsibilityTabTypeDataCollection)
    private static readonly string[] Icons = { "game-concepts-board_small", StaffIcon, "game-concepts-scouting-magnifying-glass_small", "game-concepts-transfer_small", "game-concepts-tv_small",
        "game-concepts-training-general_small", "game-concepts-training-tactics_small", "game-concepts-formation_small", "game-concepts-training-set-pieces_small" };

    internal sealed class Look { public List<DutyArea> Areas = new(); public List<DutyPerson> Staff = new(); public string Chosen = Everyone; public HashSet<string> Lost = new(); public Func<string, bool, float> Measured; public Kept Kept; public Func<DutyPerson, Bx> Card; public Func<DutyPerson, bool> Bare; }        // Measured: how wide FM draws words in one line at size 14

    // What the page showed since it was opened. The owner 26 Dec, on 0.37: "Responsibilities that change shouldn't be moved off the screen until it is closed - if I accidentally
    // change responsibility, I don't want to have to find that staff member to change it back": one that goes to another keeps its place with who had it, and
    // says who has it now; the staff keep their order; one who has none left stays in the list
    internal sealed class Kept
    {
        private readonly Dictionary<string, HashSet<string>> _had = new(); private readonly List<DutyPerson> _staff = new();
        internal bool Had(Duty d, DutyPerson p) => _had.TryGetValue(d.Slot, out var who) && who.Contains(p.Key);

        internal void Take(List<DutyArea> areas, List<DutyPerson> staff)
        {
            // FM's own come first, in FM's order; those it no longer names after them, with nothing of FM's to turn to
            foreach (var p in _staff) if (p.No != "" && staff.All(q => q.No != p.No)) staff.Add(new DutyPerson { P = p.P, Job = p.Job, No = p.No, You = p.You });
            foreach (var p in staff) { int i = _staff.FindIndex(q => q.No == p.No && (p.No != "" || q.P.Name == p.P.Name)); if (i < 0) _staff.Add(p); else _staff[i] = p; }
            Tell(areas, staff); Counted(areas, staff); var seen = new Dictionary<string, int>();
            foreach (var a in areas) foreach (var g in a.Groups) foreach (var d in g.All)
            {
                string s = $"{a.Name}/{g.Name}/{d.Name}/{d.About}"; seen[s] = seen.TryGetValue(s, out int n) ? n + 1 : 0; d.Slot = $"{s}/{seen[s]}";
                if (!_had.TryGetValue(d.Slot, out var who)) _had[d.Slot] = who = new(); who.Add(d.Key);
            }
        }

        // The most first, as it was when each was first shown
        private List<string> _order;
        internal List<DutyPerson> Order(List<DutyPerson> staff)
        {
            string Of(DutyPerson p) => p.No != "" ? p.No : p.P.Name; _order ??= StaffDutiesPlan.Order(staff).Select(Of).ToList(); foreach (var p in staff) if (!_order.Contains(Of(p))) _order.Add(Of(p));
            return staff.OrderBy(p => _order.IndexOf(Of(p))).ToList();
        }
    }

    // Two of the staff can have one name: then FM's number for each (No) tells them apart, else the name alone
    internal static void Tell(List<DutyArea> areas, List<DutyPerson> staff)
    {
        bool twins = staff.Select(p => p.P.Name).Distinct().Count() < staff.Count; foreach (var p in staff) p.Id = twins ? p.No : ""; foreach (var d in areas.SelectMany(a => a.All)) d.Id = twins ? d.No : "";
    }
    // How many each has: those that stand here. FM's own figure has some twice (118 of 105, 0.40), so the list said 16 beside a heading of 15
    internal static void Counted(List<DutyArea> areas, List<DutyPerson> staff)
    {
        if (!areas.Any(a => a.All.Any())) return; var n = areas.SelectMany(a => a.All).GroupBy(d => d.Key).ToDictionary(g => g.Key, g => g.Count()); foreach (var p in staff) p.Count = n.TryGetValue(p.Key, out int k) ? k : 0;
    }
    // For the log: which of an area are yours and which the staff's (owner 1 Jan 2027: press conferences for cup matches, given to the assistant, came up all the same)
    internal static string Mine(List<DutyArea> areas, int at) => at < 0 || at >= areas.Count ? "nothing" : $"{areas[at].Name}: " + string.Join("; ", areas[at].Groups.SelectMany(g => g.All.Select(d => $"{g.Name} / {d.Name} = {(d.You ? "you" : d.No == "" ? "nobody" : "staff")}")));

    // FM gave the name as a link to their profile
    internal static bool Opens(Named n) => n.Ref != null && n.Raw?.Contains('\x02') == true;
    internal static string KeyOf(string name, string id) => name + "|" + id;
    internal static string IdOf((int Kind, int No) r) => r.Kind < 0 ? "" : $"{r.Kind}.{r.No}";

    // The same responsibility in what FM said last
    internal static Duty Now(List<DutyArea> areas, Duty d) => d.Slot == "" ? null : areas.SelectMany(a => a.All).FirstOrDefault(x => x.Slot == d.Slot);

    // It is p's from now on, before FM says so
    internal static void Give(Duty d, DutyPerson p, List<DutyPerson> staff)
    {
        if (staff.FirstOrDefault(q => q.No == d.No && q.No != "") is { } had) had.Count = Math.Max(0, had.Count - 1); if (!staff.Contains(p)) staff.Add(p);
        p.Count++; d.Who = new Named { Raw = p.P.Raw, Name = p.P.Name, Ref = p.P.Ref }; d.No = p.No; d.You = p.You; d.Id = p.Id;
    }

    // All that is shown of them: the same again is not drawn again
    internal static string Says(List<DutyArea> areas, List<DutyPerson> staff) =>
        string.Join("\n", staff.Select(p => $"{p.Key} {p.Job} {p.Count} {p.You}").Concat(areas.SelectMany(a => a.Groups.SelectMany(g => g.All.Select(d => $"{a.Name}/{g.Name}/{d.Name}/{d.About}: {d.Key} {d.You} {d.Can}")))));

    // FM's own row shows a name with its links and styles in it, and may set another space or mark: the letters and numbers count
    internal static bool Same(string shown, string words) { static string Of(string s) => string.Concat(NowRule.Plain(s).Where(char.IsLetterOrDigit)).ToLowerInvariant(); string a = Of(shown); return a != "" && a == Of(words); }
    internal static bool ByArea(Look l) => l.Areas.Count > 1 && l.Areas.Any(a => a.All.Any());
    internal static (int You, int Staff) Split(DutyArea a) { int you = a.All.Count(d => d.You); return (you, a.All.Count() - you); }
    internal static string Said((int You, int Staff) n) => $"You {n.You}, staff {n.Staff}";
    internal static List<DutyPerson> Order(IEnumerable<DutyPerson> staff) => staff.OrderByDescending(p => p.Count).ToList();     // (stays in FM's order where the counts are the same)

    // Where each Change stands in the boxes at the right, for FM's list to open under it: within the part that scrolls
    internal readonly record struct Spot(float X, float Y, float W, float H);

    internal static Bx Page(Look l, float w, float h, Dictionary<string, (Duty Duty, Spot At)> changes = null)
    {
        var page = new Bx { W = w, H = h }; bool all = l.Chosen == Everyone && ByArea(l); var one = all ? null : l.Staff.FirstOrDefault(p => p.Key == l.Chosen) ?? l.Staff.FirstOrDefault(p => p.You) ?? l.Staff.FirstOrDefault();
        page.Pick = "sel:" + (all || one == null ? Everyone : one.Key);
        // Undo to Confirm stand under the right side, in both tabs and whoever is chosen: nothing moves when another is
        Staff(page, l, h); float x = Left + Gap, room = w - x; h -= Foot;
        if (all) Areas(page, l, x, room, h); else if (one != null) One(page, l, one, x, room, h, changes);
        return page;
    }

    // ---- the staff ------------------------------------------------------------------------------------------------------------------------------

    private static void Staff(Bx page, Look l, float h)
    {
        var t = Sheet.TileAt(page, "staff", 0, 0, Left, h, "Staff"); float w = Left - 2;
        var staff = l.Kept?.Order(l.Staff) ?? Order(l.Staff); bool every = ByArea(l); int rows = staff.Count + (every ? 1 : 0); float room = h - 2 - Sheet.HeadH; int most = Math.Max(1, staff.Count == 0 ? 1 : staff.Max(p => p.Count));
        var list = t.Add(new Bx { Y = Sheet.HeadH, W = w, H = room, Scrolls = rows * RowH > room, Clip = true, Sig = "staff" }); float y = 0;
        if (every)
        {
            var r = Row(list, y, w, Everyone); y += RowH; var ring = r.Add(new Bx { X = Side, Y = 7, W = 32, H = 32, Fill = Olr.Lifted, Round = 16 });
            for (int i = 0; i < 3; i++) ring.Add(new Bx { X = 10, Y = 11 + i * 5, W = 12, H = 1, Fill = Sheet.Soft });
            Sheet.T(r, Side + 42, 12, 180, "Everyone", 15, Sheet.Txt, true); Count(r, w, l.Areas.Sum(a => a.All.Count()));
        }
        foreach (var p in staff)
        {
            var r = Row(list, y, w, p.Key); y += RowH; Face(r, Side, 7, 32, p.P); float x = Side + 42, bar = 80f * p.Count / most, end = w - Side - 44 - 80 - 10, wide = w - Side - 44 - bar - 10;
            float nx = x + Hovered(l, r, x, 3, p, Left + Gap); float most1 = (p.You ? end - 34 : wide) - nx; string name = Cut(Sheet.Fitted(p.P.Name, most1, 14, true), most1, 14, true); Sheet.T(r, nx, 4, most1, name, 14, Sheet.Txt, true);
            if (p.You) Sheet.T(r, Math.Min(end - 34, nx + Sheet.Wide(name, 14, true) + 2), 5, 34, "You", 12, Sheet.Head, true);
            Sheet.T(r, x, 23, wide - x, Cut(p.Job, wide - x, 12), 12, Sheet.Soft);
            r.Add(new Bx { X = w - Side - 44 - bar, Y = 21, W = Math.Max(2, bar), H = 5, Round = 2, Fill = p.You ? Sheet.Head : Olr.EdgeStrong }); Count(r, w, p.Count);
        }
    }

    // The hover icon before the name, as beside a player's, with the pop-up of our own (StaffCard); from the list it opens beside it, not over it. None for the human
    // manager and where FM knows nothing of them. Returns the room it takes
    internal const string HoverIcon = "ui-concepts-object-preview_small";
    private static float Hovered(Look l, Bx r, float x, float y, DutyPerson p, float aside)
    {
        if (p.You || p.P.Ref == null || l.Bare?.Invoke(p) == true) return 0;
        var i = r.Add(new Bx { X = x, Y = y, W = Sheet.FaceIcon, H = 22, TipTitle = p.P.Name, Tip = new() { ("Job", p.Job), ("Responsibilities", Sheet.N(p.Count)), ("No", p.No) }, Card = () => l.Card?.Invoke(p), Aside = aside, Hand = true });
        i.Add(new Bx { X = 2, Y = 5, W = 12, H = 12, Style = HoverIcon }); return Sheet.FaceIcon + 3;
    }

    private static Bx Row(Bx list, float y, float w, string key)
    {
        var r = list.Add(new Bx { Y = y, W = w, H = RowH, Do = "sel:" + key, Pick = "sel:" + key, Lit = true }); Sheet.Hair(r, 0, RowH - 1, w); return r;
    }
    private static void Count(Bx r, float w, int n) => Sheet.T(r, w - Side - 40, 12, 40, Sheet.N(n), 15, Sheet.Txt, true, 1);
    private static void Face(Bx p, float x, float y, float d, Named who, float ring = 0)
    {
        var b = p.Add(new Bx { X = x - ring, Y = y - ring, W = d + 2 * ring, H = d + 2 * ring, Fill = ring > 0 ? Sheet.Tile : Olr.Lifted, Round = d / 2 + ring }); b.Add(new Bx { X = ring, Y = ring, W = d, H = d, Face = who, Fill = Olr.Lifted, Round = d / 2 });
    }

    // Words that don't fit end in dots
    internal static string Cut(string s, float w, float size, bool bold = false)
    {
        if (Sheet.Wide(s, size, bold) <= w) return s; int n = s.Length; while (n > 1 && Sheet.Wide(s.Substring(0, n).TrimEnd() + "\u2026", size, bold) > w) n--; return s.Substring(0, n).TrimEnd() + "\u2026";
    }

    // ---- everyone: who has what ----------------------------------------------------------------------------------------------------------------

    private static void Areas(Bx page, Look l, float x, float w, float h)
    {
        var areas = l.Areas.Where(a => a.All.Any()).ToList(); int cols = 3, rows = Math.Max(1, (areas.Count + cols - 1) / cols); float cw = (float)Math.Floor((w - Gap * (cols - 1)) / cols), ch = (float)Math.Floor((h - Gap * (rows - 1)) / rows);
        for (int i = 0; i < areas.Count; i++)
        {
            var a = areas[i]; var t = Heading(page, "area" + i, x + i % cols * (cw + Gap), i / cols * (ch + Gap), cw, ch, a.Name, Icon(l, a)); var n = Split(a); float iw = cw - 2, right = iw - Side;
            Bar(t, right - 110, 17, 110, n); string said = Said(n); Sheet.T(t, right - 122 - 130, 10, 130, said, 13, Sheet.Soft, false, 1);
            float room = ch - 2 - Sheet.HeadH; var list = t.Add(new Bx { Y = Sheet.HeadH, W = iw, H = room, Scrolls = a.Groups.Count * GroupH > room + 1, Clip = true, Sig = "area" + i }); float y = 0;
            foreach (var g in a.Groups) { Group(list, y, iw, g); y += GroupH; }
        }
    }

    internal static void Bar(Bx p, float x, float y, float w, (int You, int Staff) n)
    {
        p.Add(new Bx { X = x, Y = y, W = w, H = 5, Fill = Olr.Edge, Round = 2 }); if (n.You > 0) p.Add(new Bx { X = x, Y = y, W = (float)Math.Round(w * n.You / (n.You + n.Staff)), H = 5, Fill = Sheet.Head, Round = 2 });
    }

    private static Bx Heading(Bx page, string key, float x, float y, float w, float h, string name, string icon)
    {
        var t = page.Add(new Bx { Key = key, X = x, Y = y, W = w, H = h, Fill = Sheet.Tile, Edge = Sheet.Edge, Round = Olr.Panel }); Sheet.Band(t, w - 2, Sheet.HeadH); float at = Side; string s = name.ToUpperInvariant();
        if (icon != null) { t.Add(icon == StaffIcon ? new Bx { X = at, Y = 10, W = 18, H = 18, Draw = p => People(p, 18), Sig = StaffIcon } : new Bx { X = at, Y = 10, W = 18, H = 18, Style = icon }); at += 28; }
        t.Add(new Bx { X = at, Y = 8, W = Math.Min(w - at - 60, Sheet.Wide(s, 16, true) + 8), H = 23, Text = s, Size = 16, Ink = Sheet.Head, Bold = true, Narrow = true }); return t;
    }
    // Two people, filled and white as FM's icons beside it, in a square of d
    internal static void People(IPen to, float d)
    {
        var p = new Lens(to, d / 18f); const uint ink = Olr.White;
        void Half(float x, float y, float rx, float ry, double from) { var v = new float[26]; for (int i = 0; i < 13; i++) { double a = Math.PI * (from + (1 - from) * i / 12); v[i * 2] = x + rx * -(float)Math.Cos(a); v[i * 2 + 1] = y - ry * (float)Math.Sin(a); } p.Area(from > 0 ? v.Concat(new[] { v[0], y }).ToArray() : v, ink, 1); }
        p.Disc(6.9f, 6f, 2.6f, ink, 1); Half(6.9f, 15f, 4.9f, 5.1f, 0); p.Disc(12.6f, 6.9f, 2f, ink, 1); Half(12.6f, 15f, 3.9f, 4.4f, 0.47);
    }
    private static string Icon(Look l, DutyArea a) => l.Areas.Count == Icons.Length ? Icons[l.Areas.IndexOf(a)] : null;

    // Who has the group: you first, then who has the most of it
    internal static List<(Duty One, int N)> Holders(DutyGroup g) => g.All.GroupBy(d => d.Key).Select(k => (One: k.First(), N: k.Count())).OrderByDescending(k => k.One.You).ThenByDescending(k => k.N).ToList();
    private static string Called(Duty d, int brief) => d.You ? "You" : string.IsNullOrEmpty(d.Who.Name) ? "Nobody" : brief == 0 ? d.Who.Name : ManagerPlan.Short(d.Who.Name, brief - 1);
    internal static string Who(DutyGroup g, float w, float size)
    {
        var o = Holders(g); if (o.Count == 0) return ""; string s = "";
        for (int k = 0; k < 3; k++)
        {
            string a = Called(o[0].One, k); s = o.Count == 1 ? a : o.Count == 2 ? $"{a} {o[0].N}, {Called(o[1].One, k)} {o[1].N}" : $"{a} {o[0].N}, {o.Count - 1} others {o.Skip(1).Sum(p => p.N)}";
            if (Sheet.Wide(s, size) <= w) return s;
        }
        return o.Count == 2 && Sheet.Wide(s = $"{Called(o[0].One, 2)} {o[0].N}, 1 other {o[1].N}", size) <= w ? s : Cut(s, w, size);
    }

    private static void Group(Bx list, float y, float w, DutyGroup g)
    {
        var r = list.Add(new Bx { Y = y, W = w, H = GroupH, TipTitle = g.Name, Tip = Holders(g).Select(h => (h.One.You ? "You" : h.One.Who.Name, Sheet.N(h.N))).ToList() }); Sheet.Hair(r, 0, GroupH - 1, w);
        var o = Holders(g); int faces = Math.Min(3, o.Count); float right = w - Side, words = right - 64 - 8, room = words - Side, name = Math.Min(room * 0.62f, Sheet.Wide(g.Name, 14) + 10), left = room - name - 12;
        string who = Who(g, left, 13.5f); bool you = o.Count == 1 && o[0].One.You; float need = Math.Min(left, Sheet.Wide(who, 13.5f, you) + 2); name = Math.Min(Sheet.Wide(g.Name, 14) + 10, room - need - 12);
        Sheet.T(r, Side, 10, name, Cut(g.Name, name, 14), 14); var called = Sheet.T(r, words - need, 11, need, who, 13.5f, you ? Sheet.Head : Sheet.Soft, you, 1);
        if (o.Count == 1 && !you && Opens(o[0].One.Who)) { called.Link = o[0].One.Who; called.Hand = true; }
        for (int i = 0; i < faces; i++) Face(r, right - 26 - (faces - 1 - i) * 17, 7, 26, o[i].One.Who, i > 0 ? 2 : 0);
    }

    // ---- one person: all they have ---------------------------------------------------------------------------------------------------------------

    internal static int Lines(Look l, string s, float w, float size, bool bold = false)
    {
        // FM's own width of it where that is known: the guess is up to a tenth too wide
        if (l.Measured is { } measured && s?.Length > 0) { float guess = Sheet.Wide(s, 14, bold), k = measured(s, bold) / guess; if (k > 0.5f && k < 1.5f) { if (guess * k * size / 14 + 3 <= w) return 1; w /= k * 1.02f; } }
        int n = 1; float x = 0, gap = Sheet.Wide(" ", size, bold); foreach (var word in (s ?? "").Split(' ')) { float k = Sheet.Wide(word, size, bold); if (x > 0 && x + gap + k > w) { n++; x = k; } else x += (x > 0 ? gap : 0) + k; } return n;
    }

    // Two that read the same: which of FM's rows is which can't be told, so neither gets a Change here
    internal static bool Alike(Duty a, Duty b) => !ReferenceEquals(a, b) && a.Name == b.Name && (a.About == b.About || a.About == "" || b.About == "");

    private static void One(Bx page, Look l, DutyPerson one, float x, float w, float h, Dictionary<string, (Duty, Spot)> changes)
    {
        var boxes = l.Areas.Select(a => (Area: a, All: a.All.Where(d => d.Key == one.Key || l.Kept?.Had(d, one) == true).ToList())).Where(b => b.All.Count > 0).ToList(); bool Has(Duty d) => d.Key == one.Key; int total = boxes.Sum(b => b.All.Count(Has)), areas = boxes.Count(b => b.All.Any(Has)); var had = boxes.SelectMany(b => b.All).ToList();
        var head = page.Add(new Bx { Key = "head", X = x, Y = 0, W = w, H = HeadH, Fill = Sheet.Tile, Edge = Sheet.Edge, Round = Olr.Panel }); Face(head, 16, 9, 44, one.P);
        float bx = w - 2 - 16; bool open = one.P.Ref != null; if (open) { bx -= 108; var b = head.Add(new Bx { X = bx, Y = 15, W = 108, H = 32, Fill = Sheet.Bar, Edge = Olr.ActionEdge, Round = Olr.Chip }); b.Add(new Bx { Y = 5, W = 106, H = 21, Text = "Open profile", Size = 13, Align = 0, Link = one.P }); bx -= 14; }
        string said = $"{total} {(total == 1 ? "responsibility" : "responsibilities")}" + (l.Areas.Count > 1 ? $" in {areas} {(areas == 1 ? "area" : "areas")}" : ""); Sheet.T(head, bx - 260, 21, 260, said, 13.5f, Sheet.Soft, false, 1);
        float nx = 74 + Hovered(l, head, 74, 10, one, Left + Gap); string called = Sheet.Fitted(one.P.Name, bx - 276 - nx, 18, true);
        // the name opens their profile, as a name does everywhere in FM (owner 26 Dec, on 0.40). As wide as its words: the hand is over them only
        head.Add(new Bx { X = nx, Y = 8, W = Math.Min(bx - 276 - nx, Sheet.Wide(called, 18, true) + 4), H = 25, Text = called, Size = 18, Bold = true, Link = Opens(one.P) ? one.P : null, Hand = Opens(one.P) }); Sheet.T(head, 74, 34, bx - 260 - 90, one.Job, 13, Sheet.Soft);

        float top = HeadH + Gap, room = h - top; int cols = boxes.Count >= 3 || boxes.Sum(b => b.All.Count) > 9 ? 3 : Math.Max(2, boxes.Count); float cw = 0; float[] highs = null;
        // beside FM's scroll bar only where there is one
        foreach (float bar in new[] { 0f, 14f })
        {
            cw = (float)Math.Floor((w - bar - Gap * (cols - 1)) / cols); highs = new float[cols]; foreach (float b in boxes.Select(b => Sheet.HeadH + 2 + b.All.Sum(d => RowHigh(l, d, cw))).OrderByDescending(v => v)) highs[Array.IndexOf(highs, highs.Min())] += b + Gap;
            if (highs.Max() - Gap <= room) break;
        }
        bool more = highs.Max() - Gap > room; highs = new float[cols]; var hold = page.Add(new Bx { Key = "boxes", X = x, Y = top, W = w, H = room, Scrolls = more, Clip = true, Sig = "boxes " + one.Key });
        var tall = boxes.Select(b => (b.Area, b.All, H: Sheet.HeadH + 2 + b.All.Sum(d => RowHigh(l, d, cw)))).OrderByDescending(b => b.H).ToList();
        foreach (var b in tall)
        {
            int c = Array.IndexOf(highs, highs.Min()); float bx0 = c * (cw + Gap), by = highs[c]; var t = Heading(hold, null, bx0, by, cw, b.H, b.Area.Name, Icon(l, b.Area)); highs[c] += b.H + Gap;
            Sheet.T(t, cw - 2 - Side - 40, 10, 40, Sheet.N(b.All.Count(Has)), 13, Sheet.Soft, false, 1); float y = Sheet.HeadH;
            foreach (var d in b.All)
            {
                float rh = RowHigh(l, d, cw), words = WordsW(cw); int nl = Lines(l, d.Name, words, 14, true), al = d.About == "" ? 0 : Lines(l, d.About, words, 12), high = nl * 20 + al * 17; var r = t.Add(new Bx { Y = y, W = cw - 2, H = rh }); Sheet.Hair(r, 0, rh - 1, cw - 2);
                float at = (float)Math.Floor((rh - high) / 2) - 1; r.Add(new Bx { X = Side, Y = at, W = words, H = nl * 20, Text = d.Name, Size = 14, Bold = true, Wrap = nl > 1 });
                // gone to another since the page was opened: in its place, as high as it was, with who has it now where the words about it stood
                if (!Has(d)) { string now = Cut($"Now with {(d.You ? "you" : string.IsNullOrEmpty(d.Who.Name) ? "nobody" : d.Who.Name)}", words, 12, true); r.Add(new Bx { X = Side, Y = at + nl * 20, W = words, H = 18, Text = now, Size = 12, Bold = true, Ink = Sheet.Head }); }
                else if (al > 0) r.Add(new Bx { X = Side, Y = at + nl * 20, W = words, H = al * 17 + 1, Text = d.About, Size = 12, Ink = Sheet.Soft, Wrap = al > 1 });
                float cx = cw - 2 - Side - ChangeW, cy = (float)Math.Floor((rh - ChangeH) / 2);
                if (d.Can == false)
                {
                    // a dark row with a padlock: nothing to press
                    r.Fill = Olr.Well; r.Add(new Bx { X = cx - 20, Y = cy, W = ChangeW + 20, H = ChangeH, Text = "Can't be changed", Size = 12, Ink = Sheet.Soft, Align = 1, Wrap = false });
                    r.Add(new Bx { X = cx - 30, Y = cy + 8, W = 14, H = 14, Style = Padlock });
                }
                else if (d.Can == true && (l.Lost.Contains(d.Name) || had.Any(o => o.Key == d.Key && Alike(o, d)))) r.Add(new Bx { X = cx - 24, Y = cy, W = ChangeW + 24, H = ChangeH, Text = "See Delegation", Size = 12, Ink = Sheet.Soft, Align = 1, Wrap = false });
                else if (d.Can == true)
                {
                    string act = $"change:{changes?.Count ?? 0}"; var k = r.Add(new Bx { X = cx, Y = cy, W = ChangeW, H = ChangeH, Fill = Sheet.Bar, Edge = Olr.ActionEdge, Round = Olr.Chip, Do = act, Lit = true });
                    Sheet.T(k, 12, 4, 60, "Change", 13); k.Add(new Bx { X = ChangeW - 25, Y = 9, W = 12, H = 12, Draw = p => p.Path(new float[] { 2, 4, 6, 8, 10, 4 }, Sheet.Soft, 1, 1.6f), Sig = "v" });
                    if (changes != null) changes[act] = (d, new Spot(bx0 + 1 + cx, by + 1 + y + cy, ChangeW, ChangeH));
                }
                y += rh;
            }
        }
    }
    private static float WordsW(float cw) => cw - 2 - Side * 2 - ChangeW - 38;
    private static float RowHigh(Look l, Duty d, float cw) { float w = WordsW(cw); return Math.Max(54, Lines(l, d.Name, w, 14, true) * 20 + (d.About == "" ? 0 : Lines(l, d.About, w, 12) * 17) + 14); }

    // An area in Delegation's list: how it is split, under its name
    internal static Bx Tab(DutyArea a, float w)
    {
        var page = new Bx { W = w, H = 59 }; var n = Split(a); var t = page.Add(new Bx { Key = "split", W = w, H = 59 }); string s = Said(n); float sw = Sheet.Wide(s, 12) * 1.13f + 4; Sheet.T(t, w - sw, 30, sw, s, 12, Sheet.Soft, false, 1); Bar(t, 0, 37, w - sw - 12, n); return page;
    }

    // Boxes in columns, each put where the most room is: x and y of each, and how high it all is
    internal static (float[] X, float[] Y, float High) Stack(IReadOnlyList<float> highs, int cols, float cw)
    {
        var at = new float[cols]; var x = new float[highs.Count]; var y = new float[highs.Count];
        for (int i = 0; i < highs.Count; i++) { int c = 0; for (int k = 1; k < cols; k++) if (at[k] < at[c] - 0.5f) c = k; x[i] = c * (cw + Gap); y[i] = at[c]; at[c] += highs[i] + Gap; }
        return (x, y, highs.Count == 0 ? 0 : at.Max() - Gap);
    }
}
