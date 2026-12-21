using System;
using System.Collections.Generic;
using System.Diagnostics;
using SI.Bindable;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// The small round player picture at the start of a player's row (Nathan 21 Dec 22:59: "Wherever there are outlier screens,
// I want the small player image shown on the player row, like it is in the squad screen").
//
// FM shows it with its template PersonPicture: about 25 elements that find the player's picture (a licensed one, or the
// face FM draws for a made-up player) and put it in an image. One of those a row would be thousands of elements in a list
// of 80, so Outlier's rows have one plain round element each, and FM's template is only used to fetch: a few at a time, off
// screen, bound to a player the way the hover card is (PlayerIcon). Once its image is there it is copied into a small
// texture of Outlier's own and the template goes. The copy is kept for the session, so a list sorted or opened again has
// its pictures at once, and a picture outlives the FM screen it was fetched on.
//
// Until the picture comes (or where there is none) the circle holds a quiet head and shoulders.
internal static class Faces
{
    private const string Guid = "a3126e03e5bea6348ba86f23b5c5d7de";   // FM's PersonPicture
    private const int MaxLive = 6;       // FM templates fetching at once
    private const int MaxKept = 3000;    // players kept (about 6 KB a picture); past it all are let go and fetched as asked for
    private const int MaxPx = 64;        // a picture's side in pixels at most
    private const float Settle = 0.4f;  // an image must stay the same this long (FM draws it large first, then to size)
    private const float GiveUp = 6f;     // no image by then: none for now

    private enum St { Wanted, Loading, Ready, None }

    private sealed class Face
    {
        public St State;
        public Texture2D Tex;
        public int Tries;
        public float RetryAt, At;
    }

    private sealed class Slot
    {
        public VisualElement El;
        public Func<string> Id;
        public Func<Il2CppSystem.Object> Find;
        public VisualElement View;   // the scrolling list it is in, if any
        public bool Looked;
        public float OffAt = -1f;
    }

    private sealed class Source
    {
        public Face For;
        public VisualElement El;
        public IBindingRoot Root;
        public float At, Since, LookAt;
        public IntPtr Seen;
    }

    private static readonly Dictionary<string, Face> Known = new();
    private static readonly List<Slot> Waiting = new();
    private static readonly List<Source> Live = new();
    private static readonly List<object> Keep = new();
    private static VisualTreeAsset _vta;
    private static bool _failed;
    private static int _at, _errors, _firsts, _sums;
    // for the log: one line a batch
    private static int _done, _none;
    private static double _startMs, _startMax;
    private static float _batchAt = -1f;

    // What a picture is kept under: FM's link to the player where the name has one (it holds the player's own number), else
    // the name.
    internal static string Id(string raw, string name, bool own = false)
    {
        if (!string.IsNullOrEmpty(raw))
        {
            int a = raw.IndexOf('\x01'), b = raw.IndexOf('\x02');
            if (b > a + 1) return "l:" + raw.Substring(a + 1, b - a - 1);
        }
        return string.IsNullOrEmpty(name) ? null : (own ? "o:" : "n:") + name.ToLowerInvariant();
    }

    // A picture in a row. id: asked for until it has an answer (a name can still be on its way when the row is made); find:
    // FM's player, asked for once the row is on screen.
    internal static VisualElement Add(VisualElement parent, float size, Func<string> id, Func<Il2CppSystem.Object> find)
    {
        if (parent == null || size <= 0f || !Settings.On("PlayerPictures")) return null;
        var e = new VisualElement { name = "olr-face" };
        e.pickingMode = PickingMode.Ignore;
        var s = e.style;
        s.width = size; s.height = size; s.flexShrink = 0; s.marginRight = FaceSize.Gap(size);
        KeyFindings.Radius(e, size / 2f);
        s.backgroundColor = new Color(1f, 1f, 1f, 0.12f);   // FM's own ground for it (colours-alpha-light-12)
        parent.Add(e);
        if (Known.TryGetValue(SafeId(id) ?? "", out var f) && f.State == St.Ready && Put(e, f)) return e;
        Blank(e, size);
        if (!_failed) Waiting.Add(new Slot { El = e, Id = id, Find = find });
        return e;
    }

