using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// The header of his own club's page (owner 1 Jan 2027 23:49, on 0.58.1: "I shouldn't have to travel to this screen for board requests; why are there two Club overview
// screens?"; 2 Jan 00:07 "Build it as drawn"): what is known of the club in two rows, and the board beside it: its grade, the last thing it was asked for, both budgets
// with FM's window for them, FM's own list of requests, those made so far, and the staff's advice. ClubBoardRead has the facts; here is only where they go.
// Where a long name leaves less room, parts go in this order: the second pair of facts, the latest request, the first pair, the budgets. The grade and the requests always stay.
internal static class ClubBoard
{
    private const float High = 96, Pad = 16, Least = 150, GradeW = 66, GradeEnd = 8 + GradeW + 8;
    internal const string AskText = "Make Board Request", Key = "board";

    internal static void Draw(Bx page, Bx banner, ClubFacts f, float x, float end)
    {
        var d = f.Board; var told = Told(f);
        foreach (var (facts, budgets, latest) in new[] { (2, true, true), (1, true, true), (2, true, false), (1, true, false), (0, true, true), (0, true, false), (1, false, false), (0, false, false) })
        {
            float fw = facts == 0 ? 0 : Facts(told, facts) + 12, w = end - x - fw, need = GradeEnd + (budgets ? Money(d).W + 26 : 0) + Buttons(d).W + 28 + (latest ? LatestW(d) + 22 : 0);
            if (w < need && (facts, budgets) != (0, false)) continue;
            if (facts > 0) Facts(banner, told, facts, x);
            Board(page, d, x + fw, w, budgets, latest); return;
        }
    }

    // ---- the club -------------------------------------------------------------------------------------------------------------------------

    private static (string What, string Says)[] Told(ClubFacts f) => new[]
    {
        ("Reputation", f.Reputation), ("Finances", f.Finances), ("Squad personality", f.Mood), ("Stadium", f.Holds == "" || f.Ground == "" ? f.Ground : f.Ground + ", " + f.Holds),
    };
    private static float Column((string What, string Says)[] told, int c) => told.Skip(2 * c).Take(2).Max(q => Math.Max(Wide(q.What, 12), Wide(Or(q.Says), 15))) * 1.05f + 4;
    private static float Facts((string, string)[] told, int cols) { float w = 2 * Pad + 20 * (cols - 1); for (int c = 0; c < cols; c++) w += Column(told, c); return w; }
    private static void Facts(Bx b, (string What, string Says)[] told, int cols, float x)
    {
        var t = b.Add(new Bx { X = x, Y = 8, W = Facts(told, cols), H = High, Fill = Tile, Edge = Edge, EdgeA = 0.75f, Round = 6 }); float at = Pad;
        for (int c = 0; c < cols; c++)
        {
            float cw = Column(told, c);
            for (int r = 0; r < 2; r++) { var (what, says) = told[2 * c + r]; T(t, at, 8 + r * 41, cw, what, 12, Soft); T(t, at, 24 + r * 41, cw, Or(says), 15, Txt); }
            at += cw + 20;
        }
    }

    // ---- the board ------------------------------------------------------------------------------------------------------------------------

    private static (float W, float Words, float Press) Money(BoardFacts d)
    {
        float lw = Math.Max(Math.Max(Wide("Transfer budget", 12), Wide("Wage budget left", 12)), Math.Max(Wide(Or(d.Budget), 15), Wide(Or(d.Wages), 15))) * 1.05f + 4, jw = Wide("Adjust", 13) + 24;
        return (lw + 8 + jw, lw, jw);
    }
    private static (float W, float Words, float Advice) Buttons(BoardFacts d)
    {
        float tw = Wide(AskText, 14, true) + 4, aw = Wide("Advice", 13) + (d.Advice >= 0 ? 14 + Wide(d.Advice.ToString(Inv), 13, true) + 12 : 24);
        return (tw + 48, tw, aw);
    }

