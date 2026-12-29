using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;
using static Outlier.CompSitePlan;

namespace Outlier;

// For the build after 0.18 (owner 23 Dec 19:49 on the Continue pop-up: "Add a range of options"): six more looks beside Full and Strip,
// each for another reading of a day. Side stands at the right edge and Bar along the bottom, with the page behind in view; Match is the next
// match alone, Week the training week, News the papers, League the table and what it is played for. All say what ContinueFacts holds and
// nothing more, so a change of look reads nothing again. The rules are ContinuePlan's: every part a tile of its own, none on another.
internal static partial class ContinuePlan
{
    internal const float SideW = 560, BarH = 92;

    private static Bx More(ContinueFacts f, int look, float w, float h)
    {
        var page = new Bx { W = w, H = h };
        uint accent = Accent(f.Colour);
        page.Add(new Bx { Key = "back", W = w, H = h, Fill = Sheet_, Edge = Edge, Round = 8 });
        if (look == Look_.Bar) { Slim(page, f, w, h, accent); return page; }
        Head(page, f, w, look == Look_.Side, accent, look == Look_.Side ? 21 : 25);
        Line(page, f, w, w - 2, accent);
        float top = HeadH_ + LineH;
        switch (look)
        {
            case Look_.Side: Side(page, f, w, top, h, accent); break;
            case Look_.Match: Ahead(page, f, w, top, h, accent); break;
            case Look_.Week: Seven(page, f, w, top, h, accent); break;
            case Look_.News: Papers(page, f, w, top, h, accent); break;
            default: Standings(page, f, w, top, h, accent); break;
        }
        return page;
    }

    // Parts side by side from y to the foot, a thin line between them
    private static Bx[] Columns(Bx page, float w, float y, float h, string[] keys, float[] part, float gap = 46)
    {
        var o = new Bx[keys.Length];
        float free = w - 2 * Edge_ - (keys.Length - 1) * gap, x = Edge_;
        for (int i = 0; i < keys.Length; i++)
        {
            float cw = Whole(free * part[i]);
            if (i > 0) page.Add(new Bx { Key = "rule" + i, X = Whole(x - gap / 2), Y = y + 20, W = 1, H = h - y - 40, Fill = Sheet.Line, FillA = 0.12f });
            o[i] = page.Add(new Bx { Key = keys[i], X = x, Y = y + 16, W = cw, H = h - y - 30 });
            x += cw + gap;
        }
        return o;
    }

    // Badge, name and when of the next match in one row of 60, with their last five at its right end
    private static void Meet(Bx t, ContinueFacts f, float y, float w)
    {
        if (f.Next == null) { T(t, 0, y + 18, w, "No match in the days ahead", 14, Mute); return; }
        t.Add(new Bx { Y = y, W = 60, H = 60, Badge = f.Next.Opp });
        float fw = f.NextForm == "" ? 0 : 140, tw = w - 76 - fw - 8;
        var (name, z) = NameFor(f.Next.Opp, tw / 0.92f, 20, true);
        t.Add(new Bx { X = 76, Y = y + 1, W = tw, H = 29, Text = name, Size = z, Ink = White, Bold = true, Narrow = true });
        Words(t, 76, y + 44, tw, When(f, false) is var s && f.Next.Where != "" ? (s == "" ? f.Next.Where : $"{s}, {f.Next.Where.ToLowerInvariant()}") : s, 14, Soft);
        if (fw == 0) return;
        Form(t, w - fw + 5, y + 5, f.NextForm, 1);
        T(t, w - fw + 5, y + 34, fw - 5, "Their last five", 12.5f, Soft);
    }

    private static string Shortly(ContinueDay d) => $"{DayName(d.Date).Substring(0, Math.Min(3, DayName(d.Date).Length))} {d.Date.Day}";

