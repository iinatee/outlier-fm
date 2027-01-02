using System;

namespace Outlier;

// A camera that is on, as Unity describes it
internal readonly record struct CameraSeen(string Name, bool Main, bool Flat, int W, int H, bool Into, float Depth)
{
    public override string ToString() => $"{Name} {W} x {H}{(Main ? " main" : "")}{(Flat ? " flat" : "")}{(Into ? " into a picture" : "")}";
}

// A ground of our own behind the match page, from the kick-off until the match's first highlight, when FM's own picture of it takes the place (MatchGround.cs). The owner
// 24 Dec 2026 20:09: "The stadium background should appear before the first highlight is shown - not all games begin with a highlight."
// Drawn from numbers, seen from where FM's main camera stands: a stand full of people, a good part of them in the home club's two colours, boards, and the grass with
// its lines in the right places (metres, the middle of the pitch at 0,0). Soft like FM's small still. Plain numbers only: no Unity types.
internal static class MatchGroundPlan
{
    // Where the ground is looked at from, the same in every match (owner 25 Dec 2026, of 0.35: "could be sharper and from a fixed position each time"): over the front row at
    // the halfway line, looking across to the other stand. mid, size: the field as FM's stadium gives it, lying flat, a unit a metre; from: FM's camera at the moment, which says
    // which of the two long sides has its places for cameras. null: that isn't a field, and FM's own view is taken
    internal readonly record struct Sight(float X, float Y, float Z, float ToX, float ToY, float ToZ, float Lens);
    internal static Sight? From((float X, float Y, float Z) mid, (float X, float Y, float Z) size, (float X, float Y, float Z) from)
    {
        bool along = size.X >= size.Z; float length = Math.Max(size.X, size.Z), across = Math.Min(size.X, size.Z); if (!(length is > 80 and < 180) || !(across is > 45 and < 130) || !float.IsFinite(mid.X + mid.Y + mid.Z)) return null;
        float off = along ? from.Z - mid.Z : from.X - mid.X; if (!float.IsFinite(off)) return null; float side = off > across * 0.35f ? 1 : -1, back = across / 2 + 1, far = -across * 0.12f, foot = mid.Y - size.Y / 2;
        return along ? new Sight(mid.X, foot + Eye, mid.Z + side * back, mid.X, foot + 2, mid.Z + side * far, Wide) : new Sight(mid.X + side * back, foot + Eye, mid.Z, mid.X + side * far, foot + 2, mid.Z, Wide);
    }
    private const float Eye = 16, Wide = 42;

    // The same ground from the mouth of the tunnel: a grown-up's eyes, on the halfway line, behind metres outside the touchline, looking level across the pitch at the stand on the
    // other side (the owner 2 Jan 2027, of a drawing of the tunnel interview: "It should be the real stadium at the angle of 4"). FM builds every stadium with the tunnel and the dugouts on the
    // low side (x = -39 of a pitch 77 wide, seen in the run of 2 Jan 2027), whatever its cameras do. other: from the far side, looking back at them
    internal static Sight? Mouth((float X, float Y, float Z) mid, (float X, float Y, float Z) size, float behind, bool other = false)
    {
        if (From(mid, size, mid) is not { } s) return null; bool along = size.X >= size.Z; float foot = s.Y - Eye, at = Math.Min(size.X, size.Z) / 2 + behind, side = other ? 1 : -1;
        return along ? new Sight(mid.X, foot + Man, mid.Z + side * at, mid.X, foot + Man + Up, mid.Z - side * at, Mouths) : new Sight(mid.X + side * at, foot + Man, mid.Z, mid.X - side * at, foot + Man + Up, mid.Z, Mouths);
    }
    private const float Man = 1.7f, Up = 1.5f, Mouths = 27;