    private static void Board(Bx page, BoardFacts d, float x, float w, bool budgets, bool latest)
    {
        var t = page.Add(new Bx { Key = Key, X = x, Y = 8, W = w, H = High, Fill = Tile, Edge = Edge, EdgeA = 0.75f, Round = 6 });
        void Split(float at) => t.Add(new Bx { X = at, Y = 14, W = 1, H = High - 30, Fill = Line, FillA = 0.14f });
        // the buttons, from the right edge. FM's own lie over ours, unseen: what is pressed is theirs (FmButton)
        const float gap = 6; var (bw, tw, aw) = Buttons(d); float mw = bw - gap - aw, bx = w - 2 - 12 - bw;
        var go = t.Add(new Bx { X = bx, Y = 12, W = bw, H = 34, Fill = Olr.Main, Edge = Olr.MainEdge, Round = 4 });
        T(go, 14, 6, tw, AskText, 14, White, true); TrainingPlan.Arrow(go, bw - 26, 13, White); Over(t, d.Ask, AskText, bx, 12, bw, 34);
        Count(t, bx, 52, mw, "Requests", d.AskedIn ? d.Asked.Count : -1, "board:asked", true);
        Count(t, bx + mw + gap, 52, aw, "Advice", d.Advice, null, false); Over(t, d.Advise, "Advice", bx + mw + gap, 52, aw, 30);
        Split(bx - 12); float right = bx - 12;
        if (budgets)
        {
            var (mid, lw, jw) = Money(d); float mx = bx - 22 - mid;
            T(t, mx, 8, lw, "Transfer budget", 12, Soft); T(t, mx, 24, lw, Or(d.Budget), 15, Txt); T(t, mx, 49, lw, "Wage budget left", 12, Soft); T(t, mx, 65, lw, Or(d.Wages), 15, Txt);
            if (d.Adjust != null) { d.Adjust.Text = "Adjust"; t.Add(new Bx { X = mx + lw + 8, Y = 32, W = jw, H = 30, Act = d.Adjust }); }
            Split(mx - 14); right = mx - 14;
        }
        // the grade: what the board says, praises and blames under the mouse, Club Vision at a press
        var g = t.Add(new Bx { X = 8, Y = 4, W = GradeW, H = High - 10, Round = 6, Do = "go:vision", Lit = true });
        T(g, 0, 4, GradeW, "Board", 12, Soft, false, 0); FeedbackPlan.Mark(g, (GradeW - 44) / 2, 49, 44, d.Grade, false);
        g.TipTitle = "The board on Club Vision"; g.Tip = new() { (Or(d.Says, "FM hasn't said yet"), string.Join("\n", d.Points.Select(q => q.Text))) }; g.Card = () => Says(d);
        if (latest) Latest(t, d, GradeEnd, right);
    }
    // As wide as the name of the request needs on two lines
    private static float LatestW(BoardFacts d) { float w = Least; string what = d.Asked.FirstOrDefault()?.Name ?? ""; while (w < 400 && FeedbackPlan.Lines(what, 12, w) > 2) w += 10; return Math.Max(w, Wide(d.Asked.FirstOrDefault()?.Said ?? "", 13) + 4); }
    private static void Latest(Bx t, BoardFacts d, float lx, float right)
    {
        t.Add(new Bx { X = lx, Y = 14, W = 1, H = High - 30, Fill = Line, FillA = 0.14f }); lx += 14; float w = right - 8 - lx;
        var l = d.Asked.FirstOrDefault(); string what = l?.Name ?? (d.AskedIn ? "None yet" : "-");
        float size = new[] { 15f, 14, 13 }.FirstOrDefault(q => Wide(what, q) <= w, 0); bool two = size == 0; if (two) size = new[] { 13f, 12 }.FirstOrDefault(q => FeedbackPlan.Lines(what, q, w) <= 2, 11); float line = two ? FeedbackPlan.Line(size) : 0;
        T(t, lx, two ? 8 : 16, w, "Latest request", 12, Soft);
        if (two) t.Add(new Bx { X = lx, Y = 25, W = w, H = 2 * line + 2, Text = what, Size = size, Ink = Txt, Wrap = true }); else T(t, lx, 34 + (15 - size) / 2, w, what, size, l == null ? Mute : Txt);
        if (l == null) return;
        float y = two ? 66 : 57, sw = Math.Min(w, Wide(l.Said, 13) + 4); T(t, lx, y, sw, l.Said, 13, Inked(l)); string day = BoardRule.Day(l.Made, false); float dw = Wide(day, 13) + 4;
        if (day != "" && sw + 8 + dw <= w) T(t, lx + sw + 8, y, dw, day, 13, Soft);
    }
    private static uint Inked(BoardAsk q) => q.Result == 0 ? Olr.Amber : q.Result > 0 ? Olr.GoodText : Olr.BadText;

