using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.RecruitDraw;
using static Outlier.Sheet;

namespace Outlier;

// Find Players as three steps (the owner 1 Jan 2027, on 0.57.0: "I think you need to show each position in the tactic rather than trying to clump
// positions together ... I still don't understand how to use it?", 20:13 "Build it as drawn"): first the team, every one of the eleven places by itself
// with who plays there and the role (FindTeam.cs); then the players found for the place that was pressed, under a sentence that says what is looked
// for (FindList.cs), in the table Scout Reports has too (FindTable.cs); beside them the one that was pressed, against our own, and what can be done
// (FindCase.cs). FindCompare.cs has the Compare tab, ReportPage.cs Scout Reports. Boxes only; FindRule.cs says what follows from what is known.
internal static partial class FindPlan
{
    internal const float FindW = 1440, FindH = 780, TabW = 1960, TabH = 800, ReportW = 1440, ReportH = 850;      // the least each page needs: Find Players and Scout Reports fit a 16:9 screen as they are, Compare is made smaller there
    internal static (float W, float H) Least(string tab) => tab == "find" ? (FindW, FindH) : tab == "reports" ? (ReportW, ReportH) : (TabW, TabH);

    private const float BarH = 48, StepH = 58, StepsY = Top + BarH + 10, BodyY = StepsY + StepH + 10, Gap = 10;
    private static bool Roomy(float w) => w > 1850;               // 21:9; else 16:9
    private static float CaseW(float w) => Roomy(w) ? 500 : 430;

    // Find Players, or Compare. Scout Reports is a page of its own (Reports)
    internal static Bx Build(Recruiting f, RecruitView v, float w, float h)
    {
        var page = new Bx { W = w, H = h };
        if (v.Find.Tab == "compare") { Strip(page, f, v, w); Compare(page, f, v, w, StepsY, h - StepsY - Top); }
        else Find(page, f, v, w, h);
        return page;
    }

    // ---- the strip on top: the two parts of it, and the money -----------------------------------------------------------------------------

    private static void Strip(Bx page, Recruiting f, RecruitView v, float w)
    {
        var t = page.Add(new Bx { Key = "strip", X = Left, Y = Top, W = w - Left * 2, H = BarH, Fill = Tile, Edge = Edge, Round = 8 }); float x = 6, ih = BarH - 2; int with = With(f, v.Find).Count;
        foreach (var (key, name, badge) in new[] { ("find", "Find Players", ""), ("compare", "Compare", with > 0 ? with.ToString(Inv) : "") })
        {
            bool on = v.Find.Tab == key; float tw = Wide(name, 16, true) + 4, bw = badge == "" ? 0 : Wide(badge, 12.5f, true) + 18, all = 40 + tw + (bw > 0 ? bw + 10 : 0);
            var b = t.Add(new Bx { X = x, W = all, H = ih, Do = on ? null : "tab:" + key, Lit = !on });
            T(b, 20, 11, tw, name, 16, on ? White : Soft, true);
            if (bw > 0) { var n = b.Add(new Bx { X = 20 + tw + 8, Y = ih / 2 - 10, W = bw, H = 20, Fill = Main, Round = 10 }); n.Add(new Bx { W = bw, H = 20, Text = badge, Size = 12.5f, Ink = White, Bold = true, Align = 0 }); }
            if (on) b.Add(new Bx { X = 6, Y = ih - 3, W = all - 12, H = 3, Fill = Olr.Accent });
            x += all;
        }
        float right = t.W - 2 - 8;
        if (f.ClubRef != null) { RecruitDraw.Fm(t, right - 150, 6, 150, Do.Budgets, f.ClubRef, "Adjust Budgets"); right -= 150 + 36; }
        var p = f.Purse; string window = p.Window == "" ? "" : p.Window.StartsWith("Opens", StringComparison.Ordinal) && p.WindowDays > 0 ? $"Opens in {p.WindowDays:0} {(p.WindowDays == 1 ? "day" : "days")}" : p.WindowDays > 0 ? $"Open, {p.WindowDays:0} {(p.WindowDays == 1 ? "day" : "days")} left" : p.Window;
        var money = Funds(f, false); money.Insert(0, ("Transfer window", Roomy(w) ? window : "", false)); Funds(t, right, 4, money, 36);
    }
    // What there is to spend, as far as FM says it, in the order it stands in
    private static List<(string Label, string Value, bool Low)> Funds(Recruiting f, bool scouting)
    {
        var p = f.Purse; string M(double d) => double.IsNaN(d) ? "" : Money(d, p.Sign); var l = new List<(string, string, bool)> { ("Transfer budget", M(p.Transfer), p.Transfer < 0), ("Wages left", M(p.Wages) is { Length: > 0 } a ? $"{a} {p.Per}".Trim() : "", p.Wages < 0) };
        if (scouting) l.Add(("Scouting budget left", M(p.Scouting), p.Scouting < 0)); return l;
    }
    // They end at right; returns where the room before them ends
    private static float Funds(Bx t, float right, float y, List<(string Label, string Value, bool Low)> all, float gap)
    {
        for (int i = all.Count - 1; i >= 0; i--)
        {
            var (label, value, low) = all[i]; if (value == "") continue; float vw = Math.Max(Wide(value, 15, true), Wide(label, 12.5f)) + 4; right -= vw;
            T(t, right, y, vw, label, 12.5f, Soft); T(t, right, y + 17, vw, value, 15, low ? Olr.BadText : White, true); right -= gap;
        }
        return right;
    }
    private static string Money(double v, string sign) => RecruitRule.Money(v, sign);

