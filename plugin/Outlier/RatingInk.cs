using System;
using System.Collections.Generic;
using System.Diagnostics;
using HarmonyLib;
using Il2CppInterop.Runtime;
using SI.Bindable;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// 0.10.15 (owner 22 Dec 18:51, on 0.10.14: "They take a second to load, almost everywhere, and change colours. They need to
// be instant."): FM's ratings, the form bars and the compared attributes get their colour in the same call in which FM fills
// them in, so they are never drawn in another one.
//
// Before, FM coloured a rating by its whole number, drew it, and CellColour found and recoloured it later: up to a second in a
// table it had to look through, longer elsewhere. FM's way of colouring is one method: a style setter (SIStyleSetter) is bound
// to the figure, and each time the figure arrives or changes it looks a class up and sets it (SIStyleSetterCore.SetClassStyle).
// That call is followed here. At that moment the exact figure still stands in the setter's binding (its BindingBag, by the
// first request in it), so nothing is asked of FM and nothing is waited for. What each class stands for: InkRule.
//
// The figure read is checked against the class FM chose from it, and a moment later against the text beside it, which wins; the
// log says how often ("ratingink: ... put right"). Should the figure not be readable at all, CellColour does the work as it did.
internal static class RatingInk
{
    private sealed class Ink
    {
        public SIStyleSetterCore Core;            // held, so its address stays its own
        public InkRule.Kind Kind;
        public VisualElement Box;                 // the pill, the bar's setter, or the attribute's setter
        public readonly List<VisualElement> Bars = new(1);
        public TextElement Te;                    // the figure's own text (none for a bar)
        public bool Leave, Placed, Training;      // Leave: not one of ours. Placed: decided where it stands. Training: a training rating, with a scale of its own
        public bool Set, InMatch, Own;            // Set: something of ours may be on it. Own: the figure is FM's binding's, not the text's
        public float Figure = float.NaN;
        public uint? Rgb;                         // our colour on it (null: FM's)
        public int Look = -1, Try;                // the frame its text is looked at next (-1: not waiting), and how often it was
        public float GoneAt = -1f;
    }

    private static readonly Dictionary<IntPtr, Ink> Inks = new();
    private static readonly List<Ink> All = new();       // the same, for the sweep
    private static readonly List<Ink> Due = new();       // whose text is to be looked at
    private static readonly int[] Looks = { 1, 6, 30 };  // frames to a text's first, second and last look: it comes with the figure, or just after
    private const int Most = 4000;
    private const float Keep = 60f;                      // FM takes a hidden page off the panel and puts it back
    private const double CheckMs = 0.15;
    internal const string TrainingClass = "olr-training-rating";
    private const float Fill = 0.4f, Rim = 0.85f;        // FM's fill for the pill, and its edge in the full colour

    private static bool _on;
    private static int _errors, _seen, _read, _odd, _put, _trained, _right, _wrong, _tellAt = 100, _sweep, _notes, _kinds;
    private static long _calls, _ticks;
    private static readonly int[] NotRead = new int[4];  // by kind
    private static VisualElement _opened;
    private static float _openedAt;

    // True while FM's calls are followed and give the figures: CellColour has nothing to do then.
    internal static bool On => _on;

    internal static void Install(Harmony h)
    {
        var m = AccessTools.Method(typeof(SIStyleSetterCore), nameof(SIStyleSetterCore.SetClassStyle), new[] { typeof(string), typeof(bool), typeof(bool) });
        if (m == null) { Out.Line("ratingink: FM's colouring not found; ratings are coloured after it, as before"); return; }
        h.Patch(m, postfix: new HarmonyMethod(typeof(RatingInk), nameof(SetPostfix)));
        _on = true;
        Out.Line("ratingink: following FM's colouring of ratings, form bars and compared attributes");
    }

