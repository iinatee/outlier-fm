using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// What stands behind the interview before and after a match (the owner 2 Jan 2027: "Will colours match the team whose stadium you're at?", "It would be cool if you could get the actual
// pitch/stadium in the background", "It should be the real stadium at the angle of 4"): the tunnel in the home club's colours (MatchTunnelArt.cs), and at its end FM's own stadium, seen
// from the tunnel's mouth.
//
//  * The stadium is taken as the teams come out (MatchGroundTunnel.cs) and kept in a file for each ground (outlier-probe/grounds): so it is there after the match, and before the next one at
//    the same ground. Where there is none yet one is taken behind Team News; until then, and where that fails, the tunnel has the stadium that was drawn with it.
//  * Everything that takes time is done beside the game: reading, adding up the colours, writing. The game's thread hands over finished pictures, one a beat, from Team News on.
internal static class MatchTunnel
{
    private const string Part = "tunnel"; private const int Wide = 1366, High = 720, Strip = 90, Most = 40;
    private static string Dir => Path.Combine(Out.Dir, "grounds");
    private static bool _off; private static int _faults;
    private static void Note(string s) => Out.Line($"{Part}: {s}");
    private static void Fault(string what, Exception e) { _off = ++_faults >= 3; Note($"{(_off ? "off for this session, " : "")}{what}: {Hover.FirstLine(e.Message)} {ClubPage.Where(e)}"); }

    // ---- the stadium
    private static Texture _stadium; private static string _stadiumOf = "", _ground = ""; private static bool _live, _asked; private static Task<(byte[] Rgba, int W, int H)> _reading;
    // ---- the tunnel
    private static Texture2D _wall; private static (uint, uint, bool, bool)? _wallOf, _makes; private static Task<Dots> _making; private static bool _late; private static float _from = -1; private static string _team = "";

    // A page around a match is open, and who plays at home is known. after: the match is over
    internal static void Want(HomeSide home, string ground, string time, bool after, float now)
    {
        if (_off || !home.Team.Is) return; _used = now;
        try
        {
            if (_team != home.Team.Name) { _team = home.Team.Name; _from = now; } foreach (var s in _stands) if (s.Team != _team) { s.Team = _team; Shows(s); } if ((home.One == null || home.Two == null) && now - _from < 1) return;
            string of = StartNotes.Slug(ground != "" ? ground : home.Team.Name); if (!after) _live = false;
            if (of != "" && of != _ground) { _ground = of; _asked = false; }
            if (!_asked && !_live) { _asked = true; if (_stadiumOf != _ground) { Gone(); string file = Path.Combine(Dir, _ground + ".png"), club = Path.Combine(Dir, StartNotes.Slug(_team) + ".png"); _reading = Task.Run(() => Good(file) ?? Good(club) ?? (null, 0, 0)); } }
            if (TunnelArt.Late(time) is { } late) _late = late; if (_reading != null) return;
            var want = (home.One ?? Olr.EdgeStrong, home.Two ?? Olr.Text, _late, _stadium != null); if (want == _wallOf && _wallFor != _team) { _wallFor = _team; foreach (var s in _stands) Shows(s); }
            if (want == _wallOf || want == _makes || _making != null) return;
            Mixes(want);
        }
        catch (Exception e) { Fault("asked", e); }
    }

    // One that was kept, if it can be used: a replay's black one (0.58.3's test) or another program's file is as good as none, and the next one taken here takes its place
    private static (byte[] Rgba, int W, int H)? Good(string file)
    {
        if (!File.Exists(file)) return null; string name = Path.GetFileName(file);
        try { var p = PngOut.Read(File.ReadAllBytes(file)); if (TunnelArt.Clear(p.Rgba, p.W, p.H)) return p; Note($"{name} has something before the pitch: not used"); } catch (Exception e) { Note($"{name} not read: {Hover.FirstLine(e.Message)}"); }
        return null;
    }
    // The ground is known and there is no picture of it
    internal static bool Lacks => !_off && _ground != "" && _asked && _reading == null && _stadium == null;

    private static float _used; private static string _makesFor = "", _wallFor = "";
    private static void Mixes((uint, uint, bool, bool) want) { _makes = want; _makesFor = _team; _making = Task.Run(() => TunnelArt.Mix(ClubArt.File(want.Item3 ? "tunnel-night.bin" : "tunnel-day.bin"), want.Item1, want.Item2, want.Item4)); }