    // FM's own button over ours; where there is none, ours can't be pressed and looks so
    private static void Over(Bx t, FmAct act, string text, float x, float y, float w, float h)
    {
        if (act == null) { t.Add(new Bx { X = x, Y = y, W = w, H = h, Fill = Tile, FillA = 0.55f, Round = 4 }); return; }
        for (var q = act; q != null; q = q.Else) { q.Text = text; q.Bare = true; } t.Add(new Bx { X = x, Y = y, W = w, H = h, Act = act });
    }
    private static void Count(Bx t, float x, float y, float w, string text, int n, string act, bool list)
    {
        var b = t.Add(new Bx { X = x, Y = y, W = w, H = 30, Fill = Olr.Bar, Edge = Olr.ActionEdge, Round = 4, Do = act, Lit = act != null }); float tw = Wide(text, 13) + 3; T(b, 10, 5, tw, text, 13, Txt);
        if (n >= 0) T(b, 10 + tw + 4, 5, Wide(n.ToString(Inv), 13, true) + 4, n.ToString(Inv), 13, Txt, true); if (list) TrainingPlan.Arrow(b, w - 21, 11, Olr.Second);
    }

    // What the board says of the season, then what it praises and what it blames
    private const float CardW = 440; private const int Most = 5;
    internal static Bx Says(BoardFacts d)
    {
        const float x = 14, w = CardW - 2 - 2 * x; var c = new Bx { Key = "card", W = CardW, Fill = Olr.Bar, Edge = Olr.EdgeStrong, Round = 6 }; string says = Or(d.Says, "FM hasn't said yet");
        c.Add(new Bx { X = x, Y = 9, W = w, H = 22, Text = "THE BOARD ON CLUB VISION", Size = 15, Ink = Head, Bold = true, Narrow = true });
        float y = 36; y += FeedbackPlan.Para(c, x, y, w, 120, says, 14, Txt) + 10;
        foreach (bool good in new[] { true, false })
            foreach (var (text, _) in d.Points.Where(q => q.Good == good).Take(Most))
            {
                float rh = FeedbackPlan.Lines(text, 13, w - 28) * FeedbackPlan.Line(13) + 10; Hair(c, x, y, w); FeedbackPlan.Thumb(c, x, y + 7, good); FeedbackPlan.Para(c, x + 28, y + 5, w - 28, rh - 8, text, 13, Txt); y += rh;
            }
        c.H = y + 6; return c;
    }

    // What was asked and answered, under its button: the newest first
    private const float ListW = 620, RowH = 36, MadeX = 280, SaidX = 392;
    internal static Bx Asked(ClubFacts f, Bx page)
    {
        var d = f.Board; var t = page.Kids.Find(k => k.Key == Key); if (d == null || t == null) return null;
        int n = d.Asked.Count; float high = 62 + Math.Max(1, n) * RowH + 8, iw = ListW - 2; var over = new Bx { Key = "menu", W = page.W, H = page.H, Do = "board:shut" };
        var b = over.Add(new Bx { X = t.X + t.W - ListW, Y = 108, W = ListW, H = high, Fill = Olr.Bar, Edge = Olr.EdgeStrong, Round = 6, Do = "menu:stay" });
        b.Add(new Bx { X = 16, Y = 9, W = 300, H = 22, Text = "BOARD REQUESTS", Size = 15, Ink = Head, Bold = true, Narrow = true });
        T(b, 16, 36, 200, "Request", 12, Mute); T(b, MadeX, 36, 80, "Made", 12, Mute); T(b, SaidX, 36, 140, "Answer", 12, Mute);
        if (n == 0) T(b, 16, 62 + 8, iw - 32, d.AskedIn ? "No requests yet" : "FM hasn't said yet", 14, Soft);
        for (int i = 0; i < n; i++)
        {
            var q = d.Asked[i]; float y = 60 + i * RowH; Hair(b, 16, y, iw - 32); var r = b.Add(new Bx { X = 1, Y = y + 1, W = iw - 2, H = RowH - 1 });
            Name(r, 15, MadeX - 32, q.Name, Txt); T(r, MadeX - 1, 7, SaidX - MadeX - 8, BoardRule.Day(q.Made, true), 14, Soft); Name(r, SaidX - 1, iw - SaidX - 16, q.Said, Inked(q));
            if (q.Came == "" && q.Over.Year == 0) continue;
            r.TipTitle = q.Name; r.Tip = new(); if (q.Over.Year > 0) r.Tip.Add(("End date", BoardRule.Day(q.Over, true))); if (q.Came != "") r.Tip.Add(("Outcome", q.Came)); r.Lit = true;
        }
        return over;
    }
    // On one line where it fits, else on two: FM's words are never cut
    private static void Name(Bx r, float x, float w, string s, uint ink)
    {
        float size = new[] { 14f, 13, 12 }.FirstOrDefault(q => Wide(s, q) <= w, 0); if (size > 0) { T(r, x, 7 + (14 - size) / 2, w, s, size, ink); return; }
        r.Add(new Bx { X = x, Y = 2, W = w, H = RowH - 4, Text = s, Size = 12, Ink = ink, Wrap = true, Mid = true });
    }
}
