using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// 0.12: Club > Club Vision > Performance Feedback, the five tabs as Nathan approved them (23 Dec 03:32, "Build as drawn";
// screens/feedback/v1): the board and the supporters side by side on each, no switch between them, the same two verdicts on top of
// all five, and the page filled to its bottom. Under FM's own row of tabs. No Unity or FM types here.
internal static class FeedbackPlan
{
    internal const float MinW = 1980, MinH = 760;
    internal static bool Fits(float w, float h) => w >= MinW && h >= MinH;

    private const float X0 = 17, Y0 = 4, Gap = 12, Low = 12, TopH = 84, Pad = 18, Body = 13.5f, Small = 12;
    private const uint Said = 0xDCE3EB, BoardInk = 0x9DB9DA, FansInk = 0xFF5FAE, Stripe = 0xFFFFFF, Up = 0x3DBE5A, Down = 0xE5484D, Dark = 0x10161D;
    private const string Silent = "FM has not said yet.";

    internal static Bx Build(FeedbackFacts f, FeedbackView v, float w, float h)
    {
        var page = new Bx { W = w, H = h };
        float iw = w - 2 * X0, half = (iw - Gap) / 2, y = Y0 + TopH + Gap, end = h - Low;
        Top(page, "board", X0, half, "Board", f.Board, false);
        Top(page, "fans", X0 + half + Gap, half, "Supporters", f.Fans, true);
        switch (f.Tab)
        {
            case Fb.Overall: Overall(page, f, y, iw, half, end); break;
            case Fb.Recruitment: Deals(page, f, v, y, iw, end); break;
            case Fb.Match: Matches(page, f, v, y, iw, end); break;
            case Fb.Tactics: Tactics(page, f, y, iw, end); break;
            case Fb.Squad: Squad(page, f, y, half, end); break;
        }
        return page;
    }

    // ---- what every tab is made of ---------------------------------------------------------------------------------------------------

    private static void Top(Bx page, string key, float x, float w, string who, Verdict v, bool fans)
    {
        var t = TileAt(page, key, x, Y0, w, TopH, null);
        Mark(t, Pad, (TopH - 2) / 2, 50, v.Grade, fans);
        float tx = Pad + 50 + 18;
        t.Add(new Bx { X = tx, Y = 9, W = Wide(who, 16, true) + 8, H = 23, Text = who.ToUpperInvariant(), Size = 16, Ink = Head, Bold = true, Narrow = true });
        Para(t, tx, 33, w - 2 - tx - Pad, TopH - 2 - 33 - 7, v.Text == "" ? Silent : v.Text, 14, v.Text == "" ? Mute : Txt);
    }

    // The board's grade in its circle; the supporters' as a face. x: its left edge
    internal static void Mark(Bx p, float x, float mid, float s, int grade, bool fans)
    {
        uint c = FeedbackRule.Ink(grade), ink = ClubInk.Contrast(c, Dark) >= ClubInk.Contrast(c, White) ? Dark : White;
        int smile = FeedbackRule.Smile(grade);
        var b = p.Add(new Bx { X = x, Y = mid - s / 2, W = s, H = s, Sig = $"{(fans ? "f" + smile : "b")}{c:X}" });
        if (!fans || smile == 0)
        {
            b.Draw = d => d.Disc(s / 2, s / 2, s / 2, c, 1);
            b.Add(new Bx { W = s, H = s, Text = grade > 0 ? TransferPlan.Grade(grade.ToString(Inv)) : "\u2013", Size = (float)Math.Round(s * 0.4f, 1), Ink = ink, Bold = true, Align = 0 });
            return;
        }
        b.Draw = d =>
        {
            float k = s / 24;
            d.Disc(12 * k, 12 * k, 12 * k, c, 1);
            d.Disc(8.6f * k, 9.5f * k, 1.5f * k, ink, 1); d.Disc(15.4f * k, 9.5f * k, 1.5f * k, ink, 1);
            // the mouth: a curve, up or down
            float bend = smile switch { 5 => 4.2f, 4 => 2.6f, 3 => 0, 2 => -2.2f, _ => -3.4f }, half = smile == 5 ? 4.6f : 4, my = smile switch { 5 => 13, 4 => 14, 3 => 15.2f, 2 => 16.6f, _ => 17.4f };
            var q = new float[18];
            for (int i = 0; i < 9; i++) { float u = i / 4f - 1; q[2 * i] = (12 + u * half) * k; q[2 * i + 1] = (my + bend * (1 - u * u)) * k; }
            if (smile == 5) d.Area(q, ink, 1); else d.Path(q, ink, 1, 1.7f * k);
        };
    }

    private static void Thumb(Bx p, float x, float y, bool good, float s = 16)
    {
        uint c = good ? Up : Down;
        p.Add(new Bx
        {
            X = x, Y = y, W = s, H = s, Sig = good ? "up" : "down",
            Draw = d =>
            {
                float k = s / 24;
                float[] At(params float[] v) { var o = new float[v.Length]; for (int i = 0; i < v.Length; i += 2) { o[i] = (good ? v[i] : 24 - v[i]) * k; o[i + 1] = (good ? v[i + 1] : 24 - v[i + 1]) * k; } return o; }
                d.Area(At(2, 10, 6, 10, 6, 21, 2, 21), c, 1);
                d.Area(At(8, 10, 13, 2, 14.7f, 2.6f, 15.5f, 4.5f, 14.7f, 9, 21, 9, 22.6f, 9.8f, 22.9f, 11.5f, 20.9f, 19, 19.8f, 20.6f, 18.5f, 21, 8, 21), c, 1);
            },
        });
    }

    private static float Line(float size) => (float)Math.Ceiling(size * 1.36f);