    // One day in one row
    private static void DayRow(Bx b, ContinueDay d, bool today, uint accent)
    {
        float mid = b.H / 2;
        if (today) { b.Fill = Olr.Lifted; b.Round = 4; b.Add(new Bx { W = 4, H = b.H, Fill = accent, Round = 2 }); }
        b.Add(new Bx { X = 14, Y = mid - 12, W = 66, H = 24, Text = Shortly(d), Size = 16, Ink = White, Bold = true, Narrow = true });
        float x = 86, w = b.W - x - 12;
        var g = d.Games.FirstOrDefault(q => q.Ours);
        if (g != null)
        {
            b.Add(new Bx { X = x, Y = mid - 12, W = 24, H = 24, Badge = g.Opp });
            float right = 150;
            Club(b, x + 34, mid, w - 34 - right - 8, g.Opp, 14.5f, false, -1, White, true);
            Words(b, x + w - right, mid, right, g.Result != "" ? $"{g.Where}, {g.Result}" : string.Join(", ", new[] { g.Where, g.Time }.Where(s => s != "")), 13.5f, Txt, false, 1);
            return;
        }
        // what is trained, each session once with its kind's colour before it; rest only on a day of nothing else
        var said = d.Sessions.Where(s => s != "").Distinct().Select(s => (S: s, K: TrainingRule.KindOf(d.Type(s)))).ToList();
        if (said.Any(s => s.K != TrainingRule.Kind.Rest)) said.RemoveAll(s => s.K == TrainingRule.Kind.Rest);
        foreach (string s in d.Other.Concat(d.Games.Select(o => o.Team + (o.Result != "" ? " " + o.Result : o.Where != "" ? " " + o.Where.ToLowerInvariant() : "")))) said.Add((s, TrainingRule.Kind.None));
        if (said.Count == 0) { Words(b, x, mid, w, d.Open ? "" : "No events", 13.5f, Mute); return; }
        // as many as fit, whole
        float at = 0;
        foreach (var (s, k) in said)
        {
            bool lit = k is not (TrainingRule.Kind.None or TrainingRule.Kind.Rest); float lead = lit ? 10 : 0, sw = Wide(s, 13.5f) + 2;
            if (at > 0 && at + lead + sw > w) break;
            if (lit) b.Add(new Bx { X = x + at, Y = mid - 8, W = 3, H = 16, Fill = TrainingRule.Colour(k), Round = 1.5f });
            Words(b, x + at + lead, mid, Math.Min(sw, w - at - lead), s, 13.5f, k == TrainingRule.Kind.Rest ? Mute : lit ? Txt : Soft); at += lead + sw + 14;
        }
    }

    // ---- Side: down the right edge ------------------------------------------------------------------------------------------------------------

    private static void Side(Bx page, ContinueFacts f, float w, float y, float h, uint accent)
    {
        const float x = 24; float cw = w - 2 * x;
        var t = page.Add(new Bx { Key = "next", X = x, Y = y + 14, W = cw, H = 64 });
        Meet(t, f, 0, cw);
        y += 90;
        var days = f.From(7); const float row = 40;
        page.Add(new Bx { Key = "rule0", X = x, Y = y, W = cw, H = 1, Fill = Sheet.Line, FillA = 0.12f });
        y += 9;
        for (int i = 0; i < 7; i++, y += row)
        {
            t = page.Add(new Bx { Key = "day" + i, X = x - 12, Y = y, W = cw + 24, H = row });
            if (i < days.Count) DayRow(t, days[i], f.Today.Year > 0 && Number(days[i].Date) == Number(f.Today), accent);
        }
        y += 9;
        page.Add(new Bx { Key = "rule1", X = x, Y = y, W = cw, H = 1, Fill = Sheet.Line, FillA = 0.12f });
        y += 14;
        const float table = 28 + 22 + 5 * 24;
        float room = h - 16 - y - table - 29;
        t = page.Add(new Bx { Key = "in", X = x, Y = y, W = cw, H = room });
        Coming(t, f, accent, 74);
        y += room + 14;
        page.Add(new Bx { Key = "rule2", X = x, Y = y, W = cw, H = 1, Fill = Sheet.Line, FillA = 0.12f });
        t = page.Add(new Bx { Key = "table", X = x, Y = y + 14, W = cw, H = table });
        Table(t, f, accent, 24);
    }

    // ---- Bar: one line along the bottom ----------------------------------------------------------------------------------------------------------

