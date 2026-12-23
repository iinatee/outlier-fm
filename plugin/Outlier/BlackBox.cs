using System;
using System.Collections.Generic;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Text;
using Il2CppInterop.Runtime;
using UnityEngine;

namespace Outlier;

// 0.10.23 (Nathan 23 Dec 00:17: Targets and Player Database crashed the game, "even after a restart"). A crash inside FM leaves no
// error, and the next start used to write over the only log. So:
//   - which part of Outlier is at work, and which page it put up last, is kept in a small mapped file: writing to it is writing to
//     memory, and Windows still puts it on the disk when the game dies;
//   - the logs of the last five sessions are kept (probe-1.log is the newest);
//   - the page a session died in is left to FM at the next start (CrashRule), so that no page can keep Nathan out of the game.
// 0.11.0: FM's own way to go down counts too (0.10.23 at every player's profile). FM takes any error nothing in it caught, shows
// "Application Error" and closes in the ordinary way, so the box said "closed". Now the error itself is noted (Watch).
internal static unsafe class BlackBox
{
    private const string Box = "blackbox.bin", Crashes = "crashes.tsv";
    private const int Size = 256, Magic = 0x31424C4F, TextAt = 64, TextLen = 48;   // 0 magic, 4 how it ended (CrashRule), 8 now, 16 made at; 64 inside, 112 made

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
            if (b is { Length: Size } && BitConverter.ToInt32(b, 0) == Magic && BitConverter.ToInt32(b, 4) is var end && end != CrashRule.Closed)
            {
                double now = BitConverter.ToDouble(b, 8), made = BitConverter.ToDouble(b, 16);
                string inside = Text(b, TextAt), last = Text(b, TextAt + TextLen);
                suspect = CrashRule.Suspect(end, inside, last, now - made);
                Out.Line($"blackbox: the last session ended {(end == CrashRule.Error ? "with an error of FM's own" : "without FM closing")}, {now:0} s in; {(inside == null ? "Outlier was not at work" : "inside " + inside)}; "
                    + $"{(last == null ? "no page put up" : $"{last} put up its page {now - made:0.00} s before")}; {(suspect == null ? "no part of Outlier's suspected" : CrashRule.Pages.Contains(suspect) ? suspect + " is left to FM this time" : suspect + " is suspected: left out after a second time")}");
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
    private static byte* Open => !_failed ? _p : null;      // after an error of FM's the box stays as it was then
    private static bool _failed;
    private static double _since, _last;

    public static void Frame(double now)
    {
        if (_from < 0) { _from = now; Watch(); }
        if (_failed)
        {
            // FM is still running ten seconds of frames later: it took the error for a small one after all
            _since += Math.Min(now - _last, 0.05);
            if (_since > 10 && _p != null) { _failed = false; *(int*)(_p + 4) = CrashRule.Gone; _p[TextAt] = 0; Out.Line("blackbox: FM went on after that error"); }
        }
        _last = now;
        if (Open != null) *(double*)(_p + 8) = now - _from;
    }
    public static void In(string part) { if (Open != null) Put(TextAt, part); }
    public static void Done() { if (Open != null) _p[TextAt] = 0; }

    // A page of Outlier's is about to be put up, or drawn again. Said before anything of it is made: pages are also put up from
    // FM's own calls, where no part is at work. (Up to 0.11.0 a part that took a millisecond counted, and reading ahead does.)
    public static void Made(string page)
    {
        if (Open == null) return;
        Put(TextAt + TextLen, page);
        *(double*)(_p + 16) = *(double*)(_p + 8);
    }

    // ---- FM's own errors ----
    private static Application.LogCallback _heard;          // kept: FM's side holds only its own half
    private static int _told, _errorAt = -10;
    private static bool _closing;

    private static void Watch()
    {
        try
        {
            _heard = DelegateSupport.ConvertDelegate<Application.LogCallback>(new Action<string, string, LogType>(Heard));
            Application.add_logMessageReceived(_heard);
        }
        catch (Exception e) { Out.Line("blackbox: FM's errors are not heard: " + Settings.FirstLine(e.Message)); }
    }

    private static void Heard(string what, string where, LogType kind)
    {
        if (_closing) return;                               // what fails while FM shuts down didn't close it
        try
        {
            // a fault in FM's own C++ part: FM says so as an ordinary error and closes at once (Closed looks at the frame)
            if (kind == LogType.Error) { _errorAt = Time.frameCount; return; }
            if (kind != LogType.Exception) return;
            if (!_failed && _p != null) { *(int*)(_p + 4) = CrashRule.Error; _failed = true; _since = 0; }
            if (_told++ < 3) Out.Line("blackbox: an error of FM's own, which can close it: " + Settings.FirstLine(what));
        }
        catch { }
    }

    // FM closes in the ordinary way, or because of an error it wrote down this very moment
    public static void Closed()
    {
        _closing = true;
        if (Open != null) *(int*)(_p + 4) = CrashRule.Closing(Time.frameCount - _errorAt);
    }
}