    private static string SafeId(Func<string> id) { try { return id?.Invoke(); } catch { return null; } }

    // Head and shoulders in the circle, kept inside it, until there is a picture.
    private static void Blank(VisualElement e, float size)
    {
        e.style.overflow = Overflow.Hidden;
        for (int i = 0; i < 2; i++)
        {
            var d = new VisualElement();
            d.pickingMode = PickingMode.Ignore;
            var s = d.style;
            float w = size * (i == 0 ? 0.36f : 0.72f);
            s.position = Position.Absolute;
            s.width = w; s.height = w; s.left = (size - w) / 2f; s.top = size * (i == 0 ? 0.2f : 0.62f);
            s.backgroundColor = new Color(1f, 1f, 1f, 0.22f);
            KeyFindings.Radius(d, w / 2f);
            e.Add(d);
        }
    }

    private static bool Put(VisualElement e, Face f)
    {
        if (f.Tex == null) { f.State = St.Wanted; return false; }   // Unity let it go: fetched again
        e.Clear();
        e.style.overflow = StyleKeyword.Null;   // the element's own round corners cut its picture: no mask needed
        e.style.backgroundImage = new StyleBackground(Background.FromTexture2D(f.Tex));
        if (f.Tex.width != f.Tex.height) e.style.backgroundSize = new StyleBackgroundSize(new BackgroundSize(BackgroundSizeType.Contain));
        return true;
    }

    // Another save: its players are other people under the same links and names. openedAt: when its loading screen opened
    // (pictures fetched since are the new save's).
    internal static void NewSave(float openedAt)
    {
        foreach (var s in Live) if (s.At < openedAt) s.For.State = St.None;
        Forget(f => f.At < openedAt);
    }

    private static void Forget(Func<Face, bool> which)
    {
        var gone = new List<string>();
        foreach (var kv in Known) if (kv.Value.State != St.Loading && which(kv.Value)) gone.Add(kv.Key);
        foreach (var id in gone)
        {
            var f = Known[id];
            if (f.Tex != null) try { UnityEngine.Object.Destroy(f.Tex); } catch { }
            f.Tex = null;
            Known.Remove(id);
        }
    }

    public static void Tick(float now)
    {
        if (_failed || (Waiting.Count == 0 && Live.Count == 0 && _batchAt < 0f)) return;
        for (int i = Live.Count - 1; i >= 0; i--) if (Look(Live[i], now)) Live.RemoveAt(i);
        bool started = false;
        // a slice a frame: a list of 300 rows is gone through in 12 frames
        for (int n = Math.Min(25, Waiting.Count); n > 0 && Waiting.Count > 0; n--)
        {
            if (_at >= Waiting.Count) _at = 0;
            var s = Waiting[_at];
            if (Gone(s, now)) { Waiting.RemoveAt(_at); continue; }
            _at++;
            if (s.OffAt >= 0f) continue;
            string id = SafeId(s.Id);
            if (id == null) continue;
            if (!Known.TryGetValue(id, out var f)) { if (Known.Count >= MaxKept) Forget(_ => true); Known[id] = f = new Face { At = now }; }
            if (f.State == St.Ready && Put(s.El, f)) { Waiting.RemoveAt(--_at); continue; }
            if (f.State == St.None && now >= f.RetryAt && f.Tries < 3) f.State = St.Wanted;
            // one a frame; the rows on screen first, the rest of a list while nothing on screen is waiting
            if (started || f.State != St.Wanted || Live.Count >= MaxLive || !(OnScreen(s) || (Live.Count == 0 && !Calm.Busy))) continue;
            started = true;
            Start(s, f, now);
        }
        if (Live.Count == 0 && _batchAt >= 0f && now - _batchAt > 2f) Summary();
    }

