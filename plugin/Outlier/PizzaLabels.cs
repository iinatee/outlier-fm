using System;
using UnityEngine;

namespace Outlier;

// 0.7.59 (owner 19:56, profile Performance Data: "Pass %" and "Passes" ran into each other): where the labels
// around an Outlier pizza go. Each label starts at its slice's anchor just outside the ring (side labels
// edge-on, top/bottom ones centred), then overlapping labels are pushed apart vertically and any label that
// would sit on the pizza is pushed outward, all kept inside the canvas.
// 0.7.61: FitR finds the largest pizza whose labels all fit (Data Hub pizzas, the owner 20:59 "cluttered"). The work
// runs on plain floats and System.MathF: Unity's Mathf, Rect and Vector2 members are calls into the game's native
// code from here, far too slow for a search that places the labels a few hundred times.
internal static class PizzaLabels
{
    // Width of a text at a font size, estimated (FM's UI font averages ~0.56 em per character; a little spare).
    public static float TextW(string s, float size) => string.IsNullOrEmpty(s) ? 0 : s.Length * size * 0.58f + 4f;

    private struct Box
    {
        public float X, Y, W, H;
        public float XMax => X + W;
        public float YMax => Y + H;
        public Box(float x, float y, float w, float h) { X = x; Y = y; W = w; H = h; }
    }

    private sealed class Job
    {
        public int N;
        public float Cx, Cy, Pad, Split;
        public float[] Cs, Sn, W, H;
        public Box Bounds;
    }

    private static Job MakeJob(Vector2 c, float pad, float[] midRad, Vector2[] size, Rect bounds)
    {
        int n = midRad.Length;
        var j = new Job { N = n, Cx = c.x, Cy = c.y, Pad = pad, Cs = new float[n], Sn = new float[n], W = new float[n], H = new float[n] };
        for (int i = 0; i < n; i++)
        {
            j.Cs[i] = MathF.Cos(midRad[i]); j.Sn[i] = MathF.Sin(midRad[i]);
            j.W[i] = size[i].x; j.H[i] = size[i].y;
        }
        j.Bounds = new Box(bounds.x, bounds.y, bounds.width, bounds.height);
        return j;
    }

    private static Rect[] ToRects(Box[] b)
    {
        var r = new Rect[b.Length];
        for (int i = 0; i < b.Length; i++) r[i] = new Rect(b[i].X, b[i].Y, b[i].W, b[i].H);
        return r;
    }

    // split: the two names either side of 12 (and 6) o'clock stand this far clear of the middle line, not centred over their
    // slices, where a long one ran up to its neighbour (22 Dec, the player pop-up: "Headers won" beside "xA").
    public static Rect[] Place(Vector2 c, float R, float pad, float[] midRad, Vector2[] size, Rect bounds, float split = 0f)
    {
        var j = MakeJob(c, pad, midRad, size, bounds);
        j.Split = split;
        return ToRects(Place(j, R));
    }

    // Label i where it starts: at its slice's anchor R + pad out (side labels edge-on, top/bottom ones centred).
    private static Box Anchor(Job j, int i, float R)
    {
        float cs = j.Cs[i], sn = j.Sn[i];
        float ax = j.Cx + (R + j.Pad) * cs, ay = j.Cy + (R + j.Pad) * sn;
        float w = j.W[i], h = j.H[i];
        float x = cs > 0.3f ? ax : cs < -0.3f ? ax - w : ax - w / 2f;
        if (j.Split > 0f && Beside(cs)) x = cs > 0f ? j.Cx + j.Split : j.Cx - j.Split - w;
        float y = sn < -0.8f ? ay - h : sn > 0.8f ? ay : ay - h / 2f + sn * h * 0.5f;
        return new Box(x, y, w, h);
    }

    // A slice at the top or the foot of the pizza, but not in its middle.
    public static bool Beside(float cos) => MathF.Abs(cos) > 0.05f && MathF.Abs(cos) <= 0.3f;

    public static Rect AnchorRect(Vector2 c, float R, float pad, float midRad, Vector2 size)
    {
        var a = Anchor(MakeJob(c, pad, new[] { midRad }, new[] { size }, default), 0, R);
        return new Rect(a.X, a.Y, a.W, a.H);
    }

