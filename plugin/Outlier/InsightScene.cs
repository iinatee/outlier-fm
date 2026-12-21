using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// 0.9.0: an Insight plan laid out at a size, as plain shapes, texts and hover areas. InsightPlot turns them into UI Toolkit
// drawing and labels; tools/insight-preview turns the same list into SVG, so what is reviewed offline is what the game
// draws. No Unity or FM types here (tests: plugin/Outlier.Tests/InsightTests.cs).
internal static class InsightScene
{
    internal enum Op { Rect, Circle, Ring, Line, Dash, Area }

    internal struct Shape
    {
        public Op Op;
        public float X, Y, W, H;    // Rect; Circle/Ring: centre and W = radius; Line/Dash: from X,Y to W,H
        public float Width;         // stroke
        public uint Rgb;
        public float A;
        public float[] Pts;         // Area (filled) and Line with Pts (a polyline): x0,y0,x1,y1...
    }

    // Align: -1 X is the left edge, 0 the middle, 1 the right edge. Y is the top of a box Size * 1.35 tall. Max: the width it may take.
    internal struct Txt { public float X, Y, Size, Max; public int Align; public uint Rgb; public bool Bold; public string S; public bool Own; }

    internal sealed class Hit
    {
        public float X, Y, W, H, R;     // a box, or (R > 0) a circle at X, Y
        public string Title = "", Note = "";
        public bool Own;
        public List<(string L, string V)> Rows = new();
        public int Shape = -1;          // the shape lit while the mouse is over
    }

    internal sealed class Scene { public readonly List<Shape> Shapes = new(); public readonly List<Txt> Texts = new(); public readonly List<Hit> Hits = new(); }

    internal const uint CText = 0xE3E8EE, CSoft = 0xA9B3C0, CMuted = 0x8A95A5, CBar = 0x566579, CTrack = 0x263240, CPop = 0xFF5FAE,
        CBlue = 0x3B9BE8, COrange = 0xE07B39, CGold = 0xFFD60A, CGreen = 0x4ED67E, CSky = 0x3CC4F5, CViolet = 0x8478E0, CWhite = 0xFFFFFF;

    internal static uint Band(float t) => t >= 0.9f ? CGold : t >= 0.65f ? CGreen : t >= 0.35f ? CSky : CViolet;

    // Width of a text, a little over FM's font (ABC Social) so nothing is cut.
    internal static float WidthOf(string s, float size, bool bold = false) => (s ?? "").Length * size * (bold ? 0.6f : 0.55f) + 2f;
    internal const float LineH = 1.35f;

    internal static Scene Build(Insight.Plan p, float w, float h)
    {
        if (p == null || w < 120 || h < 70) return null;
        var s = new Scene();
        bool big = w >= 420 && h >= 220;
        float fs = big ? 13f : 11f, pad = big ? 14f : 8f;
        // top line: what is drawn, and ours
        float vw = p.Value == "" ? 0 : WidthOf(p.Value, fs + 1, true) + 8;
        Put(s, pad, big ? 10 : 4, p.Head, fs, CSoft, -1, false, w - 2 * pad - vw);
        if (p.Value != "") Put(s, w - pad, (big ? 10 : 4) - 0.5f, p.Value, fs + 1, float.IsNaN(p.Score) || p.Kind == Insight.Kind.Funnel && p.Dots.Count(d => d.Own) > 1 ? CText : Band(p.Score), 1, true);
        float top = (big ? 10 : 4) + fs * LineH + (big ? 10 : 4), foot = fs * LineH + (big ? 8 : 3);
        var a = new Box(pad, top, w - 2 * pad, h - top - foot);
        switch (p.Kind)
        {
            case Insight.Kind.Mirror: Mirror(s, p, a, h, fs, big); break;
            case Insight.Kind.Columns: Columns(s, p, a, h, fs, big); break;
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
            if (b.Own) Rect(s, cx - slot / 2, a.Y - 1, slot, a.H + 2, CPop, 0.26f);
            float hu = b.Up * k, hd = b.Down * k;
            s.Hits.Add(new Hit
            {
                X = cx - slot / 2, Y = a.Y, W = slot, H = a.H, Own = b.Own, Title = b.Name ?? (b.Own ? "Us" : "Club"), Shape = s.Shapes.Count,
                Rows = { (p.UpName, Insight.Fmt(b.Up, Insight.Dp(b.Up))), (p.DownName, Insight.Fmt(b.Down, Insight.Dp(b.Down))), ("Difference", Insight.Signed(b.V, 2)), ("League rank", $"{Insight.Ord(b.Rank)} of {n}") },
            });
            Rect(s, cx - bw / 2, zero - hu, bw, Math.Max(0.5f, hu - 0.5f), CBlue, al);
            Rect(s, cx - bw / 2, zero + 0.5f, bw, Math.Max(0.5f, hd - 0.5f), COrange, al);
        }
        Line(s, a.X, zero, a.R, zero, CWhite, 0.35f, 1);
        float y = h - fs * LineH - (big ? 6 : 2), x = a.X;
        x = Key(s, x, y, fs - 0.5f, CBlue, p.UpName);
        x = Key(s, x, y, fs - 0.5f, COrange, p.DownName);
        string order = "Best difference first";
        if (x + WidthOf(order, fs - 0.5f) < a.R) Put(s, a.R, y, order, fs - 0.5f, CMuted, 1);
    }

