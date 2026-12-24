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
//  * One good picture for each half. Empty: the next highlight is tried, three in all; then, before the first highlight, and with the setting off, it is dark as before.
//  * Where FM draws its camera into a picture of its own, that is copied and nothing is drawn at all.
internal static class MatchGround
{
    private const string Part = "matchground"; private const int High = 420, Most = 3; private const float Into = 1f;
    private static VisualElement _at; private static RenderTexture _pic; private static Camera _cam; private static bool _was, _off, _had, _tried; private static int _empty; private static float _on = -1, _find = -1000, _from;

    private static void Note(string s) => Out.Line($"{Part}: {s}");

    // Each frame of the match page. root: the whole of FM's screen of the match; shown: the page has it; under: something else lies over it; replay: FM shows something again
    internal static void Tick(VisualElement root, bool shown, bool under, bool replay, float now)
    {
        if (_off) return;
        try
        {
            if (!Settings.On("MatchGround") || root?.panel == null) { End(); return; }
            if (!shown) { _was = false; Seen(false); if (!_had && _empty < Most) Highlight(root, under || replay || !MatchMode.Live, now); return; }
            if (!_was) { _was = true; _tried = false; _on = -1; _from = now; }
            Seen(_had && !under); if (_had && _at != null && now - _from < 0.6f) _at.style.opacity = Math.Clamp((now - _from) / 0.4f, 0, 1);
        }
        catch (Exception e) { _off = true; Note($"off for this session: {Hover.FirstLine(e.Message)} {ClubPage.Where(e)}"); try { End(); } catch { } }
    }
    private static void Seen(bool on) { if (_at == null) return; var d = on ? DisplayStyle.Flex : DisplayStyle.None; if (_at.style.display.value != d) _at.style.display = d; }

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
        _empty = 0; if (_at == null || _at.panel == null || _at.hierarchy.parent?.Pointer != root.Pointer) { _at?.RemoveFromHierarchy(); Mount(root); } _had = true; _at.MarkDirtyRepaint();
    }
    // How bright it is in the middle, from a few dots of it
    private static float Light(RenderTexture of)
    {
        var small = RenderTexture.GetTemporary(8, 8, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); var before = RenderTexture.active; Texture2D t = null;
        try { Graphics.Blit(of, small); RenderTexture.active = small; t = new Texture2D(8, 8, TextureFormat.RGBA32, false, false) { hideFlags = HideFlags.HideAndDontSave }; t.ReadPixels(new Rect(0, 0, 8, 8), 0, 0); t.Apply(); float sum = 0; for (int x = 0; x < 8; x++) for (int y = 0; y < 8; y++) sum += t.GetPixel(x, y).maxColorComponent; return sum / 64; }
        finally { RenderTexture.active = before; RenderTexture.ReleaseTemporary(small); if (t != null) UnityEngine.Object.Destroy(t); }
    }
    private static void Mount(VisualElement root)
    {
        _at = new VisualElement { name = "olr-match-ground", pickingMode = PickingMode.Ignore }; var s = _at.style; s.position = Position.Absolute; s.left = s.top = s.right = s.bottom = 0; s.display = DisplayStyle.None; s.opacity = 0;
        s.backgroundImage = new StyleBackground(Background.FromRenderTexture(_pic)); s.unityBackgroundImageTintColor = new Color(0.82f, 0.82f, 0.82f, 1); s.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover); root.hierarchy.Insert(0, _at);
    }
    // The match is over
    internal static void End()
    {
        _at?.RemoveFromHierarchy(); _at = null; if (_pic != null) { _pic.Release(); UnityEngine.Object.Destroy(_pic); } _pic = null; _cam = null; _was = _had = _tried = false; _empty = 0; _on = -1; _find = -1000;
    }
}