    // How many lines a text takes in a width, word by word as FM breaks it
    internal static int Lines(string s, float size, float w, bool bold = false)
    {
        int n = 1; float at = 0, space = size * 0.40f;
        foreach (string word in (s ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            float ww = Wide(word, size, bold);
            if (at > 0 && at + space + ww > w) { n++; at = ww; } else at += (at > 0 ? space : 0) + ww;
        }
        return n;
    }

    // Words in a room of w by h: as large as given where they fit, else smaller, in the middle of its height if mid. What still
    // doesn't fit is whole in the tip. Returns the height taken.
    private static float Para(Bx p, float x, float y, float w, float h, string s, float size, uint ink = Txt, bool bold = false, bool mid = false)
    {
        while (size > 11.5f && Lines(s, size, w, bold) * Line(size) > h + 0.5f) size -= 0.5f;
        int n = Lines(s, size, w, bold);
        float need = n * Line(size), take = Math.Min(need, (float)Math.Floor(h / Line(size)) * Line(size)), room = Math.Min(h, take + 4);
        var b = p.Add(new Bx { X = x, Y = mid ? y + (h - take) / 2 : y, W = w, H = mid || n == 1 ? take : room, Text = s, Size = size, Ink = ink, Bold = bold, Wrap = n > 1, Mid = mid });
        if (need > take + 0.5f) { b.TipTitle = ""; b.Tip = new() { (s, "") }; }
        return take;
    }

    private static float RowOf(string s, float w, float least = 38) => Math.Max(least, Lines(s, Body, w) * Line(Body) + 16);

    // Remarks one under the other, a thumb before each and a line between them; the list scrolls where they don't fit
    private static void List(Bx p, float x, float y, float w, float h, IEnumerable<(string Text, bool Good)> all, float least = 38)
    {
        var l = all.ToList();
        float need = l.Sum(r => RowOf(r.Text, w - 28 - 12, least));
        bool over = need > h;
        var into = over ? p.Add(new Bx { X = x, Y = y, W = w, H = h, Scrolls = true }) : p;
        float ox = over ? 0 : x, at = over ? 0 : y;
        foreach (var (text, good) in l)
        {
            float rh = RowOf(text, w - 28 - 12, least);
            Hair(into, ox, at, w - (over ? 12 : 0));
            Thumb(into, ox, at + rh / 2 - 8, good);
            Para(into, ox + 28, at + 2, w - 28 - 12, rh - 3, text, Body, Said, mid: true);
            at += rh;
        }
    }

    // A heading with its count, and the remarks under it. none: what stands there when FM has none
    private static void Column(Bx p, float x, float y, float w, float h, string title, Remarks r, bool good, string none = "None", float least = 38)
    {
        float tw = Wide(title, 14, true) + 6;
        T(p, x, y, tw, title, 14, White, true);
        if (r.In && r.All.Count > 0) T(p, x + tw, y, 40, r.All.Count.ToString(Inv), 14, Mute);
        y += 27; h -= 27;
        if (r.All.Count == 0) { Hair(p, x, y, w); T(p, x, y + 10, w, r.In ? none : Silent, Body, Mute); return; }
        List(p, x, y, w, h, r.All.Select(q => (q.Text, good)), least);
    }

    private static void Heads(Bx t, float y, float h, float w, params (float X, float W, string S, sbyte Align)[] all)
    {
        foreach (var (x, cw, s, a) in all) T(t, x, y + (h - 17) / 2 - 1, cw, s, Small, Mute, false, a);
        Hair(t, 0, y + h - 1, w, 0.12f);
    }

    private static void Striped(Bx p, float y, float w, float h, int i) { if (i % 2 == 1) p.Add(new Bx { Y = y, W = w, H = h, Fill = Stripe, FillA = 0.028f }); }

    // ---- Overall Performance ---------------------------------------------------------------------------------------------------------

    private static void Overall(Bx page, FeedbackFacts f, float y, float iw, float half, float end)
    {
        float free = end - y - Gap, bh = (float)Math.Round(free * 0.6f), y2 = y + bh + Gap, h2 = end - y2;
        var t = TileAt(page, "areas", X0, y, iw, bh, "Area by area");
        float rh = (bh - 2 - HeadH) / Math.Max(1, f.Areas.Count), at = HeadH, fx = half + Gap / 2 - 1;
        t.Add(new Bx { X = fx, Y = HeadH, W = 1, H = bh - 2 - HeadH, Fill = Edge });
        int i = 0;
        foreach (var (name, b, s) in f.Areas)
        {
            if (i++ > 0) Hair(t, 0, at, iw - 2);
            float mid = at + rh / 2;
            T(t, Pad, mid - 11, 142, name, 15, White, true);
            void Say(float x, float right, Verdict v, bool fans)
            {
                Mark(t, x, mid, 34, v.Grade, fans);
                Para(t, x + 48, at + 4, right - x - 48, rh - 8, v.Text == "" ? Silent : v.Text, Body, v.Text == "" ? Mute : Said, mid: true);
            }
            Say(Pad + 146, fx - Pad, b, false);
            Say(fx + Pad, iw - 2 - Pad, s, true);
            at += rh;
        }
        void Two(string key, float x, string who, Remarks good, Remarks bad)
        {
            var q = TileAt(page, key, x, y2, half, h2, who + ": highlights and criticisms");
            float cw = (half - 2) / 2, lh = h2 - 2 - HeadH - 12;
            q.Add(new Bx { X = cw, Y = HeadH, W = 1, H = h2 - 2 - HeadH, Fill = Sheet.Line, FillA = 0.12f });
            Column(q, Pad, HeadH + 12, cw - 2 * Pad, lh, "Highlights", good, true);
            Column(q, cw + Pad, HeadH + 12, cw - 2 * Pad, lh, "Criticisms", bad, false);
        }
        Two("said-board", X0, "Board", f.BoardGood, f.BoardBad);
        Two("said-fans", X0 + half + Gap, "Supporters", f.FansGood, f.FansBad);
    }

    // ---- Recruitment -------------------------------------------------------------------------------------------------------------------

    private static readonly string[] Kinds = { "Every deal", "Bought", "Free", "Loans" }, KindsOut = { "Every deal", "Sold", "Free", "Loans" };

    private static void Deals(Bx page, FeedbackFacts f, FeedbackView v, float y, float iw, float end)
    {
        const float sw = 440, hh = 30;
        float tw = iw - sw - Gap, h = end - y, w = tw - 2;
        var all = v.Out ? f.Out : f.In; bool known = v.Out ? f.OutKnown : f.InKnown;
        var shown = all.Where(d => d.P.Is && FeedbackRule.Of(d, v.Kind)).ToList();
        var (rate, sym) = FeedbackRule.Money(f.In.Concat(f.Out));
        var t = TileAt(page, "deals", X0, y, tw, h, "Every deal");
        // two choices in the bar: which way, and which kind
        float r = Tab(t, w - 8, $"Out {f.Out.Count}", v.Out, "way:out", BoardInk);
        r = Tab(t, r, $"In {f.In.Count}", !v.Out, "way:in", BoardInk);
        t.Add(new Bx { X = r - 9, Y = 10, W = 1, H = HeadH - 21, Fill = Edge });
        r -= 18;
        for (int k = 3; k >= 0; k--) r = Tab(t, r, (v.Out ? KindsOut : Kinds)[k], v.Kind == k, "kind:" + k, BoardInk);
        float c1 = Pad + 316, c2 = c1 + 112, c3 = c2 + 100, cw = (w - Pad - c3) / 2;
        Heads(t, HeadH, hh, w, (Pad, 300, "Player", -1), (c1, 100, "Fee", -1), (c2, 90, "Wage", -1), (c3, 200, "Board", -1), (c3 + cw, 200, "Supporters", -1));
        float top = HeadH + hh, room = h - 2 - top;
        if (shown.Count == 0)
            T(t, Pad, top + room / 2 - 11, w - 2 * Pad, !known ? "FM has not said which players came and went." : all.Count == 0 ? v.Out ? "No player has left." : "No player has come in." : "No deals of this kind.", 15, Mute, false, 0);
        else
        {
            // as high as the room gives, but not so high that a few rows lie far apart
            float rh = Math.Clamp(room / shown.Count, 56, 78); bool over = rh * shown.Count > room + 0.5f;
            var list = t.Add(new Bx { Y = top, W = w, H = room, Scrolls = over });
            float rw = over ? w - 12 : w; int i = 0;
            foreach (var d in shown)
            {
                var row = list.Add(new Bx { Y = i * rh, W = rw, H = rh });
                if (i++ % 2 == 1) { row.Fill = Stripe; row.FillA = 0.028f; }
                float mid = rh / 2;
                Player(row, Pad, d.Nation == "" ? mid : mid - 9, c1 - Pad - 12, d.P, 0, Body, true);
                // the picture is of the whole row's height, the name and the country beside it
                Shift(row, 54);
                row.Add(new Bx { X = Pad, Y = mid - 21, W = 42, H = 42, Face = d.P });
                if (d.Nation != "") T(row, Pad + 54 + FaceIcon + 5, mid + 2, c1 - Pad - 54 - FaceIcon - 17, d.Nation, Small, Soft);
                string fee = FeedbackRule.Fee(d, rate, sym);
                T(row, c1, mid - 10, 106, fee, fee.Length > 11 ? 12.5f : Body, Txt, true);
                T(row, c2, mid - 10, 94, Wage(d, rate, sym), Body, Said);
                Say(row, c3, cw, rh, d.Board, false); Say(row, c3 + cw, cw - (over ? 12 : 0), rh, d.Fans, true);
            }
        }
        // at the right: the money, the grades, the best and the worst
        float x = X0 + tw + Gap, h1 = 146, h2 = 222, h3 = h - h1 - h2 - 2 * Gap, si = sw - 2;
        var m = TileAt(page, "money", x, y, sw, h1, "Money in these deals");
        double Sum(List<DealSaid> l) => l.Where(d => !d.Loan && d.Fee > 0).Sum(d => d.Fee) * rate;
        double spent = Sum(f.In), got = Sum(f.Out); bool sums = f.InKnown && f.OutKnown && sym != "";
        float mw = (si - 2 * Pad) / 3;
        void Figure(int i, string what, string s, string note, uint ink)
        {
            T(m, Pad + i * mw, HeadH + 11, mw - 8, what, 12.5f, Soft);
            float size = 28; while (size > 18 && Wide(s, size, true) * 0.8f > mw - 8) size -= 1;
            m.Add(new Bx { X = Pad + i * mw, Y = HeadH + 31, W = mw - 6, H = 38, Text = s, Size = size, Ink = ink, Bold = true, Narrow = true });
            T(m, Pad + i * mw, HeadH + 74, mw - 4, note, 12.5f, Soft);
        }
        Figure(0, "Spent", sums ? OfferFigures.Short(spent, sym) : "-", f.InKnown ? $"{f.In.Count} {(f.In.Count == 1 ? "player" : "players")} in" : "", White);
        Figure(1, "Received", sums ? OfferFigures.Short(got, sym) : "-", f.OutKnown ? $"{f.Out.Count} {(f.Out.Count == 1 ? "player" : "players")} out" : "", White);
        Figure(2, "Balance", sums ? (got > spent ? "+" : "") + OfferFigures.Short(got - spent, sym) : "-", "", got >= spent ? White : Down);

        var g = TileAt(page, "grades", x, y + h1 + Gap, sw, h2, "How the deals were graded");
        T(g, si - Pad - 120, 10, 120, v.Out ? "Players out" : "Players in", 12.5f, Soft, false, 1);
        const float lab = 96;
        float gw = (si - 2 * Pad - lab) / 2, gy = HeadH + 8;
        T(g, Pad + lab, gy, gw, "Board", Small, Mute); T(g, Pad + lab + gw, gy, gw, "Supporters", Small, Mute);
        gy += 20;
        var n = new int[4, 2];
        foreach (var d in all) { int a = FeedbackRule.Row(d.Board.Grade), b = FeedbackRule.Row(d.Fans.Grade); if (a >= 0) n[a, 0]++; if (b >= 0) n[b, 1]++; }
        int most = 1; foreach (int q in n) most = Math.Max(most, q);
        float gh = (h2 - 2 - gy - 8) / 4;
        for (int i = 0; i < 4; i++)
        {
            float mid = gy + gh * (i + 0.5f); uint c = FeedbackRule.Ink(new[] { 11, 8, 5, 2 }[i]);
            T(g, Pad, mid - 10, lab - 6, new[] { "A", "B", "C", "D or worse" }[i], 13, Txt, true);
            for (int k = 0; k < 2; k++)
            {
                float bx = Pad + lab + k * gw, len = n[i, k] == 0 ? 0 : Math.Max(4, (gw - 44) * n[i, k] / most);
                if (len > 0) g.Add(new Bx { X = bx, Y = mid - 6, W = len, H = 12, Fill = c, Round = 2 });
                T(g, bx + len + (len > 0 ? 8 : 0), mid - 10, 34, n[i, k].ToString(Inv), 13, n[i, k] == 0 ? Mute : Txt);
            }
        }

        var e = TileAt(page, "ends", x, y + h1 + h2 + 2 * Gap, sw, h3, "Best and worst received");
        var (bb, bw) = FeedbackRule.Ends(all, d => d.Board.Grade); var (sb, sworst) = FeedbackRule.Ends(all, d => d.Fans.Grade);
        float eh = h3 - 2 - HeadH;
        if (bb == null && sb == null) { T(e, Pad, HeadH + eh / 2 - 11, si - 2 * Pad, all.Count == 0 && known ? "No deals to compare" : "No deal has a grade yet", Body, Mute, false, 0); return; }
        bool two = bw != null || sworst != null;
        float part = two ? eh / 2 : eh;
        void Pair(float at, float ph, string title, DealSaid b, DealSaid s)
        {
            T(e, Pad, at + 9, 200, title, 14, White, true);
            float ry = at + 34, rh = (ph - 36) / 2;
            if (rh > 70) rh = 70;
            void One(DealSaid d, bool fans)
            {
                if (d == null) return;
                Hair(e, Pad, ry, si - 2 * Pad);
                float mid = ry + rh / 2;
                e.Add(new Bx { X = Pad, Y = mid - 18, W = 36, H = 36, Face = d.P });
                Player(e, Pad + 46, mid - 9, si - 2 * Pad - 46 - 44, d.P, 0, Body, true);
                T(e, Pad + 46 + FaceIcon + 5, mid + 1, si - 2 * Pad - 46 - 44 - 21, $"{(fans ? "Supporters" : "Board")}, {Lower(FeedbackRule.Fee(d, rate, sym))}", Small, Soft);
                Mark(e, si - Pad - 28, mid, 28, (fans ? d.Fans : d.Board).Grade, fans);
                ry += rh;
            }
            One(b, false); One(s, true);
        }
        Pair(HeadH, part, "Best", bb, sb);
        if (two) { Hair(e, 0, HeadH + part, si, 0.12f); Pair(HeadH + part, part, "Worst", bw, sworst); }
    }

    private static string Lower(string s) => s is "Free" ? "free transfer" : s is "On loan" or "Undisclosed" or "Nominal" or "Not known" ? s.ToLowerInvariant() + (s == "On loan" ? "" : " fee") : s;
    private static string Wage(DealSaid d, double rate, string sym) => !double.IsNaN(d.Wage) && d.Wage > 0 && sym != "" ? OfferFigures.Exact(d.Wage * rate, sym) : d.WageText != "" ? d.WageText : "-";
    // what a row has so far, moved right by dx
    private static void Shift(Bx row, float dx) { foreach (var k in row.Kids) { k.X += dx; if (k.Text != null) k.W = Math.Max(20, k.W - dx); } }

    private static void Say(Bx row, float x, float w, float h, Verdict v, bool fans)
    {
        Mark(row, x, h / 2, 30, v.Grade, fans);
        Para(row, x + 42, 3, w - 42 - 14, h - 6, v.Text == "" ? Silent : v.Text, 13, v.Text == "" ? Mute : Said, mid: true);
    }

    // ---- Match --------------------------------------------------------------------------------------------------------------------------

    private static void Matches(Bx page, FeedbackFacts f, FeedbackView v, float y, float iw, float end)
    {
        const float lw = 470, hh = 28, rh = 50;
        float h = end - y, li = lw - 2;
        int n = f.Matches.Count(m => m.Opp.Is);
        // the list takes what it needs, but leaves the graph a third of the height
        float lh = n == 0 ? 170 : Math.Min(2 + HeadH + hh + rh * n, h - Gap - Math.Max(230, h * 0.33f)), room = lh - 2 - HeadH - hh;
        var t = TileAt(page, "matches", X0, y, lw, lh, "Matches");
        Heads(t, HeadH, hh, li, (16, 56, "Date", -1), (72, 120, "Opponent", -1), (258, 70, "Result", -1), (330, 52, "Board", 0), (386, 78, "Supporters", 0));
        var sel = FeedbackRule.Shown(f.Matches.Where(m => m.Opp.Is).ToList(), v.Match);
        page.Pick = sel == null ? "" : "match:" + sel.Key;
        if (n == 0) T(t, 16, HeadH + hh + room / 2 - 11, li - 32, f.MatchesKnown ? "No matches yet" : "FM has not said which matches", Body, Mute, false, 0);
        else
        {
            bool over = rh * n > room + 0.5f;
            var list = t.Add(new Bx { Y = HeadH + hh, W = li, H = room, Scrolls = over });
            int i = 0;
            foreach (var m in f.Matches.Where(m => m.Opp.Is))
            {
                Striped(list, i * rh, li, rh, i);
                var row = list.Add(new Bx { Y = i++ * rh, W = li, H = rh, Pick = "match:" + m.Key, Do = "match:" + m.Key, Lit = true });
                bool on = m == sel;
                T(row, 16, 15, 54, ClubRead.ShortDay(m.Day), 12.5f, Soft);
                row.Add(new Bx { X = 71, Y = 11, W = 28, H = 28, Badge = m.Opp });
                string ha = m.AtHome is { } at ? at ? "H" : "A" : ""; const float nw = 256 - 108;
                float fit = Wide(m.Opp.Name, Body) * 0.94f, size = fit > nw - 18 ? 12 : Body; bool wrap = Wide(m.Opp.Name, size) * 0.94f > nw - 18;
                if (wrap) Para(row, 108, 4, nw - 18, 42, m.Opp.Name, size, Txt, mid: true); else T(row, 108, 15, nw - 18, m.Opp.Name, size, Txt);
                float hx = 108 + Math.Min(nw - 16, (wrap ? nw - 16 : Wide(m.Opp.Name, size) + 6));
                T(row, hx, 15, 16, ha, 12.5f, Mute);
                T(row, 258, 15, 74, m.Next ? Cut(m.When) : m.Score, m.Next ? 12 : Body, m.Next ? Soft : m.Went switch { 1 => Up, -1 => 0xF0676B, _ => Txt }, !m.Next);
                if (m.Next) { T(row, 330, 15, 52, "\u2013", Body, Mute, false, 0); T(row, 386, 15, 78, "\u2013", Body, Mute, false, 0); }
                else { Mark(row, 330 + 12, rh / 2, 28, m.Board.Grade, false); Mark(row, 386 + 25, rh / 2, 28, m.Fans.Grade, true); }
            }
        }
        Graph(page, f, X0, y + lh + Gap, lw, h - lh - Gap);

        float x = X0 + lw + Gap, w = iw - lw - Gap, half = (w - Gap) / 2;
        if (sel == null)
        {
            var none = TileAt(page, "match", x, y, w, h, "Match");
            T(none, Pad, h / 2 - 11, w - 2 * Pad, f.MatchesKnown ? "What the board and the supporters made of each match will be here once you have played one." : Silent, 15, Mute, false, 0);
            return;
        }
        float ch = sel.Next ? 132 : sel.HomeGoals.Count + sel.AwayGoals.Count > 0 ? 214 : 186, y2 = y + ch + Gap, h2 = end - y2;
        Card(page, f, sel, x, y, w, ch);
        if (sel.Next)
        {
            Hopes(page, "hope-board", x, half, y2, h2, "What the board expect", sel.BoardExpect, sel.BoardHopes);
            Hopes(page, "hope-fans", x + half + Gap, half, y2, h2, "What the supporters expect", sel.FansExpect, sel.FansHopes);
        }
        else
        {
            // what they say of the match is whole; the same height for both, so that the lists below begin on one line
            float tw = half - 2 - 2 * Pad - 52, size = Math.Max(Lines(sel.Board.Text, 14.5f, tw), Lines(sel.Fans.Text, 14.5f, tw)) > 2 ? Body : 14.5f;
            float say = Math.Clamp(Math.Max(Lines(sel.Board.Text, size, tw), Lines(sel.Fans.Text, size, tw)) * Line(size) + 2, 42, h2 * 0.4f);
            Side(page, "side-board", x, half, y2, h2, "Board on this match", sel.Board, false, sel.BoardGood, sel.BoardBad, say, size);
            Side(page, "side-fans", x + half + Gap, half, y2, h2, "Supporters on this match", sel.Fans, true, sel.FansGood, sel.FansBad, say, size);
        }
    }
    private static string Cut(string s) => Wide(s, 12) > 74 ? "Next" : s == "" ? "Next" : s;

    // One match: where and when, who, the score, and four figures of both sides
    private static void Card(Bx page, FeedbackFacts f, MatchSaid m, float x, float y, float w, float h)
    {
        var t = TileAt(page, "match", x, y, w, h, null);
        float i = w - 2, at = Pad;
        if (m.Comp.Is)
        {
            t.Add(new Bx { X = at + 1, Y = 12, W = 20, H = 20, Badge = m.Comp });
            float cw = Wide(m.Comp.Name, Body, true) + 4;
            T(t, at + 30, 12, cw, m.Comp.Name, Body, Txt, true); at += 30 + cw + 8;
        }
        T(t, at, 12, 260, m.Next && m.When != "" ? $"{m.Day}, {Low1(m.When)}" : m.Day, Body, Soft);
        string ground = m.Ground + (m.Next || double.IsNaN(m.Crowd) || m.Crowd <= 0 ? "" : $"{(m.Ground == "" ? "A" : ", a")}ttendance {N(m.Crowd)}");
        T(t, i - Pad - 640, 12, 640, ground, Body, Soft, false, 1);
        const float my = 74; float mid = i / 2;
        bool home = m.AtHome ?? true;
        Named a = m.HomeSide.Is ? m.HomeSide : home ? new Named("Your team") : m.Opp, b = m.AwaySide.Is ? m.AwaySide : home ? m.Opp : new Named("Your team");
        t.Add(new Bx { X = mid - 58 - 54, Y = my - 26, W = 52, H = 52, Badge = a }); t.Add(new Bx { X = mid + 60, Y = my - 26, W = 52, H = 52, Badge = b });
        T(t, Pad, my - 14, mid - 136 - Pad, Fitted(a.Name, mid - 136 - Pad, 19, true), 19, White, true, 1); T(t, mid + 136, my - 14, i - Pad - mid - 136, Fitted(b.Name, i - Pad - mid - 136, 19, true), 19, White, true);
        t.Add(new Bx { X = mid - 56, Y = my - 20, W = 112, H = 40, Text = m.Next ? "v" : m.Score == "" ? "-" : m.Score, Size = m.Next ? 24 : 28, Ink = White, Bold = true, Narrow = true, Align = 0 });
        if (m.Next) return;
        float sy = 116;
        if (m.HomeGoals.Count + m.AwayGoals.Count > 0)
        {
            Para(t, Pad, sy - 10, mid - 62 - Pad, 34, string.Join(", ", m.HomeGoals), 12.5f, Soft); var last = t.Kids[^1]; last.Align = 1;
            Para(t, mid + 62, sy - 10, i - Pad - mid - 62, 34, string.Join(", ", m.AwayGoals), 12.5f, Soft);
            sy += 28;
        }
        uint ours = Accent(f.OurInk), theirs = ClubInk.Lift(m.OppInk ?? Steel, ClubInk.MarkRatio);
        if (Near(ours, theirs)) theirs = Near(ours, Steel) ? White : Steel;
        string[] what = { "Shots", "On target", "Fouls", "Possession" };
        float gap = 34, bw = (i - 2 * Pad - 3 * gap) / 4;
        for (int k = 0; k < 4; k++)
        {
            double p = m.Home[k + 1], q = m.Away[k + 1]; float bx = Pad + k * (bw + gap); string u = k == 3 ? "%" : "";
            bool has = !double.IsNaN(p) && !double.IsNaN(q);
            T(t, bx, sy + 8, 60, has ? $"{p:0}{u}" : "-", Body, Txt, true); T(t, bx + bw - 60, sy + 8, 60, has ? $"{q:0}{u}" : "-", Body, Txt, true, 1);
            T(t, bx + 64, sy + 8, bw - 128, what[k], 12.5f, Soft, false, 0);
            float sum = has ? (float)(p + q) : 0, cut = sum > 0 ? Math.Clamp((float)(p / sum), 0.02f, 0.98f) * (bw - 3) : (bw - 3) / 2;
            t.Add(new Bx { X = bx, Y = sy + 33, W = cut, H = 6, Fill = sum > 0 ? home ? ours : theirs : Edge, Round = 2 });
            t.Add(new Bx { X = bx + cut + 3, Y = sy + 33, W = bw - 3 - cut, H = 6, Fill = sum > 0 ? home ? theirs : ours : Edge, Round = 2 });
        }
    }
    private static string Low1(string s) => s.Length > 1 && char.IsUpper(s[0]) && char.IsLower(s[1]) ? char.ToLowerInvariant(s[0]) + s.Substring(1) : s;
    private static bool Near(uint a, uint b) { int D(int sh) => Math.Abs((int)(a >> sh & 255) - (int)(b >> sh & 255)); return D(16) + D(8) + D(0) < 110; }

    private static void Side(Bx page, string key, float x, float w, float y, float h, string title, Verdict v, bool fans, Remarks good, Remarks bad, float say, float size)
    {
        var t = TileAt(page, key, x, y, w, h, title);
        float i = w - 2, at = HeadH + 14;
        Mark(t, Pad, at + say / 2, 38, v.Grade, fans);
        Para(t, Pad + 52, at, i - 2 * Pad - 52, say, v.Text == "" ? Silent : v.Text, size, v.Text == "" ? Mute : Txt, mid: true);
        at += say + 16;
        const string none = "Nothing of particular interest to highlight.";
        float room = h - 2 - at - 8, w1 = i - 2 * Pad;
        // each gets what it needs; what they lack is taken from the longer
        float Need(Remarks r) => 27 + 14 + (r.All.Count == 0 ? 34 : r.All.Sum(q => RowOf(q.Text, w1 - 40, 44)));
        float a = Need(good), b = Need(bad);
        if (a + b > room) { float half = room / 2; if (a < half) b = room - a; else if (b < half) a = room - b; else a = b = half; }
        Column(t, Pad, at, w1, a - 14, "Positives", good, true, none, 44);
        Column(t, Pad, at + a, w1, b - 14, "Negatives", bad, false, none, 44);
    }

    private static void Hopes(Bx page, string key, float x, float w, float y, float h, string title, string expect, Remarks hopes)
    {
        var t = TileAt(page, key, x, y, w, h, title);
        float i = w - 2;
        Para(t, Pad, HeadH + 8, i - 2 * Pad, 56, expect == "" ? Silent : expect, 15, expect == "" ? Mute : Txt, true, true);
        Hair(t, 0, HeadH + 72, i, 0.12f);
        T(t, Pad, HeadH + 84, 300, "What they hope to see", 14, White, true);
        float at = HeadH + 112, room = h - 2 - at - 8, w1 = i - 2 * Pad;
        if (hopes.All.Count == 0) { Hair(t, Pad, at, w1); T(t, Pad, at + 10, w1, hopes.In ? "Nothing in particular." : Silent, Body, Mute); return; }
        float each = Math.Min(84, room / hopes.All.Count);
        var needs = hopes.All.Select(q => Math.Max(each, Lines(q.Text, 14, w1 - 12) * Line(14) + 16)).ToList();
        bool over = needs.Sum() > room + 0.5f;
        var into = over ? t.Add(new Bx { X = Pad, Y = at, W = w1, H = room, Scrolls = true }) : t;
        float ox = over ? 0 : Pad, yy = over ? 0 : at;
        for (int k = 0; k < needs.Count; k++)
        {
            Hair(into, ox, yy, w1 - (over ? 12 : 0));
            Para(into, ox, yy + 2, w1 - 12, needs[k] - 3, hopes.All[k].Text, 14, Said, mid: true);
            yy += needs[k];
        }
    }

    // The grades of the matches played, the oldest at the left
    private static void Graph(Bx page, FeedbackFacts f, float x, float y, float w, float h)
    {
        var t = TileAt(page, "graph", x, y, w, h, "Match by match");
        float r = w - 2 - 16;
        foreach (var (s, c) in new[] { ("Supporters", FansInk), ("Board", BoardInk) })
        {
            float sw = Wide(s, 12.5f) + 2;
            T(t, r - sw, 10, sw, s, 12.5f, Soft); t.Add(new Bx { X = r - sw - 20, Y = 18, W = 14, H = 3, Fill = c });
            r -= sw + 34;
        }
        var all = f.Matches.Where(m => m.Opp.Is && !m.Next && (m.Board.Grade > 0 || m.Fans.Grade > 0)).OrderBy(m => m.Order).ToList();
        if (all.Count > 14) all = all.Skip(all.Count - 14).ToList();
        if (all.Count < 2) { T(t, 16, HeadH + (h - HeadH) / 2 - 12, w - 34, all.Count == 0 ? "No match has a grade yet" : "Shown once two matches have a grade", Body, Mute, false, 0); return; }
        var grades = all.SelectMany(m => new[] { m.Board.Grade, m.Fans.Grade }).Where(g => g > 0).ToList();
        int lo = Math.Max(1, grades.Min() - 1), hi = Math.Min(12, grades.Max() + 1);
        if (hi - lo < 4) { hi = Math.Min(12, lo + 4); lo = Math.Max(1, hi - 4); }
        float px = 46, py = HeadH + 14, pw = w - 2 - px - 16, ph = h - 2 - py - 32;
        float Yof(float g) => py + (hi - g) / (hi - lo) * ph;
        int step = ph / (hi - lo) < 20 ? (int)Math.Ceiling(20 / (ph / (hi - lo))) : 1;
        for (int g = hi; g >= lo; g -= step)
        {
            Hair(t, px, Yof(g), pw);
            T(t, 4, Yof(g) - 9, px - 12, TransferPlan.Grade(g.ToString(Inv)), 12, Mute, false, 1);
        }
        float Xof(int i) => 18 + i * (pw - 36) / (all.Count - 1);
        int every = (int)Math.Ceiling(46 / ((pw - 36) / (all.Count - 1)));
        for (int i = all.Count - 1; i >= 0; i -= every) T(t, px + Xof(i) - 24, h - 2 - 26, 48, ClubRead.ShortDay(all[i].Day), 12, Mute, false, 0);
        var sig = string.Join(",", all.Select(m => $"{m.Board.Grade}/{m.Fans.Grade}"));
        var plot = t.Add(new Bx { X = px, Y = py - 8, W = pw, H = ph + 16, Sig = $"{sig} {lo}-{hi}" });
        plot.Draw = d =>
        {
            foreach (bool fans in new[] { false, true })
            {
                var pts = new List<float>();
                for (int i = 0; i < all.Count; i++)
                {
                    int g = fans ? all[i].Fans.Grade : all[i].Board.Grade;
                    if (g <= 0) continue;
                    // where both are the same, one lies just over the other
                    float off = all[i].Fans.Grade == all[i].Board.Grade ? fans ? 2.5f : -2.5f : 0;
                    pts.Add(Xof(i)); pts.Add(Yof(g) - py + 8 + off);
                }
                uint c = fans ? FansInk : BoardInk;
                if (pts.Count >= 4) d.Path(pts.ToArray(), c, 1, 2.2f);
                for (int i = 0; i < pts.Count; i += 2) { d.Disc(pts[i], pts[i + 1], 5.5f, Tile, 1); d.Disc(pts[i], pts[i + 1], 4, c, 1); }
            }
        };
    }

    // ---- Tactics ------------------------------------------------------------------------------------------------------------------------

    private static void Tactics(Bx page, FeedbackFacts f, float y, float iw, float end)
    {
        bool posts = f.Posts.Count > 0, figures = f.Figures.Count > 0;
        float pw = posts ? 600 : 0, w = iw - (posts ? pw + Gap : 0), h = end - y, i = w - 2;
        var t = TileAt(page, "areas", X0, y, w, h, "Board: area by area");
        if (!posts && f.PostsKnown) T(t, i - Pad - 500, 10, 500, "The supporters have posted nothing about the tactics", 12.5f, Soft, false, 1);
        float fw = figures ? 344 : 0, nameW = 160, sx = Pad + nameW, sw = i - sx - fw - (figures ? Pad : 0) - Pad;
        if (figures) Heads(t, HeadH, 28, i, (Pad, 150, "Area", -1), (sx, 300, "What they say", -1), (i - fw - Pad, fw, "Your figures, place in the " + (f.League == "" ? "league" : f.League), -1));
        else Heads(t, HeadH, 28, i, (Pad, 150, "Area", -1), (sx, 300, "What they say", -1));
        float top = HeadH + 28, room = h - 2 - top;
        // two columns of remarks where the box has the whole width and no figures
        int cols = sw > 1300 ? 2 : 1; float cw = (sw - (cols - 1) * 40) / cols;
        float One(string s) => Lines(s, Body, cw - 40) * Line(Body) + 9;
        float Need(AreaSaid a)
        {
            float n = 0; for (int k = 0; k < a.Said.All.Count; k += cols) n += a.Said.All.Skip(k).Take(cols).Max(q => One(q.Text));
            return Math.Max(Math.Max(n, 32 * Math.Min(2, f.Figures.Count(g => g.Area == f.Tactics.IndexOf(a)))) + 18, 60);
        }
        var needs = f.Tactics.Select(Need).ToList();
        float spare = room - needs.Sum();
        bool over = spare < -0.5f;
        // each row as high as the others where that is enough, else what it needs and a share of the rest
        float even = room / Math.Max(1, needs.Count);
        var highs = over ? needs : needs.All(q => q <= even) ? needs.Select(_ => even).ToList() : needs.Select(q => q + spare / needs.Count).ToList();
        var into = t.Add(new Bx { Y = top, W = i, H = room, Scrolls = over });
        float at = 0;
        for (int k = 0; k < f.Tactics.Count; k++)
        {
            var a = f.Tactics[k]; float rh = highs[k], mid = at + rh / 2;
            if (k > 0) Hair(into, 0, at, i - (over ? 12 : 0));
            T(into, Pad, mid - 11, nameW - 8, a.Name, 15, White, true);
            if (a.Said.All.Count == 0) T(into, sx, mid - 10, sw, a.Said.In ? "No reactions" : Silent, Body, Mute);
            else
            {
                var l = a.Said.All; float full = 0;
                for (int q = 0; q < l.Count; q += cols) full += l.Skip(q).Take(cols).Max(z => One(z.Text));
                float ry = mid - full / 2;
                for (int q = 0; q < l.Count; q += cols)
                {
                    float lh = l.Skip(q).Take(cols).Max(z => One(z.Text));
                    for (int c = 0; c < cols && q + c < l.Count; c++)
                    {
                        float cx = sx + c * (cw + 40);
                        Thumb(into, cx, ry + lh / 2 - 8, l[q + c].Good);
                        Para(into, cx + 28, ry, cw - 40, lh, l[q + c].Text, Body, Said, mid: true);
                    }
                    ry += lh;
                }
            }
            var fg = f.Figures.Where(g => g.Area == k).OrderBy(g => g.Order).Take(2).ToList();
            for (int q = 0; q < fg.Count; q++)
            {
                float my = mid + (q - (fg.Count - 1) / 2f) * 32, fx = i - fw - Pad;
                T(into, fx, my - 10, 200, fg[q].What, 13, Soft);
                T(into, fx + 200, my - 10, 78, fg[q].Value, Body, Txt, true, 1);
                if (fg[q].Place > 0) T(into, fx + 282, my - 10, 58, OppLeague.Ordinal(fg[q].Place), 13, PlaceInk(fg[q]), true, 1);
            }
            at += rh;
        }
        if (!posts) return;
        var s = TileAt(page, "posts", X0 + w + Gap, y, pw, h, "Supporters: what they are saying");
        float pi = pw - 2, tx = Pad + 56, tw = pi - tx - 82, ph = h - 2 - HeadH;
        var ns = f.Posts.Select(p => Math.Max(74, Lines(p.Text, Body, tw) * Line(Body) + 24 + 20)).ToList();
        bool more = ns.Sum() > ph + 0.5f;
        float each = more ? 0 : Math.Min(70, (ph - ns.Sum()) / ns.Count);
        var pl = s.Add(new Bx { Y = HeadH, W = pi, H = ph, Scrolls = more });
        at = 0;
        for (int k = 0; k < f.Posts.Count; k++)
        {
            var p = f.Posts[k]; float rh = ns[k] + each, need = ns[k] - 20, py = at + (rh - need) / 2;
            if (k > 0) Hair(pl, 0, at, pi - (more ? 12 : 0));
            var c = pl.Add(new Bx { X = Pad, Y = at + rh / 2 - 21, W = 42, H = 42, Fill = 0x2A3542, Round = 21 });
            c.Add(new Bx { W = 42, H = 42, Text = p.Initials != "" ? p.Initials : FeedbackRule.Initials(p.Name), Size = 13.5f, Ink = 0xC4D6EA, Bold = true, Align = 0 });
            T(pl, tx, py, tw, p.Name == "" ? "A supporter" : p.Name, Body, Txt, true);
            Para(pl, tx, py + 22, tw, need - 22, p.Text, Body, Said);
            if (p.Likes != "") { Thumb(pl, pi - Pad - 58, at + rh / 2 - 8, true, 15); T(pl, pi - Pad - 40, at + rh / 2 - 10, 40, p.Likes, 12.5f, Soft, false, 1); }
            at += rh;
        }
    }
    private static uint PlaceInk(TeamFigure g) => g.Of < 2 ? Soft : Scale.Band((int)Math.Round((1 - (g.Place - 1.0) / (g.Of - 1)) * 99));

    // ---- Squad --------------------------------------------------------------------------------------------------------------------------

    private static void Squad(Bx page, FeedbackFacts f, float y, float half, float end)
    {
        float h = end - y, bh = (h - Gap) / 2;
        Feel(page, "backing", y, half, bh, "Board: how the players back you", f.Backing);
        Feel(page, "air", y + bh + Gap, half, bh, "Board: mood around the club", f.Air);
        var men = f.Men.Where(m => m.P.Is).OrderByDescending(m => double.IsNaN(m.Average) ? -1 : m.Average).ToList();
        var t = TileAt(page, "men", X0 + half + Gap, y, half, h, "Supporters: your players");
        float i = half - 2, cw = i / 2; const float hh = 28;
        if (men.Count == 0) { T(t, Pad, h / 2 - 11, i - 2 * Pad, f.MenKnown ? "The supporters have no view of a player yet" : Silent, 15, Mute, false, 0); return; }
        T(t, i - Pad - 300, 10, 300, $"{men.Count} {(men.Count == 1 ? "player" : "players")}, best rated first", 12.5f, Soft, false, 1);
        float room = h - 2 - HeadH - hh; int rows = Math.Max(12, (men.Count + 1) / 2);
        float rh = Math.Max(34, room / rows); bool over = rh * ((men.Count + 1) / 2) > room + 0.5f;
        float col = over ? cw - 6 : cw;
        // name | last five | average | supporters
        const float c4 = 122, c3 = 60, c2 = 76;
        for (int c = 0; c < 2; c++)
        {
            float x = c * col, e = x + col - 10;
            Heads(t, HeadH, hh, i, (x + 16, 100, "Player", -1), (e - c4 - c3 - c2, c2, "Last five", -1), (e - c4 - c3, c3, "Average", -1), (e - c4, c4, "Supporters", -1));
        }
        var list = t.Add(new Bx { Y = HeadH + hh, W = i, H = room, Scrolls = over });
        int per = over || men.Count > rows ? (men.Count + 1) / 2 : Math.Min(rows, men.Count);
        list.Add(new Bx { X = col, W = 1, H = over ? per * rh : room, Fill = Sheet.Line, FillA = 0.12f });
        for (int k = 0; k < men.Count; k++)
        {
            var m = men[k]; float x = k / per * col, ry = k % per * rh, mid = rh / 2;
            var row = list.Add(new Bx { X = x + (x > 0 ? 1 : 0), Y = ry, W = col - 1, H = rh });
            if (k % per % 2 == 1) { row.Fill = Stripe; row.FillA = 0.028f; }
            float e = col - 10, bx = e - c4 - c3 - c2, face = Math.Min(30, rh - 6);
            float nw = bx - 14 - 8 - face - 8 - FaceIcon - 5, ns = 13;
            while (ns > 10 && Wide(Fitted(m.P.Name, nw, ns), ns) > nw) ns -= 0.5f;
            Player(row, 14, mid, bx - 14 - 8, m.P, face, ns);
            Bars(row, bx, mid, m.Last);
            double av = m.Average;
            T(row, bx + c2, mid - 10, c3 - 6, av > 0 ? av.ToString("0.00", Inv) : "-", Body, av > 0 ? RatingInk(av) : Mute, true);
            if (m.Fans.Grade > 0 || m.Fans.Text != "") { Mark(row, e - c4, mid, 22, m.Fans.Grade, true); T(row, e - c4 + 28, mid - 9, c4 - 28, FeedbackRule.Word(m.Fans), 12.5f, Said); }
            else T(row, e - c4, mid - 9, c4, "No view yet", 12.5f, Mute);
        }
    }

    private static void Bars(Bx row, float x, float mid, List<double> last)
    {
        var l = last.Skip(Math.Max(0, last.Count - 5)).ToList();
        for (int i = 0; i < l.Count; i++)
        {
            double r = l[i]; float h = r > 0 ? (float)Math.Clamp(8 + (r - 5.5) * 6, 6, 26) : 3;
            row.Add(new Bx { X = x + i * 13, Y = mid + 13 - h, W = 11, H = h, Fill = r > 0 ? RatingInk(r) : Edge, Round = 1.5f });
        }
        if (l.Count > 0) { var tip = row.Add(new Bx { X = x, Y = mid - 14, W = 66, H = 28, TipTitle = "Last five matches", Tip = new() }); for (int i = l.Count - 1; i >= 0; i--) tip.Tip.Add((i == l.Count - 1 ? "Latest" : $"{l.Count - i} ago", l[i] > 0 ? l[i].ToString("0.00", Inv) : "No rating")); }
    }

    private static void Feel(Bx page, string key, float y, float w, float h, string title, Mood m)
    {
        var t = TileAt(page, key, X0, y, w, h, title);
        float i = w - 2;
        if (!m.Known && m.Said.All.Count == 0) { T(t, Pad, h / 2 - 11, i - 2 * Pad, Silent, 15, Mute, false, 0); return; }
        double of = !double.IsNaN(m.Of100) ? Math.Clamp(m.Of100, 0, 100) : m.Step >= 0 ? m.Step * 100.0 / 7 : double.NaN;
        uint c = double.IsNaN(of) ? Mute : Scale.Band((int)Math.Round(of));
        const float g = 104; float gx = Pad, gy = HeadH + 12;
        t.Add(new Bx
        {
            X = gx, Y = gy, W = g, H = g, Sig = $"{of:0}{c:X}",
            Draw = d =>
            {
                float[] Arc(double to) { int n = Math.Max(2, (int)Math.Ceiling(48 * to)); var q = new float[2 * n + 2]; for (int k = 0; k <= n; k++) { double a = (135 + 270 * to * k / n) * Math.PI / 180; q[2 * k] = g / 2 + 44 * (float)Math.Cos(a); q[2 * k + 1] = g / 2 + 44 * (float)Math.Sin(a); } return q; }
                d.Path(Arc(1), 0x2A3542, 1, 10);
                if (of > 0.5) d.Path(Arc(of / 100), c, 1, 10);
            },
        });
        float tx = gx + g + 22, tw = i - tx - Pad;
        if (m.Level != "") t.Add(new Bx { X = tx, Y = gy + 10, W = tw, H = 38, Text = m.Level, Size = 27, Ink = c, Bold = true, Narrow = true });
        if (m.Text != "") Para(t, tx, gy + (m.Level != "" ? 50 : 20), tw, 44, m.Text, 14, Said);
        float at = gy + g + 6, room = h - 2 - at - 8, cw = (i - 2 * Pad - 26) / 2;
        var good = new Remarks { In = m.Said.In }; var bad = new Remarks { In = m.Said.In };
        foreach (var r in m.Said.All) (r.Good ? good : bad).All.Add(r);
        Column(t, Pad, at, cw, room, "Going well", good, true, "None", 34);
        Column(t, Pad + cw + 26, at, cw, room, "Going badly", bad, false, "None", 34);
    }
}
