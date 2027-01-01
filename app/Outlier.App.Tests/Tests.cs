using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using Outlier.App;

// Everything the app does, on a stand-in FM folder. With two folders and a file as arguments (FM's own files, payload.zip,
// BepInEx's zip) the same tests run on the real ones; a fourth, such as 2/4, runs only that part of them.
static class Tests
{
    static byte[] _payload, _bep; static Dictionary<string, byte[]> _own; static string _fm = "27.2.1.1", _tmp;
    static byte[] B(string s) { return Encoding.GetEncoding(28591).GetBytes(s); }
    static void Is(bool ok, string what) { if (!ok) throw new Exception(what); }

    static byte[] Zip(Dictionary<string, byte[]> files)
    {
        var m = new MemoryStream();
        using (var z = new ZipArchive(m, ZipArchiveMode.Create, true)) foreach (var f in files) using (var s = z.CreateEntry(f.Key).Open()) s.Write(f.Value, 0, f.Value.Length);
        return m.ToArray();
    }

    static byte[] Core(string v) { return B("P\0r\0o\0d\0u\0c\0t\0V\0e\0r\0s\0i\0o\0n\0\0\0\0\0" + string.Concat(v.Select(c => c + "\0")) + "\0\0"); }

    static void StandIns()
    {
        var rnd = new Random(1); var data = new byte[700000]; for (int i = 0; i < data.Length; i++) data[i] = (byte)(rnd.Next(8) == 0 ? rnd.Next(256) : i / 64);
        var frame = new MemoryStream(); byte[] start = B("UnityFS\0\0\0\0\x08" + "5.x.x\0" + "6000.3.18f1\0");
        frame.Write(new byte[] { 0, 0, 0, (byte)start.Length }, 0, 4); frame.Write(start, 0, start.Length); frame.Write(B("a folder"), 0, 8);
        var changed = data.Take(1000).Concat(B("something new")).Concat(data.Skip(1000).Take(300000)).Concat(data.Skip(400000)).ToArray(); var tall = data.Take(5000).Concat(B("for 16:9")).Concat(data.Skip(5000)).ToArray();
        byte[] own = Bundle.From(frame.ToArray(), data).Write(), ours = Bundle.From(frame.ToArray(), changed).Write();
        Is(Bundle.Read(own).Data.SequenceEqual(data), "a bundle reads back");
        _own = new Dictionary<string, byte[]> { { "ui-a.bundle", own }, { "catalog.bin", B("a catalogue with a check 1234 in it, and more after it") } };
        var after = new Dictionary<string, byte[]> { { "ui-a.bundle", ours }, { "catalog.bin", B("a catalogue with a check 0000 in it, and more after it") } };
        var p = new Dictionary<string, byte[]> { { "skin/skin.json", B("{}") }, { "skin/styles/a.uss", B("a") }, { "Outlier.dll", B("fm.outlier 0.46.3") } };
        p["skin-16x9/styles/a.uss"] = B("a for 16:9"); p["skin-16x9/styles/b.uss"] = B("b");
        var shapes = new List<string>();
        foreach (string shape in new[] { "21:9", "16:9" })
        {
            if (shape == "16:9") after["ui-a.bundle"] = Bundle.From(frame.ToArray(), tall).Write();
            var files = new List<string>();
            foreach (var f in _own)
            {
                string change = shape == "16:9" && f.Key != "catalog.bin" ? "changes-16x9/" + f.Key : "changes/" + f.Key;
                p[change] = Delta.Make(f.Value, after[f.Key]);
                files.Add("\"" + f.Key + "\":{\"before\":\"" + Engine.Sha(f.Value) + "\",\"after\":\"" + Engine.Sha(Delta.Apply(f.Value, p[change])) + "\",\"change\":\"" + change + "\"}");
            }
            shapes.Add("\"" + shape + "\":{" + string.Join(",", files) + "}");
        }
        p["release.json"] = B("{\"version\":\"0.46.3\",\"fm\":\"" + _fm + "\",\"shapes\":{" + string.Join(",", shapes) + "}}");
        _payload = Zip(p);
        _bep = Zip(new Dictionary<string, byte[]> { { "winhttp.dll", B("doorstop") }, { "doorstop_config.ini", B("target_assembly = BepInEx\\core\\BepInEx.Unity.IL2CPP.dll\r\n") },
            { "dotnet/coreclr.dll", B("clr") }, { "BepInEx/core/BepInEx.Unity.IL2CPP.dll", B("x") }, { "BepInEx/core/BepInEx.Core.dll", Core("6.0.0-be.791") } });
    }

