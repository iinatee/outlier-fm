using System;
using System.Collections.Generic;

namespace Outlier;

// 0.47 (owner 27 Dec 2026, 21:46, on 16:9: "Build the screens first"): a page laid out for the width of a 21:9 screen, drawn whole and smaller
// where FM's page is narrower. FM keeps 945 units of height, so a 16:9 screen is 1,680 units wide; the pages need 1,850 to 2,100.
// Where a page has the room it asks for, nothing here does anything: at 21:9 every page is what it was (tests: PageScaleTests.cs).
//
// The page is laid out in the room it would have at its own size (Fit's pw and ph) and made smaller by k as it is shown (ClubView.Small).
// Letters don't all go down with it: below 11 units (12.6 points on a 1080-line screen) they stay as large as their boxes have room for.
internal static class PageScale
{
    internal const float Least = 0.75f;        // smaller than this isn't read any more: FM's page is shown
    internal const float Read = 11;            // letters are kept at this where there is room

    // Where FM puts what is to stand at v: on a whole dot of the screen, dots to a unit (1.524 at 3440 by 1440)
    internal static float Dot(float v, float dots) => (float)(Math.Floor((double)v * dots + 0.5) / dots);

    // The room the page is laid out in, and how large it is drawn. False: too small for it
    internal static bool Fit(float w, float h, float minW, float minH, out float pw, out float ph, out float k)
    {
        k = Math.Min(1, Math.Min(w / minW, h / minH));
        if (k >= 1) { k = 1; pw = w; ph = h; return true; }
        if (k < Least) { pw = w; ph = h; k = 1; return false; }
        pw = Math.Max(minW, w / k); ph = Math.Max(minH, h / k);
        return true;
    }

    private readonly record struct Kind(float Size, bool Bold, bool Narrow, bool Wrap);

    // The whole of it at k of its size. A tile's letters of one kind stay alike: a column has one size, the largest that all of it has room for.
    internal static Bx Shrink(Bx page, float k)
    {
        if (k >= 1) return page;
        if (page.Kids != null) foreach (var t in page.Kids) Tile(t, k);
        page.W *= k; page.H *= k;
        return page;
    }

    private static void Tile(Bx t, float k)
    {
        var sizes = new Dictionary<Kind, float>();
        Look(t, k, sizes);
        Put(t, k, sizes);
    }

    private const int Sample = 30;             // of a long list: what its first rows have room for goes for all

    private static void Look(Bx b, float k, Dictionary<Kind, float> sizes)
    {
        if (!string.IsNullOrEmpty(b.Text))
        {
            var q = Of(b); float s = Best(b, k);
            sizes[q] = sizes.TryGetValue(q, out float was) ? Math.Min(was, s) : s;
        }
        if (b.Kids != null) foreach (var c in b.Kids) Look(c, k, sizes);
        if (b.Row != null) for (int i = 0; i < b.Rows && i < Sample; i++) Look(b.Row(i), k, sizes);
    }

    private static Kind Of(Bx b) => new(b.Size, b.Bold, b.Narrow, b.Wrap);

    private static void Put(Bx b, float k, Dictionary<Kind, float> sizes)
    {
        float size = b.Size;
        if (!string.IsNullOrEmpty(b.Text)) { size = Best(b, k); if (sizes.TryGetValue(Of(b), out float all)) size = Math.Min(all, size); } else size *= k;
        var kids = b.Kids; var row = b.Row; b.Kids = null; b.Row = null;
        b.Zoom(k); b.Size = size;
        b.Kids = kids;
        if (kids != null) foreach (var c in kids) Put(c, k, sizes);
        if (row != null) b.Row = i => { var r = row(i); Put(r, k, sizes); return r; };
        if (b.Aside is { } x) b.Aside = x * k;
    }

    // The largest these words can be: as they were made smaller, a whole size up, or as large as is easily read
    private static float Best(Bx b, float k)
    {
        float down = b.Size * k, top = Math.Min(b.Size, Math.Max((float)Math.Ceiling(down - 0.01f), Read));
        for (float s = top; s > down + 0.01f; s -= s > 11 ? 1 : 0.5f) if (Holds(b, k, s)) return s;
        return down;
    }

    private static bool Holds(Bx b, float k, float s)
    {
        float w = b.W * k, h = b.H * k, wide = b.Link is { Is: true } ? Sheet.Full(b.Text, s, b.Bold) : Sheet.Wide(b.Text, s, b.Bold);
        if (!b.Wrap) return wide * 1.03f + 1 <= w && s * 1.2f <= h;      // a hair over: letters are set to whole dots
        // as many lines as fit; a line ends before its last word, so some of its width stays free
        return Math.Ceiling(wide * 1.12f / w) * s * 1.35f <= h;
    }
}
