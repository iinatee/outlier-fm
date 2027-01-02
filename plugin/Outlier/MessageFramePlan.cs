using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

internal sealed class MsgRow { public string Name = "", Says = ""; public Named Link; }
internal sealed class MsgPart { public string Title = ""; public readonly List<MsgRow> Rows = new(); internal void Put(string name, string says, Named link = null) { if (string.IsNullOrWhiteSpace(says)) return; Rows.RemoveAll(r => r.Name == name); Rows.Add(new MsgRow { Name = name, Says = says, Link = link }); } }
// A line of the list beside a page of advice: pressed, it goes there. N: how many, -1: not said
internal sealed class MsgPlace { public string Title = "", Says = "", Do = ""; public int N = -1; public bool On; }
// What readers say of a piece of news. Who's Ref: a club or a person; Fake: one FM made up, with the first letters of the name alone
internal sealed class MsgVoice { public Named Who = new(); public string Initials = "", Says = ""; public bool Fake, IsClub; }

internal sealed class MsgFacts
{
    public MsgKind Kind; public Named Who = new(); public string Job = ""; public readonly MsgPart About = new(); public readonly List<MsgPart> Parts = new();
    // a match
    public Named Home = new(), Away = new(), Result = new(); public string Score = "", Under = "";
    public readonly List<MsgPlace> Places = new();
    // the page at the left, where it is ours: FM's text (its paragraphs, with the links in them), and one of the three
    public List<Named> Text = new(); public StaffFacts Staff; public List<MsgFinding> Findings; public PastFacts Match; public List<MsgVoice> Voices;
    public bool Own => Staff != null || Findings != null || Voices != null;
    internal MsgPart Part(string title) { var p = Parts.Find(x => x.Title == title); if (p == null) Parts.Add(p = new MsgPart { Title = title }); return p; }
}

// The one frame of a message (drawing screens/messages/overhaul-v2, "Build as drawn", 2 Jan 2027): who or what it is about in a column at the right, and the pages that are ours at the
// left. The header, the foot and FM's own blocks are the skin's (inbox.py, messages.uss). No boxes: a heading, a line under it, and rows a line apart. No Unity or FM types here
internal static class MessageFramePlan
{
    internal const float SideW = MessageFrameRule.SideW, FootH = 72, Pad = 28, RowH = 40, Body = 18, TextW = 860; private const float MainPad = 29;
    internal const string Ack = "msg:ack", Apply = "msg:apply";

    private static void Hr(Bx b, float x, float y, float w) => b.Add(new Bx { X = x, Y = y, W = w, H = 1, Fill = Olr.Rule });
    private static float Head(Bx b, float x, float y, float w, string s) { b.Add(new Bx { X = x, Y = y, W = w, H = 22, Text = s.ToUpperInvariant(), Size = 17, Ink = Olr.Accent, Bold = true, Narrow = true }); Hr(b, x, y + 31, w); return y + 32; }

    // ---- the column at the right ------------------------------------------------------------------------------------------------------------------------------------------

    internal static Bx Side(MsgFacts f, float h)
    {
        var page = new Bx { W = SideW, H = h }; var all = page.Add(new Bx { Key = "side", W = SideW, H = h, Fill = Olr.Tile, Scrolls = true, Sig = "msg-side" }); const float w = SideW - 2 * Pad; float y = Pad;
        if (f.Kind == MsgKind.Advice) { foreach (var g in f.Places.GroupBy(p => p.Title)) { if (y > Pad) y += 26; y = Head(all, Pad, y, w, g.Key); foreach (var p in g) y = Place(all, p, y, w); } return page; }
        y = f.Kind == MsgKind.Match ? Teams(all, f, y, w) : Who(all, f, y, w);
        foreach (var r in f.About.Rows) y = Row(all, r, y, w);
        foreach (var p in f.Parts.Where(p => p.Rows.Count > 0)) { y = Head(all, Pad, y + 26, w, p.Title); foreach (var r in p.Rows) y = Row(all, r, y, w); }
        all.Add(new Bx { Y = y, W = 1, H = Pad }); return page;
    }

    private static float Who(Bx b, MsgFacts f, float y, float w)
    {
        const float d = 104; float x = (SideW - d) / 2; bool person = f.Kind is MsgKind.Player or MsgKind.Staff; var pic = new Bx { X = x, Y = y, W = d, H = d }; if (person) pic.Face = f.Who; else pic.Badge = f.Who; b.Add(pic); y += d + 14;
        float z = 22; int n = ReportPlan.Lines(f.Who.Name, z, w, true); while (n > 2 && z > 16) n = ReportPlan.Lines(f.Who.Name, --z, w, true); float h = n * (float)Math.Ceiling(z * 1.3f);
        b.Add(new Bx { X = Pad, Y = y, W = w, H = h, Text = f.Who.Name, Size = z, Ink = White, Bold = true, Wrap = n > 1, Align = 0, Link = f.Who }); y += h + 4;
        if (f.Job != "") { ReportPlan.Fit(b, Pad, y, w, f.Job, 15, Soft, false, 0); y += 22; } return y + 18;
    }

