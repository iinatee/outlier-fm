using System;
using System.Collections.Generic;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Text;

namespace Outlier;

// 0.10.23 (Nathan 23 Dec 00:17: Targets and Player Database crashed the game, "even after a restart"). A crash inside FM leaves no
// error, and the next start used to write over the only log. So:
//   - which part of Outlier is at work, and which page it made last, is kept in a small mapped file: writing to it is writing to
//     memory, and Windows still puts it on the disk when the game dies;
//   - the logs of the last five sessions are kept (probe-1.log is the newest);
//   - the page a session died in is left to FM at the next start (CrashRule), so that no page can keep Nathan out of the game.
internal static unsafe class BlackBox
{
    private const string Box = "blackbox.bin", Crashes = "crashes.tsv";
    private const int Size = 256, Magic = 0x31424C4F, TextAt = 64, TextLen = 48;   // 0 magic, 4 closed, 8 now, 16 made at; 64 inside, 112 made

    private static byte* _p;
    private static double _from = -1;
    private static MemoryMappedFile _map;          // kept: the pointer lives as long as they do
    private static MemoryMappedViewAccessor _view;
    private static readonly Dictionary<string, byte[]> Names = new();

    // Before anything is written to probe.log
    public static void KeepLogs(string dir)
    {
        for (int i = 4; i >= 0; i--)
        {
            string from = Path.Combine(dir, i == 0 ? "probe.log" : $"probe-{i}.log");
            try { if (File.Exists(from)) File.Move(from, Path.Combine(dir, $"probe-{i + 1}.log"), true); } catch { }
        }
    }

    // The parts to leave to FM in this session
    public static HashSet<string> Start(string dir, string version)
    {
        string box = Path.Combine(dir, Box), list = Path.Combine(dir, Crashes), suspect = null;
        try
        {
            var b = File.Exists(box) ? File.ReadAllBytes(box) : null;
            if (b is { Length: Size } && BitConverter.ToInt32(b, 0) == Magic && BitConverter.ToInt32(b, 4) == 0)
            {
                double now = BitConverter.ToDouble(b, 8), made = BitConverter.ToDouble(b, 16);
                string inside = Text(b, TextAt), last = Text(b, TextAt + TextLen);
                suspect = CrashRule.Suspect(false, inside, last, now - made);
                Out.Line($"blackbox: the last session ended without FM closing, {now:0} s in; {(inside == null ? "Outlier was not at work" : "inside " + inside)}; "
                    + $"{(last == null ? "no page made" : $"{last} made its page {now - made:0.00} s before")}; {(suspect == null ? "no page of Outlier's suspected" : suspect + " is left to FM this time")}");
                if (suspect != null) File.AppendAllText(list, $"{version}\t{suspect}\t{DateTime.Now:yyyy-MM-dd HH:mm:ss}\n");
            }
        }
        catch (Exception e) { Out.Line("blackbox: the last session's not read: " + Settings.FirstLine(e.Message)); }
        var off = new HashSet<string>();
        try
        {
            off = CrashRule.Off(File.Exists(list) ? File.ReadAllLines(list) : Array.Empty<string>(), version, suspect);
            foreach (var p in off) if (p != suspect) Out.Line($"blackbox: {p} crashed twice in {version}: left to FM ({list} says so)");
        }
        catch (Exception e) { Out.Line("blackbox: list of crashes not read: " + Settings.FirstLine(e.Message)); }
        try
        {
            File.WriteAllBytes(box, new byte[Size]);
            _map = MemoryMappedFile.CreateFromFile(box, FileMode.Open);
            _view = _map.CreateViewAccessor(0, Size);
            byte* p = null;
            _view.SafeMemoryMappedViewHandle.AcquirePointer(ref p);
            p += _view.PointerOffset;
            *(int*)p = Magic;
            _p = p;
        }
        catch (Exception e) { _p = null; Out.Line("blackbox: not kept this time: " + Settings.FirstLine(e.Message)); }
        return off;
    }

    private static string Text(byte[] b, int at)
    {
        int n = Array.IndexOf(b, (byte)0, at, TextLen) - at;
        return n <= 0 ? null : Encoding.ASCII.GetString(b, at, n);
    }

    private static void Put(int at, string s)
    {
        if (!Names.TryGetValue(s, out var t))
        {
            t = new byte[TextLen];
            Encoding.ASCII.GetBytes(s, 0, Math.Min(s.Length, TextLen - 1), t, 0);
            Names[s] = t;
        }
        fixed (byte* f = t) Buffer.MemoryCopy(f, _p + at, TextLen, TextLen);
    }

    // ---- once per frame, and round each part ----
    public static void Frame(double now) { if (_from < 0) _from = now; if (_p != null) *(double*)(_p + 8) = now - _from; }
    public static void In(string part) { if (_p != null) Put(TextAt, part); }
    public static void Done(string part, double ms)
    {
        if (_p == null) return;
        _p[TextAt] = 0;
        if (ms < CrashRule.MakingMs || !CrashRule.Pages.Contains(part)) return;
        Put(TextAt + TextLen, part);
        *(double*)(_p + 16) = *(double*)(_p + 8);
    }

    // FM closes in the ordinary way
    public static void Closed() { if (_p != null) *(int*)(_p + 4) = 1; }
}
