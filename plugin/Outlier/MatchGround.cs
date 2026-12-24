using System;
using FM.Match.Camera;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// The ground of the match behind the match page (Nathan 24 Dec 2026 18:44, on 0.23.0: "Is a pitch background of sorts possible? You don't feel very in the match
// between highlights"). FM switches its match camera off between highlights (MatchVisualizationMode.SetEnabledMainMatchCamera) and leaves the screen dark. So one
// picture, small and therefore soft, is taken while a highlight has the screen, and stands behind the page once that comes back.
//
//  * Only while FM's camera is on and drawing by itself, a second into a highlight and not in a replay: the state FM draws in every frame. A camera that is off is
//    never asked for a picture: FM's own parts of the drawing run from Unity's side, no catch of ours reaches a fault in there, and FM closes the game over one.
//  * One good picture for each match, kept over the break. Empty: the next highlight is tried, three in all.
//  * Until there is one, a ground of our own in the home club's colours stands there from the kick-off (MatchGroundPlan.cs): not every match begins with a highlight
//    (Nathan 24 Dec 20:09). It is worked out off the game's thread and asks nothing of FM.
//  * Where FM draws its camera into a picture of its own, that is copied and nothing is drawn at all.
internal static class MatchGround
{
    private const string Part = "matchground"; private const int High = 420, Most = 3; private const float Into = 1f;
    private static VisualElement _at; private static RenderTexture _pic; private static Camera _cam; private static bool _was, _off, _had, _tried; private static Texture2D _own; private static uint _ownOf; private static System.Threading.Tasks.Task<Dots> _making; private static float _since = -1, _born; private static int _empty; private static float _on = -1, _find = -1000, _from;

    private static void Note(string s) => Out.Line($"{Part}: {s}");

    // Each frame of the match page. root: the whole of FM's screen of the match; shown: the page has it; under: something else lies over it; replay: FM shows something again
    internal static void Tick(VisualElement root, bool shown, bool under, bool replay, NowSide home, float now)
    {
        if (_off) return;
        try
        {
            if (!Settings.On("MatchGround") || root?.panel == null) { End(); return; }
            if (_born < MatchMode.EndedAt) Forget(); if (_since < 0) _since = _born = now; Stands(root); if (!_had) Own(home, now);
            if (!shown) { _was = false; Seen(false); if (!_had && _empty < Most) Highlight(root, under || replay || !MatchMode.Live, now); return; }
            if (!_was) { _was = true; _tried = false; _on = -1; _from = _had || _own != null ? now : -1; }
            bool any = _had || _own != null; if (any && _from < 0) _from = now; Seen(any && !under); if (any && _at != null && now - _from < 0.6f) _at.style.opacity = Math.Clamp((now - _from) / 0.4f, 0, 1);
        }
        catch (Exception e) { _off = true; Note($"off for this session: {Hover.FirstLine(e.Message)} {ClubPage.Where(e)}"); try { End(); } catch { } }
    }
    private static void Seen(bool on) { if (_at == null) return; var d = on ? DisplayStyle.Flex : DisplayStyle.None; if (_at.style.display.value != d) _at.style.display = d; }

