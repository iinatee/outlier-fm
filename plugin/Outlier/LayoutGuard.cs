using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Outlier;

// The owner 14 Dec 20:26 ("Yes" to moving saved match layouts aside each time FM starts).
// When a tile is swapped through a tile drop-down on a match screen, FM writes the whole layout to
// <persistentDataPath>\CustomGridCompositions, and from then on that saved copy replaces Outlier's match layout
// (seen 19:35 and 19:37 on 14 Dec). At every FM start, before FM builds any grid, the plugin MOVES only the saved
// copies of the match layouts Outlier replaces into a new timestamped folder under skins\outlier-backup\.
// Nothing is deleted or overwritten, other saved layouts are left alone, and every move is logged.
// A swap therefore lasts until FM restarts. Plain System.IO with no Unity types, so it is tested offline.
internal static class LayoutGuard
{
    // The compositions matchday.py replaces, at any breakpoint or variant: MatchExperienceHuman (and -NoLeague),
    // HalfTimeTeamReportHuman, FullTimeTeamReportHuman, PastMatchTeamReport and PastMatchTeamReportHuman; and the Data Hub's Last
    // Match (lastmatch.py), of which FM had saved a copy with 0.19.0's arrangement in the owner's log of 23 Dec 2026.
    // FM names the files <Composition>GridComposition-<Breakpoint>[-<Variant>], without an extension.
    internal static readonly Regex MatchLayout = new(
        @"^(MatchExperienceHuman|HalfTimeTeamReportHuman|FullTimeTeamReportHuman|PastMatchTeamReport(Human)?|DataHubLastMatchKeyFindings)GridComposition(-[A-Za-z0-9]+)*(\.[A-Za-z0-9]+)?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    internal static bool IsMatchLayout(string fileName) => !string.IsNullOrEmpty(fileName) && MatchLayout.IsMatch(fileName);

    internal const string Note = "moved-by-Outlier.txt";

    // Moves the saved match layouts in customDir into a new folder under backupRoot. Returns how many were moved.
    internal static int Run(string customDir, string backupRoot, DateTime now, Action<string> log)
    {
        if (string.IsNullOrEmpty(customDir) || !Directory.Exists(customDir))
        {
            log($"guard: no saved layouts folder at {customDir ?? "(unknown)"}; nothing to move");
            return 0;
        }
        string[] all;
        try { all = Directory.GetFiles(customDir); }
        catch (Exception e) { log($"guard: could not list {customDir}: {e.Message}; nothing moved"); return 0; }

        var match = all.Where(f => IsMatchLayout(Path.GetFileName(f)))
                       .OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToArray();
        int others = all.Length - match.Length;
        if (match.Length == 0)
        {
            log($"guard: no saved match layouts in {customDir} ({others} other saved layout(s) left alone)");
            return 0;
        }
        if (string.IsNullOrEmpty(backupRoot) || !Directory.Exists(backupRoot))
        {
            log($"guard: {match.Length} saved match layout(s) found but the backup folder {backupRoot ?? "(unknown)"} " +
                "does not exist; left in place, so they replace Outlier's match layouts this session");
            return 0;
        }

        string stamp = $"CustomGridCompositions-{now:yyyy-MM-dd-HHmmss}";
        string dest = Path.Combine(backupRoot, stamp);
        for (int n = 2; Directory.Exists(dest) || File.Exists(dest); n++)
            dest = Path.Combine(backupRoot, $"{stamp}-{n}");
        try { Directory.CreateDirectory(dest); }
        catch (Exception e)
        {
            log($"guard: could not create {dest}: {e.Message}; {match.Length} saved match layout(s) left in place");
            return 0;
        }

        var moved = new List<string>();
        var failed = new List<string>();
        var unchecked_ = new List<string>();
        foreach (var src in match)
        {
            string name = Path.GetFileName(src), dst = Path.Combine(dest, name);
            byte[] before;
            string sha;
            try
            {
                before = File.ReadAllBytes(src);
                sha = Sha(before);
                // dest is a new folder, so nothing can be overwritten; on one drive this is a rename
                File.Move(src, dst, false);
            }
            catch (Exception e)
            {
                failed.Add(name);
                log($"guard: could not move {name}: {e.Message}; left in place");
                continue;
            }
            // 0.7.78 (code sweep 18 Dec): the check has its own try. A read-back that failed used to log "left in place"
            // for a file that had been moved.
            bool ok;
            try { ok = !File.Exists(src) && File.Exists(dst) && Sha(File.ReadAllBytes(dst)) == sha; }
            catch (Exception e)
            {
                unchecked_.Add(name);
                log($"guard: moved {name} to {dest}, but the copy could not be read back to check it: {e.Message}");
                continue;
            }
            if (!ok)
            {
                failed.Add(name);
                log($"guard: WARNING {name}: after the move the copy in {dest} does not match the original " +
                    $"(source still there: {File.Exists(src)})");
                continue;
            }
            moved.Add(name);
            log($"guard: moved {name} ({before.Length} bytes, sha256 {sha.Substring(0, 12)}) from {customDir} to {dest}");
        }

        try
        {
            var sb = new StringBuilder();
            sb.AppendLine($"The Outlier plugin moved these saved match layouts here when Football Manager started ({now:yyyy-MM-dd HH:mm:ss}).");
            sb.AppendLine("FM saves a whole match layout after a tile is swapped on a match screen, and that saved copy replaces Outlier's match layout.");
            sb.AppendLine($"From: {customDir}");
            foreach (var m in moved) sb.AppendLine("Moved: " + m);
            foreach (var u in unchecked_) sb.AppendLine("Moved (the copy could not be read back to check it): " + u);
            foreach (var f in failed) sb.AppendLine("Not moved, or the copy did not match (see the log): " + f);
            sb.AppendLine("Nothing was deleted. To use one again, close FM and copy it back into the folder above;");
            sb.AppendLine("the plugin moves saved match layouts aside again at the next start while this guard is in place.");
            File.WriteAllText(Path.Combine(dest, Note), sb.ToString());
        }
        catch (Exception e) { log($"guard: could not write {Note}: {e.Message}"); }

        log($"guard: {moved.Count + unchecked_.Count} of {match.Length} saved match layout(s) moved aside to {dest}" +
            $"{(unchecked_.Count > 0 ? $" ({unchecked_.Count} not read back)" : "")}{(failed.Count > 0 ? $", {failed.Count} not moved or not matching" : "")}; {others} other saved layout(s) left alone");
        return moved.Count + unchecked_.Count;
    }

    private static string Sha(byte[] b) => Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
}
