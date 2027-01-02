using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// The rooms behind a team meeting and a press conference, and the lockers' insides (owner 2 Jan 2027, 13:52: "Build both as drawn"), in your club's colours. They are Outlier's own
// models, worked out once in Blender and kept as the tunnel is (MatchTunnelArt.cs: how each looks with the clothes black, and how much light falls on what wears the first and the second
// colour); adding them up is done beside the game's thread, which only takes over a finished picture, one a beat.
//
//  * The first time in a session a room comes on behind its page a moment after it, over a third of a second; from then on it is there with the page.
//  * Ten minutes without either, or another save: what they hold is given back.
//  * Where anything of it fails the page stands on its plain ground, and all of it works.
// art/room-*.bin, seat.png: tools/rooms. Log: "rooms:".
internal static class MatchRooms
{
    internal const string Prefix = "room-"; private const string Part = "rooms", Dress = "room-dress", Press = "room-press";
    private sealed class Room_ { public string Name; public Texture2D Pic; public (uint, uint)? Of, Makes; public Task<Dots> Making; }
    private sealed class Standing { public VisualElement Host, Wall; public string Name; public double From = -1; }
    private static readonly List<Room_> _rooms = new(); private static readonly List<Standing> _stands = new(); private static readonly List<(VisualElement El, string Name, float Since)> _hung = new();
    private static bool _off; private static int _faults; private static float _used, _from = -1;
    private static void Note(string s) => Out.Line($"{Part}: {s}");
    private static void Fault(string what, Exception e) { _off = ++_faults >= 3; Note($"{(_off ? "off for this session, " : "")}{what}: {Hover.FirstLine(e.Message)} {ClubPage.Where(e)}"); }
    private static Room_ Of(string name) { var r = _rooms.Find(q => q.Name == name); if (r == null) _rooms.Add(r = new() { Name = name }); return r; }

    // One of the two pages is open: what it shows is made in these colours. Until FM has said them it waits, for a second
    internal static void Want(bool meets, HomeSide us, float now)
    {
        if (_off) return; if (now - _used > 1) _from = now; _used = now; if ((us.One == null || us.Two == null) && now - _from < 1) return;
        try
        {
            var of = (us.One ?? Olr.EdgeStrong, us.Two ?? Olr.Text);
            foreach (string name in meets ? new[] { "room-locker0", "room-locker1", Dress } : new[] { Press })
            {
                var r = Of(name); if (r.Of == of || r.Making != null) continue; r.Makes = of; r.Making = Task.Run(() => TunnelArt.Mix(ClubArt.File(name + ".bin"), of.Item1, of.Item2, false));
            }
        }
        catch (Exception e) { Fault("asked", e); }
    }

    // Every beat
    internal static void Tick(float now)
    {
        if (_off || _rooms.Count == 0) return;
        try
        {
            if (_rooms.Find(r => r.Making is { IsCompleted: true }) is { } r)
            {
                var made = r.Making; r.Making = null; if (made.IsFaulted) { _off = true; Note("off for this session: " + Hover.FirstLine(made.Exception?.InnerException?.Message ?? "")); return; }
                if (r.Makes is { } of)        // (null: another save was loaded meanwhile)
                {
                    float began = Time.realtimeSinceStartup; var old = r.Pic; r.Pic = Picture(made.Result, "olr-" + r.Name); r.Of = of; r.Makes = null; foreach (var s in _stands) if (s.Name == r.Name) Shows(s, r, old == null); foreach (var (el, name, _) in _hung) if (name == r.Name) Hangs(el, r.Pic);
                    if (old != null) UnityEngine.Object.Destroy(old); Note($"{r.Name} in {of.Item1:X6} and {of.Item2:X6}, handed over in {(Time.realtimeSinceStartup - began) * 1000:0.0} ms");
                }
                return;
            }
            for (int i = _stands.Count - 1; i >= 0; i--)
            {
                var s = _stands[i]; if (s.Host.hierarchy.parent == null) { _stands.RemoveAt(i); continue; }
                if (s.From < 0) continue; float k = Fade.Enabled ? (float)Math.Clamp((Beat.Clock - s.From) / 0.3, 0, 1) : 1; s.Wall.style.opacity = k; if (k >= 1) s.From = -1;
            }
            for (int i = _hung.Count - 1; i >= 0; i--) if (now - _hung[i].Since > 2 && _hung[i].El.panel == null) _hung.RemoveAt(i);
            if (_stands.Count > 0) _used = now; else if (now - _used > 600 && _hung.Count == 0 && _rooms.TrueForAll(q => q.Making == null)) { Empty(); Note("put away"); }
        }
        catch (Exception e) { Fault("fault", e); }
    }
    internal static void NewSave() { try { if (_rooms.Count > 0) Empty(); } catch (Exception e) { Fault("another save", e); } }
    private static void Empty()
    {
        foreach (var s in _stands) { s.Wall.style.opacity = 0; s.Wall.style.backgroundImage = StyleKeyword.None; s.From = -1; } foreach (var (el, _, _) in _hung) el.style.backgroundImage = StyleKeyword.None;
        foreach (var r in _rooms) { if (r.Pic != null) UnityEngine.Object.Destroy(r.Pic); r.Pic = null; r.Of = r.Makes = null; } _rooms.RemoveAll(r => r.Making == null);
    }
    private static unsafe Texture2D Picture(Dots d, string name)
    {
        if (d.Rgba.Length != d.W * d.H * 4) throw new InvalidOperationException($"{d.Rgba.Length} for {d.W} x {d.H}"); var t = new Texture2D(d.W, d.H, TextureFormat.RGBA32, false, false) { name = name, hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        fixed (byte* p = d.Rgba) t.LoadRawTextureData((IntPtr)p, d.Rgba.Length); t.Apply(false, true); return t;
    }

    // Behind a page. host: the page's own element, w by h; everything of the page is added after it
    internal static void Stand(VisualElement host, bool meets, float w, float h)
    {
        if (_off) return;
        try
        {
            var e = new VisualElement { name = "olr-room", pickingMode = PickingMode.Ignore }; var q = e.style; q.position = Position.Absolute; q.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100)); q.opacity = 0;
            var s = new Standing { Host = host, Wall = e, Name = meets ? Dress : Press }; host.hierarchy.Insert(0, e); _stands.Add(s); Fits(host, w, h); if (Of(s.Name) is { Pic: not null } r) Shows(s, r, false);
        }
        catch (Exception e) { Fault("behind the page", e); }
    }
    // The page has another size: the picture covers all of it
    internal static void Fits(VisualElement host, float w, float h) { const float shape = 2560 / 1004f; foreach (var s in _stands) if (s.Host.Pointer == host.Pointer) { float a = Math.Max(w, h * shape), b = a / shape; var q = s.Wall.style; q.left = (w - a) / 2; q.top = (h - b) / 2; q.width = a; q.height = b; } }
    private static void Shows(Standing s, Room_ r, bool comes) { Hangs(s.Wall, r.Pic); s.From = comes ? Beat.Clock : -1; s.Wall.style.opacity = comes ? 0 : 1; }
    // A box of a page with one of these pictures (Bx.Art): at once, or as soon as it is there
    internal static void Hang(VisualElement e, string name) { if (_off) return; e.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100)); _hung.Add((e, name, Time.realtimeSinceStartup)); if (Of(name).Pic is { } pic) Hangs(e, pic); }
    private static void Hangs(VisualElement e, Texture2D pic) => e.style.backgroundImage = new StyleBackground(Background.FromTexture2D(pic));
}
