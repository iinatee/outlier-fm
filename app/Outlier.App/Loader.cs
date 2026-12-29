using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Outlier.App
{
    /// <summary>BepInEx, which runs the plugin in FM: where it is, which one it is, what else uses it.</summary>
    public static class Loader
    {
        public const string Version = "6.0.0-be.791";
        public const string Url = "https://builds.bepinex.dev/projects/bepinex_be/791/BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.791%2Bb782da4.zip";
        public const string Sha256 = "bb1c510909b69522733791f3a0817a487379a52da6468a492f1c9c19b3ec6f9a";
        const string Main = "BepInEx.Unity.IL2CPP.dll";
        /// <summary>What makes FM start BepInEx.</summary>
        public static readonly string[] Starters = { "winhttp.dll", "doorstop_config.ini" };
        /// <summary>Made by BepInEx itself while FM runs.</summary>
        public static readonly string[] MadeFolders = { "interop", "cache", "unity-libs" }, MadeFiles = { "LogOutput.log", "ErrorLog.log", "config/BepInEx.cfg" };
        /// <summary>What the plugin keeps for its user in outlier-probe: the Data Hub's graphs, tactic abilities, rating and competition colours.</summary>
        public static readonly string[] Kept = { "datahub-graphs.txt", "datahub-none.txt", "tacticstars.txt", "ratings.txt", "compcolours.tsv" };
        /// <summary>BepInEx's own window stays away; it adds its other settings to this file, and still writes its log.</summary>
        public const string Quiet = "[Logging.Console]\r\n\r\nEnabled = false\r\n";

        /// <summary>News and Player Database stay loaded as Squad and Tactics do: the plugin of 0.54.0 has that off until it is switched on.
        /// The plugin adds its other settings. MorePagesKeptBy says that the app chose it, not the person.</summary>
        public const string Start = "[Views]\r\n\r\nMorePagesKept = true\r\n\r\n[App]\r\n\r\nMorePagesKeptBy = 0.54.0\r\n";

        /// <summary>The plugin's settings with that in them, or null when the person's own already say it, either way.</summary>
        public static byte[] Started(byte[] settings)
        {
            byte[] start = Encoding.ASCII.GetBytes(Start);
            if (settings == null) return start;
            if (Regex.IsMatch(Encoding.UTF8.GetString(settings), @"(?m)^\s*MorePagesKept\s*=")) return null;
            return settings.Concat(Encoding.ASCII.GetBytes("\r\n")).Concat(start).ToArray();
        }

        /// <summary>The BepInEx folder FM starts, or null.</summary>
        public static string Find(string game)
        {
            string ini = Path.Combine(game, Starters[1]), dll = Path.Combine(game, Starters[0]);
            if (!File.Exists(ini))
            {
                if (File.Exists(dll)) throw new Stop("Another add-on's winhttp.dll is in FM's folder. Remove that add-on first.");
                return null;
            }
            var m = Regex.Match(File.ReadAllText(ini), @"(?m)^\s*target_assembly\s*=\s*(.+?)\s*$");
            if (!m.Success || !File.Exists(dll)) return null;
            string target = Path.Combine(game, m.Groups[1].Value.Replace('\\', Path.DirectorySeparatorChar));
            if (Path.GetFileName(target) != Main || !File.Exists(target)) return null;
            return Path.GetDirectoryName(Path.GetDirectoryName(target));
        }

        public static string VersionOf(string root)
        {
            string core = Path.Combine(root, "core", "BepInEx.Core.dll");
            if (!File.Exists(core)) return null;
            var m = Regex.Match(Encoding.GetEncoding(28591).GetString(File.ReadAllBytes(core)), "P\0r\0o\0d\0u\0c\0t\0V\0e\0r\0s\0i\0o\0n\0(?:\0\0)+((?:[0-9A-Za-z.\\-]\0)+)");
            return m.Success ? m.Groups[1].Value.Replace("\0", "") : null;
        }

        public static IEnumerable<string> Dlls(string folder)
        {
            return Directory.Exists(folder) ? Directory.GetFiles(folder, "*.dll", SearchOption.AllDirectories) : new string[0];
        }

        /// <summary>Outlier's plugin, however it got there.</summary>
        public static bool IsOutlier(string path)
        {
            return string.Equals(Path.GetFileName(path), "Outlier.dll", StringComparison.OrdinalIgnoreCase)
                && Encoding.GetEncoding(28591).GetString(File.ReadAllBytes(path)).Contains("fm.outlier");
        }

        public static List<string> OtherPlugins(string root)
        {
            return Dlls(Path.Combine(root, "plugins")).Concat(Dlls(Path.Combine(root, "patchers")))
                .Where(p => !IsOutlier(p) && !string.Equals(Path.GetFileName(p), "Outlier.Probe.dll", StringComparison.OrdinalIgnoreCase))
                .Select(Path.GetFileName).ToList();
        }

        public static Dictionary<string, byte[]> Unzip(byte[] zip)
        {
            var r = new Dictionary<string, byte[]>();
            using (var z = new ZipArchive(new MemoryStream(zip)))
                foreach (var e in z.Entries.Where(e => !e.FullName.EndsWith("/")))
                    using (var s = e.Open()) using (var m = new MemoryStream()) { s.CopyTo(m); r[e.FullName] = m.ToArray(); }
            return r;
        }
    }
}