    sealed class World
    {
        public readonly string Root = Path.Combine(_tmp, Guid.NewGuid().ToString("N")), Game, Skins; public int Downloads; public Func<byte[]> Net = () => _bep;
        public World()
        {
            Game = Path.Combine(Root, "game"); Skins = Path.Combine(Root, "skins"); Directory.CreateDirectory(Skins);
            Put(Path.Combine(Game, "fm.exe"), B("fm")); Put(Path.Combine(Game, "fm_Data", "globalgamemanagers"), B("..." + _fm + "...")); Steam();
        }
        public string In(string n) { string aa = Path.Combine(Game, "fm_Data", "StreamingAssets", "aa"); return n == "catalog.bin" ? Path.Combine(aa, n) : Path.Combine(aa, "StandaloneWindows64", n); }
        public string G(string rel) { return Path.Combine(Game, rel.Replace('/', Path.DirectorySeparatorChar)); }
        /// <summary>What Steam's file check does: FM's own files as they were, everything added left alone.</summary>
        public void Steam() { foreach (var f in _own) Put(In(f.Key), f.Value); }
        public Engine App() { return new Engine(_payload, Game, Skins, p => { Downloads++; return Net(); }, Engine.Sha(_bep)); }
        public void Install() { App().Install((s, d) => Is(d >= 0 && d <= 1, "progress " + d)); }
        public void Install(string shape) { var a = App(); a.Shape = shape; a.Install((s, d) => { }); }
        public string Uninstall() { return App().Uninstall((s, d) => { }); }
        public State Look() { string v; return App().Look(out v); }
        public string Print(string but = "\0")
        {
            return string.Join("\n", Directory.GetFiles(Root, "*", SearchOption.AllDirectories).Where(f => !f.Contains(but)).OrderBy(f => f, StringComparer.Ordinal).Select(f => f + " " + Engine.Sha(File.ReadAllBytes(f))));
        }
        public string GamePrint() { return string.Join("\n", Print().Split('\n').Where(l => l.StartsWith(Game))); }
        public void Refused(string word)
        {
            string before = Print();
            try { Install(); } catch (Stop e) { Is(e.Message.Contains(word), "said: " + e.Message); Is(Print() == before, "something was changed"); return; }
            throw new Exception("not refused");
        }
        public void ByHand()                                // a plugin put in without the app, its BepInEx in another folder
        {
            foreach (var f in Loader.Unzip(_bep)) Put(G(f.Key.Contains("/") ? "backup/" + f.Key : f.Key), f.Value);
            string ini = File.ReadAllText(G("doorstop_config.ini")).Replace("BepInEx\\core", "backup\\BepInEx\\core"); File.WriteAllText(G("doorstop_config.ini"), ini);
            Put(G("backup/BepInEx/plugins/Outlier/Outlier.dll"), B("fm.outlier older")); Put(G("backup/BepInEx/config/outlier.cfg"), B("mine"));
            Put(G("backup/BepInEx/config/BepInEx.cfg"), B("theirs")); Put(G("backup/BepInEx/outlier-probe/tacticstars.txt"), B("stars"));
            Put(G("backup/BepInEx/outlier-probe/datahub-graphs.txt"), B("graphs")); Put(G("backup/BepInEx/outlier-probe/probe.log"), B("log"));
        }
    }

    static void Put(string path, byte[] b) { Directory.CreateDirectory(Path.GetDirectoryName(path)); File.WriteAllBytes(path, b); }

    /// <summary>The person's settings as they were, and under them the one Outlier starts with.</summary>
    static bool Mine(string cfg) { return File.ReadAllText(cfg) == "mine\r\n" + Loader.Start; }