    private static void Columns(Scene s, Insight.Plan p, Box a, float h, float fs, bool big)
    {
        int n = p.Bars.Count;
        float hi = Math.Max(0, p.Bars.Max(b => b.V)), lo = Math.Min(0, p.Bars.Min(b => b.V));
        if (hi - lo < 1e-6f) hi = lo + 1;
        float k = (a.H - 2f) / (hi - lo), zero = a.Y + 1 + hi * k;
        float slot = a.W / n, bw = Math.Min(slot * 0.66f, big ? 26f : 15f);
        for (int i = 0; i < n; i++)
        {
            var b = p.Bars[i];
            float cx = a.X + slot * (i + 0.5f), len = Math.Max(1f, Math.Abs(b.V) * k);
            s.Hits.Add(new Hit
            {
                X = cx - slot / 2, Y = a.Y, W = slot, H = a.H, Own = b.Own, Title = b.Name ?? (b.Own ? "Us" : "Club"), Shape = s.Shapes.Count,
                Rows = { (p.Head, lo < 0 ? Insight.Signed(b.V, 2) : Insight.Fmt(b.V, Insight.Dp(b.V))), ("League average", lo < 0 ? Insight.Signed(p.Mean, 2) : Insight.Fmt(p.Mean, Insight.Dp(p.Mean))), ("League rank", $"{Insight.Ord(b.Rank)} of {n}") },
                Note = p.LowerBetter ? "Lower is better here." : "",
            });
            Rect(s, cx - bw / 2, b.V >= 0 ? zero - len : zero, bw, len, b.Own ? CPop : CBar, 1f);
        }
        if (lo < 0) Line(s, a.X, zero, a.R, zero, CWhite, 0.35f, 1);
        float my = zero - p.Mean * k;
        Dash(s, a.X, my, a.R, my, CWhite, 0.45f);
        float y = h - fs * LineH - (big ? 6 : 2);
        Put(s, a.X, y, "Best", fs - 0.5f, CMuted, -1);
        Put(s, a.R, y, "Worst", fs - 0.5f, CMuted, 1);
        Put(s, a.X + a.W / 2, y, "- - League average " + (lo < 0 ? Insight.Signed(p.Mean, 2) : Insight.Fmt(p.Mean, Insight.Dp(p.Mean))), fs - 0.5f, CMuted, 0);
    }

    // ---- dots ------------------------------------------------------------------------------------------------------