    // FM has just given an element its class. Called for every style setter in the game, so what isn't ours leaves at once.
    private static void SetPostfix(SIStyleSetterCore __instance, string ussClass, bool applyToChildInstead)
    {
        if (!_on) return;
        _calls++;
        var kind = InkRule.Of(ussClass);
        if (kind == InkRule.Kind.None || __instance == null) return;
        long t0 = Stopwatch.GetTimestamp();
        try { Follow(__instance, kind, ussClass, applyToChildInstead); }
        catch (Exception e) { Failed(e); }
        _ticks += Stopwatch.GetTimestamp() - t0;
    }

    private static void Failed(Exception e)
    {
        if (_errors++ < 3) Out.Line("ratingink: " + Settings.FirstLine(e.Message));
        if (_errors >= 40 && _errors > _read) GiveUp("too many errors");
    }

    private static void GiveUp(string why)
    {
        _on = false;
        foreach (var k in All) try { if (!k.Leave) Plain(k); } catch { }
        Inks.Clear(); All.Clear(); Due.Clear();
        Ratings.Adopt();
        Out.Line($"ratingink: off ({why}); ratings are coloured after FM's, as before");
    }

    private static void Follow(SIStyleSetterCore core, InkRule.Kind kind, string cls, bool child)
    {
        if (!Inks.TryGetValue(core.Pointer, out var k))
        {
            if (All.Count >= Most) Prune();
            k = new Ink { Core = core, Kind = kind, Set = true };
            Find(k, child);
            Inks[core.Pointer] = k; All.Add(k);
        }
        if (k.Leave) return;
        _seen++;
        if (MatchMode.Live) { Plain(k); k.Figure = float.NaN; k.InMatch = true; return; }   // a match in play keeps FM's bands
        k.InMatch = false;
        if (!k.Placed) { Place(k); if (k.Leave) return; }
        k.Own = true;
        if (InkRule.Empty(kind, cls)) k.Figure = float.NaN;
        // FM chooses a training rating's class by a number that need not be the rating (TrainingRatingColourIndex): the text is what is read
        else if (k.Training) { k.Own = false; float was = k.Figure; k.Figure = k.Te == null ? float.NaN : Text(k); if (float.IsNaN(k.Figure)) k.Figure = was; if (k.Te != null) Wait(k); }
        else
        {
            float f = Read(core, kind) is { } v ? InkRule.Figure(kind, v) : float.NaN;
            bool odd = !InkRule.Fits(kind, cls, f);
            if (odd && _odd++ < 3) Out.Line($"ratingink: {cls} with {f:0.00}: not the figure FM went by, its text is waited for");
            if (float.IsNaN(f) || odd)
            {
                // FM's class shows until the text says more; never the last figure's colour on another one
                k.Figure = float.NaN; k.Own = false;
                if (++NotRead[(int)kind] == 60 && _read == 0) { GiveUp("the figures can't be read"); return; }
            }
            else { k.Figure = f; _read++; }
            if (k.Te != null) Wait(k);
        }
        if (k.Placed) Paint(k); else Wait(k);
        First(k, cls);
        if (_seen >= _tellAt) { _tellAt *= 4; Tell(); }
    }

    // ---- where it stands -------------------------------------------------------------------------------------------

    private static void Find(Ink k, bool child)
    {
        var e = k.Core.Element;
        k.Box = e;
        if (e == null) { k.Leave = true; return; }
        switch (k.Kind)
        {
            case InkRule.Kind.Pill:
                // training's: named by a class of ours on FM's setter (bubbles.py), which colours itself or its first child
                if (e.ClassListContains(TrainingClass))
                {
                    k.Training = k.Placed = true; var on = k.Core.m_visualElementContent; if (child && on != null && on.Count > 0 && on[0] != null) k.Box = on[0];
                    k.Te = e.Q("text", (string)null)?.TryCast<TextElement>(); k.Leave = k.Te == null; if (!k.Leave && _trained++ == 0) Out.Line("ratingink: training ratings of FM's own have their scale"); break;
                }
                // #Expect > #ValidRating > #Background > #text
                if (e.name != "Background" || e.hierarchy.parent?.name != "ValidRating") { k.Leave = true; return; }
                k.Te = e.Q("text", (string)null)?.TryCast<TextElement>();
                break;
            case InkRule.Kind.Bar:
                k.Placed = true;
                if (!child) { k.Bars.Add(e); break; }
                var all = k.Core.m_visualElementContent;
                for (int i = 0; all != null && i < all.Count && i < 4; i++) if (all[i] != null) k.Bars.Add(all[i]);
                k.Leave = k.Bars.Count == 0;
                break;
            case InkRule.Kind.Attribute:
                k.Placed = true;
                k.Te = e.Q((string)null, "attributes-value-cell")?.TryCast<TextElement>();
                k.Leave = k.Te == null;
                break;
        }
    }

