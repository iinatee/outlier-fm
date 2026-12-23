using System.Collections.Generic;
using System;
using System.Collections.Concurrent;
using System.IO;
using System.Text;
using System.Threading;
using BepInEx;

namespace Outlier;

// Writes probe results to BepInEx\outlier-probe\. probe.log mirrors the
// BepInEx log lines; other files hold larger dumps.
// 0.7.56 (Nathan 19:34 occasional stutter): no file is touched on the game's thread any more. Lines and files are
// queued and written by one background thread (a disk or antivirus pause can no longer hold a frame).
internal static class Out
{
    public static string Dir;
    private static readonly ConcurrentQueue<(string File, string Text, bool Append)> Q = new();
    private static readonly AutoResetEvent Wake = new(false);
    private static Thread _writer;
    private const int Kept = 5;       // earlier sessions' logs: probe-1.log is the last one's

    public static void Start()
    {
        Dir = Path.Combine(Paths.BepInExRootPath, "outlier-probe");
        Directory.CreateDirectory(Dir);
        // the last sessions' logs stay: after FM closed by itself the next start wrote over the one that told of it (0.10.22)
        try { for (int i = Kept; i > 0; i--) { string from = Path.Combine(Dir, i == 1 ? "probe.log" : $"probe-{i - 1}.log"); if (File.Exists(from)) File.Move(from, Path.Combine(Dir, $"probe-{i}.log"), true); } } catch { }
        File.WriteAllText(Path.Combine(Dir, "probe.log"), $"Outlier Probe {Plugin.Version} {DateTime.Now:yyyy-MM-dd HH:mm:ss}\n");
        _writer = new Thread(Write) { IsBackground = true, Name = "Outlier log writer", Priority = ThreadPriority.BelowNormal };
        _writer.Start();
    }

    private static void Write()
    {
        var sb = new StringBuilder();
        while (true)
        {
            Wake.WaitOne(500);
            try
            {
                // consecutive appends to probe.log go out in one write
                while (Q.TryDequeue(out var w))
                {
                    if (w.Append && w.File == "probe.log")
                    {
                        sb.Append(w.Text);
                        if (Q.TryPeek(out var nx) && nx.Append && nx.File == "probe.log") continue;
                        Do(w.File, sb.ToString(), true);
                        sb.Clear();
                    }
                    else Do(w.File, w.Text, w.Append);
                }
            }
            catch { }
        }
    }

    private static int _writeErrors;   // the writer thread only

    private static void Do(string name, string text, bool append)
    {
        try
        {
            var p = Path.IsPathRooted(name) ? name : Path.Combine(Dir, name);
            if (append) File.AppendAllText(p, text); else File.WriteAllText(p, text);
        }
        catch (Exception e) { if (_writeErrors++ < 6) Plugin.L.LogInfo($"could not write {name}: {e.Message}"); }   // 0.7.78: capped (a locked file failed every line)
    }

    // 0.8.1 (WTS idea 25): with [Privacy] NamesInLogs false (the default) every log line has the names Outlier has read
    // (league players, short forms, teams; the squad) taken out, and dumps of FM's screens and the league sample file
    // are not written. Nathan's test runs set it true in outlier.cfg.
    public static bool Names = true;
    private static volatile string[] _private = System.Array.Empty<string>();
    private static readonly HashSet<string> PrivateSet = new();
    public static void AddPrivate(IEnumerable<string> names)
    {
        if (Names) return;
        lock (PrivateSet)
        {
            int before = PrivateSet.Count;
            foreach (var n in names) if (!string.IsNullOrWhiteSpace(n)) PrivateSet.Add(n.Trim());
            if (PrivateSet.Count != before) _private = Guards.NameList(PrivateSet);
        }
    }

    public static void Line(string s)
    {
        if (!Names) s = Guards.Scrub(s, _private);
        Plugin.L.LogInfo(s);
        Q.Enqueue(("probe.log", $"[{DateTime.Now:HH:mm:ss.fff}] {s}\n", true));
        Wake.Set();
    }

    public static void File_(string name, string text)
    {
        Q.Enqueue((name, text, false));
        Wake.Set();
    }

    public static void Append(string path, string text)
    {
        Q.Enqueue((path, text, true));
        Wake.Set();
    }
}
