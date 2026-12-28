using System;

namespace Outlier;

// A whole team's heat map (Nathan 23 Dec 2026 22:34: "I want whole-team heat maps."). FM has one for each player only: a grid of where he
// was in the match, 65 across the pitch by 100 along it, attack at the far end, his left touchline first, each cell 0 to 1. All of a
// team's are added up here, each counting alike, but for the goalkeeper (Nathan 25 Dec 2026, on 0.35.0: "Exclude the goalkeeper from team heat maps."): he is the
// brightest spot of every team's map and says nothing of how it played. His own map stays. Plain numbers only (TeamHeatTests.cs); TeamHeat.cs reads and draws.
internal sealed class TeamHeatPlan
{
    public int Across, Along, Players;
    // of all but the goalkeepers
    public float[] Sum
    {
        get
        {
            if (_sum != null || _rest == null) return _sum;
            var more = Turned ? _low : _high; if (more == null) return _sum = _rest;      // who stood as far ahead is a striker
            var o = (float[])_rest.Clone(); for (int i = 0; i < o.Length; i++) o[i] += more[i];
            return _sum = o;
        }
    }
    private float[] _sum, _rest, _low, _high;                                 // those who stood by one goal or the other are kept apart till it is known which is theirs
    internal const float ByGoal = 0.3f;                                       // of the pitch from its middle: no field player's average place is within 21 m of his own goal line
    private float _far;                                                       // how far from the middle line the last man stood, + ahead

    // one player's grid, row by row; false when it isn't of the size of those before. keeper: is he one? Null: his place says so. One man's map alone: false
    public bool Add(float[] grid, int across, int along, bool? keeper = null)
    {
        if (grid == null || across < 2 || along < 2 || grid.Length != across * along) return false;
        if (_rest == null) { Across = across; Along = along; _rest = new float[grid.Length]; }
        else if (across != Across || along != Along) return false;
        double all = 0, at = 0;
        for (int a = 0, i = 0; a < across; a++)
            for (int l = 0; l < along; l++, i++)
            {
                float v = grid[i];
                if (!(v > 0f)) continue;                                      // also what is no number
                v = MathF.Min(v, 1f); all += v; at += v * (double)(l + 0.5f);
            }
        if (all <= 0) return true;                                            // on the list and never on the pitch
        Players++;
        float far = (float)(at / all / along - 0.5);
        if (MathF.Abs(far) > MathF.Abs(_far)) _far = far;
        _sum = null; if (keeper == true) return true;
        var to = keeper == false || MathF.Abs(far) < ByGoal ? _rest : far < 0 ? _low ??= new float[grid.Length] : _high ??= new float[grid.Length];
        for (int i = 0; i < grid.Length; i++) if (grid[i] > 0f) to[i] += MathF.Min(grid[i], 1f);
        return true;
    }

    // Which of a team's players (their maps of the whole match, a byte to a cell) kept goal: with the ball alone one may stand far up the pitch
    internal static bool[] Keepers(byte[][] grids, int along, bool turned)
    {
        var o = new bool[grids?.Length ?? 0];
        for (int m = 0; m < o.Length; m++)
        {
            if (grids[m] is not { } g) continue; double all = 0, at = 0; for (int i = 0; i < g.Length; i++) { all += g[i]; at += g[i] * (i % along + 0.5); }
            if (all > 0) { double far = at / all / along - 0.5; o[m] = turned ? far >= ByGoal : far <= -ByGoal; }
        }
        return o;
    }

    // The man furthest from the middle is the goalkeeper: a team that has him ahead is drawn from the other side
    public bool Turned => Turn ?? _far > 0.2f;
    public bool? Turn { get => _turn; set { _turn = value; _sum = null; } }
    private bool? _turn;                                                        // one man's map alone: as his team's, for a striker stands ahead too

    // How much of the time was spent in each cell, as it lies on the screen: from the top left, attack to the right, their left touchline at
    // the top; a little softened, no colour yet
    public float[] Lying()
    {
        if (Sum == null || Players == 0) return null;
        var s = Soft(Soft(Sum, Across, Along), Across, Along);
        if (Turned) Array.Reverse(s);
        return s;
    }

