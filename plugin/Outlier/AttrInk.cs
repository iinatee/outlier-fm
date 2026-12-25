using System;
using System.Collections.Generic;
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
    internal static Harmony H;
    private static bool _on;
    private static readonly HashSet<IntPtr> Walked = new();      // elements the walk gave another class than the one FM remembers
    private static string _due;                      // the class an element of Walked must have after FM's call
    private static int _read, _not, _errors, _back;

    internal static void Tick()
    {
        if (_on || H == null || !Scale.Attributes.Moved && !NumLook.On) return;
        _on = true;
        try
        {
            var m = AccessTools.Method(typeof(SIStyleSetterCore), nameof(SIStyleSetterCore.SetClassStyle), new[] { typeof(string), typeof(bool), typeof(bool) });
            H.Patch(m, prefix: new HarmonyMethod(typeof(AttrInk), nameof(Prefix)), postfix: new HarmonyMethod(typeof(AttrInk), nameof(Postfix)));
            Out.Line($"attrink: limits {Scale.Attributes.SaveLimits()}, shown as {Display.Numbers.Now}: following FM's colouring of attributes");
        }
        catch (Exception e) { Out.Line("attrink: FM's numbers keep the limits they came with: " + Settings.FirstLine(e.Message)); }
    }

    private static string Class(int step) => AttrSteps.Class(step);

    private static void Prefix(SIStyleSetterCore __instance, ref string ussClass, bool applyToChildInstead, bool applyToParentInstead)
    {
        _due = null;
        if (_errors > 20 || __instance == null) return;
        bool ours = AttrSteps.Ours(ussClass);
        if (!ours && Walked.Count == 0 && !NumLook.On) return;
        try
        {
            // another setter's class on the same element says nothing about the figure
            if (!ours && !Gave(__instance)) return;
            string cls = ours ? For(__instance, ussClass) : null;
            if (!ours && NumLook.On) NumLook.Gone(__instance.Element);
            if (Walked.Count > 0)
            {
                foreach (var e in At(__instance, applyToChildInstead, applyToParentInstead))
                    if (Walked.Contains(e.Pointer)) { AttrSteps.Off(e.RemoveFromClassList, cls); if (ours) _due = cls; else Walked.Remove(e.Pointer); }
            }
            if (ours) ussClass = cls;
        }
        catch (Exception e) { if (_errors++ < 3) Out.Line("attrink: " + Settings.FirstLine(e.Message)); }
    }

    // FM gives an element no class that it remembers having given: where the walk changed it meanwhile, it is put on here
    private static void Postfix(SIStyleSetterCore __instance, bool applyToChildInstead, bool applyToParentInstead)
    {
        if (_due is not { } cls) return;
        _due = null;
        try
        {
            foreach (var e in At(__instance, applyToChildInstead, applyToParentInstead))
                if (Walked.Remove(e.Pointer) && AttrSteps.On(e.ClassListContains, e.AddToClassList, cls) && _back++ == 0) Out.Line($"attrink: FM left {cls} out of a figure it filled in again, put back");
        }
        catch (Exception e) { if (_errors++ < 3) Out.Line("attrink: " + Settings.FirstLine(e.Message)); }
    }

    // Was the last class FM gave through this setter an attribute's?
    private static bool Gave(SIStyleSetterCore c)
    {
        var was = c.m_addedClasses;
        for (int i = 0; was != null && i < was.Count && i < 4; i++) if (AttrSteps.Ours(was[i])) return true;
        return false;
    }

    // The class a figure gets instead of FM's
    private static string For(SIStyleSetterCore core, string fm)
    {
        if (!Scale.Attributes.Moved && !NumLook.On) return fm;
        // a figure that can't be read never keeps the box or bar of the last one there
        if (RatingInk.Read(core, InkRule.Kind.Attribute) is not { } v) { NumLook.Gone(core.Element); return fm; }
        int n = (int)Math.Round(v);
        // read right: it is the number FM chose its class by
        if (Class(Scale.Attributes.KeyStep(n)) != fm) { NumLook.Gone(core.Element); if (_not++ == 0) Out.Line($"attrink: {fm} with {v:0.##}: not the number FM went by, left as it is"); return fm; }
        string cls = Class(Scale.Attributes.Step(n));
        if (NumLook.On) NumLook.Set(core.Element, n);
        if (_read++ == 0) Out.Line($"attrink: first number read: {n}, {cls}");
        return cls;
    }

    // The elements FM's call is about
    private static List<VisualElement> At(SIStyleSetterCore c, bool child, bool parent)
    {
        var at = new List<VisualElement>(1);
        if (child) { var all = c.m_visualElementContent; for (int i = 0; all != null && i < all.Count && i < 4; i++) if (all[i] != null) at.Add(all[i]); }
        else if ((parent ? c.Element?.hierarchy.parent : c.Element) is { } e) at.Add(e);
        return at;
    }

    // ScaleUi's walk after a limit was moved: an element with one of the classes gets the one its number has now
    internal static void Put(VisualElement e)
    {
        int has = AttrSteps.Of(e.ClassListContains);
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
        e.RemoveFromClassList(Class(has)); e.AddToClassList(Class(now)); Walked.Add(e.Pointer);
    }
}
