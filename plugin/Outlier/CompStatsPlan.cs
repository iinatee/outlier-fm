using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.CompStatsRule;
using static Outlier.Sheet;

namespace Outlier;

// Competition Analytics as drawn (CompStatsRule has the why): the competitions at the top, every team of the one chosen on the left, who leads its players
// on the right. The same page in the Data Hub and in the place of a competition's own Stats. What stands where, for any size from 21:9 up. No Unity or
// FM types here (tests: CompStatsTests.cs; pictures: tools/club-preview, names beginning "stats-").
internal static class CompStatsPlan
{
    internal const float MinW = 1980, MinH = 760, Left = 14, Right = 16, HeadBar = 42, Top = 54, Low = 12, Gap = 12;
    internal const uint Best = Olr.Accent, Rest = Olr.ActionEdge, On = Olr.Action, Value_ = Olr.Soft;
    private const float ListHead = 34, ListRow = 31.4f, LongRow = 38;
    internal const int MostNamed = 12;                     // rows a list can have on the page
    internal static bool Fits(float w, float h) => w >= MinW && h >= MinH;

    // A box for words on one line, with room to spare: FM's own letters are not quite the ones measured
    private static float Free(string s, float size, bool bold = false) => (float)Math.Ceiling(Wide(s, size, bold) * 1.03f) + 3;

    internal static Bx Build(CsFacts f, CsPick v, float w, float h)
    {
        var page = new Bx { W = w, H = h };
        Head_(page, f, w);
        float high = h - Top - Low, wide = w - Left - Right;
        if (f.None) { Empty(page, "none", Left, wide, high, "It has not begun yet", "The teams and players are here once the first matches have been played."); return page; }
        if (f.Settled && f.Teams.Count == 0 && f.Players.Count == 0) { Empty(page, "none", Left, wide, high, "No figures yet", "FM has none of this competition this season."); return page; }
        // a cup without a table is its players'
        bool table = f.Teams.Count > 1 || !f.TableIn;
        float a = table ? (float)Math.Round(wide * 0.6348f) : 0, x = table ? Left + a + Gap : Left;
        if (table) Compared(page, f, v, Left, Top, a, high);
        Players(page, f, v, x, Top, w - Right - x, high, table ? 2 : 3);
        if (v.Menu.Open) Sets(f);
        if (Chooses(f, v) && ColumnMenu.Draw(w, h, v.Cols, ListOfTab(TabOf(f, v)), v.Menu, ColRoom(a), 0, where: (ax, ay) => ax > Left + NameEnd && ax < Left + a && ay > Top + HeadH && ay < Top + high) is { } menu) page.Add(menu);
        return page;
    }

    private static void Empty(Bx page, string key, float x, float w, float h, string head, string words)
    {
        var t = page.Add(new Bx { Key = key, X = x, Y = Top, W = w, H = h, Fill = Tile, Edge = Edge, Round = 8 });
        t.Add(new Bx { Y = h / 2 - 34, W = w - 2, H = 28, Text = head, Size = 18, Ink = Txt, Bold = true, Align = 0 });
        t.Add(new Bx { Y = h / 2 - 2, W = w - 2, H = 24, Text = words, Size = 15, Ink = Soft, Align = 0 });
    }

    // ---- the head ---------------------------------------------------------------------------------------------------------------------------------------------------------------