    // A row out of the screen for a minute is let go (lists are made again on each visit and sort).
    private static bool Gone(Slot s, float now)
    {
        if (s.El.panel != null) { s.OffAt = -1f; return false; }
        if (s.OffAt < 0f) s.OffAt = now;
        return now - s.OffAt > 60f;
    }

    private static bool OnScreen(Slot s)
    {
        if (!s.El.areAncestorsAndSelfDisplayed) return false;
        if (!s.Looked)
        {
            s.Looked = true;
            for (var a = s.El.hierarchy.parent; a != null && s.View == null; a = a.hierarchy.parent)
                if (a.ClassListContains("unity-scroll-view__content-viewport")) s.View = a;
        }
        var b = s.El.worldBound;
        if (float.IsNaN(b.width) || b.width < 1f || b.x < -100f) return false;
        return s.View == null || s.View.worldBound.Overlaps(b);
    }

    private static readonly Stopwatch Sw = new();

    // FM's template for one player, off screen at the size the rows show it, bound under the view the row is in.
    private static void Start(Slot s, Face f, float now)
    {
        f.Tries++;
        f.State = St.Loading;
        Il2CppSystem.Object who = null;
        try { who = s.Find?.Invoke(); } catch { }
        if (who == null) { None(f, now); return; }
        Sw.Restart();
        VisualElement el = null;
        try
        {
            if (_vta == null && !Load()) return;
            var tree = _vta.Instantiate();
            var wrapped = BindingUtils.GetOrWrapInBindingRoot(tree);
            el = wrapped.Item1 ?? tree;
            el.pickingMode = PickingMode.Ignore;
            tree.style.width = FaceSize.Row; tree.style.height = FaceSize.Row;
            el.style.position = Position.Absolute;
            el.style.width = FaceSize.Row; el.style.height = FaceSize.Row;
            PlayerIcon.Stash(s.El.panel).Add(el);
            Bindings.Key view = default;
            try { view = BindingUtils.GetViewKey(s.El.hierarchy.parent ?? s.El); } catch { }
            Bindings.Key key;
            if (view.IsValid()) key = BindingUtils.CreateUniqueChild(Fm.B, view, Fm.Span("olrface"));
            else { var span = Fm.Span("olrface" + (++_seq)); key = Fm.B.Create(ref span); }
            var pspan = Fm.Span("person");
            Fm.B.Set(ref key, ref pspan, Fm.AsTyped(who));
            wrapped.Item2?.Bind(ref key);
            Live.Add(new Source { For = f, El = el, Root = wrapped.Item2, At = now });
        }
        catch (Exception e)
        {
            try { el?.RemoveFromHierarchy(); } catch { }
            None(f, now);
            Error("fetch", e);
        }
        double ms = Sw.Elapsed.TotalMilliseconds;
        if (_batchAt < 0f) _batchAt = now;
        _startMs += ms;
        if (ms > _startMax) _startMax = ms;
    }
    private static int _seq;

    private static void None(Face f, float now) { f.State = St.None; f.RetryAt = now + 20f; _none++; }

    private static void Error(string what, Exception e)
    {
        if (_errors++ < 4) Out.Line($"faces: {what}: {e.GetType().Name}: {Settings.FirstLine(e.Message)}");
        if (_errors >= 12 && !_failed) { _failed = true; Out.Line("faces: stopped after 12 errors; rows keep the plain circle"); }
    }

    // A template fetching: true when it is finished with (its image copied, or none came).
    private static bool Look(Source s, float now)
    {
        try
        {
            if (s.El.panel == null) { s.For.State = St.Wanted; s.For.Tries--; Drop(s); return true; }   // its panel went: again elsewhere
            if (now < s.LookAt) return false;
            s.LookAt = now + 0.05f;
            var img = Picture(s.El, 0);
            var seen = img == null ? IntPtr.Zero : img.sprite != null ? img.sprite.Pointer : img.image.Pointer;
            if (seen != s.Seen) { s.Seen = seen; s.Since = now; }
            if (seen == IntPtr.Zero)
            {
                if (now - s.At < GiveUp) return false;
                None(s.For, now);
                Drop(s);
                return true;
            }
            if (now - s.Since < Settle) return false;
            s.For.Tex = Copy(img, out string how);
            s.For.State = s.For.Tex != null ? St.Ready : St.None;
            _done++;
            if (_firsts++ < 2) Out.Line($"faces: a picture in {(now - s.At) * 1000f:0} ms ({how}; FM's '{img.TryCast<SI.UI.Image>()?.m_imageAddressableID}')");
            Drop(s);
            return true;
        }
        catch (Exception e)
        {
            None(s.For, now);
            Drop(s);
            Error("picture", e);
            return true;
        }
    }

