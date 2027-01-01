using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// 0.9.0: an Insight plan laid out at a size, as plain shapes, texts and hover areas. InsightPlot turns them into UI Toolkit
// drawing and labels; tools/insight-preview turns the same list into SVG, so what is reviewed offline is what the game
// draws. No Unity or FM types here (tests: plugin/Outlier.Tests/InsightTests.cs).
internal static class InsightScene
{
    internal enum Op { Rect, Circle, Ring, Line, Dots, Area }

    internal struct Shape
    {
        public Op Op;
        public float X, Y, W, H;    // Rect; Circle/Ring: centre and W = radius; Line/Dots: from X,Y to W,H
        public float Width;         // stroke; Dots: a dot's size
        public uint Rgb;
        public float A;
        public float[] Pts;         // Area (filled) and Line with Pts (a polyline): x0,y0,x1,y1...
    }

    // Align: -1 X is the left edge, 0 the middle, 1 the right edge. Y is the top of a box Size * 1.35 tall. Max: the width it may take.
    internal struct Txt { public float X, Y, Size, Max; public int Align; public uint Rgb; public bool Bold; public string S; public bool Own; public bool Plate; public string Who; public float Face; }   // Plate: the graph's own colour behind it, so no line runs through it. Who: a player's full name, whose hover icon stands in the IconW left of the text's own box; Face: the size of the picture before that (0: none)

    internal const float IconW = FaceSize.Icon;   // 0.9.5: room for the player hover icon beside a name

    internal sealed class Hit
    {
        public float X, Y, W, H, R;     // a box, or (R > 0) a circle at X, Y
        public string Title = "", Note = "";
        public bool Own;
        public List<(string L, string V)> Rows = new();
        public int Shape = -1;          // the shape lit while the mouse is over
    }

    internal sealed class Scene { public bool Opened; public readonly List<Shape> Shapes = new(); public readonly List<Txt> Texts = new(); public readonly List<Hit> Hits = new(); }

    internal const uint CText = Olr.Text, CBack = Olr.Deep, CSoft = Olr.Soft, CMuted = Olr.Mute, CBar = Olr.ActionEdge, CTrack = Olr.Lifted,
        CWhite = Olr.White, CRange = Olr.Mute;   // CRange: the funnel's normal range, not a judgement

    // judgements: the scale's bands (0.10.0)
    internal static uint CGood => Scale.Good;
    internal static uint CLow => Scale.Low;
    internal static uint Band(float t) => Scale.Band(t);

    // Width of a text, a little over FM's font (ABC Social) so nothing is cut.
    internal static float WidthOf(string s, float size, bool bold = false) => (s ?? "").Length * size * (bold ? 0.66f : 0.57f) + 2f;   // 0.9.2: measured on 0.9.0's shots (0.65 and 0.56)
    internal const float LineH = 1.35f;

    // named: the panel round the graph already carries its name; the top line then says whose figure stands at its right.
    internal static Scene Build(Insight.Plan p, float w, float h, bool named = false, bool opened = false)      // opened: the graph opened large, so with the 25% and 75% lines beside the median
    {
        if (p == null || w < 120 || h < 70) return null;
        var s = new Scene { Opened = opened };
        bool big = w >= 420 && h >= 220;
        float fs = big ? 13f : 11f, pad = big ? 4f : 2f;   // 0.9.5: no ground of its own, so it lines up with the heading and the verdict
        // opened, with a named row a club: the rows say it all, no top line
        if (named && big && (p.Kind is Insight.Kind.Mirror or Insight.Kind.Columns))
        {
            var all = new Box(pad, 10, w - 2 * pad, h - 10 - fs * LineH - 12);
            if (Rows(p, all))
            {
                if (p.Kind == Insight.Kind.Mirror) MirrorRows(s, p, all, h, fs); else ColumnRows(s, p, all, h, fs);
                return s;
            }
        }
        // top line: what is drawn, and ours
        float vw = p.Value == "" ? 0 : WidthOf(p.Value, fs + 1, true) + 8;
        string own = p.Bars.FirstOrDefault(b => b.Own)?.Name ?? (p.Dots.Count(d => d.Own) == 1 ? p.Dots.First(d => d.Own).Name : null);
        string head = !named || p.Heading != p.Head ? p.Head : p.Value == "" ? "" : p.Dots.Count(d => d.Own) > 1 ? "Our players" : p.Dots.Count > 0 ? "Ours" : own ?? "Ours";
        Put(s, pad, big ? 10 : 4, head, fs, named && head == own ? p.Ink : CSoft, -1, named && head == own, w - 2 * pad - vw);
        if (p.Value != "") Put(s, w - pad, (big ? 10 : 4) - 0.5f, p.Value, fs + 1, float.IsNaN(p.Score) || p.Kind == Insight.Kind.Funnel && p.Dots.Count(d => d.Own) > 1 ? CText : Band(p.Score), 1, true);
        float top = (big ? 10 : 4) + fs * LineH + (big ? 10 : 4), foot = fs * LineH + (big ? 8 : 3);
        var a = new Box(pad, top, w - 2 * pad, h - top - foot);
        switch (p.Kind)
        {
            case Insight.Kind.Mirror: if (big && Rows(p, a)) MirrorRows(s, p, a, h, fs); else Mirror(s, p, a, h, fs, big); break;
            case Insight.Kind.Columns: if (big && Rows(p, a)) ColumnRows(s, p, a, h, fs); else Columns(s, p, a, h, fs, big); break;
            case Insight.Kind.Funnel: Funnel(s, p, a, h, fs, big); break;
            case Insight.Kind.Map: Map(s, p, a, h, fs, big); break;
            case Insight.Kind.Pairs: Pairs(s, p, a, h, fs, big); break;
            case Insight.Kind.Strips: Strips(s, p, a, h, fs, big); break;
        }
        return s;
    }

    // The hit under a point: the nearest dot within reach (ours first when level), else the box it is in. -1: none.
    internal static int At(Scene s, float x, float y)
    {
        int best = -1; float bd = float.MaxValue;
        for (int i = 0; i < s.Hits.Count; i++)
        {
            var t = s.Hits[i];
            if (t.R > 0)
            {
                float dx = t.X - x, dy = t.Y - y, d = MathF.Sqrt(dx * dx + dy * dy) - (t.Own ? 0.5f : 0f);
                if (d < t.R && d < bd) { bd = d; best = i; }
            }
            else if (x >= t.X && x < t.X + t.W && y >= t.Y && y < t.Y + t.H) return i;
        }
        return best;
    }