    private static void Head_(Bx page, CsFacts f, float w)
    {
        uint c = f.Tint;
        var t = page.Add(new Bx { Key = "head", W = w, H = HeadBar, Fill = Olr.Tile });
        // the club's colour, from the left to nothing at the right, as on the Data Hub's other tabs
        t.Add(new Bx { W = w, H = HeadBar - 1, Sig = c.ToString(), Draw = p =>
        {
            const int n = 48;
            for (int i = 0; i < n; i++) { float u = 1 - (i + 0.5f) / n; p.Rect(w * i / n, 0, w / n, HeadBar - 1, c, u * u * 0.2f); }
        } });
        t.Add(new Bx { Y = HeadBar - 1, W = w, H = 1, Fill = Olr.Edge });
        t.Add(new Bx { W = 4, H = HeadBar, Fill = c });
        float x = 18, r = w - 16;
        var all = f.Comps.Count > 0 ? f.Comps : new List<Named> { f.Comp }; int at = f.Comps.Count > 0 ? f.At : 0;
        float CompW(Named n) => 9 + 22 + 8 + Free(n.Name, 15.5f, true) + 12;
        float need = all.Where(n => n.Is).Sum(n => CompW(n) + 6);
        // the right side first: what does not fit beside the competitions is left out, the words before the key
        string cap = Caption(f); bool key = f.Teams.Count > 1;
        float keyW = key ? 30 + Free("Your club", 15) + 18 + 30 + Free("Top three", 15) : 0;
        bool words = cap != "" && x + need + keyW + 18 + Free(cap, 15) < r;
        if (words) { float cw = Free(cap, 15); t.Add(new Bx { X = r - cw, Y = 9, W = cw, H = 24, Text = cap, Size = 15, Ink = Soft, Align = 1 }); r -= cw + 18; }
        if (key && x + need + keyW < r)
        {
            foreach (var (s, ink) in f.Teams.Any(q => q.Ours) ? new[] { ("Top three", Best), ("Your club", UsMark) } : new[] { ("Top three", Best) })
            {
                float tw = Free(s, 15); r -= tw;
                t.Add(new Bx { X = r, Y = 9, W = tw, H = 24, Text = s, Size = 15, Ink = Soft });
                r -= 30; t.Add(new Bx { X = r, Y = 16, W = 22, H = 10, Fill = ink, Round = 4 }); r -= 18;
            }
        }
        for (int i = 0; i < all.Count; i++)
        {
            var n = all[i]; if (!n.Is) continue;
            float cw = CompW(n); bool on = i == at;
            if (x + cw > w - 16) break;
            var b = t.Add(new Bx { X = x, Y = 6, W = cw, H = 30, Round = 6, Do = on ? null : "comp:" + i, Lit = !on });
            if (on && all.Count > 1) b.Fill = On;
            b.Add(new Bx { X = 9, Y = 4, W = 22, H = 22, Badge = n });
            b.Add(new Bx { X = 39, Y = 3, W = cw - 41, H = 24, Text = n.Name, Size = 15.5f, Ink = on ? White : Olr.Second, Bold = on });
            x += cw + 6;
        }
    }

    // ---- the teams -----------------------------------------------------------------------------------------------------------------------------------------------------------------

    internal static string TabOf(CsFacts f, CsPick v) => TabsOf(f).Contains(v.Tab) ? v.Tab : Overview;

    // The columns of the comparison (one list of teams, not a cup's two halves): from CX on
    private const float CX = 6 + 30 + 10 + 26 + 10 + 204 + 42, NameEnd = CX - 42;
    private static bool Chooses(CsFacts f, CsPick v) => v.Cols != null && f.Teams.Count > 1 && !Halves(f);
    private static float ColRoom(float a) => a - 2 - 10 - CX;
    private static List<ColAt> Stand(CsPick v, string tab, List<CsCol> cols, float room)
    {
        if (v.Cols == null || !v.Cols.Own(ListOfTab(tab))) return cols.Select((c, i) => new ColAt(ListOfTab(tab).Of(c.Key), i * room / cols.Count, room / cols.Count)).ToList();
        return ColumnRule.Fit(cols.Select(c => ListOfTab(tab).Of(c.Key)), room, 0);
    }
    internal static string ColumnAt(CsFacts f, CsPick v, float w, float x)
    {
        string tab = TabOf(f, v); float a = (float)Math.Round((w - Left - Right) * 0.6348f); return ColumnRule.At(Stand(v, tab, ColumnsOf(f, tab, v.Cols), ColRoom(a)), x - Left - CX);
    }