    private static void Funnel(Scene s, Insight.Plan p, Box a, float h, float fs, bool big)
    {
        float xhi = p.Dots.Max(d => d.X) * 1.05f, xlo = p.Limits ? 0.6f * p.Dots.Min(d => d.X) : Math.Max(0f, p.Dots.Min(d => d.X) - 0.08f * (p.Dots.Max(d => d.X) - p.Dots.Min(d => d.X)));
        if (xhi - xlo < 1e-6f) xhi = xlo + 1;
        float ylo = p.Dots.Min(d => d.Y), yhi = p.Dots.Max(d => d.Y);
        if (p.Limits)
        {
            // room for the limits at the quarter mark, so the funnel's mouth shows without flattening the dots
            var (ql, qh) = Insight.LimitsAt(p.Mean, Math.Max(xlo, xhi * 0.2f));
            ylo = Math.Min(ylo, ql); yhi = Math.Max(yhi, qh);
        }
        ylo = Math.Min(ylo, p.Mean - 1); yhi = Math.Max(yhi, p.Mean + 1);
        float gap = (yhi - ylo) * 0.06f; ylo = Math.Max(0, ylo - gap); yhi = Math.Min(100, yhi + gap);
        float inset = big ? 9f : 8.5f;
        float X(float v) => a.X + inset + (a.W - 2 * inset) * (v - xlo) / (xhi - xlo);
        float Y(float v) => a.B - inset * 0.8f - (a.H - 1.6f * inset) * (Math.Clamp(v, ylo, yhi) - ylo) / (yhi - ylo);
        if (p.Limits)
        {
            const int N = 40;
            List<float> hiP = new(), loP = new(), area = new(), under = new();
            for (int i = 0; i <= N; i++)
            {
                float t = (float)i / N, v = Math.Max(1f, xlo + (xhi - xlo) * t * t);   // closer steps at the mouth, where the curve is steep
                var (l, u) = Insight.LimitsAt(p.Mean, v);
                area.Add(X(v)); area.Add(Y(u)); under.Add(X(v)); under.Add(Y(l));
                if (u <= yhi) { hiP.Add(X(v)); hiP.Add(Y(u)); }     // no line along the graph's own edge
                if (l >= ylo) { loP.Add(X(v)); loP.Add(Y(l)); }
            }
            for (int i = under.Count - 2; i >= 0; i -= 2) { area.Add(under[i]); area.Add(under[i + 1]); }
            s.Shapes.Add(new Shape { Op = Op.Area, Pts = area.ToArray(), Rgb = CSky, A = 0.09f });
            if (hiP.Count > 3) s.Shapes.Add(new Shape { Op = Op.Line, Pts = hiP.ToArray(), Rgb = CSky, A = 0.5f, Width = 1 });
            if (loP.Count > 3) s.Shapes.Add(new Shape { Op = Op.Line, Pts = loP.ToArray(), Rgb = CSky, A = 0.5f, Width = 1 });
        }
        Dash(s, a.X, Y(p.Mean), a.R, Y(p.Mean), CWhite, 0.45f);
        string xw = Insight.LowerFirst(p.XName);
        Dots(s, p, d => X(d.X), d => Y(d.Y), a, fs, big, d =>
        {
            if (d.Own) return CPop;
            if (!Insight.Ok(d.Z) || Math.Abs(d.Z) < Insight.Z95) return CMuted;
            return d.Z > 0 != p.LowerBetter ? CGreen : COrange;
        }, d =>
        {
            var r = new List<(string, string)> { (p.YName, Insight.Fmt(d.Y, 1) + "%"), ("League", Insight.Fmt(p.Mean, 1) + "%"), (p.XName, Insight.Fmt(d.X, p.Limits ? 0 : 1)) };
            if (p.Limits) { var (l, u) = Insight.LimitsAt(p.Mean, d.X); r.Add(("95% range for that many", $"{Insight.Fmt(l, 0)}\u2013{Insight.Fmt(u, 0)}%")); }
            return (r, !p.Limits ? "" : Math.Abs(d.Z) < Insight.Z95 ? "Within normal variation." : (d.Z > 0 != p.LowerBetter ? "Clearly better" : "Clearly worse") + " than the league, beyond chance.");
        });
        float y = h - fs * LineH - (big ? 6 : 2);
        Put(s, a.R, y, p.XName + " \u2192", fs - 0.5f, CMuted, 1);
        if (p.Limits) { Rect(s, a.X, y + fs * 0.3f, 10, fs * 0.7f, CSky, 0.3f); Put(s, a.X + 14, y, "Normal range", fs - 0.5f, CMuted, -1); }
        else Put(s, a.X, y, "- - Average " + Insight.Fmt(p.Mean, 0) + "%", fs - 0.5f, CMuted, -1);
    }