    private readonly struct Box
    {
        public readonly float X, Y, W, H;
        public Box(float x, float y, float w, float h) { X = x; Y = y; W = w; H = h; }
        public float R => X + W;
        public float B => Y + H;
    }

    // ---- columns ---------------------------------------------------------------------------------------------------

    private static Hit MirrorHit(Scene s, Insight.Plan p, Insight.Bar b, float x, float y, float w, float h, int shape) => new()
    {
        X = x, Y = y, W = w, H = h, Own = b.Own, Title = b.Name ?? (b.Own ? "Us" : "Club"), Shape = shape,
        Rows = { (p.UpName, Insight.Fmt(b.Up, Insight.Dp(b.Up))), (p.DownName, Insight.Fmt(b.Down, Insight.Dp(b.Down))), ("Difference", Insight.Signed(b.V, 2)), ("Median difference", Insight.Signed((float)p.All.Mid, 2)), ("Mean difference", Insight.Signed((float)p.All.Mean, 2)), ("League rank", $"{Insight.Ord(b.Rank)} of {p.Bars.Count}") },
    };

    private static bool Sign(Insight.Plan p) => p.Base == 0f && p.Bars.Min(b => b.V) < 0;
    private static string Fig(Insight.Plan p, float v) => (Sign(p) ? Insight.Signed(v, p.Dp) : Insight.Fmt(v, p.Dp)) + (p.Base > 0 ? "%" : "");

    // The colour of a figure by its place among all of them: the first has the best, the last the worst
    internal static uint Rated(IReadOnlyList<float> all, float v, bool less) => Band(all.Count <= 1 ? 1f : 1f - all.Count(q => less ? q < v : q > v) / (all.Count - 1f));

    // What a figure is compared with, under the mouse: the median and the mean, and the quarters where they are drawn
    private static List<(string L, string V)> Middles(Scene s, Func<Func<Guards.Mids, double>, string> say)
    {
        var l = new List<(string, string)> { ("Median", say(m => m.Mid)), ("Mean", say(m => m.Mean)) };
        if (s.Opened) { l.Add(("25%", say(m => m.Low))); l.Add(("75%", say(m => m.High))); }
        return l;
    }

    private static Hit ColumnHit(Scene s, Insight.Plan p, Insight.Bar b, float x, float y, float w, float h, int shape) => new()
    {
        X = x, Y = y, W = w, H = h, Own = b.Own, Title = b.Name ?? (b.Own ? "Us" : "Club"), Shape = shape,
        Rows = Middles(s, q => Fig(p, (float)q(p.All))).Prepend((p.Head, Fig(p, b.V))).Append(("League rank", $"{Insight.Ord(b.Rank)} of {p.Bars.Count}")).ToList(),
        Note = p.LowerBetter ? "Lower is better." : "",
    };

    // Opened: a row a club with its name and figure, where every row has the height for them.
    private const float RowMin = 19f;
    private static bool Rows(Insight.Plan p, Box a) => a.H / p.Bars.Count >= RowMin;

    private static float RowNames(Scene s, Insight.Plan p, Box a, float rh, float f)
    {
        float nw = Math.Min(a.W * 0.32f, p.Bars.Max(b => WidthOf(b.Name ?? "Club", f, b.Own)));
        for (int i = 0; i < p.Bars.Count; i++)
        {
            var b = p.Bars[i];
            float cy = a.Y + rh * (i + 0.5f);
            if (b.Own) Rect(s, a.X - 4, cy - rh / 2 + 0.5f, a.W + 8, rh - 1, p.Mark, 0.12f);
            Put(s, a.X, cy - f * LineH / 2, b.Name ?? (b.Own ? "Us" : "Club"), f, b.Own ? p.Ink : CSoft, -1, b.Own, nw);
        }
        return nw + 10;
    }

    private static void MirrorRows(Scene s, Insight.Plan p, Box a, float h, float fs)
    {
        float rh = a.H / p.Bars.Count, f = Math.Min(fs, rh * 0.62f), nw = RowNames(s, p, a, rh, f), vw = WidthOf("+00.00", f, true) + 6, side = WidthOf("00.00", f) + 4;
        float up = Math.Max(1e-6f, p.Bars.Max(b => b.Up)), dn = Math.Max(1e-6f, p.Bars.Max(b => b.Down)), x0 = a.X + nw + side, x1 = a.R - vw - side, k = (x1 - x0) / (up + dn), zero = x0 + dn * k, bh = Math.Min(rh * 0.62f, 16f);
        for (int i = 0; i < p.Bars.Count; i++)
        {
            var b = p.Bars[i];
            float cy = a.Y + rh * (i + 0.5f), al = b.Own ? 1f : 0.5f;
            s.Hits.Add(MirrorHit(s, p, b, a.X - 4, cy - rh / 2, a.W + 8, rh, s.Shapes.Count));
            Rect(s, zero - b.Down * k, cy - bh / 2, Math.Max(0.5f, b.Down * k - 0.5f), bh, CLow, al);
            Rect(s, zero + 0.5f, cy - bh / 2, Math.Max(0.5f, b.Up * k - 0.5f), bh, CGood, al);
            Put(s, zero - b.Down * k - 4, cy - f * LineH / 2, Whole(p) ? Insight.Fmt(b.Down, 0) : Insight.Fmt(b.Down, 2), f, CMuted, 1);
            Put(s, zero + b.Up * k + 4, cy - f * LineH / 2, Whole(p) ? Insight.Fmt(b.Up, 0) : Insight.Fmt(b.Up, 2), f, CMuted, -1);
            Put(s, a.R, cy - f * LineH / 2, Insight.Signed(b.V, Whole(p) ? 0 : 2), f, b.Own ? CText : CSoft, 1, true);
        }
        Line(s, zero, a.Y, zero, a.B, CWhite, 0.35f, 1);
        float y = h - fs * LineH - 6, x = Key(s, a.X, y, fs - 0.5f, CLow, p.DownName);
        Key(s, x, y, fs - 0.5f, CGood, p.UpName);
        Put(s, a.R, y, "Difference", fs - 0.5f, CMuted, 1);
    }