    private static void Compared(Bx page, CsFacts f, CsPick v, float x, float y, float w, float h)
    {
        var t = TileAt(page, "teams", x, y, w, h, "All teams");
        if (f.Teams.Count < 2) { t.Add(new Bx { Y = h / 2 - 12, W = w - 2, H = 24, Text = "Reading the table", Size = 15, Ink = Mute, Align = 0 }); return; }
        string tab = TabOf(f, v); var tabs = TabsOf(f);
        float r = w - 12;
        if (tabs.Count > 1) foreach (string s in Enumerable.Reverse(tabs)) r = Tab(t, r, s, s == tab, "tab:" + s, Best) - 4;
        if (Chooses(f, v))
        {
            ColumnMenu.Buttons(t, v.Cols, ListOfTab(tab), r - 12, 6, x, y);
            t.Alt = "cols:open"; t.AltAt = (ax, ay) => ay > HeadH && ax > NameEnd;
        }
        var cols = ColumnsOf(f, tab, v.Cols); var rows = Sorted(f, v, cols);
        int parts = Halves(f) ? 2 : 1, per = (rows.Count + parts - 1) / parts;
        // what a figure is counted in stands beside its name; under it where one of the tab's has no room
        float pw = (w - 2) / parts; var at_ = parts > 1 ? null : Stand(v, tab, cols, ColRoom(w)); if (at_ != null && at_.Count < cols.Count) cols = cols.Where(c => at_.Exists(q => q.C.Key == c.Key)).ToList();      // a smaller window: the last ones wait
        float Room(int i) => (at_ != null ? at_[i].W : (pw - 10 - 300) / Math.Max(1, cols.Count)) - 18;
        bool under = cols.Where((c, i) => c.Unit != "" && Wide(c.Name, 13.5f, true) + 5 + Wide(c.Unit, 13) > Room(i)).Any();
        float name = cols.Where((c, i) => Wide(c.Name, 13.5f, true) + 2 > Room(i) + 1).Any() ? 12.5f : 13.5f;
        float y0 = HeadH, heads = under ? 48 : 38, rh = Math.Min(50, (h - 2 - y0 - heads - 4) / per);
        var values = cols.Select(c => f.Teams.Select(c.Of).ToList()).ToList();
        for (int k = 0; k < parts; k++)
        {
            float px = k * pw, i0 = 6, posW = 30, crest = 26, nameW = parts == 1 ? 204 : pw > 640 ? 200 : 178, ptW = 42, nameX = i0 + posW + 10 + crest + 10, ptX = nameX + nameW, cx = ptX + ptW, each = (pw - 10 - cx) / Math.Max(1, cols.Count), numW = 52; float XOf(int c) => cx + (at_ != null ? at_[c].X : c * each); float WOf(int c) => at_ != null ? at_[c].W : each;
            if (k > 0) t.Add(new Bx { X = px, Y = HeadH, W = 1, H = h - 2 - HeadH, Fill = Line, FillA = 0.12f });
            bool takes = Chooses(f, v); if (takes) { t.GripY = y0 + 2; t.GripH = heads - 4; t.Grips = new() { new("team", "Team", nameX, nameW, null, true) }; }
            void H(float hx, float hw, string s, sbyte al, string act, bool on, string unit = "", string key = null)
            {
                var b = t.Add(new Bx { X = px + hx, Y = y0 + 2, W = hw, H = heads - 4, Do = act, Lit = act != null, Round = 4 }); if (key != null && takes) { b.X += 2; b.W -= 4; b.Fill = on ? Olr.Picked : White; b.FillA = on ? 1 : 0.06f; b.Hot = White; b.HotA = 0.16f; t.Grips.Add(new(key, s, px + hx, hw, act, false)); hw -= 4; }
                if (key != null)
                {
                    // the heading in the middle of its ground, its unit under it, and the arrow beside the name it sorts by
                    float nw = Wide(s, name, true) + 1, x0 = Math.Max(0, (b.W - nw) / 2); if (on) x0 = Math.Max(13, x0); float y = under ? 1 : 5, all = under || unit == "" ? nw : nw + Wide(unit, 13) + 3; if (!under) x0 = Math.Max(on ? 13 : 0, (b.W - all) / 2);
                    b.Add(new Bx { X = x0, Y = y, W = Math.Min(nw, b.W - x0), H = 24, Text = s, Size = name, Ink = on ? White : Olr.Second, Bold = true });
                    if (unit != "") b.Add(under ? new Bx { Y = 20, W = b.W, H = 20, Text = unit, Size = 13, Ink = on ? Txt : Mute, Align = 0 } : new Bx { X = x0 + nw + 1, Y = 5, W = Wide(unit, 13) + 2, H = 24, Text = unit, Size = 13, Ink = on ? Txt : Mute });
                    if (on) { bool back = v.Back; b.Add(new Bx { X = x0 - 13, Y = y + 9, W = 10, H = 7, Sig = back ? "u" : "d", Draw = p => p.Path(back ? new float[] { 1, 6, 5, 1, 9, 6 } : new float[] { 1, 1, 5, 6, 9, 1 }, Best, 1, 1.8f) }); } return;
                }
                bool left = al < 0 && act != null; float at = left ? 18 : 0, size = left ? name : 14, tw = al < 0 ? Wide(s, size, true) + 1 : hw, ty = under && !left ? 11 : under && unit != "" ? 1 : 5;
                b.Add(new Bx { X = at, Y = ty, W = Math.Min(tw, hw - at), H = 24, Text = s, Size = size, Ink = on ? White : left ? Olr.Second : Mute, Bold = left || on, Align = al });
                if (unit != "") b.Add(new Bx { X = under ? at : at + tw + 1, Y = under ? 20 : 5, W = Wide(unit, 13) + 2, H = under ? 20 : 24, Text = unit, Size = 13, Ink = on ? Txt : Mute });
                if (on && left) { bool up = v.Back; b.Add(new Bx { X = 4, Y = ty + 9, W = 10, H = 7, Sig = up ? "u" : "d", Draw = p => p.Path(up ? new float[] { 1, 6, 5, 1, 9, 6 } : new float[] { 1, 1, 5, 6, 9, 1 }, Best, 1, 1.8f) }); }
            }
            bool byTable = !cols.Any(c => c.Key == v.Sort);
            H(i0, posW + 2, "#", 1, "sort:", false); H(nameX, nameW, "Team", 0, null, false); H(ptX, ptW, "Pts", 0, "sort:", byTable);
            for (int c = 0; c < cols.Count; c++) H(XOf(c), WOf(c), cols[c].Name, -1, "sort:" + cols[c].Key, cols[c].Key == v.Sort, cols[c].Unit, cols[c].Key);

            for (int i = 0; i < per && k * per + i < rows.Count; i++)
            {
                var q = rows[k * per + i]; float ry = y0 + heads + i * rh, my = rh / 2;
                var b = t.Add(new Bx { X = px + i0, Y = ry, W = pw - i0 - 8, H = rh });
                if (q.Ours) { b.Fill = UsMark; b.FillA = UsWash; }
                Hair(b, 0, 0, pw - i0 - 8, 0.06f);
                void S(float sx, float sw, string s, sbyte al, uint ink, bool bold, float size = 16) => b.Add(new Bx { X = sx - i0, Y = my - 12, W = sw, H = 24, Text = s, Size = size, Ink = ink, Bold = bold, Align = al });
                S(i0, posW, q.Pos > 0 ? q.Pos.ToString() : "-", 1, Txt, true, 15.5f);
                b.Add(new Bx { X = posW + 10, Y = my - crest / 2, W = crest, H = crest, Badge = q.Who });
                b.Add(new Bx { X = nameX - i0, Y = my - 12, W = nameW, H = 24, Text = TeamName(q.Who, nameW, 16, q.Ours), Size = 16, Ink = q.Ours ? UsInk : Txt, Bold = q.Ours, Link = q.Who });
                S(ptX, ptW, N(q.Points), 0, White, true, 16);
                for (int c = 0; c < cols.Count; c++)
                {
                    var col = cols[c]; double val = col.Of(q); float cw = WOf(c), bx = XOf(c) + 18 - i0, bw = cw - 18 - numW - 6;
                    double most = values[c].Where(z => !double.IsNaN(z)).DefaultIfEmpty(0).Max(), least = values[c].Where(z => !double.IsNaN(z)).DefaultIfEmpty(0).Min();
                    b.Add(new Bx { X = bx, Y = my - 6, W = bw, H = 12, Fill = Line, FillA = 0.05f, Round = 4 });
                    bool lit = !double.IsNaN(val) && !col.Plain && f.Teams.Count > 5 && most > least && Better(values[c], val, col.Low) < 3;
                    if (!double.IsNaN(val) && most > col.From)
                    {
                        float fw = (float)(bw * Math.Clamp((val - col.From) / (most - col.From), 0, 1));
                        b.Add(new Bx { X = bx, Y = my - 6, W = Math.Max(2, fw), H = 12, Fill = q.Ours ? UsMark : lit ? Best : Rest, Round = Math.Min(3, Math.Max(2, fw) / 2) });
                    }
                    S(XOf(c) + cw - numW - 4, numW, col.Say(val), 1, lit || q.Ours ? White : Value_, lit);
                }
            }
        }
    }