    // ---- the three steps: where one is, and what comes next ------------------------------------------------------------------------------

    private enum Is { Later, Now, Done }
    // at: where the second and the third begin, in the page
    private static void Steps(Bx page, float w, float two, float three, params (string Title, string Tells, Is Is, string Do)[] all)
    {
        var t = page.Add(new Bx { Key = "steps", X = Left, Y = StepsY, W = w - Left * 2, H = StepH, Fill = Tile, Edge = Edge, Round = 8, Clip = true }); float ih = StepH - 2; float[] at = { 0, two - Left - 1, three - Left - 1, t.W - 2 };
        for (int i = 0; i < 3; i++)
        {
            var (title, tells, is_, act) = all[i]; float sw = at[i + 1] - at[i]; var b = t.Add(new Bx { X = at[i], W = sw, H = ih, Fill = is_ == Is.Now ? Olr.Picked : null, Do = act, Lit = act != null });
            if (i > 0) t.Add(new Bx { X = at[i], W = 1, H = ih, Fill = Olr.Rule });
            var o = b.Add(new Bx { X = 20, Y = ih / 2 - 16, W = 32, H = 32, Fill = is_ == Is.Now ? Main : null, Edge = is_ switch { Is.Now => Olr.FaceRing, Is.Done => Olr.GoodText, _ => Olr.ActionEdge }, Round = 16 });
            o.Add(new Bx { W = 30, H = 30, Text = (i + 1).ToString(Inv), Size = 15, Bold = true, Align = 0, Ink = is_ switch { Is.Now => White, Is.Done => Olr.GoodText, _ => Soft } });
            T(b, 66, 5, sw - 76, Fit(title, sw - 76, 16, true), 16, is_ switch { Is.Now => White, Is.Done => Txt, _ => Soft }, true); T(b, 66, 28, sw - 76, tells, 14, is_ == Is.Now ? Olr.Second : Soft);
        }
    }

    // ---- pieces -----------------------------------------------------------------------------------------------------------------------------

    // A share of 100 as a ring, with the figure in it
    internal static Bx Ring(Bx p, float x, float y, float d, int v, float size, List<(string, string)> tip = null)
    {
        uint c = Scale.Band(v); float th = d >= 60 ? 4.5f : 4, r = d / 2 - th / 2;
        var b = p.Add(new Bx { X = x, Y = y, W = d, H = d, Sig = $"ring {v} {c}", TipTitle = tip == null ? null : $"Match {v}", Tip = tip, Draw = q => { q.Ring(d / 2, d / 2, r, Olr.Lifted, 1, th); if (v > 0) q.Path(Arc(d / 2, d / 2, r, -90, -90 + 3.6f * Math.Min(99.9f, v)), c, 1, th); } });
        b.Add(new Bx { W = d, H = d, Text = v.ToString(Inv), Size = size, Ink = White, Bold = true, Align = 0 });
        return b;
    }
    // What the figure is made of
    private static List<(string, string)> Made(FindRule.Seek s, FindRule.Case c)
    {
        var l = new List<(string, string)>(); var v = s.V;
        for (int k = 0; k < v.W.Length; k++) if (v.W[k] > 0) l.Add((FindRule.Kinds[k].Name, FindRule.Evidence(k, c.P, c.Role, s.BestRole, s.F.Purse) is { } e ? $"{e:0} of 100, counts {v.W[k]} of 3" : $"Not known, counts as average"));
        return l;
    }

