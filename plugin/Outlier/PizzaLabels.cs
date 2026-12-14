using System;
using UnityEngine;

namespace Outlier;

// 0.7.59 (Nathan 19:56, profile Performance Data: "Pass %" and "Passes" ran into each other): where the labels
// around an Outlier pizza go. Each label starts at its slice's anchor just outside the ring (side labels
// edge-on, top/bottom ones centred), then overlapping labels are pushed apart vertically and any label that
// would sit on the pizza is pushed outward, all kept inside the canvas.
internal static class PizzaLabels
{
    // Width of a text at a font size, estimated (FM's UI font averages ~0.56 em per character; a little spare).
    public static float TextW(string s, float size) => string.IsNullOrEmpty(s) ? 0 : s.Length * size * 0.58f + 4f;

    public static Rect[] Place(Vector2 c, float R, float pad, float[] midRad, Vector2[] size, Rect bounds)
    {
        int n = midRad.Length;
        var r = new Rect[n];
        var cs = new float[n]; var sn = new float[n];
        for (int i = 0; i < n; i++)
        {
            cs[i] = Mathf.Cos(midRad[i]); sn[i] = Mathf.Sin(midRad[i]);
            float ax = c.x + (R + pad) * cs[i], ay = c.y + (R + pad) * sn[i];
            float w = size[i].x, h = size[i].y;
            float x = cs[i] > 0.3f ? ax : cs[i] < -0.3f ? ax - w : ax - w / 2f;
            float y = sn[i] < -0.8f ? ay - h : sn[i] > 0.8f ? ay : ay - h / 2f + sn[i] * h * 0.5f;
            r[i] = new Rect(x, y, w, h);
        }
        for (int pass = 0; pass < 40; pass++)
        {
            bool moved = false;
            for (int i = 0; i < n; i++)
            {
                // off the pizza: push outward horizontally (side labels) or vertically (top/bottom)
                if (HitsCircle(r[i], c, R + 3f))
                {
                    r[i].x += cs[i] * 2f; r[i].y += sn[i] * 2f;   // radially outward
                    moved = true;
                }
                for (int j = i + 1; j < n; j++)
                {
                    var a = r[i]; var b = r[j];
                    const float gap = 2f;
                    float ox = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin) + gap;
                    float oy = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin) + gap;
                    if (ox <= 0 || oy <= 0) continue;
                    // apart along the shorter overlap, each by half
                    if (oy <= ox)
                    {
                        float half = oy / 2f + 0.5f;
                        if (a.center.y <= b.center.y) { r[i].y -= half; r[j].y += half; }
                        else { r[i].y += half; r[j].y -= half; }
                    }
                    else
                    {
                        float half = ox / 2f + 0.5f;
                        if (a.center.x <= b.center.x) { r[i].x -= half; r[j].x += half; }
                        else { r[i].x += half; r[j].x -= half; }
                    }
                    moved = true;
                }
            }
            for (int i = 0; i < n; i++) r[i] = Clamp(r[i], bounds);
            if (!moved) break;
        }
        return r;
    }

    private static bool HitsCircle(Rect rc, Vector2 c, float rad)
    {
        float px = Mathf.Clamp(c.x, rc.xMin, rc.xMax), py = Mathf.Clamp(c.y, rc.yMin, rc.yMax);
        float dx = c.x - px, dy = c.y - py;
        return dx * dx + dy * dy < rad * rad;
    }

    private static Rect Clamp(Rect a, Rect b)
    {
        if (b.width <= 0 || b.height <= 0) return a;
        float x = Mathf.Clamp(a.x, b.xMin, Mathf.Max(b.xMin, b.xMax - a.width));
        float y = Mathf.Clamp(a.y, b.yMin, Mathf.Max(b.yMin, b.yMax - a.height));
        return new Rect(x, y, a.width, a.height);
    }
}