    private static string TeamName(Named n, float w, float size, bool bold)
    {
        w /= 1.04f;     // FM's text of a link is a little wider than a plain one
        return Wide(n.Name, size, bold) <= w ? n.Name : n.Brief != "" && Wide(n.Brief, size, bold) <= w ? n.Brief : ReportPlan.Within(n.Name, size, w, 1, bold);
    }

    // ---- the players -------------------------------------------------------------------------------------------------------------------------------------------------------------------

    private static void Players(Bx page, CsFacts f, CsPick v, float x, float y, float w, float h, int cols)
    {
        if (Lists.FirstOrDefault(q => q.Key == v.List) is { } one) { Whole(page, f, one, x, y, w, h); return; }
        const string hint = "Click a heading for the full list", note = "Per 90 minutes in all club competitions this season, for players with 300 minutes or more";
        var t = TileAt(page, "players", x, y, w, h, "Leading players");
        var tabs = MenTabsOf(f); string tab = tabs.Contains(v.Men) ? v.Men : Leading; var lists = ListsOf(tab);
        if (tabs.Count > 1) { float r = w - 12; foreach (string s in Enumerable.Reverse(tabs)) r = Tab(t, r, s, s == tab, "men:" + s, Best) - 4; }
        else t.Add(new Bx { X = w - 18 - Free(hint, 14), Y = 7, W = Free(hint, 14), H = 24, Text = hint, Size = 14, Ink = Soft, Align = 1 });
        float foot = tabs.Count > 1 ? 30 : 0;
        if (foot > 0)
        {
            t.Add(new Bx { Y = h - 2 - foot, W = w - 2, H = 1, Fill = Line, FillA = 0.12f });
            string say = tab == Leading ? "Totals of this competition. " + hint : note;
            t.Add(new Bx { X = 16, Y = h - foot + 1, W = Free(say, 13.5f), H = 24, Text = say, Size = 13.5f, Ink = Soft });
        }
        h -= foot;
        int down = (lists.Count + cols - 1) / cols;
        float cw = (w - 2) / cols, ch = (h - 2 - HeadH) / down;
        int fit = Math.Clamp((int)((ch - ListHead - 4) / (foot > 0 ? 29.5f : ListRow)), 4, MostNamed); float rh = (ch - ListHead - 5) / fit;
        for (int i = 0; i < lists.Count; i++)
        {
            var l = lists[i]; float cx = i % cols * cw, cy = HeadH + i / cols * ch;
            if (i % cols > 0) t.Add(new Bx { X = cx, Y = cy, W = 1, H = ch, Fill = Line, FillA = 0.12f });
            if (i >= cols) t.Add(new Bx { X = cx, Y = cy, W = cw, H = 1, Fill = Line, FillA = 0.12f });
            var top = Top(f, l.Key); float inner = cw - 20;
            float tw = Wide(l.Name, 15.5f, true) + 10;
            var hd = t.Add(new Bx { X = cx + 8, Y = cy + 4, W = tw + 14, H = 27, Round = 4, Do = top.Count > 0 ? "list:" + l.Key : null, Lit = top.Count > 0 });
            hd.Add(new Bx { X = 8, Y = 2, W = tw, H = 24, Text = l.Name.ToUpperInvariant(), Size = Olr.SubSize, Ink = Head, Bold = true, Narrow = true });
            if (top.Count > 0) hd.Add(new Bx { X = 8 + (float)Math.Round(Wide(l.Name.ToUpperInvariant(), 14, true) * 0.76f) + 8, Y = 9, W = 7, H = 10, Draw = p => p.Path(new float[] { 1, 1, 5, 5, 1, 9 }, Best, 0.8f, 1.6f) });
            float uw = Free(l.Unit, 14); t.Add(new Bx { X = cx + cw - 18 - uw, Y = cy + 6, W = uw, H = 24, Text = l.Unit, Size = 14, Ink = Mute, Align = 1 });
            if (top.Count == 0) { t.Add(new Bx { X = cx + 8, Y = cy + ch / 2 - 12, W = cw - 16, H = 24, Text = f.PlayersIn ? "None yet" : "Reading", Size = 14.5f, Ink = Mute, Align = 0 }); continue; }
            for (int k = 0; k < fit && k < top.Count; k++) Man(t, cx + 8, cy + ListHead + k * rh, inner - 2, rh, top[k], l, false);
        }
    }

