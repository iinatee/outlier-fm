using System;
using System.Collections.Generic;
using System.IO;

namespace Outlier.App
{
    /// <summary>A set of file changes that all happen or none do. What each file was is kept first; if anything fails,
    /// or the PC goes off halfway, everything is put back (at once, or when the app is next opened).</summary>
    public sealed class Changes
    {
        readonly string _undo;
        readonly List<KeyValuePair<string, byte[]>> _list = new List<KeyValuePair<string, byte[]>>();

        public Changes(string undoFolder) { _undo = undoFolder; }
        public int Count { get { return _list.Count; } }
        public void Write(string path, byte[] data) { _list.Add(new KeyValuePair<string, byte[]>(path, data)); }
        public void Remove(string path) { if (File.Exists(path)) _list.Add(new KeyValuePair<string, byte[]>(path, null)); }

        public void Apply(Action<int, int> progress)
        {
            if (Directory.Exists(_undo)) Directory.Delete(_undo, true);
            Directory.CreateDirectory(_undo);
            var lines = new List<string>();
            for (int i = 0; i < _list.Count; i++)
            {
                string path = _list[i].Key; bool was = File.Exists(path);
                if (was) File.Copy(path, Path.Combine(_undo, i.ToString()));
                lines.Add((was ? "was " : "new ") + path);
            }
            File.WriteAllLines(Journal(_undo), lines);                      // from here a stop halfway is put back
            try
            {
                for (int i = 0; i < _list.Count; i++)
                {
                    string path = _list[i].Key; byte[] data = _list[i].Value;
                    if (data == null) { File.Delete(path); Prune(Path.GetDirectoryName(path)); }
                    else
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(path));
                        string temp = path + ".outlier-new";
                        using (var f = new FileStream(temp, FileMode.Create)) { f.Write(data, 0, data.Length); f.Flush(true); }
                        if (File.Exists(path)) File.Delete(path);
                        File.Move(temp, path);
                    }
                    if (progress != null) progress(i + 1, _list.Count);
                }
            }
            catch { PutBack(_undo); throw; }
            File.Delete(Journal(_undo));
            try { Directory.Delete(_undo, true); } catch (IOException) { }
        }

        static string Journal(string undo) { return Path.Combine(undo, "journal.txt"); }

        /// <summary>Puts everything back from an unfinished set of changes. True when there was one.</summary>
        public static bool PutBack(string undo)
        {
            if (!File.Exists(Journal(undo))) return false;
            string[] lines = File.ReadAllLines(Journal(undo));
            for (int i = lines.Length - 1; i >= 0; i--)
            {
                string path = lines[i].Substring(4);
                if (File.Exists(path + ".outlier-new")) File.Delete(path + ".outlier-new");
                if (lines[i].StartsWith("was ")) { Directory.CreateDirectory(Path.GetDirectoryName(path)); File.Copy(Path.Combine(undo, i.ToString()), path, true); }
                else if (File.Exists(path)) { File.Delete(path); Prune(Path.GetDirectoryName(path)); }
            }
            File.Delete(Journal(undo));
            Directory.Delete(undo, true);
            return true;
        }

        /// <summary>Removes a folder that is now empty, and the empty ones above it.</summary>
        public static void Prune(string folder)
        {
            while (Directory.Exists(folder) && Directory.GetFileSystemEntries(folder).Length == 0) { Directory.Delete(folder); folder = Path.GetDirectoryName(folder); }
        }
    }
}