    // The one that draws the match on the screen: it is as large as the screen and sees in depth; Unity's main one first, then one that draws straight on it, then
    // the one drawn first, since those after it lay something over it. -1: none
    internal static int Camera(System.Collections.Generic.IReadOnlyList<CameraSeen> all, int w, int h)
    {
        int best = -1;
        for (int i = 0; i < all.Count; i++)
        {
            var c = all[i]; if (c.Flat || c.W < 0.6 * w || c.H < 0.6 * h || c.Name.Contains("UI", StringComparison.Ordinal)) continue;
            if (best < 0 || (c.Main, !c.Into, -c.Depth).CompareTo((all[best].Main, !all[best].Into, -all[best].Depth)) > 0) best = i;
        }
        return best;
    }

    internal const int W = 1000, H = 420;
    // the camera: the far touchline (34) stands at Far of the height, the ground goes down to Near metres before the camera's foot
    private const float Far = 0.335f, Horizon = -0.075f, Lens = 41f, Tall = 18f, Middle = 66f, Boards = 0.035f, Ledge = 0.125f;

    // Where a place on the pitch stands in the picture, both 0 to 1 (x along the pitch, y across it, away from the camera), and back
    internal static (float U, float V) Seen(float x, float y) { float z = Middle + y; return (0.5f + x * (Lens / Tall) / z * H / W, Horizon + Lens / z); }
    internal static (float X, float Y) Ground(float u, float v) { float z = Lens / Math.Max(0.02f, v - Horizon); return ((u - 0.5f) * W / H * z * Tall / Lens, z - Middle); }

    internal static Dots Picture(uint one, uint two)
    {
        var a = new float[W * H * 3];
        for (int j = 0; j < H; j++) for (int i = 0; i < W; i++)
        {
            float u = (i + 0.5f) / W, v = (j + 0.5f) / H; var (r, g, b) = v < Far - Boards ? People(i, j, u, v, one, two) : v < Far ? Board(u, (Far - v) / Boards) : Grass(u, v);
            float edge = (u - 0.5f) * (u - 0.5f) * 1.1f; float k = 1 - edge; int n = (j * W + i) * 3; a[n] = r * k; a[n + 1] = g * k; a[n + 2] = b * k;
        }
        Soften(a, 2, H); Soften(a, 1, H); Soften(a, 2, (int)((Far - Boards) * H));            // the people once more: a crowd, no dots
        var o = new byte[W * H * 4];
        // Unity's pictures begin at the bottom
        for (int j = 0; j < H; j++) for (int i = 0; i < W; i++) { int n = (j * W + i) * 3, q = ((H - 1 - j) * W + i) * 4; for (int c = 0; c < 3; c++) o[q + c] = (byte)Math.Clamp(a[n + c] * 255 + 0.5f, 0, 255); o[q + 3] = 255; }
        return new Dots { W = W, H = H, Rgba = o, Key = $"ground-{one:X6}-{two:X6}" };
    }

    private static float Rand(int x, int y, int s) { uint h = (uint)(x * 374761393 + y * 668265263 + s * 1274126177); h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777216f; }
    private static (float R, float G, float B) Of(uint c, float k = 1) => (((c >> 16) & 255) / 255f * k, ((c >> 8) & 255) / 255f * k, (c & 255) / 255f * k);
    private static (float, float, float) Mix((float R, float G, float B) a, (float R, float G, float B) b, float t) => (a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t);