    private static void Man(Bx t, float x, float y, float w, float h, (CsPlayer P, double V, int Place) q, List_ l, bool wide)
    {
        var p = q.P; float my = h / 2, size = 15.5f, face = Math.Min(wide ? 28 : 25, h - 4);
        var b = t.Add(new Bx { X = x, Y = y, W = w, H = h });
        if (p.Ours) { b.Fill = UsMark; b.FillA = UsWash; }
        Hair(b, 0, 0, w, 0.06f);
        b.Add(new Bx { X = 0, Y = my - 11, W = wide ? 34 : 24, H = 22, Text = q.Place.ToString(), Size = 14, Ink = Mute, Align = 1 });
        float at = (wide ? 34 : 24) + 9, numW = l.Sign ? 58 : 52, badge = 20, clubW = wide ? 210 : 0, nameW = w - at - numW - 8 - badge - 10 - clubW;
        if (p.Who.Is)
        {
            b.Add(new Bx { X = at, Y = my - face / 2, W = face, H = face, Face = p.Who }); float tx = at + face + 8, tw = nameW - face - 8;
            if (p.Who.Ref != null) b.Add(new Bx { X = tx, Y = my - 11, W = FaceIcon, H = 22, Icon = p.Who });
            tx += FaceIcon + 6; tw -= FaceIcon + 6;
            b.Add(new Bx { X = tx, Y = my - 12, W = tw, H = 24, Text = Fitted(p.Who.Name, tw / 1.04f, size), Size = size, Ink = p.Ours ? UsInk : Txt, Link = p.Who });
        }
        if (p.Team is { Who.Is: true } team)
        {
            float bx = w - 8 - numW - 10 - badge - clubW;
            b.Add(new Bx { X = bx, Y = my - badge / 2, W = badge, H = badge, Badge = team.Who });
            if (wide) b.Add(new Bx { X = bx + badge + 8, Y = my - 12, W = clubW - 8, H = 24, Text = TeamName(team.Who, clubW - 8, 14.5f, false), Size = 14.5f, Ink = Soft, Link = team.Who });
        }
        b.Add(new Bx { X = w - 8 - numW, Y = my - 12, W = numW, H = 24, Text = Said(q.V, l), Size = 16, Ink = White, Bold = true, Align = 1 });
    }