    private static float Teams(Bx b, MsgFacts f, float y, float w)
    {
        const float d = 72; float z = 38; while (z > 22 && Wide(f.Score, z, true) > w - 2 * d - 24) z -= 2; y += 6;
        b.Add(new Bx { X = Pad + 4, Y = y, W = d, H = d, Badge = f.Home }); b.Add(new Bx { X = Pad + w - d - 4, Y = y, W = d, H = d, Badge = f.Away });
        T(b, Pad + d, y + d / 2 - z * 0.7f, w - 2 * d, f.Score == "" ? "v" : f.Score, f.Score == "" ? 20 : z, f.Score == "" ? Soft : White, f.Score != "", 0, f.Score != "" && f.Result.Is ? f.Result : null); y += d + 12;
        string both = $"{f.Home.Name} v {f.Away.Name}"; if (Wide(both, 15) > w * 1.08f) both = $"{Short(f.Home)} v {Short(f.Away)}"; ReportPlan.Fit(b, Pad, y, w, both, 15, Soft, false, 0); y += 22;
        if (f.Under != "") { ReportPlan.Fit(b, Pad, y, w, f.Under, 14, Soft, false, 0); y += 21; } return y + 16;
    }
    private static string Short(Named n) => n.Brief != "" ? n.Brief : n.Name;

    // What it is called at the left, what FM says at the right; where both have no room in one line, what FM says under it, whole
    private static float Row(Bx b, MsgRow r, float y, float w)
    {
        float nw = Wide(r.Name, 15) + 2, room = w - nw - 12; bool two = Wide(r.Says, 15, true) > room * 1.1f; float h = two ? 60 : RowH; var q = b.Add(new Bx { X = Pad, Y = y, W = w, H = h });
        T(q, 0, 9, nw, r.Name, 15, Soft); if (two) ReportPlan.Fit(q, 0, 31, w, r.Says, 15, Txt, true, -1, r.Link); else ReportPlan.Fit(q, nw + 12, 9, room, r.Says, 15, Txt, true, 1, r.Link); Hr(q, 0, h - 1, w); return y + h;
    }

    private static float Place(Bx b, MsgPlace p, float y, float w)
    {
        const float h = 44; var q = b.Add(new Bx { X = Pad, Y = y, W = w, H = h, Fill = p.On ? Olr.Picked : null, Do = p.On ? null : p.Do, Lit = !p.On }); if (p.On) q.Add(new Bx { W = 3, H = h, Fill = Olr.Accent });
        ReportPlan.Fit(q, 14, 11, w - 14 - 44, p.Says, 15, p.On ? White : Soft); if (p.N >= 0) T(q, w - 44, 11, 32, N(p.N), 15, Txt, true, 1); Hr(q, 0, h - 1, w); return y + h;
    }

    // ---- the pages that are ours ------------------------------------------------------------------------------------------------------------------------------------------

    internal static Bx Main(MsgFacts f, float w, float h)
    {
        var page = new Bx { W = w, H = h }; var all = page.Add(new Bx { Key = "main", W = w, H = h, Scrolls = true, Sig = "msg-main" }); float iw = w - MainPad - 32, y = Pad - 2, tw = Math.Min(TextW, iw);
        foreach (var p in f.Text) { int n = ReportPlan.Lines(p.Name, Body, tw); float ph = n * 28; all.Add(new Bx { X = MainPad, Y = y, W = tw, H = ph, Text = p.Name, Size = Body, Wrap = true, Ink = Txt, Link = p.Raw.IndexOf('\x02') >= 0 ? p : null }); y += ph + 14; }
        if (f.Text.Count > 0) y += 12;
        if (f.Staff != null) y = Attributes(all, f.Staff, y, iw); else if (f.Findings != null) y = Graphs(all, f, y, iw, h); else if (f.Voices is { Count: > 0 }) y = Said(all, f.Voices, y, iw);
        all.Add(new Bx { Y = y, W = 1, H = 24 }); return page;
    }

