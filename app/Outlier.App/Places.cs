using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Outlier.App
{
    /// <summary>Where FM and its skins are, whether it runs, and BepInEx's download.</summary>
    static class Places
    {
        const string Game = "Football Manager 27";

        public static string Skins
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Sports Interactive", Game, "skins"); }
        }

        public static bool IsGame(string folder)
        {
            return File.Exists(Path.Combine(folder, "fm.exe")) && Directory.Exists(Path.Combine(folder, "fm_Data", "StreamingAssets", "aa", "StandaloneWindows64"));
        }

        public static string FindGame()
        {
            var libs = new List<string>();
            foreach (var k in new[] { @"HKEY_CURRENT_USER\Software\Valve\Steam|SteamPath", @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam|InstallPath" })
            {
                var p = Registry.GetValue(k.Split('|')[0], k.Split('|')[1], null) as string;
                if (p != null) libs.Add(p.Replace('/', '\\'));
            }
            libs.Add(@"C:\Program Files (x86)\Steam");
            foreach (string s in libs.ToList())
            {
                string vdf = Path.Combine(s, "steamapps", "libraryfolders.vdf");
                if (File.Exists(vdf)) foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\"")) libs.Add(m.Groups[1].Value.Replace(@"\\", @"\"));
            }
            return libs.Select(l => Path.Combine(l, "steamapps", "common", Game)).FirstOrDefault(IsGame);
        }

        public static bool FmRuns()
        {
            var p = Process.GetProcessesByName("fm");
            foreach (var x in p) x.Dispose();
            return p.Length > 0;
        }

        public static byte[] BepInEx(Action<double> progress)
        {
            try
            {
                var ask = (HttpWebRequest)WebRequest.Create(Loader.Url);
                ask.UserAgent = "Outlier"; ask.Timeout = ask.ReadWriteTimeout = 30000;
                using (var answer = ask.GetResponse()) using (var s = answer.GetResponseStream()) using (var m = new MemoryStream())
                {
                    var b = new byte[81920]; int n;
                    while ((n = s.Read(b, 0, b.Length)) > 0) { m.Write(b, 0, n); if (answer.ContentLength > 0) progress((double)m.Length / answer.ContentLength); }
                    return m.ToArray();
                }
            }
            catch (Exception e) when (e is WebException || e is IOException)
            {
                throw new Stop("BepInEx couldn't be downloaded, so nothing was changed. Check your internet connection and try again.");
            }
        }
    }
}