    public static void More_kept_pages_start_on_and_a_choice_of_ones_own_stays()
    {
        var w = new World(); string cfg = w.G("BepInEx/config/outlier.cfg"); w.Install(); Is(File.ReadAllText(cfg) == Loader.Start, "on in a new install");
        w.Install(); Is(File.ReadAllText(cfg) == Loader.Start, "written once"); w.Uninstall(); Is(!File.Exists(cfg), "nothing of the person's in it, so it goes");
        string own = "[Views]\n\n# MorePagesKept = is explained here\nMorePagesKept = false\n";
        w.Install(); Put(cfg, B(own)); w.Install(); Is(File.ReadAllText(cfg) == own, "a choice stays"); w.Uninstall(); Is(File.ReadAllText(cfg) == own, "also after an uninstall");
        Put(cfg, B("[Views]\n\n# MorePagesKept = is explained here\nSharpFaces = false\n")); w.Install();
        Is(File.ReadAllText(cfg) == "[Views]\n\n# MorePagesKept = is explained here\nSharpFaces = false\n\r\n" + Loader.Start, "settings of an older version, and under them the new one");
    }

    public static void New_then_uninstalled_leaves_FM_as_it_was()
    {
        var w = new World(); string before = w.GamePrint();
        Is(w.Look() == State.NotInstalled, "not installed"); w.Install(); Is(w.Look() == State.Installed, "installed: " + w.Look());
        foreach (var f in _own) Is(!File.ReadAllBytes(w.In(f.Key)).SequenceEqual(f.Value), f.Key + " is Outlier's");
        Put(w.G("BepInEx/interop/x.dll"), B("made")); Put(w.G("BepInEx/LogOutput.log"), B("log")); Is(File.ReadAllText(w.G("BepInEx/config/BepInEx.cfg")) == Loader.Quiet, "no console"); Put(w.G("BepInEx/config/BepInEx.cfg"), B("filled in by BepInEx"));
        Is(w.Uninstall() == null, "nothing to say"); Is(w.GamePrint() == before, "FM as before"); Is(w.Look() == State.NotInstalled, "gone");
        Is(!Directory.Exists(w.G("BepInEx")) && !Directory.Exists(w.G("dotnet")), "no folders left"); Is(!Directory.Exists(Path.Combine(w.Skins, "outlier")), "skin gone");
    }

    public static void Settings_stay_after_uninstall()
    {
        var w = new World(); w.Install(); Put(w.G("BepInEx/config/outlier.cfg"), B("mine")); w.Uninstall();
        Is(File.Exists(w.G("BepInEx/config/outlier.cfg")), "settings"); w.Install(); Is(Mine(w.G("BepInEx/config/outlier.cfg")), "still mine");
    }

    public static void Steams_check_then_repair_or_uninstall()
    {
        var w = new World(); string before = w.GamePrint(); w.Install(); string done = w.Print("state.json");
        w.Steam(); Is(w.Look() == State.Changed, "needs a repair"); w.Install(); Is(w.Print("state.json") == done, "as installed"); Is(w.Downloads == 1, "one download");
        w.Steam(); Is(w.Uninstall() == null, "nothing to say"); Is(w.GamePrint() == before, "FM as before");
    }

    public static void The_screen_shape_can_be_switched_and_switched_back()
    {
        var w = new World(); string before = w.GamePrint(); Is(string.Join(" ", w.App().Shapes) == "21:9 16:9", "both shapes"); Is(w.App().InstalledShape == null, "none yet");
        w.Install("21:9"); string wide = w.Print("state.json"); Put(w.G("BepInEx/config/outlier.cfg"), B("mine"));
        w.Install("16:9"); Is(w.Look() == State.Installed && w.App().InstalledShape == "16:9" && w.App().Shape == "16:9", "16:9 is in"); Is(w.Print("state.json") != wide, "other files");
        Is(w.Downloads == 1, "one download"); Is(Mine(w.G("BepInEx/config/outlier.cfg")), "settings");
        w.Steam(); Is(w.Look() == State.Changed, "needs a repair"); w.Install(); Is(w.App().InstalledShape == "16:9" && w.Look() == State.Installed, "repaired as 16:9");
        File.Delete(w.G("BepInEx/config/outlier.cfg")); w.Install("21:9"); Is(w.Print("state.json") == wide && w.App().InstalledShape == "21:9", "21:9 again, nothing of 16:9 left");
        w.Install("16:9"); Is(w.Uninstall() == null, "nothing to say"); Is(w.GamePrint() == before && !Directory.Exists(Path.Combine(w.Skins, "outlier")), "FM as before");
    }