    private static bool Whole(Insight.Plan p) => p.Bars.All(b => b.Up == MathF.Round(b.Up) && b.Down == MathF.Round(b.Down));

    private static void ColumnRows(Scene s, Insight.Plan p, Box a, float h, float fs)
    {
        if (s.Opened) a = new Box(a.X, a.Y + TagH, a.W, a.H - TagH);
        float rh = a.H / p.Bars.Count, f = Math.Min(fs, rh * 0.62f), nw = RowNames(s, p, a, rh, f), vw = WidthOf(Sign(p) ? "+00.00" : "100.0%", f, true) + 6;
        float hi = Math.Max(p.Base, p.Bars.Max(b => b.V)), lo = Math.Min(p.Base, p.Bars.Min(b => b.V));
        if (hi - lo < 1e-6f) hi = lo + 1;
        float x0 = a.X + nw, x1 = a.R - vw - 4, k = (x1 - x0) / (hi - lo), zero = x0 + (p.Base - lo) * k, bh = Math.Min(rh * 0.62f, 16f);
        for (int i = 0; i < p.Bars.Count; i++)
        {
            var b = p.Bars[i];
            float cy = a.Y + rh * (i + 0.5f), d = b.V - p.Base, len = Math.Max(2f, Math.Abs(d) * k);
            s.Hits.Add(ColumnHit(s, p, b, a.X - 4, cy - rh / 2, a.W + 8, rh, s.Shapes.Count));
            Rect(s, d >= 0 ? zero : zero - len, cy - bh / 2, len, bh, b.Own ? p.Mark : CBar, 1f);
            Put(s, a.R, cy - f * LineH / 2, Fig(p, b.V), f, b.Own ? CText : CSoft, 1, true);
        }
        if (lo < p.Base) Line(s, zero, a.Y, zero, a.B, CWhite, 0.35f, 1);
        Upright(s, p.All, v => zero + ((float)v - p.Base) * k, a.Y, a.B, a, fs);
        Foot(s, p, a, h - fs * LineH - 6, fs - 0.5f, a.W);
    }

    private static void Mirror(Scene s, Insight.Plan p, Box a, float h, float fs, bool big)
    {
        int n = p.Bars.Count;
        float up = Math.Max(1e-6f, p.Bars.Max(b => b.Up)), dn = Math.Max(1e-6f, p.Bars.Max(b => b.Down));
        float zero = a.Y + a.H * up / (up + dn), k = (a.H - 2f) / (up + dn);
        float slot = a.W / n, bw = Math.Min(slot * 0.66f, big ? 26f : 15f);
        for (int i = 0; i < n; i++)
        {
            var b = p.Bars[i];
            float cx = a.X + slot * (i + 0.5f), al = b.Own ? 1f : 0.36f;
            if (b.Own) Rect(s, cx - slot / 2, a.Y - 1, slot, a.H + 2, p.Mark, 0.26f);
            float hu = b.Up * k, hd = b.Down * k;
            s.Hits.Add(MirrorHit(s, p, b, cx - slot / 2, a.Y, slot, a.H, s.Shapes.Count));
            Rect(s, cx - bw / 2, zero - hu, bw, Math.Max(0.5f, hu - 0.5f), CGood, al);
            Rect(s, cx - bw / 2, zero + 0.5f, bw, Math.Max(0.5f, hd - 0.5f), CLow, al);
        }
        Line(s, a.X, zero, a.R, zero, CWhite, 0.35f, 1);
        float y = h - fs * LineH - (big ? 6 : 2), x = a.X;
        x = Key(s, x, y, fs - 0.5f, CGood, p.UpName);
        x = Key(s, x, y, fs - 0.5f, CLow, p.DownName);
        string order = "Sorted by difference";
        if (x + WidthOf(order, fs - 0.5f) < a.R) Put(s, a.R, y, order, fs - 0.5f, CMuted, 1);
    }

    private static void Columns(Scene s, Insight.Plan p, Box a, float h, float fs, bool big)
    {
        var full = a;
        if (s.Opened) a = new Box(a.X, a.Y, a.W - TagW, a.H);
        int n = p.Bars.Count;
        float hi = Math.Max(p.Base, p.Bars.Max(b => b.V)), lo = Math.Min(p.Base, p.Bars.Min(b => b.V));
        if (hi - lo < 1e-6f) hi = lo + 1;
        float k = (a.H - 2f) / (hi - lo), zero = a.Y + 1 + (hi - p.Base) * k;
        float slot = a.W / n, bw = Math.Min(slot * 0.66f, big ? 26f : 15f);
        for (int i = 0; i < n; i++)
        {
            var b = p.Bars[i];
            float cx = a.X + slot * (i + 0.5f), d = b.V - p.Base, len = Math.Max(b.Own ? 3f : 1f, Math.Abs(d) * k);
            // ours is found at once even where its column is next to nothing (the best defence of set pieces)
            if (b.Own) Rect(s, cx - slot / 2, a.Y - 1, slot, a.H + 2, p.Mark, 0.14f);
            s.Hits.Add(ColumnHit(s, p, b, cx - slot / 2, a.Y, slot, a.H, s.Shapes.Count));
            Rect(s, cx - bw / 2, d >= 0 ? zero - len : zero, bw, len, b.Own ? p.Mark : CBar, 1f);
        }
        if (lo < p.Base) Line(s, a.X, zero, a.R, zero, CWhite, 0.35f, 1);
        Level(s, p.All, v => zero - ((float)v - p.Base) * k, a, fs);
        float y = h - fs * LineH - (big ? 6 : 2);
        bool grade = !float.IsNaN(p.Score);
        Put(s, a.X, y, grade ? "Best" : "Most", fs - 0.5f, CMuted, -1);
        Put(s, a.R, y, grade ? "Worst" : "Least", fs - 0.5f, CMuted, 1);
        Foot(s, p, a, y, fs - 0.5f, a.W - 2 * WidthOf("Worst", fs) - 12);
    }

    // ---- dots ------------------------------------------------------------------------------------------------------

