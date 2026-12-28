using System;
using System.IO;
using System.Text;

namespace Outlier.App
{
    /// <summary>A Unity bundle (UnityFS), opened to its plain contents and closed again with LZ4 blocks.</summary>
    public sealed class Bundle
    {
        const int BlockSize = 128 * 1024;
        byte[] _start;           // "UnityFS", format, Unity's versions
        byte[] _folder;          // the list of files inside, as it stands after the list of blocks
        public byte[] Data;      // everything inside, unpacked

        public static bool Is(byte[] file) { return file.Length > 8 && Encoding.ASCII.GetString(file, 0, 8) == "UnityFS\0"; }

        public static Bundle Read(byte[] f)
        {
            if (!Is(f)) throw new FormatException("not a Unity bundle");
            int o = 12; while (f[o++] != 0) { } while (f[o++] != 0) { }
            var b = new Bundle { _start = Part(f, 0, o) };
            int packed = Int(f, o + 8), plain = Int(f, o + 12), flags = Int(f, o + 16);
            o = Align(o + 20);
            int infoAt = (flags & 0x80) != 0 ? f.Length - packed : o;
            byte[] info = Open(f, infoAt, packed, plain, flags);
            if ((flags & 0x80) == 0) o += packed;
            if ((flags & 0x200) != 0) o = Align(o);
            int n = Int(info, 16), at = 20, total = 0;
            for (int k = 0; k < n; k++) total += Int(info, at + 10 * k);
            b.Data = new byte[total];
            for (int k = 0, to = 0; k < n; k++, at += 10)
            {
                int u = Int(info, at), c = Int(info, at + 4), kind = (info[at + 8] << 8 | info[at + 9]) & 0x3f;
                if (kind == 0) Buffer.BlockCopy(f, o, b.Data, to, u);
                else if (kind == 2 || kind == 3) Lz4.Unpack(f, o, c, b.Data, to, u);
                else throw new FormatException("bundle packed in another way: " + kind);
                o += c; to += u;
            }
            b._folder = Part(info, at, info.Length - at);
            return b;
        }

        /// <summary>The parts that aren't data, to travel in an update.</summary>
        public byte[] Frame()
        {
            using (var m = new MemoryStream())
            {
                Put(m, _start.Length); m.Write(_start, 0, _start.Length); m.Write(_folder, 0, _folder.Length);
                return m.ToArray();
            }
        }

        public static Bundle From(byte[] frame, byte[] data)
        {
            int n = Int(frame, 0);
            return new Bundle { _start = Part(frame, 4, n), _folder = Part(frame, 4 + n, frame.Length - 4 - n), Data = data };
        }

        public byte[] Write()
        {
            int n = (Data.Length + BlockSize - 1) / BlockSize;
            var body = new MemoryStream(Data.Length / 4 + 1024);
            var list = new MemoryStream();
            list.Write(new byte[16], 0, 16); Put(list, n);
            byte[] dst = new byte[BlockSize]; int[] head = Lz4.Heads(), prev = new int[BlockSize];
            for (int at = 0; at < Data.Length; at += BlockSize)
            {
                int u = Math.Min(BlockSize, Data.Length - at), c = Lz4.Pack(Data, at, u, dst, head, prev);
                bool packed = c > 0 && c < u;
                if (packed) body.Write(dst, 0, c); else { body.Write(Data, at, u); c = u; }
                Put(list, u); Put(list, c); list.WriteByte(0); list.WriteByte((byte)(packed ? 2 : 0));
            }
            list.Write(_folder, 0, _folder.Length);
            byte[] info = list.ToArray(), small = new byte[info.Length + info.Length / 255 + 64];
            int size = Lz4.Pack(info, 0, info.Length, small, head, new int[Math.Max(info.Length, 1)]);
            int start = Align(_start.Length + 20);
            var f = new MemoryStream(start + (int)body.Length + size);
            f.Write(_start, 0, _start.Length);
            Put(f, 0); Put(f, start + (int)body.Length + size); Put(f, size); Put(f, info.Length); Put(f, 0xC2);
            while (f.Length < start) f.WriteByte(0);
            body.WriteTo(f); f.Write(small, 0, size);
            return f.ToArray();
        }

        static byte[] Open(byte[] f, int at, int packed, int plain, int flags)
        {
            var r = new byte[plain];
            int kind = flags & 0x3f;
            if (kind == 0) Buffer.BlockCopy(f, at, r, 0, plain);
            else if (kind == 2 || kind == 3) Lz4.Unpack(f, at, packed, r, 0, plain);
            else throw new FormatException("bundle packed in another way: " + kind);
            return r;
        }

        static int Align(int o) { return (o + 15) & ~15; }
        static byte[] Part(byte[] f, int at, int n) { var r = new byte[n]; Buffer.BlockCopy(f, at, r, 0, n); return r; }
        static int Int(byte[] f, int o) { return f[o] << 24 | f[o + 1] << 16 | f[o + 2] << 8 | f[o + 3]; }
        static void Put(Stream s, int v) { s.WriteByte((byte)(v >> 24)); s.WriteByte((byte)(v >> 16)); s.WriteByte((byte)(v >> 8)); s.WriteByte((byte)v); }
    }
}