    public static void A_plugin_put_in_by_hand_is_updated_where_it_is()
    {
        var w = new World(); w.ByHand(); Is(w.Look() == State.Older, "older"); w.Install();
        Is(w.Downloads == 0 && !Directory.Exists(w.G("BepInEx")), "its BepInEx is used"); Is(Loader.IsOutlier(w.G("backup/BepInEx/plugins/Outlier/Outlier.dll")) && w.Look() == State.Installed, "updated");
        Is(Mine(w.G("backup/BepInEx/config/outlier.cfg")), "settings");
    }

    public static void A_plugin_put_in_by_hand_is_uninstalled_and_a_new_install_takes_the_settings()
    {
        var w = new World(); w.ByHand(); w.Uninstall();
        Is(!File.Exists(w.G("winhttp.dll")) && !File.Exists(w.G("backup/BepInEx/plugins/Outlier/Outlier.dll")), "off");
        Is(File.Exists(Path.Combine(w.Skins, "outlier-backup", "bepinex-before", "doorstop_config.ini")), "kept"); Is(w.Look() == State.NotInstalled, "gone");
        w.Install(); Is(Mine(w.G("BepInEx/config/outlier.cfg")) && File.ReadAllText(w.G("BepInEx/config/BepInEx.cfg")) == Loader.Quiet, "settings taken along");
        Is(File.ReadAllText(w.G("BepInEx/outlier-probe/tacticstars.txt")) == "stars", "abilities taken along");
        Is(File.ReadAllText(w.G("BepInEx/outlier-probe/datahub-graphs.txt")) == "graphs", "the Data Hub's graphs taken along"); Is(!File.Exists(w.G("BepInEx/outlier-probe/probe.log")), "no old log");
        Is(File.Exists(w.G("backup/BepInEx/config/outlier.cfg")), "old folder stays");
    }

    public static void Second_copies_of_the_plugin_go()
    {
        var w = new World(); w.ByHand(); Put(w.G("backup/BepInEx/plugins/Outlier.dll"), B("fm.outlier")); Put(w.G("backup/BepInEx/plugins/x/Outlier.dll"), B("not ours")); w.Install();
        Is(!File.Exists(w.G("backup/BepInEx/plugins/Outlier.dll")) && File.Exists(w.G("backup/BepInEx/plugins/x/Outlier.dll")), "only ours");
    }

    public static void Other_plugins_keep_BepInEx()
    {
        var w = new World(); w.Install(); Put(w.G("BepInEx/plugins/Other.dll"), B("other")); w.Uninstall();
        Is(File.Exists(w.G("winhttp.dll")) && File.Exists(w.G("BepInEx/plugins/Other.dll")) && !Directory.Exists(w.G("BepInEx/plugins/Outlier")), "only Outlier goes");
        File.Delete(w.G("BepInEx/plugins/Other.dll")); w.Uninstall(); Is(!File.Exists(w.G("winhttp.dll")), "then all of it");
    }

    public static void What_doesnt_fit_is_refused_and_nothing_changes()
    {
        var w = new World(); Put(w.In("catalog.bin"), B("another add-on's")); w.Refused("Verify integrity"); w.Steam();
        File.Delete(w.In(_own.Keys.First())); w.Refused("Verify integrity"); w.Steam();
        Put(w.G("fm_Data/globalgamemanagers"), B("27.9.9")); w.Refused("another version"); Put(w.G("fm_Data/globalgamemanagers"), B(_fm));
        Put(w.G("winhttp.dll"), B("someone's")); w.Refused("winhttp.dll"); File.Delete(w.G("winhttp.dll"));
        Put(w.G("dotnet/coreclr.dll"), B("someone's")); w.Refused("dotnet/coreclr.dll"); File.Delete(w.G("dotnet/coreclr.dll"));
        w.Net = () => B("half a file"); w.Refused("whole"); w.Net = () => { throw new Stop("offline"); }; w.Refused("offline"); w.Net = () => _bep;
        w.ByHand(); Put(w.G("backup/BepInEx/core/BepInEx.Core.dll"), Core("6.0.0-be.700")); w.Refused("6.0.0-be.700");
    }

