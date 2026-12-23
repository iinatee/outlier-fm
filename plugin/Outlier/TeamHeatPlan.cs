using System;

namespace Outlier;

// A whole team's heat map (Nathan 23 Dec 2026 22:34: "I want whole-team heat maps."). FM has one for each player only: a grid of where he
// was in the match, 65 across the pitch by 100 along it, attack at the far end, his left touchline first, each cell 0 to 1. All of a
// team's are added up here, each counting alike. Plain numbers only (TeamHeatTests.cs); TeamHeat.cs reads and draws.
internal sealed class TeamHeatPlan
{
    public int Across, Along, Players;
    public float[] Sum;
    private float _far;                                                       // how far from the middle line the last man stood, + ahead

    // one player's grid, row by row; false when it isn't of the size of those before
    public bool Add(float[] grid, int across, int along)
    {
        if (grid == null || across < 2 || along < 2 || grid.Length != across * along) return false;
        if (Sum == null) { Across = across; Along = along; Sum = new float[grid.Length]; }
        else if (across != Across || along != Along) return false;
        double all = 0, at = 0;
        for (int a = 0, i = 0; a < across; a++)
            for (int l = 0; l < along; l++, i++)
            {
                float v = grid[i];
                if (!(v > 0f)) continue;                                      // also what is no number
                v = MathF.Min(v, 1f); Sum[i] += v; all += v; at += v * (double)(l + 0.5f);
            }
        if (all <= 0) return true;                                            // on the list and never on the pitch
        Players++;
        float far = (float)(at / all / along - 0.5);
        if (MathF.Abs(far) > MathF.Abs(_far)) _far = far;
        return true;
    }

    // The man furthest from the middle is the goalkeeper: a team that has him ahead is drawn from the other side
    public bool Turned => _far > 0.2f;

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

    // How much more they were on one side of the pitch: under 0 the left, over 0 the right; a seventh of all there is counts as leaning
    public string Side()
    {
        if (Sum == null) return "";
        double left = 0, right = 0;
        for (int a = 0, i = 0; a < Across; a++)
            for (int l = 0; l < Along; l++, i++) if (a < Across / 2) left += Sum[i]; else if (a >= Across - Across / 2) right += Sum[i];
        if (Turned) (left, right) = (right, left);
        double all = left + right;
        if (all <= 0) return "";
        double lean = (right - left) / all;
        return lean > 0.07 ? "more on the right than on the left" : lean < -0.07 ? "more on the left than on the right" : "as much on the left as on the right";
    }

    // A team's own play in the three thirds, of a hundred: FM gives them as parts of both teams' play together
    public static int[] Shares(int a, int b, int c)
    {
        int all = a + b + c;
        if (all <= 0 || a < 0 || b < 0 || c < 0) return null;
        int x = (int)Math.Round(a * 100.0 / all), z = (int)Math.Round(c * 100.0 / all);
        return new[] { x, 100 - x - z, z };
    }

    public static string Says(bool ours, string side)
    {
        string who = ours ? "our" : "their";
        return $"All {who} players together{(side == "" ? "" : ", " + side)}. The figures: how much of {who} play was in each third.";
    }
}