    private static void Map(Scene s, Insight.Plan p, Box a, float h, float fs, bool big)
    {
        float x0 = p.Dots.Min(d => d.X), x1 = p.Dots.Max(d => d.X), y0 = p.Dots.Min(d => d.Y), y1 = p.Dots.Max(d => d.Y);
        if (x1 - x0 < 1e-6f) x1 = x0 + 1;
        if (y1 - y0 < 1e-6f) y1 = y0 + 1;
        const float inset = 9f;
        float cf = fs - 0.5f, cap = p.Corners != null ? cf * LineH : 0f;   // corner names keep a line of their own at top and bottom
        float X(float v) { float t = (v - x0) / (x1 - x0); if (p.FlipX) t = 1 - t; return a.X + inset + (a.W - 2 * inset) * t; }
        float Y(float v) { float t = (v - y0) / (y1 - y0); if (p.FlipY) t = 1 - t; return a.B - cap - inset * 0.8f - (a.H - 2 * cap - 1.6f * inset) * t; }
        float mx = X(p.MeanX), my = Y(p.MeanY);
        var o = p.Dots.First(d => d.Own);
        bool right = X(o.X) >= mx, top = Y(o.Y) <= my;
        Rect(s, right ? mx : a.X, top ? a.Y : my, right ? a.R - mx : mx - a.X, top ? my - a.Y : a.B - my, CPop, 0.08f);
        Dash(s, mx, a.Y, mx, a.B, CWhite, 0.35f);
        Dash(s, a.X, my, a.R, my, CWhite, 0.35f);
        if (p.Corners != null)
            for (int i = 0; i < 4; i++)
            {
                bool r = (i & 1) == 1, t = i < 2, mine = r == right && t == top;
                Put(s, r ? a.R - 4 : a.X + 4, t ? a.Y : a.B - cf * LineH, p.Corners[i], cf, mine ? CText : CMuted, r ? 1 : -1, mine);
            }
        Dots(s, p, d => X(d.X), d => Y(d.Y), a, fs, big, d => d.Own ? CPop : CMuted, d =>
            (new List<(string, string)> { (p.YName, Insight.Fmt(d.Y, Insight.Dp(d.Y))), (p.XName, Insight.Fmt(d.X, Insight.Dp(d.X))) }, ""));
        float y = h - fs * LineH - (big ? 6 : 2);
        Put(s, a.X, y, "\u2191 " + p.YName, cf, CMuted, -1);
        Put(s, a.R, y, p.XName + " \u2192", cf, CMuted, 1);
    }