    // A choice in a sentence, which opens under itself; returns where it ends
    private static float Token(Bx p, float x, float y, string s, string act, bool open, float size = 16, float w = 0, float h = 38)
    {
        float tw = Wide(s, size, true) * 0.96f + 3; if (w <= 0) w = 13 + tw + 9 + 11 + 12;
        var b = p.Add(new Bx { X = x, Y = y, W = w, H = h, Fill = open ? Olr.Action : Olr.Picked, Edge = Olr.MainEdge, Round = 5, Do = act, Lit = true }); T(b, 12, (h - 2) / 2 - (float)Math.Ceiling(size * 1.4f) / 2, w - 12 - 34 + 4, s, size, White, true);
        b.Add(new Bx { X = w - 2 - 23, Y = (h - 2) / 2 - 4, W = 12, H = 8, Sig = open ? "up" : "down", Draw = q => q.Area(open ? new[] { 1f, 7f, 6, 1, 11, 7 } : new[] { 1f, 1f, 6, 7, 11, 1 }, Olr.Second, 1) }); return x + w;
    }
    // Words as they fit, whole words only
    private static string Brief2(string s, float w, float size)
    {
        if (Wide(s, size) <= w) return s; var l = s.Split(' ').ToList();
        while (l.Count > 1) { l.RemoveAt(l.Count - 1); string q = string.Join(" ", l).TrimEnd(','); if (Wide(q, size) <= w) return q; }
        return s;
    }
    // A tick, what it is for, how many it is
    private static Bx Tick(Bx p, float x, float y, float w, float h, bool on, string text, int count, string act, bool can = true)
    {
        var b = p.Add(new Bx { X = x - 4, Y = y, W = w + 8, H = h, Round = 4, Do = can ? act : null, Lit = can }); float m = h / 2;
        TickBox(b, 4, m, on, can);
        float cw = count < 0 ? 0 : Wide(count.ToString("#,0", Inv), 14) + 2; T(b, 31, m - 10, w - 27 - cw - 4, text, 14, can ? Txt : Mute); if (count >= 0) T(b, w + 4 - cw, m - 10, cw, count.ToString("#,0", Inv), 14, count > 0 ? Txt : Mute, false, 1);
        return b;
    }
    internal static void TickBox(Bx b, float x, float m, bool on, bool can = true)
    {
        var q = b.Add(new Bx { X = x, Y = m - 8.5f, W = 17, H = 17, Fill = on ? Main : Olr.Well, Edge = on ? Olr.MainEdge : can ? Olr.ActionEdge : Olr.Rule, Round = 4 });
        if (on) q.Add(new Bx { W = 15, H = 15, Sig = "tick", Draw = d => d.Path(new[] { 3.5f, 7.8f, 6.4f, 10.6f, 11.5f, 4.4f }, White, 1, 1.8f) });
    }
    // How many lines some words take in a width
    internal static int Lines(string s, float w, float size)
    {
        int n = 1; float at = 0, space = size * 0.38f;
        foreach (string word in (s ?? "").Split(' ')) { float ww = Wide(word, size); if (at > 0 && at + space + ww > w) { n++; at = ww; } else at += (at > 0 ? space : 0) + ww; }
        return n;
    }
    // A reason with its sign before it, on as many lines as it takes; returns how high it is
    private const float LineH = 19;
    private static float Reason(Bx p, float x, float y, float w, char sign, string s, float size = 14)
    {
        T(p, x, y, 12, sign == '-' ? "\u2013" : sign.ToString(), size, sign == '+' ? Olr.GoodText : sign == '-' ? Olr.BadText : Olr.Accent, true);
        int n = Lines(s, w - 16, size); if (n == 1) { T(p, x + 16, y, w - 16, s, size); return LineH + 7; }
        p.Add(new Bx { X = x + 16, Y = y, W = w - 16, H = n * LineH + 1, Text = s, Size = size, Wrap = true }); return n * LineH + 7;
    }
    private static float Needs(string s, float w, float size = 14) => Lines(s, w - 16, size) * LineH + 7;
    // Hover icon and name, one size
    private static void Name(Bx b, float x, float mid, float w, Prospect p, float size, Recruiting f) { while (size > 13 && Full(Fit(p.P.Name, w - FaceIcon - 5, size, true), size, true) > w - FaceIcon - 5) size--; Who(b, x, mid, w, p.P, 0, size, true, White, Facts(p, f.Purse.Sign)); }
    private static void ClubOf(Bx b, float x, float mid, float w, Prospect p) { if (p.Free || !p.Club.Is) T(b, x, mid - 9.5f, w, p.Free ? "Free agent" : "Club not known", 13.5f, Soft); else ClubAt(b, x, mid, w, p.Club, Soft); }
    private static bool Dear(Prospect p, Recruiting f) => !p.Ours && !double.IsNaN(f.Purse.Transfer) && FindRule.Fee(p) > Math.Max(0, f.Purse.Transfer);
    private static string Worth(Prospect p) => p.Free ? "Free" : p.ValueText;
    private static string Pay(Prospect p, Recruiting f, bool per = false) => double.IsNaN(p.Wage) ? "" : OfferFigures.Short(p.Wage, f.Purse.Sign) + (per && f.Purse.Per != "" ? " " + f.Purse.Per : "");
    private static uint RoleInk(double v) => Scale.Attr((float)v);
    private static void Unknown(Bx b, float x, float mid, float w, sbyte align, string s = "Not known") => T(b, x, mid - 9.5f, w, s, 13, Mute, false, align);


