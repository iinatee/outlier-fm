using System;
using System.Collections.Generic;
using SI.Bindable;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// How FM's attributes are shown (Preferences > Outlier): the number in its colour (as the skin has it), a box in that colour with the number
// dark on it, or the number with a bar under it as long as the attribute. FM's badge for an attribute is the same everywhere: a style setter
// with the class min-width-28px and a class of ours for its step (AttrInk), the number's text inside. Box and bar are written on that badge.
// With Number, nothing is hooked, looked for or written.
internal static class NumLook
{
    private const string Badge = "min-width-28px";
    private static readonly Dictionary<IntPtr, (VisualElement El, int N, int Version)> Done = new();       // the badges with something of ours on them: for which number, in which colours
    private static Texture2D _dot;
    private static int _notes, _none, _errors, _most = 3000;

    internal static bool On => !Display.Numbers.Is("number") && _errors < 20;

    internal static bool IsBadge(VisualElement e) => e.ClassListContains(Badge);
    // The badge of a setter FM has just coloured, or null
    private static VisualElement Of(VisualElement e) => e != null && e.ClassListContains(Badge) ? e : null;

    private static TextElement Words(VisualElement e)
    {
        foreach (string name in AttrSteps.Words) if (e.Q(name, (string)null)?.TryCast<TextElement>() is { } t) return t;
        return null;
    }

    internal static void Set(VisualElement at, int n)
    {
        if (Of(at) is not { } e) return;
        try
        {
            if (Done.TryGetValue(e.Pointer, out var has) && has.N == n && has.Version == Scale.Version) return;
            var words = Words(e);
            if (words == null) { if (_none++ == 0) Out.Line("numlook: a badge without a text of FM's names, left as a number"); return; }
            if (n is < 1 or > 20) { Clear(e); return; }
            if (Done.Count > _most) { Prune(); _most = Math.Max(3000, Done.Count * 2); ScaleUi.Look(); }
            Done[e.Pointer] = (e, n, Scale.Version);
            var ink = Hex(Scale.Attr(n)); var s = e.style;
            if (Display.Numbers.Is("box"))
            {
                Bare(s);
                s.backgroundColor = ink; words.style.color = Hex(Olr.OnFill);
            }
            else
            {
                s.backgroundColor = StyleKeyword.Null; words.style.color = StyleKeyword.Null;
                s.backgroundImage = new StyleBackground(Background.FromTexture2D(Dot)); s.unityBackgroundImageTintColor = ink;
                s.backgroundSize = new StyleBackgroundSize(new BackgroundSize(Length.Percent(n * 5), new Length(3)));
                s.backgroundPositionX = new StyleBackgroundPosition(new BackgroundPosition(BackgroundPositionKeyword.Left));
                s.backgroundPositionY = new StyleBackgroundPosition(new BackgroundPosition(BackgroundPositionKeyword.Bottom));
                s.backgroundRepeat = new StyleBackgroundRepeat(new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat));
            }
            if (_notes++ == 0) Out.Line($"numlook: attributes as {Display.Numbers.Now}: first one {n}");
        }
        catch (Exception x) { if (_errors++ < 3) Out.Line("numlook: " + Settings.FirstLine(x.Message)); }
    }

    // FM gave the badge a class that is no attribute's (nothing to show, a "?")
    internal static void Gone(VisualElement at) { if (Done.Count > 0 && at != null && Done.ContainsKey(at.Pointer)) Clear(at); }

    private static void Bare(IStyle s)
    {
        s.backgroundImage = StyleKeyword.Null; s.unityBackgroundImageTintColor = StyleKeyword.Null; s.backgroundSize = StyleKeyword.Null;
        s.backgroundPositionX = StyleKeyword.Null; s.backgroundPositionY = StyleKeyword.Null; s.backgroundRepeat = StyleKeyword.Null;
    }

    private static void Clear(VisualElement e)
    {
        Done.Remove(e.Pointer);
        try { Bare(e.style); e.style.backgroundColor = StyleKeyword.Null; if (Words(e) is { } w) w.style.color = StyleKeyword.Null; } catch { }
    }

    // Another way was chosen: what is on goes; ScaleUi's walk puts the new one on what stands on screen (AttrInk.Put)
    internal static void Turned() { foreach (var d in new List<(VisualElement El, int, int)>(Done.Values)) Clear(d.El); Done.Clear(); _notes = 0; }

    // FM keeps pages it doesn't show, so what is off the panel is only cleared, never left as it is: it may come back
    private static void Prune() { foreach (var d in new List<(VisualElement El, int, int)>(Done.Values)) { bool off; try { off = d.El.panel == null; } catch { off = true; } if (off) Clear(d.El); } }

    private static Texture2D Dot
    {
        get
        {
            if (_dot != null) return _dot;
            _dot = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            _dot.SetPixel(0, 0, Color.white); _dot.Apply();
            return _dot;
        }
    }
}