    private static void Slim(Bx page, ContinueFacts f, float w, float h, uint accent)
    {
        float top = LineH, mid = (h - top) / 2 + top;
        uint a = f.Colour is { } c ? Mix(Bar, c, 0.34) : Mix(Bar, Sheet.Head, 0.1);
        float lit = Whole(w * 0.3f);
        page.Add(new Bx { Key = "ground", X = 1, Y = top, W = w - 2, H = h - top - 1, Fill = Sheet_, Round = 7, Sig = $"{a}", Draw = p => Fade(p, lit, h - top - 1, (0, a), (0.28f, a), (1, Sheet_)) });
        float dw = w - 2, done = f.Minutes < 0 ? 0 : Whole(dw * f.Minutes / 1440f);
        page.Add(new Bx { Key = "line", X = 1, Y = 1, W = dw, H = LineH - 1, Fill = Quiet, Round = 6, Sig = $"{done}/{accent}", Draw = p => { p.Rect(4, 2, dw - 8, 4, Olr.Rule, 1); if (done > 4) p.Rect(4, 2, done - 4, 4, accent, 1); float at = Math.Clamp(done, 8, dw - 8); p.Disc(at, 4, 4, accent, 1); } });
        page.Add(new Bx { Key = "badge", X = Edge_, Y = mid - 26, W = 52, H = 52, Badge = f.Club });
        string day = f.Today.Year <= 0 ? "" : DayName(f.Today).ToUpperInvariant(), date = f.Today.Year <= 0 ? "" : $"{f.Today.Day} {MonthNames[f.Today.Month]}";
        var t = page.Add(new Bx { Key = "date", X = Edge_ + 68, Y = mid - 28, W = 150, H = 56 });
        t.Add(new Bx { Y = 0, W = 150, H = 30, Text = day, Size = 21, Ink = White, Bold = true, Narrow = true });
        T(t, 0, 31, 150, date, 14, Txt);
        float x = Edge_ + 68 + 158;
        if (f.Minutes >= 0)
        {
            var k = page.Add(new Bx { Key = "clock", X = x, Y = mid - 18, W = 90, H = 36, Fill = Olr.Text, Round = 6 });
            k.Add(new Bx { W = 90, H = 36, Text = Clock(f.Minutes), Size = 21, Ink = Olr.Well, Bold = true, Align = 0 });
            x += 90;
        }
        x += 44;
        float end = w - (f.CanClose ? 24 + 32 + 24 : 24);
        if (f.CanClose) Shut(page, w - 24 - 32, mid - 16);
        string[] keys = { "next", "news", "in" }; float gap = 44, free = end - x - 2 * gap; float[] part = { 0.36f, 0.32f, 0.32f };
        for (int i = 0; i < 3; i++)
        {
            float cw = Whole(free * part[i]);
            page.Add(new Bx { Key = "rule" + i, X = Whole(x - gap / 2), Y = top + 14, W = 1, H = h - top - 28, Fill = Sheet.Line, FillA = 0.14f });
            t = page.Add(new Bx { Key = keys[i], X = x, Y = mid - 32, W = cw, H = 64 });
            if (i == 0) Meet(t, f, 2, cw);
            else if (i == 1) { if (f.News.Count > 0) Story(t, f.News[0], 0, 0, cw, 64, 56); else T(t, 0, 22, cw, "No news yet", 14, Mute); }
            else Latest(t, f, cw, 32, accent);
            x += cw + gap;
        }
    }

    // The newest message, or the newest result once there is one and no message
    private static void Latest(Bx t, ContinueFacts f, float w, float mid, uint accent)
    {
        int all = Math.Max(f.NotesN, f.Notes.Count);
        if (all == 0 || f.Notes.Count == 0)
        {
            if (f.Scores.Count == 0) { T(t, 0, mid - 10, w, all == 0 ? "No new messages" : Many(all, "new message", "new messages"), 14, Mute); return; }
            T(t, 0, mid - 28, w, "Today's results", 13, Soft); Result(t, f.Scores[f.Scores.Count - 1], 0, mid, w);
            return;
        }
        var n = f.Notes[0]; const float right = 140;
        t.Add(new Bx { Y = mid - 27, W = 4, H = 54, Fill = accent, Round = 2 });
        Words(t, 18, mid - 14, w - right - 26, string.Join(", ", new[] { n.From, n.Time }.Where(s => s != "")), 13, Soft);
        Words(t, 18, mid + 12, w - right - 26, n.Title, 15, White, true);
        T(t, w - right, mid - 9, right, Many(all, "new message", "new messages"), 13, Soft, false, 1);
    }

