using System;

namespace Outlier.App
{
    /// <summary>LZ4 blocks, as Unity's bundles hold them. The packer always gives the same bytes for the same data.</summary>
    public static class Lz4
    {
        public static void Unpack(byte[] src, int at, int size, byte[] dst, int to, int want)
        {
            int i = at, end = at + size, o = to, stop = to + want;
            while (i < end)
            {
                int token = src[i++], n = token >> 4;
                if (n == 15) { int b; do { b = src[i++]; n += b; } while (b == 255); }
                if (i + n > end || o + n > stop) throw new FormatException("LZ4 block is damaged");
                Buffer.BlockCopy(src, i, dst, o, n); i += n; o += n;
                if (i >= end) break;                                    // the last sequence has no match
                int back = src[i] | src[i + 1] << 8; i += 2;
                n = token & 15;
                if (n == 15) { int b; do { b = src[i++]; n += b; } while (b == 255); }
                n += 4;
                if (back == 0 || o - back < to || o + n > stop) throw new FormatException("LZ4 block is damaged");
                if (back >= n) { Buffer.BlockCopy(dst, o - back, dst, o, n); o += n; }
                else for (; n > 0; n--, o++) dst[o] = dst[o - back];
            }
            if (o != stop) throw new FormatException("LZ4 block is short");
        }

        const int Bits = 15, Tries = 32;

        /// <summary>One block of at most 128 KB. Returns the packed bytes in `dst` from 0, or -1 when they don't fit.</summary>
        public static int Pack(byte[] src, int at, int size, byte[] dst, int[] head, int[] prev)
        {
            for (int k = 0; k < head.Length; k++) head[k] = -1;
            int o = 0, anchor = 0, i = 0, lastMatch = size - 12, matchEnd = size - 5;
            while (i <= lastMatch)
            {
                int best = 0, from = 0, h = Hash(src, at + i), p = head[h];
                for (int t = 0; t < Tries && p >= 0 && i - p <= 65535; t++, p = prev[p])
                {
                    if (best > 0 && (i + best >= matchEnd || src[at + p + best] != src[at + i + best])) continue;
                    int n = 0; while (i + n < matchEnd && src[at + p + n] == src[at + i + n]) n++;
                    if (n > best) { best = n; from = p; }
                }
                prev[i] = head[h]; head[h] = i;
                if (best < 4) { i++; continue; }
                o = Put(src, at + anchor, i - anchor, i - from, best, dst, o);
                if (o < 0) return -1;
                int until = Math.Min(i + best, lastMatch + 1);
                for (int k = i + 1; k < until; k++) { int g = Hash(src, at + k); prev[k] = head[g]; head[g] = k; }
                i += best; anchor = i;
            }
            return Put(src, at + anchor, size - anchor, 0, 0, dst, o);
        }

        public static int[] Heads() { return new int[1 << Bits]; }

        static int Hash(byte[] b, int i)
        {
            uint v = (uint)(b[i] | b[i + 1] << 8 | b[i + 2] << 16 | b[i + 3] << 24);
            return (int)(unchecked(v * 2654435761u) >> (32 - Bits));
        }

        static int Put(byte[] src, int at, int lits, int back, int match, byte[] dst, int o)
        {
            if (o + lits + lits / 255 + match / 255 + 8 > dst.Length) return -1;
            int m = match > 0 ? match - 4 : 0;
            dst[o++] = (byte)(Math.Min(lits, 15) << 4 | Math.Min(m, 15));
            if (lits >= 15) { int r = lits - 15; for (; r >= 255; r -= 255) dst[o++] = 255; dst[o++] = (byte)r; }
            Buffer.BlockCopy(src, at, dst, o, lits); o += lits;
            if (match == 0) return o;
            dst[o++] = (byte)back; dst[o++] = (byte)(back >> 8);
            if (m >= 15) { int r = m - 15; for (; r >= 255; r -= 255) dst[o++] = 255; dst[o++] = (byte)r; }
            return o;
        }
    }
}
