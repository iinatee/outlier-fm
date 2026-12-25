using System;
using System.Linq;
using HarmonyLib;
using SI.Bindable;
using UnityEngine.UIElements;

namespace Outlier;

// The attributes' limits as moved in Preferences > Outlier, on FM's own numbers. The skin gives FM's table of attribute bands a class of
// ours for each (olr-attr-N, patches.py attribute_bands), by the limits it was made with. FM sets that class in one method
// (SIStyleSetterCore.SetClassStyle, see RatingInk): there the number is read, and the class of the step it belongs to now is set in its
// place. Numbers already on screen are put right by ScaleUi's walk, from their text. With the limits as they come, nothing is hooked.
internal static class AttrInk
{
    private const string Prefix_ = "olr-attr-";
    internal static Harmony H;
    private static bool _on, _walked;                // _walked: some elements have another class than FM thinks
    private static int _read, _not, _errors;

    internal static void Tick()
    {
        if (_on || H == null || !Scale.Attributes.Moved && !NumLook.On) return;
        _on = true;
        try
        {
            var m = AccessTools.Method(typeof(SIStyleSetterCore), nameof(SIStyleSetterCore.SetClassStyle), new[] { typeof(string), typeof(bool), typeof(bool) });
            H.Patch(m, prefix: new HarmonyMethod(typeof(AttrInk), nameof(Prefix)));
            Out.Line($"attrink: limits {Scale.Attributes.SaveLimits()}, shown as {Display.Numbers.Now}: following FM's colouring of attributes");
        }
        catch (Exception e) { Out.Line("attrink: FM's numbers keep the limits they came with: " + Settings.FirstLine(e.Message)); }
    }

    // the skin's own limits, which never move
    private static readonly string[] Names = Enumerable.Range(0, Scale.Steps).Select(i => Prefix_ + Scale.Attributes.Key(i)).ToArray();
    private static string Class(int step) => Names[step];

    private static void Prefix(SIStyleSetterCore __instance, ref string ussClass)
    {
        if (_errors > 20 || __instance == null) return;
        if (ussClass == null || !ussClass.StartsWith(Prefix_, StringComparison.Ordinal)) { if (NumLook.On) NumLook.Gone(__instance.Element); return; }
        try
        {
            if (_walked) Clear(__instance);
            if (!Scale.Attributes.Moved && !NumLook.On) return;
            // a figure that can't be read never keeps the box or bar of the last one there
            if (RatingInk.Read(__instance, InkRule.Kind.Attribute) is not { } v) { NumLook.Gone(__instance.Element); return; }
            int n = (int)Math.Round(v);
            // read right: it is the number FM chose its class by
            if (Class(Scale.Attributes.KeyStep(n)) != ussClass) { NumLook.Gone(__instance.Element); if (_not++ == 0) Out.Line($"attrink: {ussClass} with {v:0.##}: not the number FM went by, left as it is"); return; }
            ussClass = Class(Scale.Attributes.Step(n));
            if (NumLook.On) NumLook.Set(__instance.Element, n);
            if (_read++ == 0) Out.Line($"attrink: first number read: {n}, {ussClass}");
        }
        catch (Exception e) { if (_errors++ < 3) Out.Line("attrink: " + Settings.FirstLine(e.Message)); }
    }

    private static void Clear(SIStyleSetterCore c)
    {
        void Off(VisualElement e) { if (e != null) for (int i = 0; i < Scale.Steps; i++) e.RemoveFromClassList(Class(i)); }
        Off(c.Element); Off(c.Element?.hierarchy.parent);
        var all = c.m_visualElementContent;
        for (int i = 0; all != null && i < all.Count && i < 4; i++) Off(all[i]);
    }

    // ScaleUi's walk after a limit was moved: an element with one of the classes gets the one its number has now
    internal static void Put(VisualElement e)
    {
        int has = -1;
        for (int i = 0; i < Scale.Steps && has < 0; i++) if (e.ClassListContains(Class(i))) has = i;
        if (has < 0) return;
        float v = float.NaN;
        void Down(VisualElement at, int deep)
        {
            if (at.TryCast<TextElement>() is { } t) v = InkRule.Shown(InkRule.Kind.Attribute, Dump.Plain(t.text ?? ""));
            for (int i = 0; float.IsNaN(v) && deep < 3 && i < at.hierarchy.childCount && i < 6; i++) Down(at.hierarchy[i], deep + 1);
        }
        Down(e, 0);
        if (float.IsNaN(v)) return;
        if (NumLook.On) NumLook.Set(e, (int)v);
        int now = Scale.Attributes.Step(v);
        if (now == has) return;
        e.RemoveFromClassList(Class(has)); e.AddToClassList(Class(now)); _walked = true;
    }
}
