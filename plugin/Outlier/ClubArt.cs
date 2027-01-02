using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;

namespace Outlier;

// 0.10.16: the pictures that are Outlier's own: the club pages' four trophies in gold and silver, an empty stand and the shirt, and
// the cap for games in a manager's best eleven.
// They are in Outlier.dll (art/, drawn by tools/club-preview). Read from it beside the game thread; a picture becomes a texture
// the first time a page shows it or ahead of that, one a frame (Ahead); a shirt is coloured for its kit in under 0.2 ms.
internal static class ClubArt
{
    private const string Root = "Outlier.art.";
    private const int ShirtN = 208, MaxShirts = 60;
    private static readonly Dictionary<string, Texture2D> Made = new();
    private static readonly List<((uint, uint, int) Kit, Texture2D Tex)> Shirts = new();   // the last used at the end
    private static Task<Dictionary<string, byte[]>> _read;
    private static Queue<string> _ahead;
    private static bool _failed;
    private static int _notes;

    private static Dictionary<string, byte[]> Bytes
    {
        get
        {
            Start();
            return _read.Result;   // in long before a page asks: started with the plugin
        }
    }

    internal static void Start() => _read ??= Task.Run(() =>
    {
        var o = new Dictionary<string, byte[]>();
        var a = typeof(ClubArt).Assembly;
        foreach (var n in a.GetManifestResourceNames())
        {
            if (!n.StartsWith(Root, StringComparison.Ordinal)) continue;
            using var s = a.GetManifestResourceStream(n);
            using var m = new MemoryStream();
            s.CopyTo(m);
            o[n.Substring(Root.Length)] = m.ToArray();
        }
        return o;
    });

    // One of the files as it is (the tunnel's, MatchTunnel.cs)
    internal static byte[] File(string name) => Bytes.TryGetValue(name, out var b) ? b : throw new FileNotFoundException(name);

    // One trophy more made; false once all are, or while they are still being read.
    internal static bool Ahead()
    {
        if (_failed || _read is not { IsCompleted: true }) return false;
        if (_ahead == null) { _ahead = new(); foreach (var n in Bytes.Keys) if (n.EndsWith(".png")) _ahead.Enqueue(n.Substring(0, n.Length - 4)); }
        while (_ahead.Count > 0) { var n = _ahead.Dequeue(); if (!Made.ContainsKey(n)) { Get(n); return true; } }
        return false;
    }

    internal static Texture2D Get(string name)
    {
        if (Made.TryGetValue(name, out var t) && t != null) return t;
        if (_failed) return null;
        try
        {
            if (!Bytes.TryGetValue(name + ".png", out var png)) return null;
            t = New(2, 2, true);
            if (!ImageConversion.LoadImage(t, (Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<byte>)png, true)) { UnityEngine.Object.Destroy(t); t = null; }
        }
        catch (Exception e) { _failed = true; t = null; Note("trophies left out: " + e); }
        return Made[name] = t;
    }

    private static Texture2D New(int w, int h, bool mips) => new(w, h, TextureFormat.RGBA32, mips, false)
    {
        name = "olr-art", hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, filterMode = mips ? FilterMode.Trilinear : FilterMode.Bilinear,
    };

    // px: points of the screen it fills, so that it is drawn as sharp as the screen is
    internal static unsafe Texture2D Shirt(uint back, uint fore, int px)
    {
        px = Math.Clamp(px, 16, ShirtN);
        for (int i = Shirts.Count - 1; i >= 0; i--)
        {
            var s = Shirts[i];
            if (s.Kit != (back, fore, px) || s.Tex == null) continue;
            if (i != Shirts.Count - 1) { Shirts.RemoveAt(i); Shirts.Add(s); }
            return s.Tex;
        }
        try
        {
            if (!Bytes.TryGetValue("shirt.raw", out var m)) return null;
            var o = ShirtArt.Colour(m, ShirtN, back, fore, px);
            var t = New(px, px, false);
            fixed (byte* p = o) t.LoadRawTextureData((IntPtr)p, o.Length);
            t.Apply(false, true);
            if (Shirts.Count >= MaxShirts) { UnityEngine.Object.Destroy(Shirts[0].Tex); Shirts.RemoveAt(0); }   // a page has three or four of them
            Shirts.Add(((back, fore, px), t));
            return t;
        }
        catch (Exception e) { Note("a shirt left out: " + e); return null; }
    }

    private static void Note(string s) { if (_notes++ < 3) Out.Line("clubart: " + Settings.FirstLine(s)); }
}