    private static void Dots(Scene s, Insight.Plan p, Func<Insight.Dot, float> fx, Func<Insight.Dot, float> fy, Box a, float fs, bool big,
        Func<Insight.Dot, uint> col, Func<Insight.Dot, (List<(string, string)> Rows, string Note)> tip)
    {
        float r = big ? 5f : p.Dots.Count > 40 ? 2.8f : 3.6f, ro = big ? 6.5f : 5f;
        var spots = p.Dots.Select(d => (X: fx(d), Y: fy(d), D: d)).ToList();
        foreach (var q in spots.OrderBy(q => q.D.Own ? 1 : 0))
        {
            var (rows, note) = tip(q.D);
            s.Hits.Add(new Hit { X = q.X, Y = q.Y, R = 10f, Own = q.D.Own, Title = q.D.Name ?? (q.D.Own ? "Ours" : "Not named yet"), Rows = rows, Note = note, Shape = s.Shapes.Count });
            uint c = col(q.D);
            s.Shapes.Add(new Shape { Op = Op.Circle, X = q.X, Y = q.Y, W = q.D.Own ? ro : r, Rgb = c, A = q.D.Own || c != CMuted ? 1f : 0.7f });
            if (q.D.Own) s.Shapes.Add(new Shape { Op = Op.Ring, X = q.X, Y = q.Y, W = ro + 1.5f, Rgb = CWhite, A = 1f, Width = 1.3f });
        }
        // our names where they cover no dot, no other name and no corner name
        var taken = s.Texts.Select(t => TextBox(t)).ToList();
        foreach (var q in spots.Where(q => q.D.Own && !string.IsNullOrEmpty(q.D.Name)).OrderByDescending(q => Math.Abs(q.D.Z)))
        {
            string n = p.Dots.Count(d => d.Own) == 1 ? q.D.Name : Insight.Short(q.D.Name);
            float w = WidthOf(n, fs, true), ht = fs * LineH, g = ro + 4;
            foreach (var (x, y) in new[] { (q.X + g, q.Y - ht / 2), (q.X - g - w, q.Y - ht / 2), (q.X - w / 2, q.Y - g - ht), (q.X - w / 2, q.Y + g), (q.X + g - 2, q.Y - ht - 2), (q.X + g - 2, q.Y + 2), (q.X - g + 2 - w, q.Y - ht - 2), (q.X - g + 2 - w, q.Y + 2) })
            {
                if (x < a.X || x + w > a.R || y < a.Y || y + ht > a.B) continue;
                if (taken.Any(t => x < t.X + t.W && x + w > t.X && y < t.Y + t.H && y + ht > t.Y)) continue;
                if (spots.Any(o => o.X > x - r && o.X < x + w + r && o.Y > y - r + 2 && o.Y < y + ht + r - 2)) continue;
                taken.Add(new Box(x, y, w, ht));
                s.Texts.Add(new Txt { X = x, Y = y, S = n, Size = fs, Rgb = CPop, Bold = true, Align = -1, Max = w, Own = true });
                break;
            }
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
        float rowMin = big ? 24f : 15.5f;
        int rows = Math.Min(p.Pairs.Count, Math.Max(1, (int)(a.H / rowMin)));
        float rh = Math.Min(a.H / rows, big ? 44f : 22f);
        float nameW = Math.Min(a.W * 0.34f, p.Pairs.Take(rows).Max(q => WidthOf(Insight.Short(q.Name), fs)) + 8);
        float valW = p.SameScale ? WidthOf("+0.00", fs, true) + 4 : WidthOf("100 | 100", fs) + 4;
        float x0 = a.X + nameW + 5, x1 = a.R - valW - 6;
        float hi = p.SameScale ? Math.Max(1e-6f, p.Pairs.Max(q => Math.Max(q.A, q.B))) * 1.03f : 100f, lo = p.SameScale ? Math.Min(0f, p.Pairs.Min(q => Math.Min(q.A, q.B))) : 0f;
        float X(float v) => x0 + (x1 - x0) * (v - lo) / (hi - lo);
        if (!p.SameScale) Dash(s, X(50), a.Y, X(50), a.Y + rh * rows, CWhite, 0.3f);
        for (int i = 0; i < rows; i++)
        {
            var q = p.Pairs[i];
            float cy = a.Y + rh * (i + 0.5f), va = p.SameScale ? q.A : q.PctA, vb = p.SameScale ? q.B : q.PctB, r = big ? 6f : 4.2f;
            Put(s, a.X, cy - fs * LineH / 2, Insight.Short(q.Name), fs, CText, -1, false, nameW);
            s.Hits.Add(new Hit
            {
                X = a.X, Y = cy - rh / 2, W = a.W, H = rh, Own = true, Title = q.Name ?? "Ours", Shape = s.Shapes.Count,
                Rows = p.SameScale
                    ? new() { (p.AName + " per 90", Insight.Fmt(q.A, 2)), (p.BName + " per 90", Insight.Fmt(q.B, 2)), ("Difference", Insight.Signed(q.A - q.B, 2)) }
                    : new() { (p.AName, $"{Insight.Fmt(q.A, Insight.Dp(q.A))}  \u00b7  {Insight.Ord(q.PctA)} percentile"), (p.BName, $"{Insight.Fmt(q.B, Insight.Dp(q.B))}  \u00b7  {Insight.Ord(q.PctB)} percentile") },
            });
            Rect(s, x0, cy - 1.5f, x1 - x0, 3, CTrack, 1f);
            uint ca = p.SameScale ? (q.A >= q.B ? CBlue : COrange) : Band(q.PctA / 100f), cb = p.SameScale ? CSoft : Band(q.PctB / 100f);
            Line(s, X(va), cy, X(vb), cy, p.SameScale ? ca : CSoft, 0.55f, 2);
            s.Shapes.Add(new Shape { Op = Op.Circle, X = X(vb), Y = cy, W = r, Rgb = 0x1A222D, A = 1f });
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
            float mean = k == 0 ? p.MeanY : p.MeanX, lo = p.Dots.Min(v), hi = p.Dots.Max(v), y0 = a.Y + rh * k;
            if (hi - lo < 1e-6f) hi = lo + 1;
            float X(float q) { float t = (q - lo) / (hi - lo); if (flip) t = 1 - t; return a.X + inset + (a.W - 2 * inset) * t; }
            Put(s, a.X, y0, name + (flip ? " (lower is better)" : ""), fs - 0.5f, CMuted, -1, false, a.W - 50);
            Put(s, a.R, y0, Insight.Fmt(v(o), Insight.Dp(v(o))), fs, CPop, 1, true);
            float cy = y0 + fs * LineH + (rh - fs * LineH) / 2f, reach = Math.Max(0, (rh - fs * LineH) / 2f - 5f);
            Line(s, a.X, cy, a.R, cy, CTrack, 1f, 2);
            Dash(s, X(mean), cy - 8, X(mean), cy + 8, CWhite, 0.55f);
            var others = p.Dots.Where(d => !d.Own).OrderBy(v).ToList();
            var off = Swarm.Offsets(others.Select(d => X(v(d))).ToList(), reach, X(v(o)));
            for (int i = 0; i <= others.Count; i++)
            {
                var d = i < others.Count ? others[i] : o;
                float x = X(v(d)), yy = cy + (d.Own ? 0 : off[i]);
                int rank = 1 + p.Dots.Count(q => flip ? v(q) < v(d) : v(q) > v(d));
                s.Hits.Add(new Hit { X = x, Y = yy, R = 9f, Own = d.Own, Title = d.Name ?? (d.Own ? "Ours" : "Not named yet"), Shape = s.Shapes.Count, Rows = { (name, Insight.Fmt(v(d), Insight.Dp(v(d)))), ("Average", Insight.Fmt(mean, Insight.Dp(mean))), ("Rank", $"{Insight.Ord(rank)} of {p.Dots.Count}") } });
                s.Shapes.Add(new Shape { Op = Op.Circle, X = x, Y = yy, W = d.Own ? 5.2f : 3.6f, Rgb = d.Own ? CPop : CMuted, A = d.Own ? 1f : 0.75f });
                if (d.Own) s.Shapes.Add(new Shape { Op = Op.Ring, X = x, Y = yy, W = 6.7f, Rgb = CWhite, A = 1f, Width = 1.3f });
            }
        }
    }

    // ---- shapes ----------------------------------------------------------------------------------------------------

    private static void Rect(Scene s, float x, float y, float w, float h, uint c, float a) => s.Shapes.Add(new Shape { Op = Op.Rect, X = x, Y = y, W = w, H = h, Rgb = c, A = a });
    private static void Line(Scene s, float x0, float y0, float x1, float y1, uint c, float a, float w) => s.Shapes.Add(new Shape { Op = Op.Line, X = x0, Y = y0, W = x1, H = y1, Rgb = c, A = a, Width = w });
    private static void Dash(Scene s, float x0, float y0, float x1, float y1, uint c, float a) => s.Shapes.Add(new Shape { Op = Op.Dash, X = x0, Y = y0, W = x1, H = y1, Rgb = c, A = a, Width = 1 });
    private static void Put(Scene s, float x, float y, string t, float size, uint c, int align, bool bold = false, float max = float.PositiveInfinity) =>
        s.Texts.Add(new Txt { X = x, Y = y, S = t ?? "", Size = size, Rgb = c, Align = align, Bold = bold, Max = max });

    private static float Key(Scene s, float x, float y, float f, uint c, string t)
    {
        Rect(s, x, y + f * 0.35f, 8, f * 0.7f, c, 1f);
        Put(s, x + 12, y, t, f, CMuted, -1);
        return x + 12 + WidthOf(t, f) + 8;
    }
}
