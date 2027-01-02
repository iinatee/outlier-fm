using System;
using System.IO;
using System.IO.Compression;

namespace Outlier;

// The players' tunnel for the interview before and after the match, as a picture (the owner 1 Jan 2027, of the one drawn from lines in 0.58: "This could be higher quality... looks
// like a child made it"). It is Outlier's own model, worked out once in Blender by daylight and under floodlights: how it looks with black walls, and how much light falls on what
// wears the home club's first and second colour. From these three, any club's tunnel is added up here in a good tenth of a second, away from the game's thread. The opening to the pitch
// can be left out, for FM's own stadium behind it (MatchTunnel.cs). art/tunnel-day.bin, tunnel-night.bin: made by export.py beside the model. Plain .NET (tests: MatchTunnelTests.cs).
internal static class TunnelArt
{
    // Where the opening stands, as parts of the picture, and where eye level is in it
    internal const float X0 = 749 / 2048f, X1 = 1299 / 2048f, Y0 = 90 / 801f, Y1 = 380 / 801f, Eye = 226 / 801f;
    internal const int W = 2560, H = 1000;

    private static float Lin(int c) { float s = (c & 255) / 255f; return s < 0.04045f ? s / 12.92f : MathF.Pow((s + 0.055f) / 1.055f, 2.4f); }
    internal static float Light(uint c) => 0.2126f * Lin((int)(c >> 16)) + 0.7152f * Lin((int)(c >> 8)) + 0.0722f * Lin((int)c);
    // A second colour that is none (white, grey, black) stays away from the lower walls: they are dark then, as they are in most grounds
    internal static bool Vivid(uint c) { int r = (int)(c >> 16) & 255, g = (int)(c >> 8) & 255, b = (int)c & 255; return Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b)) > 60; }
    // The walls' colours of a club. Black walls swallow everything: a club in black has its light colour there
    internal static (uint One, uint? Two) Walls(uint one, uint two) => Light(one) < 0.03f && Light(two) > 0.5f ? (two, null) : (one, Vivid(two) ? two : null);
    // A light colour over a whole wall would shine: it is taken back
    private static float[] Paint(uint c) { float l = Light(c), k = Math.Min(1, MathF.Pow(0.2f / Math.Max(l, 1e-4f), 0.75f)); return new[] { Lin((int)(c >> 16)) * k, Lin((int)(c >> 8)) * k, Lin((int)c) * k }; }

    // Under floodlights from five in the afternoon. time: as FM writes a kick-off, 15:00 or 3:00 PM; null: it doesn't say
    internal static bool? Late(string time)
    {
        if (string.IsNullOrEmpty(time)) return null; int c = time.IndexOf(':'), i = c - 1; if (c < 1) return null; while (i >= 0 && char.IsDigit(time[i])) i--;
        if (!int.TryParse(time.AsSpan(i + 1, c - i - 1), out int h)) return null; string rest = time[c..].ToLowerInvariant(); if (rest.Contains('p') && h < 12) h += 12; else if (rest.Contains('a') && h == 12) h = 0; return h is >= 17 or < 6;
    }

    // open: the opening is left out. Unity's pictures begin at the bottom
    internal static Dots Mix(byte[] file, uint one, uint two, bool open)
    {
        if (file.Length < 20 || file[0] != 'O' || file[1] != 'L' || file[2] != 'T' || file[3] != '1') throw new InvalidDataException("not a tunnel");
        int w = BitConverter.ToInt32(file, 4), h = BitConverter.ToInt32(file, 8), at = 20; float most = BitConverter.ToSingle(file, 12), gamma = BitConverter.ToSingle(file, 16); if (w is < 2 or > 8192 || h is < 2 or > 8192 || (w | h) % 2 != 0) throw new InvalidDataException($"{w} x {h}");
        var (a, b) = Walls(one, two); var sum = new float[w * h * 3]; var of = new float[256]; for (int i = 0; i < 256; i++) of[i] = most * MathF.Pow(i / 255f, gamma);
        for (int layer = 0; layer < 3; layer++)
        {
            byte[] g = Plane(file, ref at, w, h), r = Plane(file, ref at, w / 2, h / 2), u = Plane(file, ref at, w / 2, h / 2); float[] k = layer == 0 ? new[] { 1f, 1, 1 } : layer == 1 ? Paint(a) : b is { } t ? Paint(t) : null; if (k == null) continue;
            for (int y = 0, n = 0; y < h; y++)
            {
                int c = y / 2 * (w / 2);
                for (int x = 0; x < w; x++, n += 3)
                {
                    int v = g[y * w + x], q = c + x / 2; if (layer > 0 && v == 0) continue;
                    sum[n] += k[0] * of[Math.Clamp(v + r[q] - 128, 0, 255)]; sum[n + 1] += k[1] * of[v]; sum[n + 2] += k[2] * of[Math.Clamp(v + u[q] - 128, 0, 255)];
                }
            }
        }
        const int Steps = 4096; float top = most * 2, scale = (Steps - 1) / MathF.Sqrt(top); var tone = new float[Steps]; for (int i = 0; i < Steps; i++) { float x = i / scale; tone[i] = 255 * Film(x * x); }
        var o = new byte[w * h * 4]; uint seed = 2463534242;
        for (int y = 0, n = 0; y < h; y++)
        {
            int to = (h - 1 - y) * w * 4; float v = (y + 0.5f) / h;
            for (int x = 0; x < w; x++, n += 3, to += 4)
            {
                seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5; float grain = ((seed & 0xFFFF) / 65535f + (seed >> 16) / 65535f - 1) * 3.2f + 0.5f;         // a little, as a camera has: it keeps the dark walls from falling into steps
                for (int c = 0; c < 3; c++) o[to + c] = (byte)Math.Clamp(tone[Math.Min(Steps - 1, (int)(MathF.Sqrt(sum[n + c]) * scale))] + grain, 0, 255);
                o[to + 3] = open ? (byte)(255 * (1 - Within((x + 0.5f) / w, v, w, h)) + 0.5f) : (byte)255;
            }
        }
        return new Dots { W = w, H = h, Rgba = o, Key = $"tunnel-{one:X6}-{two:X6}-{open}" };
    }
    // How far inside the opening a place is: 0 to 1 over three dots
    private static float Within(float u, float v, int w, int h) { float d = Math.Min(Math.Min(u - X0, X1 - u) * w, Math.Min(v - Y0, Y1 - v) * h); d = Math.Clamp(d / 3 + 0.5f, 0, 1); return d * d * (3 - 2 * d); }
    private static float Film(float x) { float y = Math.Clamp(x * (2.51f * x + 0.03f) / (x * (2.43f * x + 0.59f) + 0.14f), 0, 1); return y < 0.0031308f ? y * 12.92f : 1.055f * MathF.Pow(y, 1 / 2.4f) - 0.055f; }

    // One plane: each dot is the difference from what its three neighbours lead one to expect
    private static byte[] Plane(byte[] file, ref int at, int w, int h)
    {
        int n = BitConverter.ToInt32(file, at); at += 4; if (n < 0 || at + n > file.Length) throw new InvalidDataException("the tunnel's picture is cut short"); var o = new byte[w * h];
        using (var z = new ZLibStream(new MemoryStream(file, at, n), CompressionMode.Decompress)) for (int got = 0; got < o.Length;) { int m = z.Read(o, got, o.Length - got); if (m <= 0) throw new InvalidDataException("the tunnel's picture is cut short"); got += m; }
        at += n;
        for (int y = 0, i = 0; y < h; y++) for (int x = 0; x < w; x++, i++)
        {
            int a = x > 0 ? o[i - 1] : 0, b = y > 0 ? o[i - w] : 0, c = x > 0 && y > 0 ? o[i - w - 1] : 0; o[i] = (byte)(o[i] + Math.Max(Math.Min(a, b), Math.Min(Math.Max(a, b), a + b - c)));
        }
        return o;
    }

    // The stadium's picture is taken with a taller view than the opening's (a camera's is the screen's shape): the part that is kept of one w by h
    // Is the way to the pitch free? In what is seen from the tunnel the lower part is grass, or snow: not the back of a pitchside monitor, a man, or the grey there is without a pitch.
    // rgba: the lowest row first, as the game has it
    internal static bool Clear(byte[] rgba, int w, int h)
    {
        const int across = 16, up = 6; const float part = 0.3f; if (w < across || h * part < up || rgba.Length != w * h * 4) return false; int good = 0;
        for (int cx = 0; cx < across; cx++)
            for (int cy = 0; cy < up; cy++)
            {
                int x0 = cx * w / across, x1 = (cx + 1) * w / across, y0 = (int)(cy * h * part / up), y1 = (int)((cy + 1) * h * part / up), sx = Math.Max(1, (x1 - x0) / 12), sy = Math.Max(1, (y1 - y0) / 12); long r = 0, g = 0, b = 0, n = 0;
                for (int y = y0; y < y1; y += sy) for (int x = x0; x < x1; x += sx) { int at = (y * w + x) * 4; r += rgba[at]; g += rgba[at + 1]; b += rgba[at + 2]; n++; }
                bool grass = g > 30 * n && g > r * 1.08 && g > b * 1.08, snow = Math.Min(r, Math.Min(g, b)) > 140 * n; if (grass || snow) good++;
            }
        return good >= across * up * 0.95;
    }
    internal static (float X, float Y, float W, float H) Part(float w, float h) { float want = (X1 - X0) * W / ((Y1 - Y0) * H); return w / h > want ? ((1 - want * h / w) / 2, 0, want * h / w, 1) : (0, (1 - w / want / h) / 2, 1, w / want / h); }
}