    // Two tiers of them, five dots wide each, in rows; a gangway every so often, a mouth in the lower tier, and it is darker under the roof
    private static (float R, float G, float B) People(int i, int j, float u, float v, uint one, uint two)
    {
        float foot = Far - Boards; bool upper = v < Ledge; float dark = 0.42f + 0.5f * Math.Clamp(v / foot, 0, 1);
        if (v >= Ledge && v < Ledge + 0.024f) return Of(v < Ledge + 0.004f ? 0x8A929Cu : 0x20262Eu, 0.8f);                                            // the front of the upper tier
        if (v > foot - 0.012f) return Of(0x39414A, 0.8f);                                                                                         // the wall before the first row
        float wide = 0.92f + 0.16f * v / foot, x = (u - 0.5f) / wide * W; int bay = (int)MathF.Floor((x + 1000) / 88); float into = x + 1000 - bay * 88;
        if (into < 4) return Of(0x6C7178, dark * 0.7f);
        if (!upper && bay % 3 == 1 && into is > 30 and < 58 && v > 0.205f && v < 0.262f) return Of(0x0D1116);
        int row = j / 5, seat = (int)MathF.Floor((x + (row % 2) * 2.5f + 1000) / 5); float who = Rand(seat, row, 1), light = 0.68f + 0.42f * Rand(seat, row, 2);
        // sat together: here more of them in the club's colours, there fewer
        float loyal = 0.5f + 0.16f * MathF.Sin(seat * 0.045f + row * 0.21f + (upper ? 2 : 0));
        var c = who < loyal * 0.7f ? Of(one) : who < loyal ? Of(two) : Of(Coats[(int)(Rand(seat, row, 3) * Coats.Length)]);
        if (j % 5 == 0) c = Mix(c, (0.72f, 0.56f, 0.46f), 0.55f); else if (j % 5 == 4) c = Mix(c, (0.05f, 0.06f, 0.08f), 0.55f);                          // a face above, the dark of the row below
        return (c.R * light * dark, c.G * light * dark, c.B * light * dark);
    }
    private static readonly uint[] Coats = { 0x1D222A, 0x2B333D, 0x3C4650, 0x5B646E, 0x8D949B, 0x262D45, 0x4A3A32, 0x6A2E2E, 0xA9AEB2, 0x20301F };

    private static (float R, float G, float B) Board(float u, float up)
    {
        if (up < 0.12f) return Of(0x14361F); if (up > 0.9f) return Of(0x0C1016); float at = u * 14; int n = (int)at; float in_ = at - n;
        return in_ is > 0.12f and < 0.8f && up is > 0.36f and < 0.68f && Rand((int)(u * W / 5), 0, 9) > 0.25f ? Of(0xC9D3DC, 0.8f) : Of(n % 2 == 0 ? 0x17314Fu : 0x122740u);
    }

    private static (float R, float G, float B) Grass(float u, float v)
    {
        var (x, y) = Ground(u, v); float px = 0.0011f * (y + Middle);                                         // half a dot of the picture, in metres
        bool light = ((int)MathF.Floor((x + 1050) / 5.25f) & 1) == 0; var c = Mix(Of(light ? 0x4C8A3Fu : 0x3F7A36u), (0.16f, 0.34f, 0.15f), 0.25f * Rand((int)(u * W / 2), (int)(v * H / 2), 5));
        if (MathF.Abs(x) > 57 || y > 36.5f) c = Of(0x2F5F2C); float w = 0.07f + px, l = 0; bool inside = MathF.Abs(x) <= 52.5f + w && MathF.Abs(y) <= 34 + w;
        void Line(float off) => l = Math.Max(l, Math.Clamp(1.4f - MathF.Abs(off) / w, 0, 1));
        if (inside) { Line(x); Line(y - 34); Line(MathF.Abs(x) - 52.5f); Line(MathF.Sqrt(x * x + y * y) - 9.15f); if (MathF.Abs(x) >= 36 - w && MathF.Abs(y) <= 20.16f + w) { Line(MathF.Abs(x) - 36); Line(MathF.Abs(y) - 20.16f); } if (x * x + y * y < 0.12f) l = 1; }
        c = Mix(c, (0.86f, 0.9f, 0.86f), l * 0.7f); float k = 0.78f + 0.2f * v; return (c.Item1 * k, c.Item2 * k, c.Item3 * k);
    }

    // Each dot with those round it, along and then down
    private static void Soften(float[] a, int r, int down)
    {
        var o = new float[a.Length]; float part = 1f / (2 * r + 1);
        for (int j = 0; j < down; j++) for (int i = 0; i < W; i++) for (int c = 0; c < 3; c++) { float s = 0; for (int d = -r; d <= r; d++) s += a[(j * W + Math.Clamp(i + d, 0, W - 1)) * 3 + c]; o[(j * W + i) * 3 + c] = s * part; }
        for (int j = 0; j < down; j++) for (int i = 0; i < W; i++) for (int c = 0; c < 3; c++) { float s = 0; for (int d = -r; d <= r; d++) s += o[(Math.Clamp(j + d, 0, down - 1) * W + i) * 3 + c]; a[(j * W + i) * 3 + c] = s * part; }
    }
}