    // ---- who is looked at --------------------------------------------------------------------------------------------------------------------

    internal static List<Prospect> With(Recruiting f, FindView v) => v.With.Select(id => f.Found.Find(p => p.Id == id)).Where(p => p != null).ToList();

    // The place that was pressed; null: none, and the page has the team. Where the tactic has changed since, the same position in it
    internal static Need At(Recruiting f, RecruitView v)
    {
        if (v.Pos == "" || f.Needs.Count == 0) return null; if (f.Of(v.Pos) is { } n) return n;
        int cut = v.Pos.IndexOf('-'); string of = cut < 0 ? v.Pos : v.Pos.Substring(0, cut); n = f.Needs.Find(q => q.At.Key == of); v.Pos = n?.Key ?? ""; if (n != null) v.Find.Last = v.Pos; return n;
    }
    // The page is left: whoever was beside the list is there again at the next visit
    internal static void Gone(RecruitView v) => v.Find.Auto = "";
    // The place, its list as it stands, and the one of it that is looked at
    internal static (FindRule.Seek S, List<FindRule.Case> List, FindRule.Case Sel) Chosen(Recruiting f, RecruitView v)
    {
        var n = At(f, v); if (n == null) return (null, new(), null); var q = v.Find;
        var s = new FindRule.Seek(f, n, q); if (n.Man == null && q.Show is 1 or 2) q.Show = 0; var l = FindRule.Ordered(s).Where(c => FindRule.In(c, q.Show)).ToList(); var by = ListOf(q);
        if (by.Of(q.Sort) is { } col && v.Cols.Has(by, col.Key)) l = ColumnRule.Sorted(l, c => Of(f, v, new Line(s, c), col), col.Low, q.Turn);
        int most = q.Show == 0 ? FindRule.MostShown : FindRule.MostShown * 2; if (l.Count > most) l = l.Take(most).ToList();
        q.Marks.Seen = l.Select(c => c.P.Id).ToList();
        // who was pressed; else the first, and the first again once the list has been put in another order (everybody at its top has been read, or a heading was pressed)
        string order = q.OrderOf + "|" + q.Sort + "|" + q.Turn; var sel = v.Sel == q.Auto && order != q.AutoOf ? null : l.Find(c => c.P.Id == v.Sel);
        if (sel == null && l.Count > 0) { sel = l[0]; v.Sel = q.Auto = sel.P.Id; q.AutoOf = order; }
        return (s, l, sel);
    }

