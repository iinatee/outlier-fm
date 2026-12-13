using System;
using System.IO;
using BepInEx;

namespace Outlier.Probe;

// Writes probe results to BepInEx\outlier-probe\. probe.log mirrors the
// BepInEx log lines; other files hold larger dumps.
internal static class Out
{
    public static string Dir;

    public static void Start()
    {
        Dir = Path.Combine(Paths.BepInExRootPath, "outlier-probe");
        Directory.CreateDirectory(Dir);
        File.WriteAllText(Path.Combine(Dir, "probe.log"), $"Outlier Probe {Plugin.Version} {DateTime.Now:yyyy-MM-dd HH:mm:ss}\n");
    }

    public static void Line(string s)
    {
        Plugin.L.LogInfo(s);
        try { File.AppendAllText(Path.Combine(Dir, "probe.log"), $"[{DateTime.Now:HH:mm:ss.fff}] {s}\n"); }
        catch { }
    }

    public static void File_(string name, string text)
    {
        try { File.WriteAllText(Path.Combine(Dir, name), text); }
        catch (Exception e) { Line($"could not write {name}: {e.Message}"); }
    }
}