    // Distance from the pizza's centre to the nearest point of a label.
    private static float Dist(Box a, float cx, float cy)
    {
        float px = Cl(cx, a.X, a.XMax), py = Cl(cy, a.Y, a.YMax);
        float dx = cx - px, dy = cy - py;
        return MathF.Sqrt(dx * dx + dy * dy);
    }

    private static Box[] Place(Job j, float R)
    {
        int n = j.N;
        var r = new Box[n];
        for (int i = 0; i < n; i++) r[i] = Anchor(j, i, R);
        for (int pass = 0; pass < 40; pass++)
        {
            bool moved = false;
            for (int i = 0; i < n; i++)
            {
                // off the pizza: push outward horizontally (side labels) or vertically (top/bottom)
                if (HitsCircle(r[i], j.Cx, j.Cy, R + 3f))
                {
                    r[i].X += j.Cs[i] * 2f; r[i].Y += j.Sn[i] * 2f;   // radially outward
                    moved = true;
                }
                for (int k = i + 1; k < n; k++)
                {
                    var a = r[i]; var b = r[k];
                    const float gap = 2f;
                    float ox = MathF.Min(a.XMax, b.XMax) - MathF.Max(a.X, b.X) + gap;
                    float oy = MathF.Min(a.YMax, b.YMax) - MathF.Max(a.Y, b.Y) + gap;
                    if (ox <= 0 || oy <= 0) continue;
                    // apart along the shorter overlap, each by half
                    if (oy <= ox)
                    {
                        float half = oy / 2f + 0.5f;
                        if (a.Y + a.H / 2f <= b.Y + b.H / 2f) { r[i].Y -= half; r[k].Y += half; }
                        else { r[i].Y += half; r[k].Y -= half; }
                    }
                    else
                    {
                        float half = ox / 2f + 0.5f;
                        if (a.X + a.W / 2f <= b.X + b.W / 2f) { r[i].X -= half; r[k].X += half; }
                        else { r[i].X += half; r[k].X -= half; }
                    }
                    moved = true;
                }
            }
            for (int i = 0; i < n; i++) r[i] = Clamp(r[i], j.Bounds);
            if (!moved) break;
        }
        return r;
    }

    // 0.7.61 (owner 20:59, Team Analytics pizzas "better but cluttered"): the largest pizza radius (between rMin and
    // rMax) whose labels, placed by Place, all sit inside 'inner' with no two touching (2 px gap) and none pushed in
    // towards the pizza from where it was anchored (1 px tolerance; a label the edges or its neighbours squeeze in
    // towards the ring does not count as fitting). Binary search, then a check stepping down 1 px at a time in case
    // the fit is not monotonic. ok = false when even rMin does not fit (the caller then keeps FM's chart).
    public static float FitR(Vector2 c, float rMin, float rMax, float pad, float[] midRad, Vector2[] size, Rect inner, out Rect[] rects, out bool ok)
    {
        var j = MakeJob(c, pad, midRad, size, inner);
        float R = FitR(j, rMin, rMax, out var boxes, out ok);
        rects = ToRects(boxes);
        return R;
    }

    // The largest pizza in the middle of a box this size whose names all stand round it in one line, with Above for those over and under it.
    // wide: a name's width at this size
    public const float Above = 24f;
    public static float Round(System.Collections.Generic.IReadOnlyList<string> names, float size, float w, float h, Func<string, float> wide, float split = 0f)
    {
        int n = names.Count;
        float least = 40f, most = MathF.Max(least, h / 2f - Above);
        if (n == 0) return most;
        var mids = new float[n]; var sizes = new Vector2[n];
        for (int i = 0; i < n; i++) { mids[i] = (-90f + (i + 0.5f) * 360f / n) * (MathF.PI / 180f); sizes[i] = new Vector2(wide(names[i]), size * 1.3f); }
        var j = MakeJob(new Vector2(w / 2f, h / 2f), 8f, mids, sizes, new Rect(0, 0, w, h)); j.Split = split;
        return FitR(j, least, most, out _, out _);
    }

