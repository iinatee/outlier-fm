using System;
using System.Collections.Generic;

namespace Outlier;

// 0.17: where each graph of Team and Player Analytics stands (Nathan 23 Dec 2026, 17:12: "Can selected graphs adjust to fill the
// screen provided, up to their individual screen if only one is selected. If 2 are selected, fill the screen with those two. If 7
// are selected, fill the bottom row out"). One graph has the whole of the page, two and three stand side by side, up to two full
// rows share its height, and with more the page scrolls at that same row height. Rows differ by one graph at most, the fuller ones
// first, and every row runs the whole width. Free of Unity and FM types, so that it can be tested.
internal static class TileLayout
{
    internal readonly struct Cell
    {
        public readonly float X, Y, W, H;       // with the gap right of and under each graph
        public Cell(float x, float y, float w, float h) { X = x; Y = y; W = w; H = h; }
    }

    internal const float Gap = 15.75f;          // FM's, between tiles and under them
    private const float MinW = 390f, MinH = 290f;       // the least a graph with its words needs, gap and all
    private const int OneRow = 3;

    internal static int Columns(float width) => Math.Max(1, (int)(width / MinW));

    // How many graphs each row holds.
    internal static int[] Rows(int n, int cols)
    {
        if (n <= 0) return Array.Empty<int>();
        cols = Math.Max(1, cols);
        int rows = n <= Math.Min(OneRow, cols) ? 1 : Math.Max(Math.Min(2, n), (n + cols - 1) / cols);
        var o = new int[rows];
        for (int r = 0, left = n; r < rows; r++) { o[r] = (left + rows - r - 1) / (rows - r); left -= o[r]; }
        return o;
    }

    // The cells of n graphs on a page of this size, in reading order, and how high they stand together.
    internal static List<Cell> Cells(int n, float width, float height, out float total)
    {
        var o = new List<Cell>(Math.Max(0, n));
        var rows = Rows(n, Columns(width));
        float h = rows.Length == 0 ? 0f : MathF.Floor(Math.Max(MinH, height / Math.Min(2, rows.Length)));
        for (int r = 0; r < rows.Length; r++)
            for (int c = 0; c < rows[r]; c++)
            {
                float x = MathF.Round(width * c / rows[r]), to = MathF.Round(width * (c + 1) / rows[r]);
                o.Add(new Cell(x, r * h, to - x, h));
            }
        total = rows.Length * h;
        return o;
    }

    // A pitch of this shape as large as fits.
    internal static (float W, float H) Fit(float w, float h, float ratio)
    {
        w = Math.Max(1f, w); h = Math.Max(1f, h);
        return w > h * ratio ? (MathF.Floor(h * ratio), MathF.Floor(h)) : (MathF.Floor(w), MathF.Floor(w / ratio));
    }

    // Slow at the end: how far along a move is after t of its time.
    internal static float Ease(float t) { t = Math.Clamp(t, 0f, 1f); float u = 1f - t; return 1f - u * u * u; }
}