    private static float[] Soft(float[] f, int rows, int cols)
    {
        var o = new float[f.Length]; var h = new float[f.Length];
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++)
            {
                int i = r * cols + c; float l = c > 0 ? f[i - 1] : f[i], n = c < cols - 1 ? f[i + 1] : f[i];
                h[i] = (l + 2f * f[i] + n) / 4f;
            }
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++)
            {
                int i = r * cols + c; float u = r > 0 ? h[i - cols] : h[i], d = r < rows - 1 ? h[i + cols] : h[i];
                o[i] = (u + 2f * h[i] + d) / 4f;
            }
        return o;
    }

    // ---- the match page's own map (MatchNow.cs) ----

    // how strong each cell is, 0 to 1, as it lies on the screen: from the top left, attack to the right, their left touchline at the top
    public float[] Strength()
    {
        if (Sum == null || Players == 0) return null;
        var s = Soft(Soft(Sum, Across, Along), Across, Along);
        if (Turned) Array.Reverse(s);
        var o = (float[])s.Clone(); Array.Sort(o);
        float most = o[(int)((o.Length - 1) * 0.99f)];                        // one spot (the goalkeeper's) doesn't pale the rest
        if (!(most > 0f)) return null;
        for (int i = 0; i < s.Length; i++) { float t = Math.Clamp(s[i] / most, 0f, 1f); s[i] = t < 0.04f ? 0f : MathF.Pow((t - 0.04f) / 0.96f, 1.15f); }
        return s;
    }

    // Unity's order for a picture: the lowest row first; the colour, and how strong it is as how much of it is seen
    public static byte[] Dots(float[] strength, int rows, int cols, uint rgb, float full = 0.94f)
    {
        var o = new byte[rows * cols * 4];
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++)
            {
                int i = ((rows - 1 - r) * cols + c) * 4;
                o[i] = (byte)(rgb >> 16); o[i + 1] = (byte)(rgb >> 8); o[i + 2] = (byte)rgb;
                o[i + 3] = (byte)(strength[r * cols + c] * full * 255f + 0.5f);
            }
        return o;
    }

    // ---- the picture: five clear steps in place of a haze (Nathan 24 Dec 2026 01:57: "The heat maps are unclear.") ----
    private static readonly float[] From = { 0.16f, 0.34f, 0.52f, 0.70f, 0.87f };       // of the busiest place, where each step begins
    internal static readonly float[] Alphas = { 0f, 0.13f, 0.28f, 0.48f, 0.74f, 1f };   // how strong the colour is on each; the last is lighter too
    internal const int Fine = 8;                                                        // dots to a cell each way

    internal static uint Top(uint rgb)
    {
        static uint Up(uint c) => (uint)(c + (255 - c) * 0.45f);
        return Up(rgb >> 16 & 255) << 16 | Up(rgb >> 8 & 255) << 8 | Up(rgb & 255);
    }

    // Unity's order: the lowest row first, four bytes a dot. 0.4 million dots: off the game's thread
    public static byte[] Picture(float[] cells, int rows, int cols, uint rgb)
    {
        for (int i = 0; i < 4; i++) cells = Soft(cells, rows, cols);
        var sorted = (float[])cells.Clone(); Array.Sort(sorted);
        float most = sorted[(int)((sorted.Length - 1) * 0.985f)];                       // one spot (the goalkeeper's) doesn't pale the rest
        if (!(most > 0f)) return null;
        int high = rows * Fine, wide = cols * Fine; var f = Smooth(cells, rows, cols); var o = new byte[high * wide * 4];
        uint top = Top(rgb);
        foreach (float step in From) { Plain(f, high, wide, step * most, 0.012f * most, true); Plain(f, high, wide, step * most, 0.012f * most, false); }
        for (int r = 0; r < high; r++)
            for (int c = 0; c < wide; c++)
            {
                int i = r * wide + c; float v = f[i] / most;
                float dx = f[r * wide + Math.Min(c + 1, wide - 1)] - f[r * wide + Math.Max(c - 1, 0)], dy = f[Math.Min(r + 1, high - 1) * wide + c] - f[Math.Max(r - 1, 0) * wide + c];
                float edge = MathF.Max(1e-5f, MathF.Sqrt(dx * dx + dy * dy) / most * 0.5f);      // one dot's worth: the edge of a step is sharp, not jagged
                float a = 0f, light = 0f;
                for (int k = 0; k < From.Length; k++)
                {
                    float t = Math.Clamp((v - From[k]) / edge + 0.5f, 0f, 1f);
                    if (t <= 0f) break;
                    a += (Alphas[k + 1] - Alphas[k]) * t; if (k == From.Length - 1) light = t;
                }
                if (a <= 0f) continue;
                int at = ((high - 1 - r) * wide + c) * 4;
                for (int q = 0; q < 3; q++) { int sh = 16 - 8 * q; float low = rgb >> sh & 255, up = top >> sh & 255; o[at + q] = (byte)(low + (up - low) * light + 0.5f); }
                o[at + 3] = (byte)(a * 255f + 0.5f);
            }
        // what isn't seen has the colour too, or the picture's edges darken as it is drawn larger
        for (int i = 0; i < o.Length; i += 4) if (o[i + 3] == 0) { o[i] = (byte)(rgb >> 16); o[i + 1] = (byte)(rgb >> 8); o[i + 2] = (byte)rgb; }
        return o;
    }

    // No specks: a patch of a step smaller than 0.4% of the pitch (a throw-in, a corner taken twice) goes back to the step round it, and a
    // hole as small is filled. They say nothing about where a team played, and made the picture look dirty (0.21's first test version).
    internal const float Speck = 0.004f;

    private static void Plain(float[] f, int high, int wide, float step, float clear, bool above)
    {
        int few = (int)(Speck * f.Length), n = 0; var been = new bool[f.Length]; var queue = new int[f.Length]; float to = above ? step - clear : step + clear;
        void Next(int i, bool band)                                           // the patch itself, or the band round it that is nearly over the step
        {
            if (been[i] || !(above ? band ? f[i] > to && f[i] <= step : f[i] > step : band ? f[i] < to && f[i] >= step : f[i] < step)) return;
            been[i] = true; queue[n++] = i;
        }
        void Round(int i, bool band)
        {
            int c = i % wide;
            if (c > 0) Next(i - 1, band); if (c < wide - 1) Next(i + 1, band); if (i >= wide) Next(i - wide, band); if (i < f.Length - wide) Next(i + wide, band);
        }
        for (int s = 0; s < f.Length; s++)
        {
            n = 0; Next(s, false);
            if (n == 0) continue;
            for (int at = 0; at < n; at++) Round(queue[at], false);
            if (n >= few) continue;
            // its soft edge goes with it, or a pale ring stays; not far, for the edge of a large patch may be near
            for (int ring = 0, from = 0; ring < Fine; ring++) { int end = n; for (int k = from; k < end; k++) Round(queue[k], true); from = end; }
            for (int k = 0; k < n; k++) f[queue[k]] = to;
        }
    }

    // Finer by Fine each way, without corners (cubic B-spline, one way and then the other)
    private static float[] Smooth(float[] f, int rows, int cols)
    {
        int high = rows * Fine, wide = cols * Fine; var h = new float[rows * wide]; var o = new float[high * wide];
        var w = new float[Fine, 4]; var at = new int[Fine];
        for (int k = 0; k < Fine; k++)
        {
            float x = (k + 0.5f) / Fine - 0.5f; at[k] = x < 0f ? -1 : 0; float t = x - at[k], u = 1f - t;
            w[k, 0] = u * u * u / 6f; w[k, 1] = (3f * t * t * t - 6f * t * t + 4f) / 6f; w[k, 2] = (3f * u * u * u - 6f * u * u + 4f) / 6f; w[k, 3] = t * t * t / 6f;
        }
        for (int c = 0; c < wide; c++)
        {
            int k = c % Fine, b = c / Fine + at[k];
            for (int q = 0; q < 4; q++) { int from = Math.Clamp(b - 1 + q, 0, cols - 1); float v = w[k, q]; for (int r = 0; r < rows; r++) h[r * wide + c] += v * f[r * cols + from]; }
        }
        for (int r = 0; r < high; r++)
        {
            int k = r % Fine, b = r / Fine + at[k];
            for (int q = 0; q < 4; q++) { int from = Math.Clamp(b - 1 + q, 0, rows - 1) * wide; float v = w[k, q]; for (int c = 0; c < wide; c++) o[r * wide + c] += v * h[from + c]; }
        }
        return o;
    }

    // ---- figures and words, from the same map as the picture, so that they say the same ----

    // Of a hundred: how much of the time in their own third, the middle, the other team's third
    public int[] Thirds()
    {
        if (Sum == null || Players == 0) return null;
        var t = new double[3];
        for (int i = 0; i < Sum.Length; i++) t[(int)((i % Along + 0.5f) * 3f / Along)] += Sum[i];
        if (Turned) Array.Reverse(t);
        double all = t[0] + t[1] + t[2]; if (!(all > 0)) return null;
        int a = (int)Math.Round(t[0] * 100 / all), c = (int)Math.Round(t[2] * 100 / all);
        return new[] { a, 100 - a - c, c };
    }

    // Where they were more than anywhere else: the pitch in six lengthwise by three across
    public string Says()
    {
        if (Sum == null || Players == 0) return "";
        var z = new double[18];
        for (int i = 0; i < Sum.Length; i++) z[(int)((i / Along + 0.5f) * 3f / Across) * 6 + (int)((i % Along + 0.5f) * 6f / Along)] += Sum[i];
        if (Turned) Array.Reverse(z);
        int best = 0; for (int i = 1; i < 18; i++) if (z[i] > z[best]) best = i;
        int side = best / 6, far = best % 6;
        string where = far switch { 0 => "own box area", 1 => "own third", 2 => "own half", 3 => "opposition half", 4 => "attacking third", _ => "opposition box area" };
        return $"Most time spent: {(side == 0 ? "left" : side == 1 ? "centre" : "right")}, {where}.";
    }
}