    // One list, everybody in it
    private static void Whole(Bx page, CsFacts f, List_ l, float x, float y, float w, float h)
    {
        string back = ListsOf(l.Tab).Count == 6 ? "All six lists" : "All four lists";
        var t = TileAt(page, "players", x, y, w, h, l.Name); var top = Top(f, l.Key);
        float bw = Free(back, 14, true) + 34;
        var b = t.Add(new Bx { X = w - 10 - bw, Y = 5, W = bw, H = 28, Fill = On, Round = 6, Do = "list:", Lit = true });
        b.Add(new Bx { X = 11, Y = 9, W = 8, H = 11, Draw = p => p.Path(new float[] { 6, 1, 2, 5.5f, 6, 10 }, Olr.White, 1, 1.8f) });
        b.Add(new Bx { X = 24, Y = 2, W = bw - 28, H = 24, Text = back, Size = 14, Ink = White, Bold = true });
        string n = $"{top.Count} {(top.Count == 1 ? "player" : "players")}, {l.Unit}"; float nw = Free(n, 14), nx = 16 + Wide(l.Name, 16, true) + 24;
        if (nx + nw < w - 20 - bw) t.Add(new Bx { X = w - 24 - bw - nw, Y = 7, W = nw, H = 24, Text = n, Size = 14, Ink = Soft, Align = 1 });
        ulong holds = 17;
        foreach (var q in top) { foreach (char c in q.P.Who.Name) holds = holds * 31 + c; holds = holds * 31 + (ulong)(q.V * 100) + (q.P.Team?.Who.Is == true ? 7u : 0u); }
        t.Add(new Bx { X = 0, Y = HeadH, W = w - 2, H = h - HeadH - 6, Scrolls = true, Sig = "list:" + l.Key + f.Comp.Name, Rows = top.Count, RowH = LongRow, Holds = holds,
            Row = i => { var r = new Bx { Y = i * LongRow, W = w - 2, H = LongRow }; Man(r, 8, 0, w - 34, LongRow, top[i], l, true); return r; } });
    }