    // ---- Match: the next one, and nothing else -----------------------------------------------------------------------------------------------------

    private static void Ahead(Bx page, ContinueFacts f, float w, float y, float h, uint accent)
    {
        const float hero = 262;
        var t = page.Add(new Bx { Key = "next", X = 1, Y = y, W = w - 2, H = hero, Fill = Olr.Tile });
        if (f.Next == null) T(t, 0, hero / 2 - 14, w - 2, "No match in the days ahead", 18, Soft, false, 0);
        else
        {
            bool away = f.Next.At == "A"; float cx = (w - 2) / 2, half = cx - 150 - 40;
            void One(float x, Named n, string form, bool right)
            {
                float bx = right ? x : x + half - 132;
                t.Add(new Bx { X = bx, Y = 46, W = 132, H = 132, Badge = n });
                float tx = right ? x + 160 : x, tw = half - 160; sbyte al = right ? (sbyte)-1 : (sbyte)1;
                var (s, z) = NameFor(n, tw / 0.94f, 30, true);
                t.Add(new Bx { X = tx, Y = 52, W = tw, H = 42, Text = s, Size = z, Ink = White, Bold = true, Narrow = true, Align = al });
                string at = Standing(n == f.Club ? Us(f) ?? RowOf(f, n) : RowOf(f, n));
                if (at != "") T(t, tx, 98, tw, at, 15, Soft, false, al);
                string five = form.Length > 5 ? form.Substring(form.Length - 5) : form;
                if (five != "") Form(t, right ? tx : tx + tw - (five.Length * 27 - 5), 134, five, 1);
            }
            One(40, away ? f.Next.Opp : f.Club, away ? f.NextForm : f.OurForm, false);
            One(cx + 150, away ? f.Club : f.Next.Opp, away ? f.OurForm : f.NextForm, true);
            string big = f.Next.Result != "" ? f.Next.Result : f.Next.Time != "" ? f.Next.Time : "v";
            T(t, cx - 140, 56, 280, When(DayName(f.NextDay), f.NextDay), 15, Soft, false, 0);
            t.Add(new Bx { X = cx - 140, Y = 80, W = 280, H = 60, Text = big, Size = 42, Ink = White, Bold = true, Narrow = true, Align = 0 });
            At(t, cx - 140, 156, 280, f.Next.Comp.Name, 15, Txt, true, 0);
            string foot = string.Join(".  ", new[] { Gap(f), Run(f.Next.Opp.Brief != "" ? f.Next.Opp.Brief : f.Next.Opp.Name, false, f.NextForm), Run("", true, f.OurForm) }.Where(s => s != ""));
            Hair(t, 40, 212, w - 82, 0.1f);
            Words(t, 40, 236, w - 82, foot, 14.5f, Txt, false, 0);
        }
        var c = Columns(page, w, y + hero, h, new[] { "compare", "out", "after" }, new[] { 0.36f, 0.32f, 0.32f });
        Compare(c[0], f, accent);
        Title(c[1], "Unavailable players"); if (f.OutIn) Out(c[1], f, 34, c[1].H - (f.Shape != "" ? 36 : 0), false);
        if (f.Shape != "") { float foot = c[1].H - 32; Hair(c[1], 0, foot, c[1].W, 0.12f); T(c[1], 0, foot + 10, c[1].W * 0.4f, "Usual formation", 13.5f, Soft); At(c[1], c[1].W * 0.4f, foot + 19, c[1].W * 0.6f, f.Shape, 14, Txt, true, 1); }
        After(c[2], f, accent);
    }
    private static string When(string day, (int Year, int Month, int Day) d) => d.Year <= 0 ? "" : $"{day} {d.Day} {MonthNames[d.Month]}";
    private static CompRow Us(ContinueFacts f) => f.Table.FirstOrDefault(q => q.Ours);

