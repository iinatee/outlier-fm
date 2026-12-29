using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace Outlier.App
{
    /// <summary>Why something can't go ahead, in words for the person. Nothing has been changed when it is thrown.</summary>
    public sealed class Stop : Exception { public Stop(string why) : base(why) { } }

    public enum State { NotInstalled, Installed, Older, Newer, Changed }

    /// <summary>Everything the app does to files. Rules: FM's files are touched only when each is exactly FM's own copy or
    /// Outlier's; FM's own copies are kept and checked first; a set of changes happens whole or not at all.</summary>
    public sealed class Engine
    {
        public readonly string Version, Fm;
        readonly string _game, _skins, _backup, _bepinexSha;
        readonly Dictionary<string, byte[]> _payload;
        /// <summary>Screen shape, then a file's name: its SHA-256 before and after, and where the change is.</summary>
        readonly Dictionary<string, Dictionary<string, string[]>> _shapes = new Dictionary<string, Dictionary<string, string[]>>();
        Dictionary<string, string[]> _files; string _shape;                                    // those of Shape
        readonly Func<Action<double>, byte[]> _bepinex;
        Dictionary<string, object> _st;

        public Engine(byte[] payload, string game, string skins, Func<Action<double>, byte[]> bepinex, string bepinexSha = Loader.Sha256)
        {
            _bepinexSha = bepinexSha;
            _payload = Loader.Unzip(payload); _game = game; _skins = skins; _bepinex = bepinex; _backup = Path.Combine(skins, "outlier-backup");
            var about = Json(Encoding.UTF8.GetString(_payload["release.json"]));
            Version = (string)about["version"]; Fm = (string)about["fm"];
            foreach (var s in (Dictionary<string, object>)about["shapes"])
            {
                var files = _shapes[s.Key] = new Dictionary<string, string[]>();
                foreach (var f in (Dictionary<string, object>)s.Value)
                {
                    var d = (Dictionary<string, object>)f.Value;
                    files[f.Key] = new[] { (string)d["before"], (string)d["after"], (string)d["change"] };
                }
            }
            Changes.PutBack(Undo);
            Load();
            Shape = InstalledShape ?? Shapes[0];
        }

        /// <summary>The screen shapes this app has Outlier for, 21:9 first.</summary>
        public string[] Shapes { get { return _shapes.Keys.OrderByDescending(s => s, StringComparer.Ordinal).ToArray(); } }

        /// <summary>The shape Install puts in.</summary>
        public string Shape { get { return _shape; } set { _files = _shapes[value]; _shape = value; } }

        /// <summary>The shape that is in the game now, or null.</summary>
        public string InstalledShape
        {
            get { string s = Text(_st, "aspect"); return Map("patched").Count > 0 && s != null && _shapes.ContainsKey(s) ? s : null; }
        }

        /// <summary>Whether a file in the game is one Outlier put there, for whichever shape.</summary>
        bool Ours(string name, string sha) { return sha != null && (sha == Recorded(name) || _shapes.Values.Any(s => s.ContainsKey(name) && s[name][1] == sha)); }

        string Undo { get { return Path.Combine(_backup, "undo"); } }
        string StatePath { get { return Path.Combine(_backup, "state.json"); } }
        string SkinFolder { get { return Path.Combine(_skins, "outlier"); } }
        string Original(string name) { return Path.Combine(_backup, "originals", name); }
        string InGame(string name)
        {
            string aa = Path.Combine(_game, "fm_Data", "StreamingAssets", "aa");
            return name == "catalog.bin" ? Path.Combine(aa, name) : Path.Combine(aa, "StandaloneWindows64", name);
        }

        // ---- the record of what is installed (the same file Outlier's earlier installer wrote; the plugin reads it too)
        static Dictionary<string, object> Json(string s) { return new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(s); }

        void Load()
        {
            _st = null;
            try { if (File.Exists(StatePath)) _st = Json(File.ReadAllText(StatePath)); } catch (ArgumentException) { } catch (InvalidOperationException) { }
            if (_st == null) _st = new Dictionary<string, object>();
        }

        Dictionary<string, object> Map(string key)
        {
            object o; _st.TryGetValue(key, out o);
            var m = o as Dictionary<string, object>;
            if (m == null) _st[key] = m = new Dictionary<string, object>();
            return m;
        }

        string Text(Dictionary<string, object> m, string key) { object o; return m.TryGetValue(key, out o) ? o as string : null; }

        string Recorded(string name) { return name == "catalog.bin" ? Text(_st, "catalog") : Text(Map("patched"), name); }

        byte[] StateBytes()
        {
            _st["updated"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            return new UTF8Encoding(false).GetBytes(new JavaScriptSerializer().Serialize(_st));
        }

        // ---- looking
        public static string Sha(byte[] b)
        {
            using (var s = SHA256.Create()) return BitConverter.ToString(s.ComputeHash(b)).Replace("-", "").ToLowerInvariant();
        }

        static string ShaOf(string path) { return File.Exists(path) ? Sha(File.ReadAllBytes(path)) : null; }

        string Installed { get { var p = Map("plugin"); return Text(p, "version"); } }

        public State Look(out string installed)
        {
            installed = Installed;
            string root = null; try { root = Loader.Find(_game); } catch (Stop) { }
            bool plugin = root != null && Loader.Dlls(Path.Combine(root, "plugins")).Any(Loader.IsOutlier);
            if (Map("patched").Count == 0 && Map("skin_files").Count == 0 && !plugin) return State.NotInstalled;
            if (installed == null) return State.Older;                                      // from before this app
            int c = Compare(installed, Version);
            if (c != 0) return c < 0 ? State.Older : State.Newer;
            string shape = InstalledShape ?? Shape;
            bool whole = plugin && _shapes[shape].All(f => ShaOf(InGame(f.Key)) == f.Value[1])
                && Skin(shape).All(s => ShaOf(At(SkinFolder, s.Key)) == Sha(s.Value));
            return whole ? State.Installed : State.Changed;
        }

        static int Compare(string a, string b) { return new Version(a).CompareTo(new Version(b)); }

        /// <summary>The skin folder for a shape: skin/, with the shape's own files over it.</summary>
        Dictionary<string, byte[]> Skin(string shape)
        {
            var r = _payload.Where(p => p.Key.StartsWith("skin/")).ToDictionary(p => p.Key.Substring(5), p => p.Value);
            string own = "skin-" + shape.Replace(':', 'x') + "/";
            foreach (var p in _payload.Where(p => p.Key.StartsWith(own))) r[p.Key.Substring(own.Length)] = p.Value;
            return r;
        }

        static string At(string root, string rel) { return Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar)); }
        string Rel(string path) { return path.Substring(_game.TrimEnd('\\', '/').Length + 1).Replace('\\', '/'); }

        /// <summary>FM's own copy of a file: the one in the game, or the kept one when Outlier's is in the game.</summary>
        byte[] Own(string name, string game)
        {
            string want = _files[name][0];
            if (game == want) return File.ReadAllBytes(InGame(name));
            if (Ours(name, game))
            {
                byte[] kept = File.Exists(Original(name)) ? File.ReadAllBytes(Original(name)) : null;
                if (kept != null && Sha(kept) == want) return kept;
            }
            return null;
        }

        const string Settings = "outlier.cfg";
        const string SteamCheck = "In Steam, right-click Football Manager 27, then Properties > Installed Files > Verify integrity of game files. Then try again.";

        // ---- install, update, repair: the same thing
        public void Install(Action<string, double> say) { try { Put(say); } catch { Load(); throw; } }

        void Put(Action<string, double> say)
        {
            say("Checking FM's files", 0);
            string settings = Path.Combine(_game, "fm_Data", "globalgamemanagers");
            if (!File.Exists(settings) || !Encoding.GetEncoding(28591).GetString(File.ReadAllBytes(settings)).Contains(Fm))
                throw new Stop("This Outlier is made for FM " + Fm + ", and your FM is another version. Look for a newer Outlier.");
            var own = new Dictionary<string, byte[]>(); var now = new Dictionary<string, string>();
            foreach (string n in _files.Keys) { now[n] = ShaOf(InGame(n)); own[n] = Own(n, now[n]); }
            if (own.Any(o => o.Value == null)) throw new Stop("Some of FM's files were changed by something else, or are missing. " + SteamCheck);
            string extra = Map("patched").Keys.FirstOrDefault(b => !_files.ContainsKey(b));
            if (extra != null) throw new Stop("Uninstall the Outlier you have first, then install this one.");

            string root = Loader.Find(_game);
            var ours = Map("loader");
            bool fresh = root == null; byte[] mine = null;
            if (!fresh && ours.Count == 0 && Loader.VersionOf(root) != Loader.Version)
                throw new Stop("FM has BepInEx " + (Loader.VersionOf(root) ?? "of an unknown version") + " from another add-on. Outlier needs " + Loader.Version + ".");

            var todo = new Changes(Undo);
            if (fresh)
            {
                say("Getting BepInEx, which runs Outlier in FM", 0.05);
                byte[] zip = _bepinex(p => say("Getting BepInEx, which runs Outlier in FM", 0.05 + 0.45 * p));
                if (Sha(zip) != _bepinexSha) throw new Stop("BepInEx didn't arrive whole. Nothing was changed. Please try again.");
                foreach (var f in Loader.Unzip(zip))
                {
                    string to = At(_game, f.Key), has = ShaOf(to), h = Sha(f.Value);
                    if (has != null && has != h && has != Text(ours, f.Key)) throw new Stop(f.Key + " is in FM's folder already and isn't Outlier's. Remove the add-on it belongs to first.");
                    if (has != h) todo.Write(to, f.Value);
                    if (has != h || ours.ContainsKey(f.Key)) ours[f.Key] = h;
                }
                root = Path.Combine(_game, "BepInEx");
                string cfg = Path.Combine(root, "config", "BepInEx.cfg");
                if (!File.Exists(cfg)) todo.Write(cfg, Encoding.ASCII.GetBytes(Loader.Quiet));
                string before = Text(_st, "loader_before");                                 // what a plugin put in by hand kept for its user
                if (before != null)
                    foreach (string f in new[] { "config", "outlier-probe" }.Select(d => Path.Combine(At(_game, before), d)).Where(Directory.Exists)
                             .SelectMany(Directory.GetFiles).Where(f => Loader.Kept.Contains(Path.GetFileName(f)) || Path.GetFileName(f).StartsWith("outlier")))
                    {
                        string to = Path.Combine(root, Path.GetFileName(Path.GetDirectoryName(f)), Path.GetFileName(f));
                        if (File.Exists(to)) continue;
                        byte[] kept = File.ReadAllBytes(f); todo.Write(to, kept);
                        if (Path.GetFileName(f) == Settings) mine = kept;
                    }
            }

            int done = 0;
            foreach (string n in _files.Keys)
            {
                say("Making Outlier's screens", 0.5 + 0.35 * done++ / _files.Count);
                if (now[n] != _files[n][1])
                {
                    byte[] made = Delta.Apply(own[n], _payload[_files[n][2]]);
                    if (Sha(made) != _files[n][1]) throw new Stop("Outlier's " + n + " didn't come out right. Nothing was changed. Please download the app again.");
                    todo.Write(InGame(n), made);
                }
                if (ShaOf(Original(n)) != _files[n][0]) Keep(n, own[n]);
                Map("originals")[n] = _files[n][0];
                if (n == "catalog.bin") _st["catalog"] = _files[n][1]; else Map("patched")[n] = _files[n][1];
            }
            Map("originals").Remove("catalog.bin");
            _st["catalog_original"] = _files.ContainsKey("catalog.bin") ? _files["catalog.bin"][0] : null;
            _st["catalog_unchecked"] = _files.Keys.Where(n => n != "catalog.bin").ToArray();

            var skin = Skin(Shape); var had = Map("skin_files");
            foreach (string gone in had.Keys.Where(k => !skin.ContainsKey(k)).ToList())
            {
                if (ShaOf(At(SkinFolder, gone)) == Text(had, gone)) todo.Remove(At(SkinFolder, gone));
                had.Remove(gone);
            }
            foreach (var f in skin)
            {
                string h = Sha(f.Value);
                if (ShaOf(At(SkinFolder, f.Key)) != h) todo.Write(At(SkinFolder, f.Key), f.Value);
                had[f.Key] = h;
            }

            string plugins = Path.Combine(root, "plugins"), dll = Path.Combine(plugins, "Outlier", "Outlier.dll");
            foreach (string p in Loader.Dlls(plugins).Where(p => p != dll && Loader.IsOutlier(p))) todo.Remove(p);
            byte[] plugin = _payload["Outlier.dll"];
            if (ShaOf(dll) != Sha(plugin)) todo.Write(dll, plugin);
            _st["plugin"] = new Dictionary<string, object> { { "path", Rel(dll) }, { "sha256", Sha(plugin) }, { "version", Version } };
            string set = Path.Combine(root, "config", Settings);
            byte[] started = Loader.Started(File.Exists(set) ? File.ReadAllBytes(set) : mine);
            if (started != null) todo.Write(set, started);
            _st["version"] = Version; _st["aspect"] = Shape;
            todo.Write(StatePath, StateBytes());
            Run(todo, say, 0.85);
        }

        void Keep(string name, byte[] data)
        {
            string to = Original(name), temp = to + ".new";
            Directory.CreateDirectory(Path.GetDirectoryName(to));
            using (var f = new FileStream(temp, FileMode.Create)) { f.Write(data, 0, data.Length); f.Flush(true); }
            if (ShaOf(temp) != Sha(data)) { File.Delete(temp); throw new Stop("FM's own files couldn't be kept safely. Nothing was changed. Is the disk full?"); }
            File.Delete(to); File.Move(temp, to);
        }

        // ---- uninstall
        /// <summary>Takes Outlier out. Returns what the person should know, or null.</summary>
        public string Uninstall(Action<string, double> say) { try { return Take(say); } catch { Load(); throw; } }

        string Take(Action<string, double> say)
        {
            say("Checking files", 0);
            var todo = new Changes(Undo); bool steam = false;
            foreach (string n in Map("patched").Keys.Concat(new[] { "catalog.bin" }).ToList())
            {
                string game = ShaOf(InGame(n));
                if (!Ours(n, game)) continue;         // FM's own again (an update, or Steam's check)
                string kept = ShaOf(Original(n)), was = n == "catalog.bin" ? Text(_st, "catalog_original") : Text(Map("originals"), n);
                if (kept != null && (kept == was || _files.ContainsKey(n) && kept == _files[n][0])) todo.Write(InGame(n), File.ReadAllBytes(Original(n)));
                else steam = true;
            }
            foreach (var f in Map("skin_files")) if (ShaOf(At(SkinFolder, f.Key)) == (string)f.Value) todo.Remove(At(SkinFolder, f.Key));

            string root = null; try { root = Loader.Find(_game); } catch (Stop) { }
            var ours = Map("loader"); var clean = new List<string>();
            string bep = root ?? (ours.Count > 0 ? Path.Combine(_game, "BepInEx") : null);
            if (bep != null)
            {
                foreach (string p in Loader.Dlls(Path.Combine(bep, "plugins")).Where(Loader.IsOutlier)) todo.Remove(p);
                string set = Path.Combine(bep, "config", Settings);                         // FM never ran: only what this app wrote is in it
                if (ShaOf(set) == Sha(Loader.Started(null))) todo.Remove(set);
                if (Loader.OtherPlugins(bep).Count == 0)
                {
                    if (ours.Count > 0)
                    {
                        foreach (var f in ours) if (ShaOf(At(_game, f.Key)) == (string)f.Value) todo.Remove(At(_game, f.Key));
                        clean.AddRange(Loader.MadeFolders.Concat(Loader.MadeFiles).Select(n => At(bep, n)));
                        _st.Remove("loader");
                    }
                    else                                    // put in by hand: its folder stays, FM just doesn't start it any more
                    {
                        foreach (string n in Loader.Starters)
                        {
                            todo.Write(Path.Combine(_backup, "bepinex-before", n), File.ReadAllBytes(Path.Combine(_game, n)));
                            todo.Remove(Path.Combine(_game, n));
                        }
                        _st["loader_before"] = Rel(bep);
                    }
                }
            }
            foreach (string k in new[] { "patched", "skin_files", "plugin", "catalog", "catalog_unchecked" }) _st.Remove(k);
            todo.Write(StatePath, StateBytes());
            Run(todo, say, 0.2);
            foreach (string c in clean)
                try { if (Directory.Exists(c)) Directory.Delete(c, true); else if (File.Exists(c)) File.Delete(c); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            if (bep != null) { Changes.Prune(Path.Combine(bep, "plugins")); Changes.Prune(Path.Combine(bep, "patchers")); Changes.Prune(Path.Combine(bep, "config")); Changes.Prune(bep); }
            return steam ? "The kept copy of some FM files is missing. " + SteamCheck.Replace(" Then try again.", "") : null;
        }

        void Run(Changes todo, Action<string, double> say, double from)
        {
            try { todo.Apply((i, n) => say("Putting files in place", from + (1 - from) * i / n)); }
            catch (UnauthorizedAccessException) { throw new Stop("Windows didn't allow a file to be changed, so everything was put back. Close FM and try again, or run this app as administrator."); }
            catch (IOException e) { throw new Stop("A file couldn't be written, so everything was put back. " + e.Message); }
        }
    }
}