    private static void Find(Bx page, Recruiting f, RecruitView v, float w, float h)
    {
        Comes(v, w); var (s, list, sel) = Chosen(f, v); var at = new Dictionary<string, (float X, float Y, float W)>(); var q = v.Find; float y = Top + AskH + Gap, body = h - y - Top;
        if (s == null)
        {
            Strip(page, f, v, w); body = h - BodyY - Top; float third = (float)Math.Floor((w - Left * 2) / 3); Steps(page, w, Left + third, Left + 2 * third, ("Choose a position", f.Needs.Count > 0 && f.Needs.TrueForAll(n => n.Open) ? "Nobody is picked yet, so your best are shown" : "Press a place in your team", Is.Now, null), ("Choose a player", "The best found for that place", Is.Later, null), ("Offer, scout or shortlist", "For the player you chose", Is.Later, null));
            if (f.Needs.Count == 0) Nothing(Panel(page, "team", Left, BodyY, w - Left * 2, body, null), f.OwnIn ? "No players yet" : Wait(f, "Reading your squad\u2026"), f.OwnIn ? "The positions come from your tactic and your players. They show here once FM has them." : "It takes a moment after a save has loaded.");
            else Team(page, f, v, w, BodyY, body);
        }
        else
        {
            RoleSet(s); page.Pick = $"sel:{sel?.P.Id}"; float cw = CaseW(w), lw = w - Left * 2 - (Hidden(v) ? 0 : cw + Gap);
            Ask(page, f, v, s, w, at); List(page, f, v, s, list, w, Left, y, lw, body); if (!Hidden(v)) Case(page, f, v, s, sel, Left + lw + Gap, y, cw, body);
        }
        if (q.Open != "") Hanging(page, f, v, s, w, h, at);
        else if (s != null && !q.Front && ColumnMenu.Draw(w, h, v.Cols, ListOf(q), v.Pick, Room(TableW(v, ListOf(q), w)), ColGap) is { } menu) page.Add(menu);
    }
    private static void Nothing(Bx t, string title, string why)
    {
        T(t, 20, t.H / 2 - 32, t.W - 42, title, 18, White, true, 0);
        t.Add(new Bx { X = 60, Y = t.H / 2, W = t.W - 122, H = 44, Text = why, Size = 14, Ink = Soft, Wrap = true, Align = 0 });
    }

    // ---- what hangs open ---------------------------------------------------------------------------------------------------------------------