    // The two teams' figures of the season, ours against theirs: the longer bar has more of it
    private static void Compare(Bx t, ContinueFacts f, uint accent)
    {
        var us = Us(f); var them = f.Next == null ? null : RowOf(f, f.Next.Opp); float w = t.W;
        if (us == null || them == null || us.Played is "" or "0") { Know(t, f, accent); return; }     // another league's team, or nothing played yet
        Title(t, "Comparison", "League, this season");
        const float value = 52, label = 128; float bar = (w - label - 2 * value) / 2 - 8, y = 34;
        // as they stand above: the home team at the left
        bool turned = f.Next.At == "A"; var (L, Rt) = turned ? (them, us) : (us, them); uint li = turned ? 0x64789A : accent, ri = turned ? accent : 0x64789A;
        Club(t, 0, y + 10, w / 2 - 20, turned ? f.Next.Opp : f.Club, 13.5f, false, -1, turned ? Txt : Clear(accent), true); Club(t, w / 2 + 20, y + 10, w / 2 - 20, turned ? f.Club : f.Next.Opp, 13.5f, false, 1, turned ? Clear(accent) : Txt, true);
        y += 30; float row = Math.Min(36, (t.H - y) / 7);
        foreach (var (what, a, b) in new[] { ("Points", L.Points, Rt.Points), ("Won", L.Won, Rt.Won), ("Drawn", L.Drawn, Rt.Drawn), ("Lost", L.Lost, Rt.Lost), ("Goals scored", L.For, Rt.For), ("Goals conceded", L.Against, Rt.Against), ("Goal difference", Plus(L.Diff), Plus(Rt.Diff)) })
        {
            if (a == "" || b == "") continue;
            float mid = y + row / 2; double A = Math.Max(0, Num(a)), B = Math.Max(0, Num(b)), most = Math.Max(1, Math.Max(A, B));
            T(t, 0, mid - 10, value, a, 14.5f, White, true); T(t, w - value, mid - 10, value, b, 14.5f, White, true, 1);
            T(t, (w - label) / 2, mid - 9, label, what, 13, Soft, false, 0);
            float aw = Math.Max(3, Whole((float)(bar * A / most))), bw = Math.Max(3, Whole((float)(bar * B / most)));
            t.Add(new Bx { X = value + bar - aw, Y = mid - 4, W = aw, H = 9, Fill = li, Round = 2 });
            t.Add(new Bx { X = w - value - bar, Y = mid - 4, W = bw, H = 9, Fill = ri, Round = 2 });
            y += row;
        }
    }
    private static double Num(string s) => double.TryParse((s ?? "").Replace("+", "").Replace('\u2212', '-'), System.Globalization.NumberStyles.AllowLeadingSign, Inv, out double v) ? v : 0;

    // Your matches after the next one, then what has come in, then the news
    private static void After(Bx t, ContinueFacts f, uint accent)
    {
        float w = t.W, y = 34;
        Title(t, "Following matches");
        y = Later(t, f, y, 3);
        if (t.H - y < 70) return;
        Hair(t, 0, y + 4, w, 0.12f);
        Latest(t, f, w, y + 14 + 32, accent); y += 88;
        int n = Math.Min(f.News.Count, (int)((t.H - y) / 68));
        for (int i = 0; i < n; i++, y += 68) { Hair(t, 0, y, w, 0.12f); Story(t, f.News[i], 0, y, w, 68, 52); }
    }
    private static float Later(Bx t, ContinueFacts f, float y, int most)
    {
        float w = t.W;
        var later = f.From(60).SelectMany(d => d.Games.Where(g => g.Ours && g.Result == "" && !ReferenceEquals(g, f.Next)).Select(g => (d.Date, G: g))).Take(most).ToList();
        if (later.Count == 0) { T(t, 0, y + 4, w, "No other match in the days ahead", 14, Mute); return y + 34; }
        foreach (var (d, g) in later)
        {
            t.Add(new Bx { Y = y + 5, W = 30, H = 30, Badge = g.Opp });
            Club(t, 42, y + 12, w - 42 - 116, g.Opp, 14.5f, false, -1, White, true);
            Words(t, 42, y + 31, w - 42 - 116, g.Comp.Name, 12.5f, Soft);
            T(t, w - 110, y + 2, 110, $"{DayName(d).Substring(0, 3)} {d.Day} {MonthNames[d.Month].Substring(0, 3)}", 13.5f, Txt, false, 1);
            Words(t, w - 110, y + 31, 110, string.Join(", ", new[] { g.Where, g.Time }.Where(s => s != "")), 12.5f, Soft, false, 1);
            y += 48;
        }
        return y;
    }