    // A pill outside a table may be training's: told by what is around it, once it is on a page.
    private static void Place(Ink k)
    {
        if (k.Box.panel == null) return;
        k.Placed = true;
        k.Training = CellColour.Training(k.Box.hierarchy.parent, out string where, out _); if (k.Training) k.Own = false;
        if (where != null && _notes++ < 10) Out.Line($"ratingink: a rating {(k.Training ? "of training's, with its own scale" : "coloured")}, in {where}");
    }

    // ---- the figure ------------------------------------------------------------------------------------------------

    private static IntPtr _handlerClass, _bagClass;
    private static int _kindAt, _bagAt;

    // The figure FM's binding holds for this setter: of a comparison the setter's own, which is asked for before the other
    // player's (the bag's list starts with the last one asked for).
    internal static unsafe double? Read(SIStyleSetterCore core, InkRule.Kind kind)
    {
        var h = core.m_bindingHandler;
        if (h == null) return null;
        IntPtr p = h.Pointer, c = IL2CPP.il2cpp_object_get_class(p);
        if (c != _handlerClass && !Learn(c)) return null;
        if (*((byte*)p + _kindAt) != 2) return null;             // BindingMethodKind.VisualFunction: only then is there a bag
        IntPtr bag = *(IntPtr*)((byte*)p + _bagAt);
        if (bag == IntPtr.Zero || IL2CPP.il2cpp_object_get_class(bag) != _bagClass) return null;
        double? found = null;
        int n = 0;
        for (var r = new BindingBag(bag).m_head; r != null && n < 8; r = r.Next, n++)
        {
            if (r.m_kind != BindingBag.Request.Kind.Binding) continue;
            var v = Fm.Num(r.Value);
            if (v != null || kind == InkRule.Kind.Attribute) found = v;
        }
        return found;
    }

    // BindingHandler<T> and what is in it, from FM's own type information: the wrapper's generic fields don't give the bag
    // without a copy of the whole state each time.
    private static bool Learn(IntPtr c)
    {
        int At(IntPtr klass, string field)
        {
            IntPtr f = IL2CPP.il2cpp_class_get_field_from_name(klass, field);
            return f == IntPtr.Zero ? -1 : (int)IL2CPP.il2cpp_field_get_offset(f);
        }
        int method = At(c, "m_binding"), state = At(c, "m_state");
        IntPtr vf = Il2CppClassPointerStore<State.VisualFunctionState>.NativeClassPtr, dir = Il2CppClassPointerStore<State.DirectState>.NativeClassPtr;
        int bag = At(vf, "Bag") - At(dir, "Key");                // a boxed struct's fields count its header too: Key is the first
        IntPtr bc = Il2CppClassPointerStore<BindingBag>.NativeClassPtr;
        bool ok = method >= 16 && state > method && bag is >= 8 and <= 48 && bag % 8 == 0 && bc != IntPtr.Zero && IL2CPP.il2cpp_class_instance_size(c) >= state + bag + 8;
        if (_handlerClass == IntPtr.Zero) Out.Line($"ratingink: FM's binding: method at {method}, state at {state}, its bag at +{bag}{(ok ? "" : ": not as expected")}");
        if (!ok) return false;
        _handlerClass = c; _bagClass = bc; _kindAt = method; _bagAt = state + bag;
        return true;
    }

    // ---- the colour ------------------------------------------------------------------------------------------------

    private static void Paint(Ink k)
    {
        uint? rgb = InkRule.Rgb(k.Kind, k.Figure, k.Training);
        if (rgb == null) { Plain(k); return; }
        if (rgb == k.Rgb) return;
        var col = Hex(rgb.Value);
        switch (k.Kind)
        {
            case InkRule.Kind.Pill:
                var s = k.Box.style;
                s.backgroundColor = new Color(col.r, col.g, col.b, Fill);
                var rim = new Color(col.r, col.g, col.b, Rim);
                s.borderTopColor = rim; s.borderRightColor = rim; s.borderBottomColor = rim; s.borderLeftColor = rim;
                break;
            case InkRule.Kind.Bar: foreach (var b in k.Bars) b.style.backgroundColor = col; break;
            default: k.Te.style.color = col; break;
        }
        k.Rgb = rgb; k.Set = true;
        _put++;
    }

    // As FM's classes have it.
    private static void Plain(Ink k)
    {
        if (!k.Set) return;
        k.Set = false; k.Rgb = null;
        switch (k.Kind)
        {
            case InkRule.Kind.Pill:
                var s = k.Box.style;
                s.backgroundColor = StyleKeyword.Null;
                s.borderTopColor = StyleKeyword.Null; s.borderRightColor = StyleKeyword.Null; s.borderBottomColor = StyleKeyword.Null; s.borderLeftColor = StyleKeyword.Null;
                break;
            case InkRule.Kind.Bar: foreach (var b in k.Bars) b.style.backgroundColor = StyleKeyword.Null; break;
            default: if (k.Te != null) k.Te.style.color = StyleKeyword.Null; break;
        }
    }

    // ---- each frame ------------------------------------------------------------------------------------------------

    private static void Wait(Ink k)
    {
        k.Try = 0;
        if (k.Look < 0) Due.Add(k);
        k.Look = Beat.Count + Looks[0];
    }

    private static int _scale = -1, _ratings = -1;

    internal static void Tick(float now)
    {
        if (!_on) return;
        if (_opened != null) Turn(now);
        // a colour changed in the panel, or the league's limits moved: all at once, also what is on a hidden page
        if (_scale != Scale.Version || _ratings != Ratings.Version)
        {
            _scale = Scale.Version; _ratings = Ratings.Version;
            foreach (var k in All) if (!k.Leave && !float.IsNaN(k.Figure)) try { Paint(k); } catch { }
        }
        int frame = Beat.Count;
        if (Due.Count > 0)
        {
            long until = TableFill.Budget(CheckMs);
            for (int i = Due.Count - 1; i >= 0; i--)
            {
                var k = Due[i];
                if (k.Look > frame) continue;
                bool done = true;
                try { done = Look(k, frame); } catch (Exception e) { Failed(e); if (!_on) return; }
                if (done) { k.Look = -1; Due[i] = Due[^1]; Due.RemoveAt(Due.Count - 1); }
                if (Stopwatch.GetTimestamp() > until) break;
            }
        }
        if (All.Count > 0) Sweep(now);
    }

    // The text beside a figure FM has just filled in. True: nothing more to look at.
    private static bool Look(Ink k, int frame)
    {
        if (k.Leave) return true;
        if (!k.Placed)
        {
            Place(k);
            if (k.Leave) return true;
            if (!k.Placed) return ++k.Try > 3 || Later(k, frame, 10);   // then with its next figure, or the sweep
            Paint(k);
        }
        if (k.Te == null) return true;
        bool last = ++k.Try >= Looks.Length;
        float shown = Text(k);
        if (float.IsNaN(shown)) return last || Later(k, frame, Looks[k.Try]);
        if (InkRule.Rgb(k.Kind, shown, k.Training) == k.Rgb) { if (k.Own) { _right++; return true; } }
        else if (k.Own && !last) { }                                    // the last player's text may still stand beside a new figure
        else
        {
            // the text is what is read: it wins
            if (k.Own && _wrong++ < 5) Out.Line($"ratingink: {k.Kind} read as {k.Figure:0.00} shows {shown:0.00}: put right");
            k.Figure = shown; k.Own = false;
            Paint(k);
        }
        return last || Later(k, frame, Looks[k.Try]);
    }

    private static bool Later(Ink k, int frame, int by) { k.Look = frame + by; return false; }

    private static float Text(Ink k)
    {
        string t = k.Te.text ?? "";
        float f = InkRule.Shown(k.Kind, t);
        return float.IsNaN(f) && t.Length > 11 ? InkRule.Shown(k.Kind, Dump.Plain(t)) : f;
    }

    // Two a frame: what no call of FM's was seen for (a match over, a page put back), and what left the screen for good.
    private static void Sweep(float now)
    {
        for (int n = 0; n < 2 && All.Count > 0; n++)
        {
            if (++_sweep >= All.Count) _sweep = 0;
            var k = All[_sweep];
            try
            {
                if (k.Box?.panel == null)
                {
                    if (k.GoneAt < 0f) k.GoneAt = now;
                    else if (now - k.GoneAt > Keep) Drop(_sweep);
                    continue;
                }
                k.GoneAt = -1f;
                if (k.Leave || k.Te == null || k.Look >= 0 || MatchMode.Live) continue;
                if (!k.Placed) { Wait(k); continue; }
                float shown = Text(k);
                if (!float.IsNaN(shown) && InkRule.Rgb(k.Kind, shown, k.Training) != k.Rgb)
                {
                    if (k.InMatch) { k.InMatch = false; if (k.Placed) { k.Figure = shown; Paint(k); } } else Wait(k);
                }
            }
            catch { Drop(_sweep); }
        }
    }

    private static void Drop(int i)
    {
        var k = All[i];
        if (k.Look >= 0) { Due.Remove(k); k.Look = -1; }
        Inks.Remove(k.Core.Pointer);
        All[i] = All[^1]; All.RemoveAt(All.Count - 1);
    }

    private static void Prune()
    {
        for (int i = All.Count - 1; i >= 0; i--)
        {
            bool gone = true;
            try { gone = All[i].Box?.panel == null; } catch { }
            if (gone) Drop(i);
        }
        if (All.Count >= Most) { Inks.Clear(); All.Clear(); Due.Clear(); }
    }

    // ---- the league's limits --------------------------------------------------------------------------------------

    // FM opened a screen or a pop-up (ScreenTime). The limits of a league read that ended meanwhile are taken over with the next
    // full page, which is still fading in: ratings that stand on screen don't change colour.
    internal static void Opened(VisualElement root)
    {
        if (!_on || !Ratings.Waiting) return;
        _opened = root; _openedAt = Time.realtimeSinceStartup;
    }

    private static void Turn(float now)
    {
        bool done = now - _openedAt > 1f;
        try
        {
            var page = _opened.panel?.visualTree;
            if (page != null)
            {
                Rect r = _opened.worldBound, all = page.worldBound;
                if (r.width > 1f && all.width > 1f)
                {
                    done = true;
                    if (r.width > all.width * 0.6f && r.height > all.height * 0.5f && Ratings.Adopt()) Out.Line($"ratings: the last league read's limits from this page on: {Ratings.Save()}");
                }
            }
        }
        catch { done = true; }
        if (done) _opened = null;
    }

    // ---- the log --------------------------------------------------------------------------------------------------

    private static void First(Ink k, string cls)
    {
        int bit = 1 << (int)k.Kind;
        if ((_kinds & bit) != 0 || k.Rgb == null) return;
        _kinds |= bit;
        Out.Line($"ratingink: first {k.Kind}: {k.Figure:0.00} ({cls}) coloured {k.Rgb:X6} in FM's own call");
    }

    private static void Tell() =>
        Out.Line($"ratingink: {_seen} figures from FM, {_read} read and coloured in the same call ({_put} changes of colour), {NotRead[1]} ratings, {NotRead[2]} bars, {NotRead[3]} attributes not read; {_right} agree with their text, {_wrong} put right; {All.Count} followed; {_ticks * 1000.0 / Stopwatch.Frequency:0.0} ms in all, of {_calls} classes FM set");
}