    private static void Drop(Source s)
    {
        try { s.Root?.Unbind(true); } catch { }
        try { s.El.RemoveFromHierarchy(); } catch { }
    }

    // The image in FM's template that has something in it (it has one a kind of picture).
    private static UnityEngine.UIElements.Image Picture(VisualElement e, int depth)
    {
        if (e == null || depth > 24) return null;
        var img = e.TryCast<UnityEngine.UIElements.Image>();
        if (img != null && (img.sprite != null || img.image != null)) return img;
        for (int i = 0; i < e.hierarchy.childCount; i++)
        {
            var hit = Picture(e.hierarchy[i], depth + 1);
            if (hit != null) return hit;
        }
        return null;
    }

    // A copy of the image as shown, on the graphics card (FM's own can't be read, and goes with its element). A large one is
    // halved until it is at most twice the size wanted, so nothing of it is skipped.
    private static Texture2D Copy(UnityEngine.UIElements.Image img, out string how)
    {
        Texture src;
        var part = new Rect(0f, 0f, 1f, 1f);
        var sp = img.sprite;
        if (sp != null)
        {
            src = sp.texture;
            var r = sp.textureRect;
            part = new Rect(r.x / src.width, r.y / src.height, r.width / src.width, r.height / src.height);
        }
        else
        {
            src = img.image;
            var uv = img.uv;
            if (uv.width > 0.01f && uv.height > 0.01f) part = uv;
        }
        float w = src.width * part.width, h = src.height * part.height;
        how = $"{(sp != null ? "sprite" : "texture")} {w:0}x{h:0}";
        if (w < 1f || h < 1f) return null;
        var (tw, th) = FaceSize.Fit(w, h, MaxPx);
        var steps = FaceSize.Steps(w, h, tw, th);
        var before = RenderTexture.active;
        RenderTexture last = null;
        try
        {
            foreach (var (sw, sh) in steps)
            {
                var rt = RenderTexture.GetTemporary(sw, sh, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                rt.filterMode = FilterMode.Bilinear;
                if (last == null) Graphics.Blit(src, rt, new Vector2(part.width, part.height), new Vector2(part.x, part.y));
                else { Graphics.Blit(last, rt); RenderTexture.ReleaseTemporary(last); }
                last = rt;
            }
            var tex = new Texture2D(tw, th, TextureFormat.RGBA32, false, false)
            {
                name = "olr-face", hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
            };
            Graphics.CopyTexture(last, tex);
            how += $" kept at {tw}x{th}";
            return tex;
        }
        finally
        {
            RenderTexture.active = before;
            if (last != null) RenderTexture.ReleaseTemporary(last);
        }
    }

    private static bool Load()
    {
        _vta = PlayerIcon.LoadTemplate(Guid, Keep);
        if (_vta != null) { Out.Line("faces: FM's player picture template loaded"); return true; }
        _failed = true;
        Out.Line("faces: FM's player picture template did not load; rows keep the plain circle");
        return false;
    }

    private static void Summary()
    {
        int n = _done + _none;
        if (n > 0 && _sums++ < 8) Out.Line($"faces: {_done} pictures fetched, {_none} not found, {_startMs / Math.Max(1, n):0.00} ms each to start (at most {_startMax:0.0}); {Known.Count} known, {Waiting.Count} rows still waiting");
        _done = _none = 0;
        _startMs = _startMax = 0;
        _batchAt = -1f;
    }
}
