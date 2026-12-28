using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace Outlier.App
{
    /// <summary>What Outlier changes in one of FM's files: which stretches of FM's own file stay, and what goes between
    /// them. FM's file itself is never in the app; the person's own copy is the starting point.</summary>
    public static class Delta
    {
        const int Key = 24, Step = 4;

        /// <summary>The change from FM's file to Outlier's.</summary>
        public static byte[] Make(byte[] original, byte[] ours)
        {
            byte[] frame = new byte[0], a = original, b = ours;
            if (Bundle.Is(ours)) { var t = Bundle.Read(ours); frame = t.Frame(); a = Bundle.Read(original).Data; b = t.Data; }
            var ops = new MemoryStream(); var fresh = new MemoryStream();
            var seen = new Dictionary<ulong, int>(a.Length / Step);
            for (int i = 0; i + Key <= a.Length; i += Step) { ulong h = Hash(a, i); if (!seen.ContainsKey(h)) seen[h] = i; }
            int at = 0, done = 0, end = 0;                                // end: where the last stretch stopped in FM's file
            while (at + Key <= b.Length)
            {
                int from = -1, next = end + (at - done);
                if (next + Key <= a.Length && Same(a, next, b, at)) from = next;
                else { int p; if (seen.TryGetValue(Hash(b, at), out p) && Same(a, p, b, at)) from = p; }
                if (from < 0) { at++; continue; }
                while (at > done && from > 0 && a[from - 1] == b[at - 1]) { at--; from--; }
                int n = 0; while (from + n < a.Length && at + n < b.Length && a[from + n] == b[at + n]) n++;
                Num(ops, at - done); Num(ops, n); Signed(ops, from - end);
                fresh.Write(b, done, at - done);
                at += n; done = at; end = from + n;
            }
            Num(ops, b.Length - done); Num(ops, 0); Signed(ops, 0);
            fresh.Write(b, done, b.Length - done);
            var r = new MemoryStream();
            using (var z = new DeflateStream(r, CompressionLevel.Optimal, true))
            using (var w = new BinaryWriter(z))
            {
                w.Write(frame.Length); w.Write(frame); w.Write(b.Length);
                w.Write((int)ops.Length); w.Write(ops.ToArray()); w.Write((int)fresh.Length); w.Write(fresh.ToArray());
            }
            return r.ToArray();
        }

        public static byte[] Apply(byte[] original, byte[] delta)
        {
            byte[] frame, ops, fresh, b;
            using (var r = new BinaryReader(new DeflateStream(new MemoryStream(delta), CompressionMode.Decompress)))
            {
                frame = r.ReadBytes(r.ReadInt32()); b = new byte[r.ReadInt32()];
                ops = r.ReadBytes(r.ReadInt32()); fresh = r.ReadBytes(r.ReadInt32());
            }
            byte[] a = frame.Length > 0 ? Bundle.Read(original).Data : original;
            int o = 0, at = 0, f = 0, end = 0;
            while (at < b.Length)
            {
                int put = Num(ops, ref o), keep = Num(ops, ref o), move = Signed(ops, ref o);
                Buffer.BlockCopy(fresh, f, b, at, put); f += put; at += put;
                Buffer.BlockCopy(a, end + move, b, at, keep); at += keep; end += move + keep;
            }
            return frame.Length > 0 ? Bundle.From(frame, b).Write() : b;
        }

        static bool Same(byte[] a, int i, byte[] b, int j)
        {
            for (int k = 0; k < Key; k++) if (a[i + k] != b[j + k]) return false;
            return true;
        }

        static ulong Hash(byte[] b, int i)
        {
            return unchecked((BitConverter.ToUInt64(b, i) * 0x9E3779B97F4A7C15UL ^ BitConverter.ToUInt64(b, i + 8)) * 0xC2B2AE3D27D4EB4FUL
                             ^ BitConverter.ToUInt64(b, i + 16)) * 0x165667B19E3779F9UL;
        }

        static void Num(Stream s, int v) { uint u = (uint)v; while (u > 127) { s.WriteByte((byte)(u | 128)); u >>= 7; } s.WriteByte((byte)u); }
        static void Signed(Stream s, int v) { Num(s, v << 1 ^ v >> 31); }
        static int Num(byte[] b, ref int o) { uint u = 0; int k = 0; byte x; do { x = b[o++]; u |= (uint)(x & 127) << k; k += 7; } while (x > 127); return (int)u; }
        static int Signed(byte[] b, ref int o) { int v = Num(b, ref o); return (int)((uint)v >> 1) ^ -(v & 1); }
    }
}
