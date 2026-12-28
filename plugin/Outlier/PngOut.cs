using System;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace Outlier;

// A picture written as a PNG file away from the game's thread: Unity's own writer runs on it, and a whole screen takes it a good part of a second.
// Plain .NET (tests: StartNotesTests.cs).
internal static class PngOut
{
    private static readonly uint[] Table = Make();
    private static uint[] Make() { var t = new uint[256]; for (uint i = 0; i < 256; i++) { uint c = i; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? c >> 1 ^ 0xEDB88320u : c >> 1; t[i] = c; } return t; }

    // rgba: four bytes a point, the lowest row first, as Unity hands them over. clear: with its see-through parts (a badge)
    internal static void Write(Stream to, byte[] rgba, int w, int h, bool clear)
    {
        if (w < 1 || h < 1 || rgba.Length < (long)w * h * 4) throw new ArgumentException("the picture is not whole");
        int n = clear ? 4 : 3; to.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        var head = new byte[13]; Big(head, 0, w); Big(head, 4, h); head[8] = 8; head[9] = (byte)(clear ? 6 : 2); Part(to, "IHDR", head, 13);
        using var packed = new MemoryStream();
        using (var z = new ZLibStream(packed, CompressionLevel.Fastest, true))
        {
            var row = new byte[1 + w * n]; row[0] = 2;       // each row as the difference from the one above it
            for (int y = 0; y < h; y++)
            {
                int at = (h - 1 - y) * w * 4, up = at + w * 4;
                for (int x = 0, o = 1; x < w; x++, at += 4, up += 4) for (int k = 0; k < n; k++) row[o++] = (byte)(rgba[at + k] - (y == 0 ? 0 : rgba[up + k]));
                z.Write(row, 0, row.Length);
            }
        }
        Part(to, "IDAT", packed.GetBuffer(), (int)packed.Length); Part(to, "IEND", Array.Empty<byte>(), 0);
    }
    // Only what Write made: the picture back as Unity takes it, always four bytes a point, the lowest row first. A file cut short or not ours: an exception
    internal static (byte[] Rgba, int W, int H) Read(byte[] b)
    {
        int Int(int at) => b[at] << 24 | b[at + 1] << 16 | b[at + 2] << 8 | b[at + 3];
        int w = Int(16), h = Int(20), n = b[25] == 6 ? 4 : 3; if (b[24] != 8 || b[25] is not (2 or 6) || w is < 1 or > 8192 || h is < 1 or > 8192) throw new InvalidDataException("not a picture of ours");
        int len = Int(33); if (b[37] != 'I' || b[38] != 'D' || len < 0 || 41L + len > b.Length) throw new InvalidDataException("the picture is not whole");
        var to = new byte[w * h * 4]; var row = new byte[1 + w * n]; using var z = new ZLibStream(new MemoryStream(b, 41, len), CompressionMode.Decompress);
        for (int y = 0; y < h; y++)
        {
            for (int got = 0; got < row.Length;) { int k = z.Read(row, got, row.Length - got); if (k <= 0) throw new InvalidDataException("the picture is not whole"); got += k; }
            if (row[0] != 2) throw new InvalidDataException("not a picture of ours");
            int at = (h - 1 - y) * w * 4, up = at + w * 4;
            for (int x = 0, o = 1; x < w; x++, at += 4, up += 4) { for (int k = 0; k < n; k++) to[at + k] = (byte)(row[o++] + (y == 0 ? 0 : to[up + k])); if (n == 3) to[at + 3] = 255; }
        }
        return (to, w, h);
    }
    private static void Big(byte[] b, int at, int v) { b[at] = (byte)(v >> 24); b[at + 1] = (byte)(v >> 16); b[at + 2] = (byte)(v >> 8); b[at + 3] = (byte)v; }
    private static void Part(Stream to, string kind, byte[] b, int n)
    {
        var f = new byte[4]; Big(f, 0, n); to.Write(f); var k = Encoding.ASCII.GetBytes(kind); to.Write(k); to.Write(b, 0, n);
        uint c = ~0u; foreach (byte x in k) c = c >> 8 ^ Table[(c ^ x) & 255]; for (int i = 0; i < n; i++) c = c >> 8 ^ Table[(c ^ b[i]) & 255]; Big(f, 0, (int)~c); to.Write(f);
    }
}