    private static float Attributes(Bx b, StaffFacts s, float top, float w)
    {
        var cols = new List<(string, List<ManagerPlan.Attr>)>(); void Col(string name, List<ManagerPlan.Attr> l) { if (l.Any(a => !StaffFacts.None(a))) cols.Add((name, l)); }
        Col("Coaching", s.Own); Col("Mental", s.Mental); Col("Knowledge", s.Knowledge); var more = s.Analysis.Concat(s.Medical).Where(a => !StaffFacts.None(a)).ToList();
        const float gap = 40; float cw = (w - 2 * gap) / 3, x = MainPad, low = top;
        float Rows(float x0, float y, string name, List<ManagerPlan.Attr> l)
        {
            y = Head(b, x0, y, cw, name); foreach (var a in l)
            {
                string v = StaffFacts.None(a) ? "-" : a.Text != "" ? a.Text : double.IsNaN(a.Value) ? "-" : ((int)Math.Round(a.Value)).ToString(Inv); float vw = Math.Max(30, Wide(v, 17, true)); var q = b.Add(new Bx { X = x0, Y = y, W = cw, H = RowH });
                ReportPlan.Fit(q, 0, 9, cw - vw - 10, a.Name, 15, Txt); T(q, cw - vw, 8, vw, v, 17, double.IsNaN(a.Value) || v == "-" ? Soft : Scale.Attr((float)a.Value), true, 1); Hr(q, 0, RowH - 1, cw); y += RowH;
            }
            return y;
        }
        for (int i = 0; i < cols.Count; i++) { float y = Rows(x, top, cols[i].Item1, cols[i].Item2); if (i == cols.Count - 1 && i > 0 && more.Count > 0) y = Rows(x, y + 26, "Analysis and medical", more); low = Math.Max(low, y); x += cw + gap; }
        return low;
    }

    // FM's findings that have a graph, in columns, each under its graph; the others under them as they are
    private static float Graphs(Bx b, MsgFacts f, float top, float w, float h)
    {
        const float gap = 32; var drawn = f.Match == null ? new List<MsgFinding>() : new[] { "mom", "race", "net" }.Select(k => f.Findings.Find(x => x.Key == k)).Where(x => x != null && Has(f.Match, x.Key)).ToList(); float low = top;
        if (drawn.Count > 0)
        {
            float cw = (float)Math.Floor((w - (drawn.Count - 1) * gap) / drawn.Count), x = MainPad; if (cw > 560) cw = 560; float says = drawn.Max(d => d.Says.Sum(s => ReportPlan.Lines(s, 15, cw) * 23f + 8) + 31 * d.More.Count), left = f.Findings.Where(x => !drawn.Contains(x)).Sum(x => Math.Max(1, x.Says.Count) + x.More.Count), gh = Math.Clamp(h - top - 32 - 14 - 16 - says - 30 - (left > 0 ? 50 + 48 * left : 0), 220, 330);
            foreach (var d in drawn)
            {
                float y = Head(b, x, top, cw, d.Key == "net" ? "Pass Maps" : d.Title) + 14;
                if (d.Key == "net") { float ph = (gh - 2 * 22 - 10) / 2; foreach (bool home in new[] { true, false }) { var s = f.Match.Report.Now.Of(home); T(b, x, y, cw, s.Team.Name, 13, Soft); var t = MatchGrid.Finding(f.Match, home ? "hnet" : "anet", cw, ph); t.X = x; t.Y = y + 22; b.Add(t); y += ph + 27; } y -= 5; }
                else { var t = MatchGrid.Finding(f.Match, d.Key, cw, gh); t.X = x; t.Y = y; b.Add(t); y += gh; }
                y += 16; var on = new List<Bx>(); void Opens(float y0, float h0, int row) { if (row >= 0) on.Add(new Bx { X = x, Y = y0, W = cw, H = h0, Do = "msg:graph:" + row, Lit = true, HotA = 0.25f, Round = 4, TipTitle = "Open FM's graph", Tip = new() }); }
                Opens(top, y - top, d.Row); for (int i = 0; i < d.Says.Count; i++) { float sh = ReportPlan.Lines(d.Says[i], 15, cw) * 23f; b.Add(new Bx { X = x, Y = y, W = cw, H = sh, Text = d.Says[i], Size = 15, Wrap = true, Ink = Txt }); Opens(y - 2, sh + 4, d.Rows[i]); y += sh + 8; }
                // FM has the same thing twice, with a graph each: the other one too
                foreach (int row in d.More) { ReportPlan.Fit(b, x, y, cw, "Open FM's other graph", 15, Olr.Accent, true); Opens(y - 2, 27, row); y += 31; }
                foreach (var o in on) b.Add(o); low = Math.Max(low, y); x += cw + gap;
            }
            low += 18;
        }
        var rest = f.Findings.Where(x => !drawn.Contains(x)).ToList(); if (rest.Count == 0) return low; low = Head(b, MainPad, low, w, drawn.Count > 0 ? "Also seen" : "Key findings"); float lw = Math.Min(w - 260, 900);
        var each = new List<MsgFinding>(); foreach (var r in rest) { if (r.Says.Count == 0) each.Add(r); for (int i = 0; i < r.Says.Count; i++) { var one = new MsgFinding { Key = r.Key, Title = r.Title, Row = i == 0 ? r.Row : r.Rows[i] }; one.Says.Add(r.Says[i]); each.Add(one); } foreach (int row in r.More) each.Add(new MsgFinding { Title = r.Title, Row = row }); }
        foreach (var r in each) { string s = string.Join(" ", r.Says); int n = ReportPlan.Lines(s, 15, lw); float rh = Math.Max(48, n * 23 + 22); var q = b.Add(new Bx { X = MainPad, Y = low, W = w, H = rh, Do = r.Row < 0 ? null : "msg:graph:" + r.Row, Lit = r.Row >= 0 }); ReportPlan.Fit(q, 0, 11, 228, r.Title, 15, White, true); q.Add(new Bx { X = 244, Y = 11, W = lw, H = n * 23, Text = s, Size = 15, Wrap = true, Ink = Txt }); Hr(q, 0, rh - 1, w); low += rh; }
        return low;
    }
    private static bool Has(PastFacts p, string key) => key switch { "mom" => p.Report.Now.Momentum.Count > 0, "race" => p.Report.Chances.Count > 1, _ => p.Report.Now.Home.Net is { Men.Count: > 0 } || p.Report.Now.Away.Net is { Men.Count: > 0 } };
    internal static bool Drawn(MsgFacts f) => f.Match != null && f.Findings != null && f.Findings.Where(x => x.Key != "").All(x => Has(f.Match, x.Key));

