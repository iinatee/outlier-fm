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

    // A pitch of this shape as large as fits; where a tile is taller than that, the pitch may be drawn longer, down to 'least' of width
    // to height, rather than leave the foot of the tile empty.
    internal static (float W, float H) Fit(float w, float h, float ratio, float least = float.NaN)
    {
        w = Math.Max(1f, w); h = Math.Max(1f, h);
        if (w > h * ratio) return (MathF.Floor(h * ratio), MathF.Floor(h));
        return (MathF.Floor(w), MathF.Floor(float.IsNaN(least) ? w / ratio : Math.Min(h, w / least)));
    }

    // How far down a page of graphs this high together goes in a room of that height: until its last graph's foot is seen
    internal static float End(float total, float room) => Math.Max(0f, MathF.Ceiling(total) - MathF.Floor(room));

    // What is drawn for w0 x h0, in the middle of w x h and as large as fits: how far to move it and how much to scale it round its middle
    internal static (float X, float Y, float K) Held(float w0, float h0, float w, float h) =>
        w0 < 1f || h0 < 1f || !(w > 1f) || !(h > 1f) ? (0f, 0f, 1f) : ((w - w0) / 2f, (h - h0) / 2f, Math.Min(w / w0, h / h0));

    // A chart grows and shrinks with its tile, unit by unit: how large it will be once the tile is laid out
    internal static float With(float drawn, float room, float now) => Math.Max(1f, drawn + now - room);

    internal static Cell Down(Cell a, float by) => by == 0f ? a : new(a.X, a.Y + by, a.W, a.H);

    // A graph on its way: between two places and sizes.
    internal static Cell Between(Cell a, Cell b, float k) => new(a.X + (b.X - a.X) * k, a.Y + (b.Y - a.Y) * k, a.W + (b.W - a.W) * k, a.H + (b.H - a.H) * k);
    internal static bool Near(Cell a, Cell b) => Math.Abs(a.X - b.X) < 0.5f && Math.Abs(a.Y - b.Y) < 0.5f && Math.Abs(a.W - b.W) < 0.5f && Math.Abs(a.H - b.H) < 0.5f;

    // A move's time after one more frame.
    internal const float Longest = 1f / 40f;
    internal static float Run(float moved, float frame) => moved + Math.Clamp(frame, 0f, Longest);

    // A graph that goes is out of sight in the first two fifths of the move.
    internal static float Out(float from, float t) => Math.Max(0f, from * (1f - t / 0.4f));

    // Slow at the end: how far along a move is after t of its time.
    internal static float Ease(float t) { t = Math.Clamp(t, 0f, 1f); float u = 1f - t; return 1f - u * u * u; }
}
