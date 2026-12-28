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
//   dotnet run --project app/Outlier.Pack -- <version> <FM's originals> <Outlier's bundles> <skin folder> <Outlier.dll> <FM version> <payload.zip>
internal static class Program
{
    static string Sha(byte[] b) => Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();

    // the style sheets without their comments, which are working notes
    static byte[] Plain(string file) => file.EndsWith(".uss")
        ? Encoding.UTF8.GetBytes(Regex.Replace(Regex.Replace(File.ReadAllText(file), @"/\*.*?\*/", "", RegexOptions.Singleline), @"(?m)^[ \t]*\r?\n", ""))
        : File.ReadAllBytes(file);

    static int Main(string[] a)
    {
        string version = a[0], originals = a[1], bundles = a[2], skin = a[3], plugin = a[4], fm = a[5], to = a[6];
        var files = new SortedDictionary<string, object>(StringComparer.Ordinal);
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
        foreach (var path in Directory.GetFiles(bundles, "*.bundle").Append(Path.Combine(bundles, "catalog.bin")).OrderBy(p => p, StringComparer.Ordinal))
        {
            string name = Path.GetFileName(path);
            byte[] before = File.ReadAllBytes(Path.Combine(originals, name)), ours = File.ReadAllBytes(path);
            byte[] delta = Delta.Make(before, ours), after = Delta.Apply(before, delta);
            bool right = Bundle.Is(ours) ? Bundle.Read(after).Data.AsSpan().SequenceEqual(Bundle.Read(ours).Data) : after.AsSpan().SequenceEqual(ours);
            if (!right) { Console.Error.WriteLine(name + ": the change doesn't give Outlier's file"); return 1; }
            Console.WriteLine($"{name}: change {delta.Length:N0} bytes, FM's {before.Length:N0}, Outlier's {after.Length:N0} (tested build {ours.Length:N0})");
            files[name] = new { before = Sha(before), after = Sha(after) };
            Add("changes/" + name, delta);
        }
        foreach (var f in Directory.GetFiles(skin, "*", SearchOption.AllDirectories).OrderBy(p => p, StringComparer.Ordinal))
            Add("skin/" + Path.GetRelativePath(skin, f).Replace('\\', '/'), Plain(f));
        Add("Outlier.dll", dll);
        Add("release.json", Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { version, fm, plugin = Sha(dll), files }, new JsonSerializerOptions { WriteIndented = true })));
        return 0;
    }
}
