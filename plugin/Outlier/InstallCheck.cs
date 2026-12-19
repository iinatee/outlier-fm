using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;

namespace Outlier;

// 0.7.65 (15 Dec 16:47: a Steam update to FM 27.2.1 put FM's own gameworld bundle and catalog back, and the next run
// went without Outlier's layout changes until Gate compared hashes by hand): at start, on a background thread, the
// bundles and the catalog Outlier's installer patched are hashed (about 22 MB) and compared with the installer's
// record (skins\outlier-backup\state.json). One "install:" line: all as installed, or which files are not.
internal static class InstallCheck
{
    public static void Start(string dataPath)
    {
        var t = new Thread(() => Run(dataPath)) { IsBackground = true, Name = "Outlier install check", Priority = ThreadPriority.BelowNormal };
        t.Start();
    }

    private static void Run(string data)
    {
        try
        {
            string state = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                "Sports Interactive", "Football Manager 27", "skins", "outlier-backup", "state.json");
            if (!File.Exists(state)) { Out.Line("install: no installer record (skins\\outlier-backup\\state.json); files not checked"); return; }
            string json = File.ReadAllText(state);
            string aa = Path.Combine(data, "StreamingAssets", "aa");
            var want = new List<(string Name, string Path, string Hash)>();
            var block = Regex.Match(json, "\"patched\"\\s*:\\s*\\{([^}]*)\\}");
            if (block.Success)
                foreach (Match m in Regex.Matches(block.Groups[1].Value, "\"([^\"]+)\"\\s*:\\s*\"([0-9a-f]{64})\""))
                    want.Add((m.Groups[1].Value, Path.Combine(aa, "StandaloneWindows64", m.Groups[1].Value), m.Groups[2].Value));
            var cat = Regex.Match(json, "\"catalog\"\\s*:\\s*\"([0-9a-f]{64})\"");
            if (cat.Success) want.Add(("catalog.bin", Path.Combine(aa, "catalog.bin"), cat.Groups[1].Value));
            if (want.Count == 0) { Out.Line("install: the installer record lists no patched files; nothing checked"); return; }
            var off = new List<string>();
            var sw = Stopwatch.StartNew();
            using (var sha = SHA256.Create())
                foreach (var (name, path, hash) in want)
                {
                    string got;
                    try
                    {
                        using var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                        got = Convert.ToHexString(sha.ComputeHash(f)).ToLowerInvariant();
                    }
                    catch (Exception e) { off.Add($"{name} (not readable: {e.GetType().Name})"); continue; }
                    if (got != hash) off.Add($"{Short(name)} is {got.Substring(0, 8)}, installed {hash.Substring(0, 8)}");
                }
            string updated = Regex.Match(json, "\"updated\"\\s*:\\s*\"([^\"]*)\"").Groups[1].Value;
            if (off.Count == 0)
                Out.Line($"install: all {want.Count} files Outlier patched are as installed (record of {updated}; checked in {sw.ElapsedMilliseconds} ms)");
            else
                Out.Line($"install: WARNING {off.Count} of {want.Count} files Outlier patched are not as installed (a Steam update or Verify puts FM's back; run Outlier's installer again with FM closed): {string.Join("; ", off)}");
        }
        catch (Exception e) { Out.Line("install: check failed: " + e.Message); }
    }

    // "ui-visualtreeassets_assets_gameworldvisualtreeassetpreload.bundle" -> "gameworld"
    private static string Short(string name)
    {
        string s = name.Replace(".bundle", "").Replace("ui-visualtreeassets_assets_", "").Replace("visualtreeassetpreload", "").Replace("ui-", "").Replace("_assets_all", "");
        return s.Length > 0 ? s : name;
    }
}