    private static void Funnel(Scene s, Insight.Plan p, Box a, float h, float fs, bool big)
    {
        var full = a;
        // the opened graph has room for both scales; a graph large in its page writes larger, and 34 cut "100%" (0.21's first test version)
        float side = Math.Max(34f, WidthOf("100%", fs - 1) + 10f);
        if (big) a = new Box(a.X + side, a.Y, a.W - side - (s.Opened ? TagW : 0f), a.H - fs * LineH - 2);
        else if (s.Opened) a = new Box(a.X, a.Y, a.W - TagW, a.H);
        float xhi = p.Dots.Max(d => d.X) * 1.05f, xlo = p.Limits ? 0.6f * p.Dots.Min(d => d.X) : Math.Max(0f, p.Dots.Min(d => d.X) - 0.08f * (p.Dots.Max(d => d.X) - p.Dots.Min(d => d.X)));
        if (xhi - xlo < 1e-6f) xhi = xlo + 1;
        float mid = (float)p.All.Mid, ylo = p.Dots.Min(d => d.Y), yhi = p.Dots.Max(d => d.Y);
        if (p.Limits)
        {
            // room for the limits at the quarter mark, so the funnel's mouth shows without flattening the dots
            var (ql, qh) = Insight.LimitsAt(mid, Math.Max(xlo, xhi * 0.2f));
            ylo = Math.Min(ylo, ql); yhi = Math.Max(yhi, qh);
        }
        ylo = Math.Min(ylo, mid - 1); yhi = Math.Max(yhi, mid + 1);
        float gap = (yhi - ylo) * 0.06f; ylo = Math.Max(0, ylo - gap); yhi = Math.Min(100, yhi + gap);
        float inset = big ? 9f : 8.5f;
        float X(float v) => a.X + inset + (a.W - 2 * inset) * (v - xlo) / (xhi - xlo);
        float Y(float v) => a.B - inset * 0.8f - (a.H - 1.6f * inset) * (Math.Clamp(v, ylo, yhi) - ylo) / (yhi - ylo);
        if (big)
        {
            foreach (float v in Steps(ylo, yhi)) { Line(s, a.X, Y(v), a.R, Y(v), CWhite, 0.06f, 1); Put(s, a.X - 6, Y(v) - (fs - 1) * LineH / 2, Insight.Fmt(v, 0) + "%", fs - 1, CMuted, 1); }
            foreach (float v in Steps(xlo, xhi)) { Line(s, X(v), a.Y, X(v), a.B, CWhite, 0.06f, 1); Put(s, X(v), a.B + 1, Insight.Fmt(v, 0), fs - 1, CMuted, 0); }
        }
        if (p.Limits)
        {
            const int N = 40;
            List<float> hiP = new(), loP = new(), area = new(), under = new();
            for (int i = 0; i <= N; i++)
            {
                float t = (float)i / N, v = Math.Max(1f, xlo + (xhi - xlo) * t * t);   // closer steps at the mouth, where the curve is steep
                var (l, u) = Insight.LimitsAt(mid, v);
                area.Add(X(v)); area.Add(Y(u)); under.Add(X(v)); under.Add(Y(l));
                if (u <= yhi) { hiP.Add(X(v)); hiP.Add(Y(u)); }     // no line along the graph's own edge
                if (l >= ylo) { loP.Add(X(v)); loP.Add(Y(l)); }
            }
            for (int i = under.Count - 2; i >= 0; i -= 2) { area.Add(under[i]); area.Add(under[i + 1]); }
            s.Shapes.Add(new Shape { Op = Op.Area, Pts = area.ToArray(), Rgb = CRange, A = 0.09f });
            if (hiP.Count > 3) s.Shapes.Add(new Shape { Op = Op.Line, Pts = hiP.ToArray(), Rgb = CRange, A = 0.5f, Width = 1 });
            if (loP.Count > 3) s.Shapes.Add(new Shape { Op = Op.Line, Pts = loP.ToArray(), Rgb = CRange, A = 0.5f, Width = 1 });
        }
        Level(s, p.All, v => Y((float)v), a, fs);
        Dots(s, p, d => X(d.X), d => Y(d.Y), a, fs, big, d =>
        {
            if (d.Own) return p.Mark;
            if (!Insight.Ok(d.Z) || Math.Abs(d.Z) < Insight.Z95) return CMuted;
            return d.Z > 0 != p.LowerBetter ? CGood : CLow;
        }, d =>
        {
            var r = Middles(s, q => Insight.Fmt((float)q(p.All), 1) + "%").Prepend((p.YName, Insight.Fmt(d.Y, 1) + "%")).Append((p.XName, Insight.Fmt(d.X, p.Limits ? 0 : 1))).ToList();
            if (p.Limits) { var (l, u) = Insight.LimitsAt(mid, d.X); r.Add(("Normal range (95%)", $"{Insight.Fmt(l, 0)}\u2013{Insight.Fmt(u, 0)}%")); }
            return (r, !p.Limits ? "" : Math.Abs(d.Z) < Insight.Z95 ? "Within the normal range." : (d.Z > 0 != p.LowerBetter ? "Above" : "Below") + " the median, outside the normal range.");
        });
        float y = h - fs * LineH - (big ? 6 : 2);
        Put(s, full.R, y, p.XName + " \u2192", fs - 0.5f, CMuted, 1);
        float kx = full.X, room = full.R - WidthOf(p.XName + " \u2192", fs - 0.5f) - 8;
        if (p.Limits) { Rect(s, kx, y + fs * 0.3f, 10, fs * 0.7f, CRange, 0.3f); Put(s, kx + 14, y, "Normal range", fs - 0.5f, CMuted, -1); kx += 14 + WidthOf("Normal range", fs - 0.5f) + 8; }
        Keys(s, kx, y, fs - 0.5f, room, "Median " + Insight.Fmt(mid, big ? 1 : 0) + "%", "Median");
    }

    // round figures inside a range, four to seven of them
    private static IEnumerable<float> Steps(float lo, float hi)
    {
        double raw = (hi - lo) / 5.0, mag = Math.Pow(10, Math.Floor(Math.Log10(Math.Max(1e-6, raw)))), m = raw / mag, st = Math.Max(1, (m < 1.5 ? 1 : m < 3.5 ? 2 : m < 7.5 ? 5 : 10) * mag);
        for (double v = Math.Ceiling(lo / st) * st; v <= hi + 1e-6; v += st) yield return (float)v;
    }