    public static void A_failure_halfway_puts_everything_back()
    {
        var w = new World(); Directory.CreateDirectory(w.G("BepInEx/plugins/Outlier/Outlier.dll"));       // a folder in the plugin's place
        string before = w.GamePrint();
        try { w.Install(); throw new Exception("no failure"); } catch (Stop e) { Is(e.Message.Contains("put back"), e.Message); }
        Is(w.GamePrint() == before, "FM as before"); Is(!File.Exists(Path.Combine(w.Skins, "outlier", "skin.json")), "no skin"); Is(w.Look() == State.NotInstalled, "not installed");
        Directory.Delete(w.G("BepInEx/plugins/Outlier/Outlier.dll")); w.Install(); Is(w.Look() == State.Installed, "then it works");
    }

    public static void Power_off_halfway_is_put_back_when_the_app_opens()
    {
        var w = new World(); string before = w.GamePrint(), undo = Path.Combine(w.Skins, "outlier-backup", "undo");
        var c = new Changes(undo); foreach (var f in _own) c.Write(w.In(f.Key), B("half")); c.Write(w.G("new/file"), B("x")); c.Remove(w.G("fm.exe"));
        string saved = Path.Combine(_tmp, "saved");
        c.Apply((i, n) => { if (i == n) { if (Directory.Exists(saved)) Directory.Delete(saved, true); Directory.CreateDirectory(saved); foreach (string f in Directory.GetFiles(undo)) File.Copy(f, Path.Combine(saved, Path.GetFileName(f))); } });
        Is(w.GamePrint() != before, "changed"); Directory.Move(saved, undo);                               // as if it had stopped there
        w.App(); Is(w.GamePrint() == before, "FM as before"); Is(!Directory.Exists(undo), "done");
    }

    public static void An_FM_update_is_left_alone_by_uninstall()
    {
        var w = new World(); w.Install(); foreach (var f in _own) Put(w.In(f.Key), B("FM's next version " + f.Key)); w.Refused("Verify integrity"); w.Uninstall();
        foreach (var f in _own) Is(File.ReadAllText(w.In(f.Key)).StartsWith("FM's next"), "left alone");
    }

    public static void A_lost_or_damaged_copy_is_never_put_in_the_game()
    {
        var w = new World(); w.Install(); string n = _own.Keys.First(), had = Engine.Sha(File.ReadAllBytes(w.In(n)));
        Put(Path.Combine(w.Skins, "outlier-backup", "originals", n), B("damaged"));
        Is(w.Uninstall().Contains("Verify integrity"), "says so"); Is(Engine.Sha(File.ReadAllBytes(w.In(n))) == had, "not the damaged one");
    }

    static int Main(string[] a)
    {
        _tmp = Path.Combine(Path.GetTempPath(), "outlier-app-tests-" + System.Diagnostics.Process.GetCurrentProcess().Id); if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true); Directory.CreateDirectory(_tmp);
        if (a.Length >= 3)
        {
            _payload = File.ReadAllBytes(a[1]); _bep = File.ReadAllBytes(a[2]); _fm = "27.2.1.2536568";
            _own = Directory.GetFiles(a[0]).ToDictionary(Path.GetFileName, File.ReadAllBytes);
        }
        else StandIns();
        int bad = 0, at = 0; var part = a.Length > 3 ? a[3].Split('/').Select(int.Parse).ToArray() : new[] { 1, 1 };
        foreach (var t in typeof(Tests).GetMethods(BindingFlags.Public | BindingFlags.Static).Where(t => at++ % part[1] == part[0] - 1))
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            try { t.Invoke(null, null); Console.WriteLine("ok   " + t.Name + " " + clock.ElapsedMilliseconds + " ms"); }
            catch (TargetInvocationException e) { bad++; Console.WriteLine("FAIL " + t.Name + ": " + e.InnerException); }
        }
        Directory.Delete(_tmp, true);
        Console.WriteLine(bad == 0 ? "all passed" : bad + " failed"); return bad;
    }
}
