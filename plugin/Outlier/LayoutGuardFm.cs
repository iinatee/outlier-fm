using System;
using System.IO;
using HarmonyLib;
using UnityEngine;

namespace Outlier;

// FM side of LayoutGuard (Nathan 14 Dec 20:26). AtStart runs the move at plugin load, before FM builds any grid.
// Two log-only postfixes check it in the game: when FM's GridLayoutManager starts, the log names FM's own saved
// layouts folder and says whether it is the folder the guard used (if it differs, the guard runs on FM's folder
// too); and every custom layout FM saves during the session is logged. Neither changes what FM does.
internal static class LayoutGuardFm
{
    private static string _dir;
    private static bool _checked;
    private static int _saves;

    public static void AtStart()
    {
        _dir = CustomDir(out string how);
        string backup = BackupRoot();
        Out.Line($"guard: saved layouts folder {_dir} ({how}); backup folder {backup}");
        LayoutGuard.Run(_dir, backup, DateTime.Now, Out.Line);
    }

    private static string CustomDir(out string how)
    {
        try
        {
            string p = Application.persistentDataPath;
            if (!string.IsNullOrEmpty(p)) { how = "Unity persistentDataPath"; return Path.Combine(p, "CustomGridCompositions"); }
        }
        catch { }
        how = "LocalLow fallback";
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(Path.GetDirectoryName(local) ?? local, "LocalLow", "Sports Interactive", "Football Manager 27",
            "CustomGridCompositions");
    }

    // The installer's backup folder (it holds state.json), beside the skin in FM's user folder.
    private static string BackupRoot() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "Sports Interactive", "Football Manager 27", "skins", "outlier-backup");

    public static void Install(Harmony h)
    {
        h.Patch(AccessTools.Method(typeof(SI.Bindable.GridLayoutManager), nameof(SI.Bindable.GridLayoutManager.Run)),
            postfix: new HarmonyMethod(typeof(LayoutGuardFm), nameof(RunPostfix)));
        h.Patch(AccessTools.Method(typeof(SI.Bindable.GridLayoutManager), nameof(SI.Bindable.GridLayoutManager.SaveCustomComposition)),
            postfix: new HarmonyMethod(typeof(LayoutGuardFm), nameof(SavePostfix)));
    }

    private static void RunPostfix(SI.Bindable.GridLayoutManager __instance)
    {
        try
        {
            if (_checked || __instance == null) return;
            _checked = true;
            string fm = __instance.CustomCompositionDirectoryPath;
            bool same = Same(fm, _dir);
            Out.Line($"guard: FM's layout manager started; FM's saved layouts folder is {fm} " +
                     $"({(same ? "the folder the guard used" : "NOT the folder the guard used")})");
            if (!same && !string.IsNullOrEmpty(fm)) LayoutGuard.Run(fm, BackupRoot(), DateTime.Now, Out.Line);
        }
        catch (Exception e) { Out.Line("guard: could not read FM's saved layouts folder: " + e.Message); }
    }

    private static void SavePostfix(SI.UI.GridComposition __0)
    {
        try
        {
            if (_saves++ >= 30) return;
            string name = __0 == null ? "(none)" : __0.name;
            bool match = name.StartsWith("MatchExperienceHuman", StringComparison.OrdinalIgnoreCase)
                         || name.StartsWith("HalfTimeTeamReportHuman", StringComparison.OrdinalIgnoreCase)
                         || name.StartsWith("FullTimeTeamReportHuman", StringComparison.OrdinalIgnoreCase)
                         || name.StartsWith("PastMatchTeamReport", StringComparison.OrdinalIgnoreCase);
            Out.Line($"guard: FM saved a custom layout {name}" +
                     (match ? " (a match layout: it applies until FM restarts, then the guard moves it aside)" : " (not a match layout: left alone)"));
        }
        catch { }
    }

    private static bool Same(string a, string b)
    {
        if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return false;
        try
        {
            string na = Path.GetFullPath(a).TrimEnd('\\', '/'), nb = Path.GetFullPath(b).TrimEnd('\\', '/');
            return string.Equals(na, nb, StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }
}