    private static void Map(Scene s, Insight.Plan p, Box a, float h, float fs, bool big)
    {
        float x0 = p.Dots.Min(d => d.X), x1 = p.Dots.Max(d => d.X), y0 = p.Dots.Min(d => d.Y), y1 = p.Dots.Max(d => d.Y);
        if (x1 - x0 < 1e-6f) x1 = x0 + 1;
        if (y1 - y0 < 1e-6f) y1 = y0 + 1;
        const float inset = 9f;
        var full = a;
        if (s.Opened) a = new Box(a.X, a.Y + TagH, a.W - TagW, a.H - TagH);
        float cf = fs - 0.5f, cap = p.Corners != null ? cf * LineH : 0f;   // corner names keep a line of their own at top and bottom
        float X(float v) { float t = (v - x0) / (x1 - x0); if (p.FlipX) t = 1 - t; return a.X + inset + (a.W - 2 * inset) * t; }
        float Y(float v) { float t = (v - y0) / (y1 - y0); if (p.FlipY) t = 1 - t; return a.B - cap - inset * 0.8f - (a.H - 2 * cap - 1.6f * inset) * t; }
        float mx = X((float)p.AllX.Mid), my = Y((float)p.AllY.Mid);
        var o = p.Dots.First(d => d.Own);
        bool right = X(o.X) >= mx, top = Y(o.Y) <= my;
        Rect(s, right ? mx : a.X, top ? a.Y : my, right ? a.R - mx : mx - a.X, top ? my - a.Y : a.B - my, p.Mark, 0.08f);
        Upright(s, p.AllX, v => X((float)v), a.Y + cap, a.B - cap, a, fs, cap);      // the corners' names keep clear of them
        Level(s, p.AllY, v => Y((float)v), a, fs);
        if (p.Corners != null)
            for (int i = 0; i < 4; i++)
            {
                bool r = (i & 1) == 1, t = i < 2, mine = r == right && t == top;
                Put(s, r ? a.R - 4 : a.X + 4, t ? a.Y : a.B - cf * LineH, p.Corners[i], cf, mine ? CText : CMuted, r ? 1 : -1, mine);
            }
        Dots(s, p, d => X(d.X), d => Y(d.Y), a, fs, big, d => d.Own ? p.Mark : CMuted, d =>
            (Both(s, p).Prepend((p.XName, Insight.Fmt(d.X, Insight.Dp(d.X)))).Prepend((p.YName, Insight.Fmt(d.Y, Insight.Dp(d.Y)))).ToList(), ""));
        float y = h - fs * LineH - (big ? 6 : 2);
        Put(s, full.X, y, "\u2191 " + p.YName, cf, CMuted, -1);
        Put(s, full.R, y, p.XName + " \u2192", cf, CMuted, 1);
        float k0 = full.X + WidthOf("\u2191 " + p.YName, cf), k1 = full.R - WidthOf(p.XName + " \u2192", cf), kw = KeysW(s, cf, "Median");
        if (k1 - k0 >= kw + 16) Keys(s, (k0 + k1 - kw) / 2, y, cf, k1, "Median", "Median");
    }

    private static void Dots(Scene s, Insight.Plan p, Func<Insight.Dot, float> fx, Func<Insight.Dot, float> fy, Box a, float fs, bool big,
        Func<Insight.Dot, uint> col, Func<Insight.Dot, (List<(string, string)> Rows, string Note)> tip)
    {
        // a whole league (some 300 players, Everyone): smaller and fainter, so that the crowd shows where it is thick and ours stand out of it
        bool crowd = p.Dots.Count > 150;
        float r = crowd ? big ? 3.6f : 2.2f : big ? 5f : p.Dots.Count > 40 ? 2.8f : 3.6f, ro = big ? 6.5f : 5f;
        var spots = p.Dots.Select(d => (X: fx(d), Y: fy(d), D: d)).ToList();
        foreach (var q in spots.OrderBy(q => q.D.Own ? 1 : 0).ThenBy(q => q.D.Own ? 0u : col(q.D)))     // those alike together, drawn in one go (InsightPlot)
        {
            var (rows, note) = tip(q.D);
            s.Hits.Add(new Hit { X = q.X, Y = q.Y, R = 10f, Own = q.D.Own, Title = q.D.Name ?? (q.D.Own ? "Ours" : "Name not loaded"), Rows = rows, Note = note, Shape = s.Shapes.Count });
            uint c = col(q.D);
            s.Shapes.Add(new Shape { Op = Op.Circle, X = q.X, Y = q.Y, W = q.D.Own ? ro : r, Rgb = c, A = q.D.Own || c != CMuted ? 1f : crowd ? 0.55f : 0.7f });
            if (q.D.Own) s.Shapes.Add(new Shape { Op = Op.Ring, X = q.X, Y = q.Y, W = ro + 1.5f, Rgb = CWhite, A = 1f, Width = 1.3f });
        }
        // Our names beside their dots: the spot that covers least. A lone dot of ours, and the one the verdict is about,
        // always get their name (0.9.0 left it out where every spot touched something); the others only where they cover no
        // dot and no text. A plate behind each keeps the average and limit lines from running through it.
        var taken = s.Texts.Select(t => TextBox(t)).ToList();
        int own = spots.Count(q => q.D.Own), order = 0;
        string about = p.Chip.Split(' ')[0];
        foreach (var q in spots.Where(q => q.D.Own && !string.IsNullOrEmpty(q.D.Name)).OrderByDescending(q => own > 1 && Insight.Short(q.D.Name) == about ? 1 : 0).ThenByDescending(q => Insight.Ok(q.D.Z) ? Math.Abs(q.D.Z) : 0f))
        {
            string n = own == 1 ? q.D.Name : Insight.Short(q.D.Name);
            float iw = p.Players ? IconW : 0f, w = WidthOf(n, fs, true) + 4 + iw, ht = fs * LineH, g = ro + 4;
            bool must = order++ == 0;
            float least = must ? float.MaxValue : 1f;
            (float X, float Y, int Side)? at = null; int nth = 0;
            foreach (var (x, y, side) in new[]
            {
                (q.X + g, q.Y - ht / 2, -1), (q.X - g - w, q.Y - ht / 2, 1), (q.X - w / 2, q.Y - g - ht, 0), (q.X - w / 2, q.Y + g, 0),
                (q.X + g - 2, q.Y - ht - 2, -1), (q.X + g - 2, q.Y + 2, -1), (q.X - g + 2 - w, q.Y - ht - 2, 1), (q.X - g + 2 - w, q.Y + 2, 1),
                (a.X, q.Y - g - ht, -1), (a.R - w, q.Y - g - ht, 1), (a.X, q.Y + g, -1), (a.R - w, q.Y + g, 1),
                (a.X, q.Y + g + ht, -1), (a.R - w, q.Y + g + ht, 1),   // along the edge, for a dot in a corner
            })
            {
                if (x < a.X - 0.5f || x + w > a.R + 0.5f || y < a.Y - 0.5f || y + ht > a.B + 0.5f) continue;
                if (x + w < q.X - g - 1 || x > q.X + g + 1) continue;   // an edge spot far from its dot says nothing
                float cost = taken.Count(t => x < t.X + t.W && x + w > t.X && y < t.Y + t.H && y + ht > t.Y) * 30f
                    + spots.Sum(o => o.X > x - r - 1 && o.X < x + w + r + 1 && o.Y > y - r + 1 && o.Y < y + ht + r - 1 ? (o.D.Own ? 20f : crowd ? 0.01f : 4f) : 0f);      // in a crowd every spot has a dot under it: our names go over those
                // 0.9.4: a name nearer another dot of ours than its own reads as that dot's
                float Off(float dx, float dy) { float ex = Math.Max(0f, Math.Max(x - dx, dx - x - w)), ey = Math.Max(0f, Math.Max(y - dy, dy - y - ht)); return MathF.Sqrt(ex * ex + ey * ey); }
                float mineOff = Off(q.X, q.Y);
                if (spots.Any(o => o.D.Own && !ReferenceEquals(o.D, q.D) && Off(o.X, o.Y) < mineOff + 3f)) cost += 25f;
                if (crowd) cost += 0.02f * nth++ + (mineOff > ro + 6f ? 0.3f : 0f);      // right beside its dot first
                if (cost >= least) continue;
                least = cost; at = (x, y, side);
                if (cost == 0f) break;
            }
            if (at is not { } b) continue;
            taken.Add(new Box(b.X, b.Y, w, ht));
            // with an icon the text is always laid out from its left, after the icon
            if (iw > 0f) s.Texts.Add(new Txt { X = b.X + iw, Y = b.Y, S = n, Size = fs, Rgb = p.Ink, Bold = true, Align = -1, Max = w - iw, Own = true, Plate = true, Who = q.D.Name });
            else s.Texts.Add(new Txt { X = b.Side < 0 ? b.X : b.Side > 0 ? b.X + w : b.X + w / 2, Y = b.Y, S = n, Size = fs, Rgb = p.Ink, Bold = true, Align = b.Side, Max = w, Own = true, Plate = true });
        }
    }