    // ---- Week: seven days, everything in them ---------------------------------------------------------------------------------------------------------

    private static void Seven(Bx page, ContinueFacts f, float w, float y, float h, uint accent)
    {
        float foot = 92, dh = h - y - foot - 2, dw = (w - 2) / 7;
        var days = f.From(7);
        for (int i = 0; i < 7; i++)
        {
            float x = Whole(1 + i * dw);
            var t = page.Add(new Bx { Key = "day" + i, X = x, Y = y, W = Whole(1 + (i + 1) * dw) - x, H = dh });
            if (i > 0) t.Add(new Bx { W = 1, H = dh, Fill = Sheet.Line, FillA = 0.1f });
            if (i >= days.Count) continue;
            var d = days[i]; bool today = f.Today.Year > 0 && Number(d.Date) == Number(f.Today);
            if (today) t.Fill = Olr.Lifted;
            const float pad = 14; float cw = t.W - 2 * pad, at = 14;
            t.Add(new Bx { X = pad, Y = at, W = 46, H = 40, Text = d.Date.Day.ToString(Inv), Size = 30, Ink = White, Bold = true, Narrow = true });
            T(t, pad + 48, at + 3, cw - 48, DayName(d.Date), 14.5f, Txt, true);
            T(t, pad + 48, at + 22, cw - 48, today ? "Today" : MonthNames[d.Date.Month], 12.5f, today ? Clear(accent) : Soft, today);
            at += 56;
            foreach (var g in d.Games.Where(g => g.Ours).Take(1))
            {
                var b = t.Add(new Bx { X = pad - 4, Y = at, W = cw + 8, H = 168, Fill = today ? Olr.Action : Olr.Lifted, Round = 6 });
                b.Add(new Bx { W = 4, H = 168, Fill = g.Colour is { } c ? ClubInk.Lift(c, 1.6) : Olr.ActionEdge, Round = 2 });
                float bw = b.W;
                b.Add(new Bx { X = (bw - 66) / 2, Y = 14, W = 66, H = 66, Badge = g.Opp });
                Club(b, 12, 98, bw - 20, g.Opp, 16, false, 0, White, true);
                Words(b, 12, 123, bw - 20, g.Result != "" ? $"{g.Where}, {g.Result}" : string.Join(", ", new[] { g.Where, g.Time }.Where(s => s != "")), 14, Txt, false, 0);
                Words(b, 12, 146, bw - 20, g.Comp.Name, 13, Soft, false, 0);
                at += 176;
            }
            var lines = d.Sessions.Where(s => s != "" && (s != "Match" && TrainingRule.KindOf(d.Type(s)) != TrainingRule.Kind.Rest || !d.Games.Any(g => g.Ours))).Select(s => (S: s, G: (ContinueGame)null))
                .Concat(d.Games.Where(g => !g.Ours).Select(g => (S: g.Team + (g.Result != "" ? " " + g.Result : g.Where != "" ? ", " + g.Where.ToLowerInvariant() : ""), G: g)))
                .Concat(d.Other.Select(s => (S: s, G: (ContinueGame)null))).ToList();
            foreach (var (s, g) in lines.Take((int)((dh - 6 - at) / 42)))
            {
                if (g == null && d.Type(s) >= 0) { Session(t, s, d.Type(s), pad - 4, at, cw + 8, 36, today ? Olr.Lifted : Sheet_); at += 42; continue; }
                var b = t.Add(new Bx { X = pad - 4, Y = at, W = cw + 8, H = 36, Fill = today ? Olr.Picked : Olr.Bar, Round = 4 });
                if (g != null) b.Add(new Bx { X = 10, Y = 9, W = 18, H = 18, Badge = g.Opp });
                Words(b, g != null ? 36 : 12, 18, cw + 8 - (g != null ? 42 : 20), s, 13.5f, Txt);
                at += 42;
            }
            if (lines.Count == 0 && !d.Open && !d.Games.Any(g => g.Ours)) T(t, pad, at + 4, cw, "No events", 13.5f, Mute);
        }
        page.Add(new Bx { Key = "rule", X = 1, Y = y + dh, W = w - 2, H = 1, Fill = Sheet.Line, FillA = 0.12f });
        Low(page, f, w, y + dh + 1, foot, accent);
    }