    private static float FitR(Job j, float rMin, float rMax, out Box[] boxes, out bool ok)
    {
        boxes = Place(j, rMin);
        ok = Valid(boxes, j, rMin);
        if (!ok || rMax <= rMin) return rMin;
        float lo = rMin, hi = rMax;
        if (Valid(Place(j, hi), j, hi)) lo = hi;
        else
            for (int it = 0; it < 14 && hi - lo > 0.25f; it++)
            {
                float mid = (lo + hi) / 2f;
                if (Valid(Place(j, mid), j, mid)) lo = mid; else hi = mid;
            }
        float R = MathF.Floor(lo);
        for (int s = 0; s < 40 && R > rMin; s++, R -= 1f)
        {
            var b = Place(j, R);
            if (Valid(b, j, R)) { boxes = b; return R; }
        }
        boxes = Place(j, rMin);
        return rMin;
    }

    // The best two-line split of a label (the break that makes the longer line shortest); null for a single word.
    // A lone "\u2193" (lower is better) or "%" stays with the word before it.
    public static string Wrap2(string s)
    {
        if (string.IsNullOrEmpty(s)) return null;
        var w = new System.Collections.Generic.List<string>();
        foreach (var x in s.Split(' '))
        {
            if (x.Length == 0) continue;
            if ((x == "\u2193" || x == "%") && w.Count > 0) w[w.Count - 1] += " " + x; else w.Add(x);
        }
        if (w.Count < 2) return null;
        string best = null;
        int bestLen = int.MaxValue;
        for (int k = 1; k < w.Count; k++)
        {
            string a = string.Join(" ", w.GetRange(0, k)), b = string.Join(" ", w.GetRange(k, w.Count - k));
            int m = Math.Max(a.Length, b.Length);
            if (m < bestLen) { bestLen = m; best = a + "\n" + b; }
        }
        return best;
    }

    // Names-only labels round an n-slice pizza (slice 0 starts at 12 o'clock): each slice's mid angle, the text
    // shown (two lines where wrap[i]) and its size at font size nSize.
    public static void NameGeometry(string[] names, float nSize, bool[] wrap, out float[] mids, out Vector2[] sizes, out string[] shown)
    {
        int n = names.Length;
        mids = new float[n]; sizes = new Vector2[n]; shown = new string[n];
        for (int i = 0; i < n; i++)
        {
            mids[i] = (-90f + (i + 0.5f) * 360f / n) * (MathF.PI / 180f);
            string t = names[i] ?? "";
            if (wrap != null && i < wrap.Length && wrap[i]) t = Wrap2(t) ?? t;
            shown[i] = t;
            var lines = t.Split('\n');
            float w = 0;
            foreach (var l in lines) w = MathF.Max(w, TextW(l, nSize));
            sizes[i] = new Vector2(w, nSize * (lines.Length * 1.3f + 0.05f));
        }
    }

    // The Data Hub pizza's layout (Projection): the largest radius whose names all fit inside 'inner', trying each
    // two-word side name on two lines (widest first) and keeping the wrap only if the radius grows by 1.5 px or more.
    public static float FitNames(Vector2 c, Rect inner, float rMin, float rMax, float pad, string[] names, float nSize, out bool[] wrap, out bool ok, out int wrapped)
    {
        int n = names.Length;
        wrap = new bool[n];
        wrapped = 0;
        NameGeometry(names, nSize, wrap, out var mids, out var sizes, out _);
        float R = FitR(c, rMin, rMax, pad, mids, sizes, inner, out _, out ok);
        var side = new System.Collections.Generic.List<int>();
        for (int i = 0; i < n; i++)
            if (MathF.Abs(MathF.Cos(mids[i])) > 0.3f && Wrap2(names[i]) != null) side.Add(i);
        var widths = new float[n];
        for (int i = 0; i < n; i++) widths[i] = sizes[i].x;
        side.Sort((a, b) => widths[b].CompareTo(widths[a]));
        foreach (int i in side)
        {
            wrap[i] = true;
            NameGeometry(names, nSize, wrap, out var m2, out var s2, out _);
            float r2 = FitR(c, rMin, rMax, pad, m2, s2, inner, out _, out bool ok2);
            if (ok2 && (!ok || r2 >= R + 1.5f)) { R = r2; ok = true; wrapped++; }
            else wrap[i] = false;
        }
        return R;
    }