    private static Box TextBox(Txt t)
    {
        float w = Math.Min(t.Max, WidthOf(t.S, t.Size, t.Bold));
        return new Box(t.Align < 0 ? t.X : t.Align > 0 ? t.X - w : t.X - w / 2, t.Y, w, t.Size * LineH);
    }

    // ---- our players a row -----------------------------------------------------------------------------------------

    private static void Pairs(Scene s, Insight.Plan p, Box a, float h, float fs, bool big)
    {
        if (s.Opened && !p.SameScale) a = new Box(a.X, a.Y + TagH, a.W, a.H - TagH);
        float rowMin = big ? 24f : 15.5f;
        int rows = Math.Min(p.Pairs.Count, Math.Max(1, (int)(a.H / rowMin)));
        float rh = Math.Min(a.H / rows, big ? 60f : 36f);
        float face = !p.Players ? 0f : rh >= 24f && h > 200f ? FaceSize.Small : FaceSize.Tiny;   // a player's row starts with the player's picture
        float iw = p.Players ? FaceSize.RowRoom(face) : 0f;
        float nameW = iw + Math.Min(a.W * 0.34f, p.Pairs.Take(rows).Max(q => WidthOf(Insight.Short(q.Name), fs)) + 8);
        float valW = p.SameScale ? WidthOf("+0.00", fs, true) + 4 : WidthOf("100 | 100", fs) + 4;
        float x0 = a.X + nameW + 5, x1 = a.R - valW - 6;
        float hi = p.SameScale ? Math.Max(1e-6f, p.Pairs.Max(q => Math.Max(q.A, q.B))) * 1.03f : 100f, lo = p.SameScale ? Math.Min(0f, p.Pairs.Min(q => Math.Min(q.A, q.B))) : 0f;
        float X(float v) => x0 + (x1 - x0) * (v - lo) / (hi - lo);
        if (!p.SameScale)
        {
            // on percentiles the median of both is the 50th
            Upright(s, new Guards.Mids(25, 50, 75, double.NaN), v => X((float)v), a.Y - 2, a.Y + rh * rows + 2, a, fs);
        }
        for (int i = 0; i < rows; i++)
        {
            var q = p.Pairs[i];
            float cy = a.Y + rh * (i + 0.5f), va = p.SameScale ? q.A : q.PctA, vb = p.SameScale ? q.B : q.PctB, r = big ? 6f : 4.2f;
            s.Texts.Add(new Txt { X = a.X + iw, Y = cy - fs * LineH / 2, S = Insight.Short(q.Name), Size = fs, Rgb = CText, Align = -1, Max = nameW - iw, Who = iw > 0f && !string.IsNullOrEmpty(q.Name) ? q.Name : null, Face = face });
            s.Hits.Add(new Hit
            {
                X = a.X, Y = cy - rh / 2, W = a.W, H = rh, Own = true, Title = q.Name ?? "Ours", Shape = s.Shapes.Count,
                Rows = p.SameScale
                    ? new List<(string, string)> { (p.AName + " per 90", Insight.Fmt(q.A, 2)), (p.BName + " per 90", Insight.Fmt(q.B, 2)), ("Difference", Insight.Signed(q.A - q.B, 2)) }.Concat(Both(s, p)).ToList()
                    : new List<(string, string)> { (p.ATip + p.AUnit, $"{Insight.Fmt(q.A, Insight.Dp(q.A))}  \u00b7  {Insight.Ord(q.PctA)} percentile"), (p.BTip + p.BUnit, $"{Insight.Fmt(q.B, Insight.Dp(q.B))}  \u00b7  {Insight.Ord(q.PctB)} percentile") }.Concat(Both(s, p)).ToList(),
            });
            Rect(s, x0, cy - 1.5f, x1 - x0, 3, CTrack, 1f);
            uint ca = p.SameScale ? (q.A >= q.B ? CGood : CLow) : Band(q.PctA / 100f), cb = p.SameScale ? CSoft : Band(q.PctB / 100f);
            Line(s, X(va), cy, X(vb), cy, p.SameScale ? ca : CSoft, 0.55f, 2);
            s.Shapes.Add(new Shape { Op = Op.Circle, X = X(vb), Y = cy, W = r, Rgb = CBack, A = 1f });
            s.Shapes.Add(new Shape { Op = Op.Ring, X = X(vb), Y = cy, W = r - 0.6f, Rgb = cb, A = 1f, Width = 1.6f });
            s.Shapes.Add(new Shape { Op = Op.Circle, X = X(va), Y = cy, W = r, Rgb = ca, A = 1f });
            if (p.SameScale) Put(s, a.R, cy - fs * LineH / 2, Insight.Signed(q.A - q.B, 2), fs, ca, 1, true);
            else { Put(s, a.R, cy - fs * LineH / 2, q.PctA + " | " + q.PctB, fs, CSoft, 1); }
        }
        float y = h - fs * LineH - (big ? 6 : 2), kx = a.X, f = fs - 0.5f;
        s.Shapes.Add(new Shape { Op = Op.Circle, X = kx + 4, Y = y + f * LineH / 2, W = 3.6f, Rgb = CSoft, A = 1f });
        Put(s, kx + 11, y, p.AName, f, CMuted, -1);
        kx += 11 + WidthOf(p.AName, f) + 8;
        s.Shapes.Add(new Shape { Op = Op.Ring, X = kx + 4, Y = y + f * LineH / 2, W = 3.2f, Rgb = CSoft, A = 1f, Width = 1.4f });
        string more = rows < p.Pairs.Count ? $"+{p.Pairs.Count - rows} more" : "";
        Put(s, kx + 11, y, p.BName, f, CMuted, -1, false, a.R - kx - 11 - (more == "" ? 0 : WidthOf(more, f) + 6));
        if (more != "") Put(s, a.R, y, more, f, CMuted, 1);
        float k0 = kx + 11 + WidthOf(p.BName, f) + 10, k1 = a.R - (more == "" ? 0 : WidthOf(more, f) + 6);
        if (!p.SameScale && k0 + KeysW(s, f, "Median") <= k1) Keys(s, k0, y, f, k1, "Median", "Median");
    }

