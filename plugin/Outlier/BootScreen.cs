using System;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// 0.10.18 (owner 22 Dec 2026: "fix all other loading screens so that they use the outlier screen rather than the standard
// fm one"): FM's last start-up film, which plays for as long as FM loads its menu (15 s in the owner's launches), with
// Outlier's loading screen over it: the backdrop, the passing move and the wordmark.
//
// The film itself is left alone (FM waits on it in its own code; its music goes on). The other films are not covered: the
// licences one has to be seen. FM's own screens of that time (version, photosensitivity warning) are drawn over this one:
// it has a panel of its own under all of theirs (SortUnder), and it goes as soon as the warning or a loading screen opens.
// Anything that fails here leaves FM's film as it was.
internal static class BootScreen
{
    public static bool On = true;   // [Launch] OutlierStartScreen
    private const float SortUnder = -1000f;
    private static GameObject _go;
    private static PanelSettings _panel;
    private static Texture2D _back, _mark;
    private static bool _tried;
    private static float _at;

    // Launch.Tick, once, as the last film begins
    public static void Show()
    {
        if (!On || _tried) return;
        _tried = true;
        try
        {
            float t0 = Time.realtimeSinceStartup;
            _back = Picture("Outlier.boot.back.jpg"); _mark = Picture("Outlier.boot.mark.png");
            if (_back == null || _mark == null) { Out.Line("boot: pictures not read, FM's film stays"); Gone(); return; }
            _panel = ScriptableObject.CreateInstance<PanelSettings>();
            _panel.hideFlags = HideFlags.HideAndDontSave;
            _panel.m_DisableNoThemeWarning = true;   // no words in it, so no theme
            _panel.scaleMode = PanelScaleMode.ConstantPixelSize;
            _panel.sortingOrder = SortUnder;
            _go = new GameObject("OutlierBoot") { hideFlags = HideFlags.HideAndDontSave };
            _go.SetActive(false);   // the document looks for its panel as it wakes
            var doc = _go.AddComponent<UIDocument>();
            doc.panelSettings = _panel;
            _go.SetActive(true);
            var root = doc.rootVisualElement;
            if (root == null) { Out.Line("boot: Unity made no panel, FM's film stays"); Gone(); return; }
            float u = Screen.height / 946f;   // FM's own units are 946 to the screen's height at 21:9
            root.pickingMode = PickingMode.Ignore;
            var s = root.style;
            s.position = Position.Absolute; s.left = 0; s.right = 0; s.top = 0; s.bottom = 0;
            s.alignItems = Align.Center; s.justifyContent = Justify.Center;
            s.backgroundColor = new Color(0x0B / 255f, 0x10 / 255f, 0x16 / 255f, 1f);
            s.backgroundImage = new StyleBackground(Background.FromTexture2D(_back));
            s.backgroundSize = new StyleBackgroundSize(new BackgroundSize(BackgroundSizeType.Cover));
            s.backgroundPositionX = new StyleBackgroundPosition(new BackgroundPosition(BackgroundPositionKeyword.Center)); s.backgroundPositionY = new StyleBackgroundPosition(new BackgroundPosition(BackgroundPositionKeyword.Center));
            Loader.Into(root, 245f * u, true);
            var m = new VisualElement { pickingMode = PickingMode.Ignore };
            m.style.position = Position.Absolute; m.style.left = 64f * u; m.style.bottom = 56f * u;
            m.style.height = 80f * u; m.style.width = 80f * u * _mark.width / _mark.height;
            m.style.backgroundImage = new StyleBackground(Background.FromTexture2D(_mark));
            root.Add(m);
            _at = Time.realtimeSinceStartup;
            Out.Line($"boot: Outlier's screen over FM's last start-up film ({(_at - t0) * 1000:0} ms to make)");
        }
        catch (Exception e) { Out.Line("boot: not shown, FM's film stays: " + e.Message.Split('\n')[0]); Gone(); }
    }

    // every screen FM opens
    public static void Opened(string name)
    {
        if (_go != null && name != null && (name.Contains("Photosensitivity") || name.Contains("Loading") || name.Contains("MainMenu"))) Hide(name);
    }

    public static void Hide(string why)
    {
        if (_go == null) return;
        Out.Line($"boot: gone after {Time.realtimeSinceStartup - _at:0.0} s ({why})");
        Gone();
    }

    private static void Gone()
    {
        try { if (_go != null) UnityEngine.Object.Destroy(_go); } catch { }
        try { if (_panel != null) UnityEngine.Object.Destroy(_panel); } catch { }
        try { if (_back != null) UnityEngine.Object.Destroy(_back); if (_mark != null) UnityEngine.Object.Destroy(_mark); } catch { }
        _go = null; _panel = null; _back = _mark = null;
    }

    private static Texture2D Picture(string resource)
    {
        using var s = typeof(BootScreen).Assembly.GetManifestResourceStream(resource);
        if (s == null) return null;
        using var m = new MemoryStream();
        s.CopyTo(m);
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, false, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
        if (ImageConversion.LoadImage(t, (Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<byte>)m.ToArray(), true)) return t;
        UnityEngine.Object.Destroy(t);
        return null;
    }
}