    // What a click does to what is chosen; false: nothing of the page's (another competition is the reading's to open)
    internal static bool Press(CsFacts f, CsPick v, string what)
    {
        int c = what.IndexOf(':'); if (c < 0) return false;
        string k = what.Substring(0, c), a = what.Substring(c + 1);
        switch (k)
        {
            case "tab": if (!TabsOf(f).Contains(a)) return false; v.Tab = a; v.Sort = ""; v.Back = false; return true;
            case "sort": v.Back = v.Sort == a && !v.Back; v.Sort = a; return true;
            case "men": if (!MenTabsOf(f).Contains(a)) return false; v.Men = a; v.List = ""; return true;
            case "list": if (a != "" && !Lists.Any(l => l.Key == a)) return false; v.List = a; return true;
            default: return false;
        }
    }

    // Run once at the start screen on a thread of its own (Warm): a small made-up competition, so that the first real one finds the code compiled
    internal static int Exercise()
    {
        var f = new CsFacts { Comp = new Named("-") { Kind = 2 }, TableIn = true, PlayersIn = true, Settled = true };
        for (int i = 0; i < 6; i++)
        {
            var t = new CsTeam { Who = new Named("Team " + i), Ours = i == 1, Pos = i + 1, Points = 9 - i, Games = 5, For = 9 - i, Against = 3 + i };
            foreach (string s in new[] { "xg", "xga", "cs", "yel", "poss" }) t.V[s] = 5 + i;
            foreach (string s in Graphs) t.Graph[s] = 10 + (i * 7 + s.Length) % 11;
            f.Teams.Add(t);
            for (int j = 0; j < 4; j++) { var p = new CsPlayer { Who = new Named($"Player {i}{j}"), Team = t, Ours = t.Ours }; foreach (var l in Lists) if (l.Key is not ("ga" or "G-xG" or "Sv+")) p.V[l.Key] = (i * 5 + j) % 7; f.Players.Add(p); }
        }
        int made = 0;
        foreach (string s in Tabs) foreach (string l in new[] { "", "goals" })
            foreach (var t in Build(f, new CsPick { Tab = s, List = l, Men = s == Attack ? Attack : s == Defence ? Keepers : Leading, Sort = s == Attack ? "sot" : "" }, 2061, 889).Kids) foreach (var b in t.Kids ?? new()) { made++; for (int i = 0; b.Row != null && i < Math.Min(8, b.Rows); i++) b.Row(i); }
        return made;
    }
}
