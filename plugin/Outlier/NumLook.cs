using System;
using System.Collections.Generic;
using SI.Bindable;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// How FM's attributes are shown (Preferences > Outlier): the number in its colour (as the skin has it), or a box in that colour with the number
// dark on it. (0.33 to 0.35 also had the number with a bar; the owner 25 Dec 2026: "I'm not convinced it has any realistic use case.") FM's badge for an attribute is the same everywhere: a style setter with the class min-width-28px and
// a class of ours for its step (AttrInk), the number's text inside. The box is written on that badge; a foot's number (feet.py) has no badge,
// so there it is written on the number itself.
// With Number, nothing is hooked, looked for or written.
internal static class NumLook
{
    private const string Badge = "min-width-28px";
    private static readonly Dictionary<IntPtr, (VisualElement El, int N, int Version)> Done = new();       // the badges with something of ours on them: for which number, in which colours
    private static int _notes, _none, _errors, _most = 3000;

    internal static bool On => !Display.Numbers.Is("number") && _errors < 20;

    internal static bool IsBadge(VisualElement e) => e.ClassListContains(Badge);
    internal static bool Shown(VisualElement e) => IsBadge(e) || e.ClassListContains(Foot);      // ScaleUi's walk
    // What is written on: the badge of a setter FM has just coloured, a foot's number, or null
    private static VisualElement Of(VisualElement e) => e == null ? null : IsBadge(e) ? e : e.ClassListContains(Foot) ? e.Q(FootText, (string)null) : null;
    private const string Foot = "olr-foot-number", FootText = "OlrFootNumberText";      // feet.py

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
            bool foot = !IsBadge(e);
            var words = foot ? e.TryCast<TextElement>() : Words(e);
            if (words == null) { if (_none++ == 0) Out.Line("numlook: a badge without a text of FM's names, left as a number"); return; }
            if (n is < 1 or > 20) { Clear(e); return; }
            if (Done.Count > _most) { Prune(); _most = Math.Max(3000, Done.Count * 2); ScaleUi.Look(); }
            Done[e.Pointer] = (e, n, Scale.Version);
            var ink = Hex(Scale.Attr(n)); var s = e.style;
            s.backgroundColor = ink; words.style.color = Hex(Olr.OnFill);
            if (foot) { s.paddingLeft = s.paddingRight = 4; s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = 4; }
            if (_notes++ == 0) Out.Line($"numlook: attributes as {Display.Numbers.Now}: first one {n}");
        }
        catch (Exception x) { if (_errors++ < 3) Out.Line("numlook: " + Settings.FirstLine(x.Message)); }
    }

    // FM gave the badge a class that is no attribute's (nothing to show, a "?")
    internal static void Gone(VisualElement at) { if (Done.Count > 0 && Of(at) is { } e && Done.ContainsKey(e.Pointer)) Clear(e); }

    private static void Bare(IStyle s)
    {
        s.paddingLeft = s.paddingRight = s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = StyleKeyword.Null;
    }

    private static void Clear(VisualElement e)
    {
        Done.Remove(e.Pointer);
        try { Bare(e.style); e.style.backgroundColor = StyleKeyword.Null; if ((IsBadge(e) ? Words(e) : e) is { } w) w.style.color = StyleKeyword.Null; } catch { }
    }

    // Another way was chosen: what is on goes; ScaleUi's walk puts the new one on what stands on screen (AttrInk.Put)
    internal static void Turned() { foreach (var d in new List<(VisualElement El, int, int)>(Done.Values)) Clear(d.El); Done.Clear(); _notes = 0; }

    // FM keeps pages it doesn't show, so what is off the panel is only cleared, never left as it is: it may come back
    private static void Prune() { foreach (var d in new List<(VisualElement El, int, int)>(Done.Values)) { bool off; try { off = d.El.panel == null; } catch { off = true; } if (off) Clear(d.El); } }
}