    // The largest radius, looked for from the top down, whose names fit round it: each side name whose line would pass the edge goes on two lines (over and under the
    // pizza: past the middle), so the
    // wraps follow from the radius. FitNames starts from what fits at rMin, where eighteen names crowd each other and nothing does (0.47.1, 28 Dec 2026)
    public static float Largest(Vector2 c, Rect inner, float rMin, float rMax, float pad, string[] names, float nSize, out bool[] wrap, out bool ok)
    {
        int n = names.Length; ok = false; wrap = new bool[n];
        NameGeometry(names, nSize, wrap, out var mids, out var one, out _);
        // in few orders of the names two that meet over or under the pizza leave no radius at all: there one may stand a little nearer to the ring than it began
        foreach (float near in new[] { 3f, 1f })
        for (float R = MathF.Floor(rMax); R >= rMin; R -= 2f)
        {
            var w = new bool[n];
            for (int i = 0; i < n; i++)
            {
                float cs = MathF.Cos(mids[i]); if (Wrap2(names[i]) == null) continue;
                // over and under the pizza two stand side by side: one that reaches past the middle line meets the other
                if (MathF.Abs(cs) <= 0.3f) { w[i] = Beside(cs) && one[i].x / 2f > (R + pad) * MathF.Abs(cs); continue; }
                float at = c.x + (R + pad) * cs; w[i] = cs > 0 ? at + one[i].x > inner.xMax : at - one[i].x < inner.x;
            }
            // then with room between the two over it and the two under it, and with their neighbours on two lines as well
            for (int more = 0; more < 3; more++)
            {
                if (more > 0) for (int i = 0; i < n; i++) if (MathF.Abs(MathF.Cos(mids[i])) <= (more == 1 ? 0.3f : 0.7f) && Wrap2(names[i]) != null) w[i] = true;
                NameGeometry(names, nSize, w, out _, out var sizes, out _); var j = MakeJob(c, pad, mids, sizes, inner);
                if (Valid(Place(j, R), j, R, near)) { wrap = w; ok = true; return R; }
            }
        }
        return rMin;
    }

    // Every label inside the bounds (0.5 px tolerance), at least 3 px off the ring and no nearer to it than where it
    // was anchored (1 px tolerance), and 2 px clear of every other label.
    public static bool Valid(Vector2 c, float R, float pad, float[] midRad, Vector2[] size, Rect inner, Rect[] rects)
    {
        var j = MakeJob(c, pad, midRad, size, inner);
        var b = new Box[rects.Length];
        for (int i = 0; i < b.Length; i++) b[i] = new Box(rects[i].x, rects[i].y, rects[i].width, rects[i].height);
        return Valid(b, j, R);
    }

    private static bool Valid(Box[] r, Job j, float R, float near = 3f)
    {
        var inner = j.Bounds;
        for (int i = 0; i < r.Length; i++)
        {
            var a = r[i];
            if (a.X < inner.X - 0.5f || a.Y < inner.Y - 0.5f || a.XMax > inner.XMax + 0.5f || a.YMax > inner.YMax + 0.5f) return false;
            float gap = Dist(a, j.Cx, j.Cy) - R, gap0 = Dist(Anchor(j, i, R), j.Cx, j.Cy) - R;
            if (gap < near || near >= 3f && gap < MathF.Min(gap0, j.Pad) - 1f) return false;
            for (int k = i + 1; k < r.Length; k++)
            {
                var b = r[k];
                if (MathF.Min(a.XMax, b.XMax) - MathF.Max(a.X, b.X) > -2f && MathF.Min(a.YMax, b.YMax) - MathF.Max(a.Y, b.Y) > -2f) return false;
            }
        }
        return true;
    }

    // Clamp that never throws (System.Math.Clamp does when lo > hi).
    private static float Cl(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;

    private static bool HitsCircle(Box rc, float cx, float cy, float rad)
    {
        float px = Cl(cx, rc.X, rc.XMax), py = Cl(cy, rc.Y, rc.YMax);
        float dx = cx - px, dy = cy - py;
        return dx * dx + dy * dy < rad * rad;
    }

    private static Box Clamp(Box a, Box b)
    {
        if (b.W <= 0 || b.H <= 0) return a;
        float x = Cl(a.X, b.X, MathF.Max(b.X, b.XMax - a.W));
        float y = Cl(a.Y, b.Y, MathF.Max(b.Y, b.YMax - a.H));
        return new Box(x, y, a.W, a.H);
    }
}