    private static float Said(Bx b, List<MsgVoice> all, float top, float w)
    {
        top = Head(b, MainPad, top, w, "Top reactions") + 16; const float gap = 40; float cw = (w - 2 * gap) / 3, low = top;
        for (int row = 0; row * 3 < all.Count; row++)
        {
            float from = low; for (int i = row * 3; i < Math.Min(all.Count, row * 3 + 3); i++)
            {
                var v = all[i]; float x = MainPad + i % 3 * (cw + gap), y = from; if (v.Fake) b.Add(new Bx { X = x, Y = y, W = 36, H = 36, Fill = Olr.Lifted, Round = 18 }).Add(new Bx { W = 36, H = 36, Text = v.Initials, Size = 13, Ink = Second, Bold = true, Align = 0 });
                else { var pic = new Bx { X = x, Y = y, W = 36, H = 36 }; if (v.IsClub) pic.Badge = v.Who; else pic.Face = v.Who; b.Add(pic); }
                ReportPlan.Fit(b, x + 48, y + 7, cw - 48, v.Who.Name, 15, White, true, -1, v.Fake ? null : v.Who); int n = ReportPlan.Lines(v.Says, 15, cw); b.Add(new Bx { X = x, Y = y + 48, W = cw, H = n * 24, Text = v.Says, Size = 15, Wrap = true, Ink = Second }); low = Math.Max(low, y + 48 + n * 24 + 26);
            }
        }
        return low;
    }
    private const uint Second = Olr.Second;

    // ---- the foot of a page of advice: FM's two buttons over its list, where every message has its buttons -----------------------------------------------------------------

    internal static Bx Foot(float w, string ack, bool canAck, string apply, bool canApply)
    {
        var page = new Bx { W = w, H = FootH }; var b = page.Add(new Bx { Key = "foot", W = w, H = FootH, Fill = Olr.Bar }); b.Add(new Bx { W = w, H = 1, Fill = Olr.Rule }); float right = w - 28;
        void Put(string s, bool can, string act, bool main)
        {
            if (string.IsNullOrEmpty(s)) return; float bw = Wide(s, 15, main) + 40; right -= bw; var q = b.Add(new Bx { X = right, Y = 16, W = bw, H = 40, Fill = !can ? null : main ? Olr.Main : Olr.Lifted, Edge = !can ? Olr.Rule : main ? Olr.MainEdge : Olr.ActionEdge, Round = 4, Do = can ? act : null, Lit = can });
            q.Add(new Bx { W = bw - 2, H = 38, Text = s, Size = 15, Ink = can ? White : Mute, Align = 0 }); right -= 12;
        }
        Put(apply, canApply, Apply, true); Put(ack, canAck, Ack, false); return page;
    }
}