    // Every beat
    internal static void Tick(float now)
    {
        if (_off) return;
        try
        {
            if (_reading is { IsCompleted: true } read)
            {
                _reading = null; if (read.IsFaulted) Note($"{_ground}: not read: {Hover.FirstLine(read.Exception?.InnerException?.Message ?? "")}");
                else if (read.Result.Rgba is { } dots && !_live) { Gone(); _stadium = Picture(dots, read.Result.W, read.Result.H, "olr-tunnel-stadium"); _stadiumOf = _ground; Note($"{_ground}: the stadium as it was kept, {read.Result.W} x {read.Result.H}"); } else if (!_live) Note($"{_ground}: no picture of this ground yet");
                return;
            }
            if (_making is { IsCompleted: true } made)
            {
                _making = null; if (made.IsFaulted) { _off = true; Note("off for this session: " + Hover.FirstLine(made.Exception?.InnerException?.Message ?? "")); return; }
                // the stadium came or went meanwhile: one with the opening as it has to be now follows
                if (_makes is { } m && m.Item4 == (_stadium != null)) { float began = Time.realtimeSinceStartup; var old = _wall; _wall = Picture(made.Result.Rgba, made.Result.W, made.Result.H, "olr-tunnel"); _wallOf = _makes; _wallFor = _makesFor; if (old != null) UnityEngine.Object.Destroy(old); Note($"the tunnel in {m.Item1:X6} and {m.Item2:X6}{(m.Item3 ? ", under floodlights" : "")}, {(m.Item4 ? "the stadium at its end" : "a drawn stadium at its end")}, handed over in {(Time.realtimeSinceStartup - began) * 1000:0.0} ms"); foreach (var s in _stands) Shows(s); }
                _makes = null; return;
            }
            Writes(); if (_stands.Count > 0) Comes(now);
            // the stadium was taken in this match: the tunnel is made ready for it while the match page stands, not as the interview opens
            if (_wallFor == _team && _wallOf is { Item4: false } w && _stadium != null && _row < 0 && MatchGround.Page && _making == null) Mixes((w.Item1, w.Item2, w.Item3, true));
            // ten minutes without a match: what it holds is given back, and made again from the files when it is wanted
            if (_stands.Count > 0 || MatchMode.Live) _used = now; else if (_wall != null && _making == null && _row < 0 && now - _used > 600) { UnityEngine.Object.Destroy(_wall); _wall = null; _wallOf = null; _wallFor = ""; Gone(); _asked = _live = false; Note("put away"); }
        }
        catch (Exception e) { Fault("fault", e); }
    }
    private static unsafe Texture2D Picture(byte[] rgba, int w, int h, string name)
    {
        if (rgba.Length != w * h * 4) throw new InvalidOperationException($"{rgba.Length} for {w} x {h}"); var t = new Texture2D(w, h, TextureFormat.RGBA32, false, false) { name = name, hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        fixed (byte* p = rgba) t.LoadRawTextureData((IntPtr)p, rgba.Length); t.Apply(false, true); return t;
    }
    private static void Gone() { foreach (var s in _stands) { s.Stadium.style.display = DisplayStyle.None; s.Stadium.style.backgroundImage = StyleKeyword.None; } if (_stadium is RenderTexture r) r.Release(); if (_stadium != null) UnityEngine.Object.Destroy(_stadium); _stadium = null; _stadiumOf = ""; _row = -1; }

    // ---- taken before the kick-off, and written once the match page is there (never while FM shows the match)
    private static int _row = -1, _calm; private static byte[] _dots; private static Texture2D _strip;
    // large: what FM's camera saw from the mouth of the tunnel, as large as the screen. It stays the caller's. keep: into the file too. False: it is none to show
    internal static bool Take(RenderTexture large, bool keep)
    {
        if (_off || _ground == "") return false; RenderTexture t = null;
        try
        {
            var (x, y, w, h) = TunnelArt.Part(large.width, large.height); t = new RenderTexture(Wide, High, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "olr-tunnel-stadium", hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Graphics.Blit(large, t, new Vector2(w, h), new Vector2(x, y)); if (!Free(t)) { t.Release(); UnityEngine.Object.Destroy(t); return false; }
            Gone(); _stadium = t; _live = true; _stadiumOf = _ground; _row = keep ? 0 : -1; _calm = 0; foreach (var s in _stands) Shows(s); return true;
        }
        catch (Exception e) { if (t != null && _stadium != t) UnityEngine.Object.Destroy(t); Fault("the stadium", e); return false; }
    }
    private static bool Free(RenderTexture of)
    {
        const int w = 96, h = 54; var small = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); var before = RenderTexture.active; Texture2D t = null;
        try { Graphics.Blit(of, small); RenderTexture.active = small; t = new Texture2D(w, h, TextureFormat.RGBA32, false, false) { hideFlags = HideFlags.HideAndDontSave }; t.ReadPixels(new Rect(0, 0, w, h), 0, 0, false); var dots = new byte[w * h * 4]; StartKeep.Copy(t, dots, 0); return TunnelArt.Clear(dots, w, h); }
        finally { RenderTexture.active = before; RenderTexture.ReleaseTemporary(small); if (t != null) UnityEngine.Object.Destroy(t); }
    }
    private static void Writes()
    {
        if (_row < 0 || _stadium is not RenderTexture pic) return; if (MatchMode.Live && !MatchGround.Page) { _calm = 0; return; } if (_calm++ < 45) return;
        _dots ??= new byte[Wide * High * 4]; if (_strip == null) _strip = new Texture2D(Wide, Strip, TextureFormat.RGBA32, false, false) { hideFlags = HideFlags.HideAndDontSave };
        var before = RenderTexture.active; var part = RenderTexture.GetTemporary(Wide, Strip, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        try { Graphics.Blit(pic, part, new Vector2(1, (float)Strip / High), new Vector2(0, (float)_row / High)); RenderTexture.active = part; _strip.ReadPixels(new Rect(0, 0, Wide, Strip), 0, 0, false); } finally { RenderTexture.active = before; RenderTexture.ReleaseTemporary(part); }
        StartKeep.Copy(_strip, _dots, _row * Wide * 4); _row += Strip; if (_row < High) return;
        var dots = _dots; string file = _stadiumOf + ".png"; _row = -1; _dots = null; UnityEngine.Object.Destroy(_strip); _strip = null;
        Task.Run(() =>
        {
            try { Directory.CreateDirectory(Dir); string to = Path.Combine(Dir, file); using (var f = File.Create(to + ".part")) PngOut.Write(f, dots, Wide, High, false); File.Move(to + ".part", to, true); foreach (string old in StartNotes.TooMany(new DirectoryInfo(Dir).GetFiles("*.png").Select(f => (f.FullName, f.LastWriteTimeUtc)), Most)) File.Delete(old); Note($"{file} is kept"); }
            catch (Exception e) { Note($"{file} not written: {Hover.FirstLine(e.Message)}"); }
        });
    }

    // ---- behind a page
    private sealed class Standing { public VisualElement Host, Stadium, Wall; public string Team = ""; public float W, H; public double From = -1; }
    private static readonly List<Standing> _stands = new();
    // team: who plays at home, where that is known already: until it is, and until the tunnel is theirs, nothing stands there. host: the page's own element, w by h; everything of the page is added after it
    internal static void Stand(VisualElement host, string team, float w, float h)
    {
        if (_off) return;
        try
        {
            VisualElement Layer(string name) { var e = new VisualElement { name = name, pickingMode = PickingMode.Ignore }; e.style.position = Position.Absolute; e.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100)); return e; }
            var s = new Standing { Host = host, Stadium = Layer("olr-tunnel-stadium"), Wall = Layer("olr-tunnel"), W = w, H = h, Team = team ?? "" }; float k = Math.Max(w / TunnelArt.W, h / TunnelArt.H), a = TunnelArt.W * k, b = TunnelArt.H * k, x = (w - a) / 2, y = (h - b) / 2; const float over = 3;
            void Put(VisualElement e, float l, float t, float ww, float hh) { e.style.left = l; e.style.top = t; e.style.width = ww; e.style.height = hh; }
            Put(s.Wall, x, y, a, b); Put(s.Stadium, x + TunnelArt.X0 * a - over, y + TunnelArt.Y0 * b - over, (TunnelArt.X1 - TunnelArt.X0) * a + 2 * over, (TunnelArt.Y1 - TunnelArt.Y0) * b + 2 * over); s.Stadium.style.unityBackgroundImageTintColor = new Color(0.94f, 0.94f, 0.94f, 1);
            host.hierarchy.Insert(0, s.Wall); host.hierarchy.Insert(0, s.Stadium); _stands.Add(s); Shows(s); if (s.From >= 0) { s.From = -1; Seen(s, 1); } else Note("the page is there before the tunnel");
        }
        catch (Exception e) { Fault("behind the page", e); }
    }
    private static void Shows(Standing s)
    {
        if (_wall == null || _wallFor != s.Team || _wallOf is not { } of) { s.From = -1; Seen(s, 0); return; }
        s.Wall.style.backgroundImage = new StyleBackground(Background.FromTexture2D(_wall)); bool real = of.Item4 && _stadium != null;
        s.Stadium.style.display = real ? DisplayStyle.Flex : DisplayStyle.None; if (real) s.Stadium.style.backgroundImage = new StyleBackground(_stadium is RenderTexture r ? Background.FromRenderTexture(r) : Background.FromTexture2D((Texture2D)_stadium)); s.Stadium.MarkDirtyRepaint(); s.From = Beat.Clock;
    }
    private static void Seen(Standing s, float on) { s.Wall.style.opacity = on; s.Stadium.style.opacity = on; }
    // One that came after its page comes on over a third of a second
    private static void Comes(float now)
    {
        for (int i = _stands.Count - 1; i >= 0; i--)
        {
            var s = _stands[i]; if (s.Host.hierarchy.parent == null) { _stands.RemoveAt(i); continue; }
            if (s.From < 0) continue; float k = Fade.Enabled ? (float)Math.Clamp((Beat.Clock - s.From) / 0.3, 0, 1) : 1; if (s.Wall.style.opacity.value < k) Seen(s, k); if (k >= 1) s.From = -1;
        }
    }
}