    // ---- News: the papers, and what comes in -----------------------------------------------------------------------------------------------------------

    private static void Papers(Bx page, ContinueFacts f, float w, float y, float h, uint accent)
    {
        var c = Columns(page, w, y, h, new[] { "lead", "stories", "in" }, new[] { 0.44f, 0.28f, 0.28f });
        var t = c[0]; float tw = t.W;
        if (f.News.Count == 0) { Title(t, "News"); T(t, 0, 40, tw, "No news yet", 14, Mute); }
        else
        {
            var s = f.News[0]; const float z = 32, ph = 330;
            int lines = Math.Min(2, ReportPlan.Lines(s.Title, z, tw / 0.92f, true)); float th = ReportPlan.High(lines, z), y0 = ph + 14;
            Picture(t, s, 0, 0, tw, ph);
            t.Add(new Bx { Y = y0, W = tw, H = th, Text = ReportPlan.Within(s.Title, z, tw / 0.92f, 2, true), Size = z, Ink = White, Bold = true, Narrow = true, Wrap = true });
            T(t, 0, y0 + th + 4, tw, s.Age, 14, Soft);
            y0 += th + 40; Hair(t, 0, y0, tw, 0.12f);
            Notes(t, f, y0 + 16);
        }
        t = c[1]; Title(t, "More news");
        int n = Math.Min(5, f.News.Count - 1); float row = Math.Min(122, (t.H - 34) / Math.Max(1, n));
        if (n <= 0) T(t, 0, 40, t.W, "No other events today", 14, Mute);
        for (int i = 0; i < n; i++) { if (i > 0) Hair(t, 0, 34 + i * row, t.W, 0.12f); Story(t, f.News[i + 1], 0, 34 + i * row, t.W, row, 84); }
        Beside(c[2], f, accent);
    }

    // The next match, those after it, and what comes in
    private static void Beside(Bx t, ContinueFacts f, uint accent)
    {
        Title(t, "Next match", Said(f).Replace("Next match ", "")); Meet(t, f, 36, t.W);
        Hair(t, 0, 110, t.W, 0.12f);
        float y = Later(t, f, 118, 3) + 6;
        Hair(t, 0, y, t.W, 0.12f);
        Arrived(t.Add(new Bx { Y = y + 14, W = t.W, H = t.H - y - 14 }), f, accent);
    }

    // The messages and the day's results, no news
    private static void Arrived(Bx t, ContinueFacts f, uint accent)
    {
        float w = t.W, y = 34; int all = Math.Max(f.NotesN, f.Notes.Count);
        Title(t, "New messages", all == 0 ? "No new messages" : Many(all, "new message", "new messages"));
        foreach (var n in f.Notes.Take(2)) { Note(t, n, 0, y, w, 62, accent); y += 70; }
        if (f.Scores.Count == 0) { if (all == 0) T(t, 0, y + 4, w, "Messages and results appear here", 13.5f, Mute); return; }
        T(t, 0, y + 4, w, "Today's results", 13, Mute); y += 30;
        foreach (var g in f.Scores.Take((int)((t.H - y) / 30))) { Result(t, g, 0, y, w); y += 30; }
    }

    private static void Result(Bx t, CompGame g, float x, float y, float w)
    {
        const float mid = 62; float side = (w - mid) / 2;
        Club(t, x, y + 12, side - 30, g.Home, 13.5f, false, 1);
        t.Add(new Bx { X = x + side - 24, Y = y + 3, W = 18, H = 18, Badge = g.Home });
        T(t, x + side, y + 3, mid, g.Score, 13.5f, White, true, 0);
        t.Add(new Bx { X = x + side + mid + 6, Y = y + 3, W = 18, H = 18, Badge = g.Away });
        Club(t, x + side + mid + 30, y + 12, side - 30, g.Away, 13.5f, false);
    }

    // ---- League: the table and what is behind it -------------------------------------------------------------------------------------------------------

    private static void Standings(Bx page, ContinueFacts f, float w, float y, float h, uint accent)
    {
        var c = Columns(page, w, y, h, new[] { "table", "know", "in" }, new[] { 0.40f, 0.30f, 0.30f });
        Table(c[0], f, accent, 34, true);
        Know(c[1], f, accent, true);
        Beside(c[2], f, accent);
    }
}
