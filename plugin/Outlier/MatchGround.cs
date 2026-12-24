using System;
using FM.Match.Camera;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// The ground of the match behind the match page (Nathan 24 Dec 2026 18:44, on 0.23.0: "Is a pitch background of sorts possible? You don't feel very in the match
// between highlights"). FM switches its match camera off between highlights (MatchVisualizationMode.SetEnabledMainMatchCamera) and leaves the screen dark. So the
// camera is asked for one picture, small and therefore soft, as the page comes back after a highlight: the ground, the light and the camera are FM's own of this match.
//
//  * One picture and no more: the camera stays as FM left it, nothing goes on being drawn. Never while a highlight has the screen, whose picture it is.
//  * Empty (FM has put the ground away too): it is asked again as the page comes back the next time, three times in all; then, and with the setting off, it is dark as before.
internal static class MatchGround
{
    private const string Part = "matchground"; private const int High = 420, Most = 3;
    private static VisualElement _at; private static RenderTexture _pic; private static Camera _cam; private static bool _was, _off, _had; private static int _empty, _frames; private static float _took = -1000, _from;

    private static void Note(string s) => Out.Line($"{Part}: {s}");

    // Each frame of the match page. root: the whole of FM's screen of the match; shown: the page has it; under: something else lies over it
    internal static void Tick(VisualElement root, bool shown, bool under, float now)
    {
        if (_off) return;
        try
        {
            if (!Settings.On("MatchGround") || root?.panel == null) { End(); return; }
            if (!shown) { _was = false; Seen(false); return; }
            if (!_was) { _was = true; _frames = 0; }
            // some frames after the page has come: that frame has enough to do, and FM's camera has settled
            if (++_frames == 6 && _empty < Most && now - _took > 15) { _took = now; Take(root, now); }
            Seen(_had && !under); if (_had && _at != null && now - _from < 0.6f) _at.style.opacity = Math.Clamp((now - _from) / 0.4f, 0, 1);
        }
        catch (Exception e) { _off = true; Note($"off for this session: {Hover.FirstLine(e.Message)} {ClubPage.Where(e)}"); try { End(); } catch { } }
    }
    private static void Seen(bool on) { if (_at == null) return; var d = on ? DisplayStyle.Flex : DisplayStyle.None; if (_at.style.display.value != d) _at.style.display = d; }

    private static void Take(VisualElement root, float now)
    {
        if (_cam == null)
        {
            var from = UnityEngine.Object.FindFirstObjectByType<CameraDirectorComponent>(FindObjectsInactive.Include); _cam = from == null ? null : from.m_mainMatchCamera;
            if (_cam == null) { _empty++; Note("no camera of FM's"); return; }
        }
        var all = root.worldBound; int h = High, w = Mathf.Clamp(Mathf.RoundToInt(h * all.width / Math.Max(1, all.height)), 400, 1600);
        if (_pic != null && (_pic.width != w || _pic.height != h)) { _pic.Release(); UnityEngine.Object.Destroy(_pic); _pic = null; }
        bool made = _pic == null; if (made) _pic = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "olr-match-ground", hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        BlackBox.Made(Part); var was = _cam.targetTexture; float began = Time.realtimeSinceStartup; try { _cam.targetTexture = _pic; _cam.Render(); } finally { _cam.targetTexture = was; }
        double ms = (Time.realtimeSinceStartup - began) * 1000; float light = Light(_pic); bool some = light > 0.02f; Note($"a picture of the ground, {w} x {h}, in {ms:0.0} ms, {light:0.00} bright{(some ? "" : ": empty")}");
        if (!some) { _empty++; if (!made || !_had) _had = false; return; }
        _empty = 0; if (_at == null || _at.panel == null || _at.hierarchy.parent?.Pointer != root.Pointer) { _at?.RemoveFromHierarchy(); Mount(root); _from = now; } _had = true; _at.MarkDirtyRepaint();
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
        _at?.RemoveFromHierarchy(); _at = null; if (_pic != null) { _pic.Release(); UnityEngine.Object.Destroy(_pic); } _pic = null; _cam = null; _was = _had = false; _empty = 0; _took = -1000;
    }
}