    private static void Hanging(Bx page, Recruiting f, RecruitView v, FindRule.Seek s, float w, float h, Dictionary<string, (float X, float Y, float W)> at)
    {
        var q = v.Find; if (q.Open.StartsWith("to:", StringComparison.Ordinal)) { if (s != null) Onto(page, f, v, q.Marks, q.Open, w, h); return; } if (q.Open != "leagues" && s == null) return; if (q.Open != "leagues" && !at.ContainsKey(q.Open == "out" ? "more" : q.Open)) return;
        var back = page.Add(new Bx { Key = "menu", W = w, H = h, Do = "open:" });
        if (q.Open == "leagues") { Leagues(back, q, w - Left, h); return; }
        if (q.Open is "more" or "out") { More(back, f, v, s, at); if (q.Open == "more") return; }
        // the team small: another place at a press
        if (q.Open == "place") { const float mw = 330, mh = 300; var p = at["place"]; Mini(back.Add(new Bx { X = p.X, Y = p.Y + 6, W = mw + 2, H = mh + 2, Fill = Olr.Bar, Edge = Olr.MainEdge, Round = 6, Do = "stay", Solid = true }), f, s.N, 0, 0, mw, mh); return; }
        var o = at[q.Open]; var (with, without) = FindRule.Roles(s.N, q); double budget = FindRule.Budget(f.Purse); string M(double d) => RecruitRule.Money(d, f.Purse.Sign);
        var rows = new List<(string Text, string Note, string Act, bool On)>(); bool two = q.Open == "when";
        switch (q.Open)
        {
            case "role": case "out": foreach (var j in q.Open == "role" ? s.N.With : s.N.Without) rows.Add((j.Name, j.Own ? "As in your tactic" : "", $"role:{(q.Open == "role" ? "in" : "out")}:{j.Mask}", ReferenceEquals(j, q.Open == "role" ? with : without))); break;
            case "when": foreach (var x in FindRule.Wants) rows.Add((x.Name, x.Tells, "want:" + (int)x.Want, x.Want == q.Want)); break;
            case "fee":
                bool any = (q.Cuts & Cut.Price) == 0; if (budget > 0) rows.Add(($"{M(budget)}, your whole budget", "", "most:", !any && double.IsNaN(q.Most)));
                foreach (double x in FindRule.Steps(budget)) rows.Add((M(x), "", "most:" + x.ToString(Inv), !any && q.Most == x)); rows.Add(("Free transfers only", "", "most:0", !any && FindRule.Limit(q, f.Purse) <= 0)); rows.Add(("Any fee", "", "most:any", any || double.IsNaN(FindRule.Limit(q, f.Purse)))); break;
            case "age": foreach (int a in FindRule.Ages) rows.Add((a == 0 ? "Any age" : $"Up to {a}", "", "age:" + a, q.Age == a)); break;
        }
        Choices(back, o, w, h, rows, two);
    }
    // What there is to choose from, under what was pressed (high: how high that is), else over it. two: what is said of each stands under it; head: what it is for, on top; line: what comes
    // from there on stands apart. One that does nothing is only said
    private static void Choices(Bx back, (float X, float Y, float W) o, float w, float h, List<(string Text, string Note, string Act, bool On)> rows, bool two = false, string head = "", int line = -1, float high = 38)
    {
        float rh = two ? 58 : 38, top = head == "" ? 4 : 36, bw = Math.Max(Math.Max(Math.Max(o.W, 210), Wide(head, 13.5f) + 44), rows.Max(r => two ? Math.Max(Wide(r.Text, 15, true), Wide(r.Note, 13.5f)) : Wide(r.Text, 15, r.On) + (r.Note == "" ? 0 : Wide(r.Note, 13) + 26)) + 44), all = rows.Count * rh + top + 6 + (line < 0 ? 0 : 9), most = h - 24, bh = Math.Min(all, most), y = o.Y + 5 + bh <= h - 8 ? o.Y + 5 : o.Y - high - 5 - bh >= 8 ? o.Y - high - 5 - bh : Math.Max(8, h - 8 - bh);
        var b = back.Add(new Bx { X = Math.Min(o.X, w - 8 - bw), Y = y, W = bw, H = bh, Fill = Olr.Bar, Edge = Olr.MainEdge, Round = 6, Do = "stay", Solid = true }); if (head != "") T(b, 16, 9, bw - 34, head, 13.5f, Soft); var into = all > bh ? b.Add(new Bx { X = 0, Y = top, W = bw - 2, H = bh - top - 6, Scrolls = true }) : b; float ry = all > bh ? 0 : top; int i = 0;
        foreach (var r in rows)
        {
            if (i++ == line) { into.Add(new Bx { X = 4, Y = ry + 4, W = bw - 10, H = 1, Fill = Olr.Edge }); ry += 9; } if (r.Act == "") { T(into, 16, ry + rh / 2 - 10.5f, bw - 34, r.Text, 15, Soft); ry += rh; continue; }
            var k = into.Add(new Bx { X = 4, Y = ry, W = bw - 10, H = rh, Round = 4, Fill = r.On ? Olr.Picked : null, Do = r.Act, Lit = !r.On }); float nw = two || r.Note == "" ? 0 : Wide(r.Note, 13) + 4;
            T(k, 12, two ? 8 : rh / 2 - 10.5f, bw - 34 - nw, r.Text, 15, r.On ? White : Txt, two || r.On); if (two) T(k, 12, 31, bw - 34, r.Note, 13.5f, Soft); else if (nw > 0) T(k, bw - 22 - nw, rh / 2 - 9.5f, nw, r.Note, 13, Soft, false, 1); ry += rh;
        }
    }
    // Who is left out, where the players come from, and the role without the ball
    private static void More(Bx back, Recruiting f, RecruitView v, FindRule.Seek s, Dictionary<string, (float X, float Y, float W)> at)
    {
        var q = v.Find; var o = at["more"]; const float w = 400, rh = 31, px = 18; var cuts = FindRule.Cuts(f.Told).ToList(); var from = FindRule.Sources.Where(x => x.Of != Src.Free || s.From(Src.Free) > 0).ToList(); bool role = s.N.Without.Count > 1;
        float bh = 2 + 12 + 24 + cuts.Count * rh + 12 + 24 + from.Count * rh + (role ? 12 + 28 + 38 : 0) + 16, iw = w - 2 - 2 * px, y = 12; var b = back.Add(new Bx { X = o.X + o.W - w, Y = o.Y + 8, W = w, H = bh, Fill = Olr.Bar, Edge = Olr.MainEdge, Round = 6, Do = "stay", Solid = true });
        Head3(b, px, y, iw, "Leave Out"); y += 24; foreach (var (cut, name) in cuts) { Tick(b, px, y, iw, rh, (q.Cuts & cut) != 0, name, s.Out(cut), "cut:" + (int)cut); y += rh; } y += 12;
        Head3(b, px, y, iw, "Found By"); y += 24; foreach (var (src, name) in from) { Tick(b, px, y, iw, rh, (q.From & src) != 0, name, s.From(src), "src:" + (int)src); y += rh; } if (!role) return; y += 12;
        Head3(b, px, y, iw, "Out of Possession"); y += 28; Token(b, px, y, FindRule.Roles(s.N, q).Without?.Name ?? "", "open:out", q.Open == "out", 15, iw); at["out"] = (b.X + 1 + px, b.Y + 1 + y + 38, iw);
    }
    private static void Leagues(Bx back, FindView q, float right, float h)
    {
        const float w = 470, rh = 30; float bh = Math.Min(640, h - 24);
        var b = back.Add(new Bx { X = right - w, Y = h - 12 - bh, W = w, H = bh, Fill = Olr.Bar, Edge = Olr.EdgeStrong, Round = 8, Do = "stay", Solid = true }); float iw = w - 2, at = 46;
        Head2(b, Pad, 11, "Leagues to Look In"); T(b, iw - Pad - 190, 13, 190, q.Busy ? "Reading their players\u2026" : $"{q.Picked.Count} of {q.MostLeagues} picked", 13.5f, Soft, false, 1);
        // the ready-made ones
        float cx = Pad; foreach (var k in LeaguePick.Quicks(q.Leagues)) { float cw = Wide(k.Text, 13) + 22; if (cx + cw > iw - Pad) { cx = Pad; at += 34; } var c = b.Add(new Bx { X = cx, Y = at, W = cw, H = 28, Fill = Olr.Action, Edge = Olr.ActionEdge, Round = 4, Do = "quick:" + k.Text, Lit = true }); c.Add(new Bx { W = cw - 2, H = 26, Text = k.Text, Size = 13, Align = 0 }); cx += cw + 7; }
        if (cx > Pad) at += 38; Hair(b, 0, at, iw, 0.12f); at += 1;
        var rows = new List<(string Nation, LeaguePick.Entry L)>(); foreach (var (nation, l) in LeaguePick.Countries(q.Leagues)) { rows.Add((nation == "" ? "Others" : nation, null)); rows.AddRange(l.Select(e => (nation, e))); }
        bool full = q.Picked.Count >= q.MostLeagues; float foot = 52;
        b.Add(new Bx { X = Pad, Y = at, W = iw - Pad - 4, H = bh - 2 - at - foot, Scrolls = true, Sig = "find leagues", Rows = rows.Count, RowH = rh, Holds = TrainingPeople.Said(rows.Select(r => r.L == null ? r.Nation : $"{r.L.Key}{q.Picked.Contains(r.L.Key)}{full}")), Row = i =>
        {
            var r = new Bx { Y = i * rh, W = iw - Pad - 20, H = rh }; var (nation, l) = rows[i];
            if (l == null) { T(r, 0, 8, r.W, nation, 13, Olr.Accent, true); return r; }
            bool on = q.Picked.Contains(l.Key); Tick(r, 4, 0, r.W - 8, rh, on, l.Name + (l.Ours ? ", your league" : ""), -1, "league:" + l.Key, on || !full); return r;
        } });
        Hair(b, 0, bh - 2 - foot, iw, 0.12f); if (full) T(b, Pad, bh - 2 - foot + 16, 300, $"{q.MostLeagues} is the most. Remove one to add another", 13, Olr.Amber); Button(b, iw - Pad - 90, bh - 2 - foot + 10, 90, "Done", "open:", true, h: 32);
    }
}