    private static void Strips(Scene s, Insight.Plan p, Box a, float h, float fs, bool big)
    {
        float rh = (h - a.Y - 4) / 2f, inset = 9f;
        var o = p.Dots.First(d => d.Own);
        for (int k = 0; k < 2; k++)
        {
            Func<Insight.Dot, float> v = k == 0 ? d => d.Y : d => d.X;
            bool flip = k == 0 ? p.FlipY : p.FlipX;
            string name = k == 0 ? p.YName : p.XName;
            var all = k == 0 ? p.AllY : p.AllX; float lo = p.Dots.Min(v), hi = p.Dots.Max(v), y0 = a.Y + rh * k;
            if (hi - lo < 1e-6f) hi = lo + 1;
            float X(float q) { float t = (q - lo) / (hi - lo); if (flip) t = 1 - t; return a.X + inset + (a.W - 2 * inset) * t; }
            string said = name + (flip ? " (lower is better)" : "");
            if (flip && WidthOf(said, fs - 0.5f) > a.W - 50) said = name + " \u2193";   // as Key Findings marks it
            Put(s, a.X, y0, said, fs - 0.5f, CMuted, -1, false, a.W - 50);
            Put(s, a.R, y0, Insight.Fmt(v(o), Insight.Dp(v(o))), fs, Rated(p.Dots.Select(v).ToList(), v(o), flip), 1, true);      // as good as it is, like every other graph's figure: in the club's red it read as bad (0.46.1, 27 Dec 2026)
            string med = "Median " + Insight.Fmt((float)all.Mid, Insight.Dp((float)all.Mid));
            float after = a.X + WidthOf(said, fs - 0.5f) + 12;
            if (after + KeysW(s, fs - 0.5f, med) <= a.R - 50) Keys(s, after, y0, fs - 0.5f, a.R - 50, med, med);
            float tags = s.Opened ? TagH : 0f, cy = y0 + fs * LineH + tags + (rh - fs * LineH - tags) / 2f, reach = Math.Max(0, (rh - fs * LineH - tags) / 2f - 5f);
            Line(s, a.X, cy, a.R, cy, CTrack, 1f, 2);
            var others = p.Dots.Where(d => !d.Own).OrderBy(v).ToList();
            var off = Swarm.Offsets(others.Select(d => X(v(d))).ToList(), reach, X(v(o)));
            for (int i = 0; i <= others.Count; i++)
            {
                var d = i < others.Count ? others[i] : o;
                float x = X(v(d)), yy = cy + (d.Own ? 0 : off[i]);
                int rank = 1 + p.Dots.Count(q => flip ? v(q) < v(d) : v(q) > v(d));
                s.Hits.Add(new Hit { X = x, Y = yy, R = 9f, Own = d.Own, Title = d.Name ?? (d.Own ? "Ours" : "Name not loaded"), Shape = s.Shapes.Count, Rows = Middles(s, q => Insight.Fmt((float)q(all), Insight.Dp((float)q(all)))).Prepend((name, Insight.Fmt(v(d), Insight.Dp(v(d))))).Append(("Rank", $"{Insight.Ord(rank)} of {p.Dots.Count}")).ToList() });
                s.Shapes.Add(new Shape { Op = Op.Circle, X = x, Y = yy, W = d.Own ? 5.2f : 3.6f, Rgb = d.Own ? p.Mark : CMuted, A = d.Own ? 1f : 0.75f });
                if (d.Own) s.Shapes.Add(new Shape { Op = Op.Ring, X = x, Y = yy, W = 6.7f, Rgb = CWhite, A = 1f, Width = 1.3f });
            }
            // over the dots: among many it would be lost under them
            float tall = Math.Min(Math.Max(10f, off.Length == 0 ? 0f : off.Max(q => Math.Abs(q)) + 6f), reach + 4f);
            Upright(s, all, q => X((float)q), cy - tall, cy + tall, new Box(a.X, cy - tall, a.W, 2 * tall), fs);
        }
    }

