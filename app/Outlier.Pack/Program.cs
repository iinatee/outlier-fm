using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Outlier.App;

// Makes payload.zip, which the app carries: what Outlier changes in each of FM's files (never the files themselves), the
// skin folder, the plugin, and release.json with the SHA-256 of everything before and after.
//   dotnet run --project app/Outlier.Pack -- <version> <FM's originals> <Outlier.dll> <FM version> <payload.zip>,
// then for each screen shape: <shape> <Outlier's bundles> <skin folder>. The first shape is carried whole, of another only what differs.
internal static class Program
{
    static string Sha(byte[] b) => Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();

    // the style sheets without their comments, which are working notes
    static byte[] Plain(string file) => file.EndsWith(".uss")
        ? Encoding.UTF8.GetBytes(Regex.Replace(Regex.Replace(File.ReadAllText(file), @"/\*.*?\*/", "", RegexOptions.Singleline), @"(?m)^[ \t]*\r?\n", ""))
        : File.ReadAllBytes(file);

    static int Main(string[] a)
    {
        string version = a[0], originals = a[1], plugin = a[2], fm = a[3], to = a[4];
        var shapes = new SortedDictionary<string, object>(StringComparer.Ordinal); var changes = new Dictionary<string, string>(); var skinHas = new Dictionary<string, string>();
        var dll = File.ReadAllBytes(plugin);
        var has = Regex.Match(Encoding.Latin1.GetString(dll), "\x07Outlier.(\\d+\\.\\d+\\.\\d+)", RegexOptions.Singleline).Groups[1].Value;
        if (has != version) { Console.Error.WriteLine($"Outlier.dll is {has}, not {version}"); return 1; }
        File.Delete(to);
        using var zip = ZipFile.Open(to, ZipArchiveMode.Create);
        void Add(string name, byte[] data)
        {
            var e = zip.CreateEntry(name, CompressionLevel.SmallestSize);
            e.LastWriteTime = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
            using var s = e.Open(); s.Write(data);
        }
        for (int at = 5; at < a.Length; at += 3)
        {
            string shape = a[at], bundles = a[at + 1], skin = a[at + 2], tail = at == 5 ? "" : "-" + shape.Replace(':', 'x');
            var files = new SortedDictionary<string, object>(StringComparer.Ordinal); int more = 0; long size = 0;
            void Carry(string name, byte[] data) { Add(name, data); more++; size += data.Length; }
            foreach (var path in Directory.GetFiles(bundles, "*.bundle").Append(Path.Combine(bundles, "catalog.bin")).OrderBy(p => p, StringComparer.Ordinal))
            {
                string name = Path.GetFileName(path);
                byte[] before = File.ReadAllBytes(Path.Combine(originals, name)), ours = File.ReadAllBytes(path);
                byte[] delta = Delta.Make(before, ours), after = Delta.Apply(before, delta);
                bool right = Bundle.Is(ours) ? Bundle.Read(after).Data.AsSpan().SequenceEqual(Bundle.Read(ours).Data) : after.AsSpan().SequenceEqual(ours);
                if (!right) { Console.Error.WriteLine($"{shape} {name}: the change doesn't give Outlier's file"); return 1; }
                if (!changes.TryGetValue(name + Sha(delta), out string change)) { changes[name + Sha(delta)] = change = "changes" + tail + "/" + name; Carry(change, delta); }
                files[name] = new { before = Sha(before), after = Sha(after), change };
            }
            var its = Directory.GetFiles(skin, "*", SearchOption.AllDirectories).ToDictionary(f => Path.GetRelativePath(skin, f).Replace('\\', '/'), Plain);
            if (skinHas.Keys.Any(k => !its.ContainsKey(k))) { Console.Error.WriteLine($"{shape}: its skin lacks a file of the first shape's"); return 1; }
            foreach (var f in its.OrderBy(f => f.Key, StringComparer.Ordinal))
            {
                if (skinHas.TryGetValue(f.Key, out string sha) && sha == Sha(f.Value)) continue;
                if (at == 5) skinHas[f.Key] = Sha(f.Value);
                Carry("skin" + tail + "/" + f.Key, f.Value);
            }
            Console.WriteLine($"{shape}: {files.Count} files of FM's, {its.Count} of the skin; carried for it {more}, {size:N0} bytes");
            shapes[shape] = files;
        }
        Add("Outlier.dll", dll);
        Add("release.json", Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { version, fm, plugin = Sha(dll), shapes }, new JsonSerializerOptions { WriteIndented = true })));
        return 0;
    }
}