    // Ours, in the colours the home side plays in: they come some frames after the page, and where FM doesn't say them it is drawn without after a second
    private static void Own(NowSide home, float now)
    {
        if (_making != null)
        {
            if (!_making.IsCompleted) return; var made = _making; _making = null; if (made.IsFaulted) { Note("our own: " + Hover.FirstLine(made.Exception?.InnerException?.Message ?? "")); return; }
            var d = made.Result; if (_own != null) UnityEngine.Object.Destroy(_own);
            _own = new Texture2D(d.W, d.H, TextureFormat.RGBA32, false, false) { name = "olr-match-own-ground", hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            unsafe { fixed (byte* p = d.Rgba) _own.LoadRawTextureData((IntPtr)p, d.Rgba.Length); } _own.Apply(false, true); Note($"our own ground is there after {(now - _since) * 1000:0} ms"); Shows(); return;
        }
        uint one = home.One, two = home.Two, of = one * 31 + two; bool told = one != new NowSide().One; if (of == _ownOf || !told && now - _since < 1) return;
        _ownOf = of; _making = System.Threading.Tasks.Task.Run(() => MatchGroundPlan.Picture(one, two));
    }

    // FM's camera has the screen: a picture once it has had it for a second without a break
    private static void Highlight(VisualElement root, bool other, float now)
    {
        if (_tried) return;
        if (_cam == null)
        {
            if (now - _find < 3) return; _find = now;
            var from = UnityEngine.Object.FindFirstObjectByType<CameraDirectorComponent>(FindObjectsInactive.Include); _cam = from == null ? null : from.m_mainMatchCamera;
            if (_cam == null) { _empty++; Note("no camera of FM's"); return; }
        }
        if (other || !_cam.isActiveAndEnabled) { _on = -1; return; }
        if (_on < 0) _on = now; if (now - _on < Into) return;
        _tried = true; Take(root);
    }

    private static void Take(VisualElement root)
    {
        var all = root.worldBound; int h = High, w = Mathf.Clamp(Mathf.RoundToInt(h * all.width / Math.Max(1, all.height)), 400, 1600);
        if (_pic != null && (_pic.width != w || _pic.height != h)) { _pic.Release(); UnityEngine.Object.Destroy(_pic); _pic = null; }
        if (_pic == null) _pic = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "olr-match-ground", hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        BlackBox.Made(Part); var was = _cam.targetTexture; float began = Time.realtimeSinceStartup; if (was != null) Graphics.Blit(was, _pic); else try { _cam.targetTexture = _pic; _cam.Render(); } finally { _cam.targetTexture = null; }
        double ms = (Time.realtimeSinceStartup - began) * 1000; float light = Light(_pic); bool some = light > 0.02f; Note($"a picture of the ground, {w} x {h}, in {ms:0.0} ms, {light:0.00} bright{(was != null ? ", copied from FM's own" : "")}{(some ? "" : ": empty")}");
        if (!some) { _empty++; return; }
        _empty = 0; _had = true; Shows();
    }
    // How bright it is in the middle, from a few dots of it
    private static float Light(RenderTexture of)
    {
        var small = RenderTexture.GetTemporary(8, 8, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); var before = RenderTexture.active; Texture2D t = null;
        try { Graphics.Blit(of, small); RenderTexture.active = small; t = new Texture2D(8, 8, TextureFormat.RGBA32, false, false) { hideFlags = HideFlags.HideAndDontSave }; t.ReadPixels(new Rect(0, 0, 8, 8), 0, 0); t.Apply(); float sum = 0; for (int x = 0; x < 8; x++) for (int y = 0; y < 8; y++) sum += t.GetPixel(x, y).maxColorComponent; return sum / 64; }
        finally { RenderTexture.active = before; RenderTexture.ReleaseTemporary(small); if (t != null) UnityEngine.Object.Destroy(t); }
    }
    private static void Stands(VisualElement root) { if (_at == null || _at.panel == null || _at.hierarchy.parent?.Pointer != root.Pointer) { _at?.RemoveFromHierarchy(); Mount(root); } }
    private static void Shows() { if (_at == null) return; if (_had) _at.style.backgroundImage = new StyleBackground(Background.FromRenderTexture(_pic)); else if (_own != null) _at.style.backgroundImage = new StyleBackground(Background.FromTexture2D(_own)); _at.MarkDirtyRepaint(); }
    private static void Mount(VisualElement root)
    {
        _at = new VisualElement { name = "olr-match-ground", pickingMode = PickingMode.Ignore }; var s = _at.style; s.position = Position.Absolute; s.left = s.top = s.right = s.bottom = 0; s.display = DisplayStyle.None; s.opacity = 0;
        s.unityBackgroundImageTintColor = new Color(0.82f, 0.82f, 0.82f, 1); s.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover); root.hierarchy.Insert(0, _at); Shows(); if (_had || _own != null) _from = Time.realtimeSinceStartup;
    }
    // The page is gone, at the break or for good: what was drawn waits for it to come back
    internal static void Rest() { _at?.RemoveFromHierarchy(); _at = null; _cam = null; _was = _tried = false; _on = -1; _find = -1000; }
    // The match is over
    internal static void End() { Rest(); Forget(); }
    private static void Forget()
    {
        if (_pic != null) { _pic.Release(); UnityEngine.Object.Destroy(_pic); } _pic = null; if (_own != null) UnityEngine.Object.Destroy(_own); _own = null; _making = null; _ownOf = 0; _had = false; _empty = 0; _since = -1; _from = -1;
    }
    internal static bool Holds => _pic != null || _own != null;
}