    // ---- shapes ----------------------------------------------------------------------------------------------------

    private static void Rect(Scene s, float x, float y, float w, float h, uint c, float a) => s.Shapes.Add(new Shape { Op = Op.Rect, X = x, Y = y, W = w, H = h, Rgb = c, A = a });
    private static void Line(Scene s, float x0, float y0, float x1, float y1, uint c, float a, float w) => s.Shapes.Add(new Shape { Op = Op.Line, X = x0, Y = y0, W = x1, H = y1, Rgb = c, A = a, Width = w });
    private static void Dotted(Scene s, float x0, float y0, float x1, float y1, bool faint) => s.Shapes.Add(new Shape { Op = Op.Dots, X = x0, Y = y0, W = x1, H = y1, Rgb = CWhite, A = faint ? 0.5f : 0.95f, Width = faint ? 1.8f : 2.2f });

    // The median across a graph as a dotted line, and in an opened graph the 25% and 75% beside it, fainter, each named at its end
    private const float TagH = 18f, TagW = 36f;
    private static void Upright(Scene s, Guards.Mids m, Func<double, float> x, float y0, float y1, Box a, float fs, float tags = 0f)      // tags: how far above the lines their names stand
    {
        if (s.Opened) { Dotted(s, x(m.Low), y0, x(m.Low), y1, true); Dotted(s, x(m.High), y0, x(m.High), y1, true); }
        Dotted(s, x(m.Mid), y0, x(m.Mid), y1, false);
        if (!s.Opened) return;
        float f = fs - 1.5f, half = WidthOf("75%", f) / 2;
        foreach (var (at, t) in Apart(new[] { (x(m.Low), "25%"), (x(m.Mid), "50%"), (x(m.High), "75%") }, 2 * half + 7, a.X + half, a.R - half))
            Put(s, at, y0 - tags - f * LineH - 1, t, f, t == "50%" ? CText : CMuted, 0);
    }
    private static void Level(Scene s, Guards.Mids m, Func<double, float> y, Box a, float fs)
    {
        if (s.Opened) { Dotted(s, a.X, y(m.Low), a.R, y(m.Low), true); Dotted(s, a.X, y(m.High), a.R, y(m.High), true); }
        Dotted(s, a.X, y(m.Mid), a.R, y(m.Mid), false);
        if (!s.Opened) return;
        float f = fs - 1.5f, half = f * LineH / 2;
        foreach (var (at, t) in Apart(new[] { (y(m.Low), "25%"), (y(m.Mid), "50%"), (y(m.High), "75%") }, 2 * half, a.Y + half, a.B - half))
            Put(s, a.R + 6, at - half, t, f, t == "50%" ? CText : CMuted, -1);
    }
    // Labels moved apart just enough not to touch; the median's stays with its line where it can
    private static IEnumerable<(float At, string T)> Apart((float At, string T)[] l, float gap, float lo, float hi)
    {
        Array.Sort(l, (p, q) => p.At != q.At ? p.At.CompareTo(q.At) : string.CompareOrdinal(p.T, q.T));
        l[1].At = Math.Clamp(l[1].At, lo + gap, Math.Max(lo + gap, hi - gap));
        l[0].At = Math.Clamp(l[0].At, lo, Math.Max(lo, l[1].At - gap)); l[2].At = Math.Clamp(l[2].At, l[1].At + gap, Math.Max(l[1].At + gap, hi));
        return l;
    }

    // The key of those lines: a sample and its name
    private const float Sample = 22f; private const string Quarters = "25% and 75%";
    private static float KeysW(Scene s, float f, string median) => Sample + WidthOf(median, f) + (s.Opened ? 10 + Sample + WidthOf(Quarters, f) : 0);
    private static void Keys(Scene s, float x, float y, float f, float end, string median, string brief)
    {
        if (x + KeysW(s, f, median) > end) median = brief;
        if (x + Sample + WidthOf(median, f) > end) return;
        float my = y + f * LineH / 2;
        Dotted(s, x, my, x + Sample - 5, my, false); Put(s, x + Sample, y, median, f, CMuted, -1);
        x += Sample + WidthOf(median, f) + 10;
        if (!s.Opened || x + Sample + WidthOf(Quarters, f) > end) return;
        Dotted(s, x, my, x + Sample - 5, my, true); Put(s, x + Sample, y, Quarters, f, CMuted, -1);
    }
    // under columns, in the middle: the median's figure, and what the columns start from where that isn't nought
    private static void Foot(Scene s, Insight.Plan p, Box a, float y, float f, float room)
    {
        string median = "Median " + Fig(p, (float)p.All.Mid), from = p.Base > 0 ? p.BaseName : "";
        float w = KeysW(s, f, median), fw = from == "" ? 0 : WidthOf(from, f) + 12;
        if (w + fw > room) { from = ""; fw = 0; }
        float x = a.X + (a.W - w - fw) / 2;
        if (from != "") Put(s, x, y, from, f, CMuted, -1);
        Keys(s, x + fw, y, f, a.X + a.W, median, "Median");
    }
    // two measures in one row each: "the first and the second"
    private static List<(string L, string V)> Both(Scene s, Insight.Plan p)
    {
        string F(double v) => Insight.Fmt((float)v, Insight.Dp((float)v));
        return Middles(s, q => $"{F(q(p.AllY))} and {F(q(p.AllX))}");
    }
    private static void Put(Scene s, float x, float y, string t, float size, uint c, int align, bool bold = false, float max = float.PositiveInfinity) =>
        s.Texts.Add(new Txt { X = x, Y = y, S = t ?? "", Size = size, Rgb = c, Align = align, Bold = bold, Max = max });

    private static float Key(Scene s, float x, float y, float f, uint c, string t)
    {
        Rect(s, x, y + f * 0.35f, 8, f * 0.7f, c, 1f);
        Put(s, x + 12, y, t, f, CMuted, -1);
        return x + 12 + WidthOf(t, f) + 8;
    }
}
