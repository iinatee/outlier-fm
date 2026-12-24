using System;
using System.Collections.Generic;
using System.Linq;
using SI.Bindable;
using SI.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// The team's instructions on Outlier's own pages of a match (MatchGridShape.cs, MatchGridSide.cs). FM's own lists of choices stand on the screen out of sight
// (matchset.py, #OlrTeamSet), made the first time they are asked for: what is set is read off them, and a choice is pressed there, the way Cancel on FM's cards
// does it (CardCancel.cs). So FM checks and keeps every choice itself.
internal sealed class MatchSet
{
    private sealed class One { public VisualElement Root; public SIRadioGroup Radio; public SIButton[] Places; public string[] Words; public int Base = -1, Last = -1, Count = -1; public string BaseSaid = ""; public float Moved; public TextElement Value; }

    private readonly VisualElement _at; private readonly string _part; private VisualElement _box; private readonly List<One> _all = new(); private int _turned; internal const int Groups = 7; private float _next, _from = -1, _pressed = -100, _knew; private bool _told, _late;
    private (int I, int To, float At)? _want;
    internal MatchSet(VisualElement at, string part) { _at = at; _part = part; }
    internal bool Known => _all.Count == SetRule.All.Length;

    // True: something is another than it was. waits: FM says that changes wait to be confirmed; null: it hasn't said yet
    internal bool Tick(float now, StageFacts f, bool? waits)
    {
        if (now < _next) return false; _next = now + (Known ? 0.25f : 0.03f); if (_from < 0) _from = now;
        if (!Find()) { if (_late) _next = now + 2f; if (!_late && now - _from > 6) { _late = true; Out.Line($"{_part}: the instructions didn't come ({_all.Count} of {SetRule.All.Length}): {(_box == null ? "FM's lists aren't on this screen" : "FM hasn't filled them")}"); } return false; }
        bool other = f.Set.Count != _all.Count, fresh = other || !_told; if (other) { f.Set.Clear(); foreach (var _ in _all) f.Set.Add(new SetLine()); }
        for (int i = 0; i < _all.Count; i++)
        {
            var o = _all[i]; var l = f.Set[i]; int at = At(o); string said = at < 0 ? "" : Said(o, at); bool can = Can(o); if (at < 0 && l.At >= 0) continue;      // FM is changing it
            // the words of the choices stay: read again where another is set or their number is another, and while FM may still be writing them
            if (at != o.Last) { o.Last = at; o.Moved = now; o.Count = -1; } int n = o.Radio != null ? o.Radio.m_radioButtons?.Count ?? 0 : o.Places.Length; bool named = false;
            if (n != o.Count || now - _knew < 2 && o.Words.Contains("")) { var words = Named(o); named = o.Words == null || !words.SequenceEqual(o.Words); if (named) o.Words = words; o.Count = n; }
            if (SetRule.InForce(waits, o.Base < 0, Math.Min(now - o.Moved, now - _pressed))) (o.Base, o.BaseSaid) = (at, said); int was = at != o.Base && o.Base >= 0 ? o.Base : -1;
            if (l.At == at && l.Value == said && l.Can == can && l.Was == was && !named && !fresh) continue;
            (l.At, l.Value, l.Can, l.Was, l.Old, l.Words) = (at, said, can, was, o.BaseSaid, o.Words); other = true;
        }
        if (!_told) { _told = true; Out.Line($"{_part}: {_all.Count} instructions read {(now - _from) * 1000:0} ms after they were asked for, {f.Set.Count(l => l.Can)} can be changed: {string.Join(", ", f.Set.Select((l, i) => SetRule.All[i].Name + " " + SetRule.Said(i, l)))}"); }
        if (_want is { } w && now - w.At > 1.2f) { bool took = f.Set[w.I].At == w.To; Out.Line($"{_part}: {SetRule.All[w.I].Name} to {w.To}: {(took ? "FM took it" : $"FM has {f.Set[w.I].At}")}"); _want = null; }
        return other;
    }

    internal void Choose(int i, int to)
    {
        if (i < 0 || i >= _all.Count) return; var o = _all[i]; float now = Time.realtimeSinceStartup; _pressed = now; _next = 0; _want = (i, to, now);
        if (o.Radio != null) { if (o.Radio.m_radioButtons is { } b && to < b.Count && b[to].TryCast<SIRadioButton>() is { } one) one.value = true; }
        else if (to < o.Places.Length) o.Places[to].SimulateButtonClick(false);
    }

    private bool Find()
    {
        if (Known && _all[0].Root.panel != null) return true;
        if (Known) _turned = 0; _all.Clear(); _box = _at?.Q("OlrTeamSet", (string)null); if (_box == null) return false;
        // FM makes what a switch holds when it is first shown: one switch a look, so that no frame is long with it (four lists at a time)
        for (; _turned < Groups; _turned++) if (_box.Q("OlrTeamSetOr" + _turned, (string)null)?.TryCast<BindableSwitchElement>() is { } or && !or.IsVisible(1)) { or.SetVisible(1); _turned++; return false; }
        for (int i = 0; i < SetRule.All.Length; i++)
        {
            var e = _box.Q("OlrSet" + i, (string)null); if (e == null) return false; var o = new One { Root = e, Radio = Radio(e, 0) };
            if (o.Radio == null) { var l = new List<SIButton>(); Buttons(e, false, l, 0); if (l.Count == 0) return false; o.Places = l.ToArray(); } else if (!(o.Radio.m_items?.Count > 0) || !(o.Radio.m_radioButtons?.Count > 0)) return false;
            _all.Add(o);
        }
        _knew = Time.realtimeSinceStartup; return true;
    }
    private static SIRadioGroup Radio(VisualElement e, int deep)
    {
        if (e.TryCast<SIRadioGroup>() is { } r) return r; for (int i = 0; deep < 20 && i < e.hierarchy.childCount; i++) if (Radio(e.hierarchy[i], deep + 1) is { } q) return q; return null;
    }
    private static void Buttons(VisualElement e, bool places, List<SIButton> into, int deep)
    {
        for (int i = 0; deep < 20 && i < e.hierarchy.childCount; i++) { var k = e.hierarchy[i]; if (places && k.TryCast<SIButton>() is { } b) into.Add(b); else Buttons(k, places || k.name == "OlrPlaces", into, deep + 1); }
    }
    private static int At(One o)
    {
        if (o.Radio != null) return o.Radio.m_selectionIndex; const string on = "tactics-multiple-choice-option-button-selected";      // as CardCancel.Lit
        for (int i = 0; i < o.Places.Length; i++) if (o.Places[i].ClassListContains(on) || o.Places[i].hierarchy.parent is { } p && p.ClassListContains(on)) return i; return -1;
    }
    private static bool Can(One o) => o.Radio != null ? o.Radio.m_radioButtons is { Count: > 0 } b && b[0].enabledInHierarchy : o.Places.Any(b => b.enabledInHierarchy);
    private static string[] Named(One o)
    {
        int n = o.Radio != null ? o.Radio.m_radioButtons?.Count ?? 0 : o.Places.Length; var l = new string[n]; for (int i = 0; i < n; i++) l[i] = Text(o.Radio != null ? o.Radio.m_radioButtons[i] : o.Places[i], 0); return l;
    }
    // steps have no words of their own: FM's word for the one that is set stands beside them
    private static string Said(One o, int at) { string s = o.Radio != null ? at < o.Radio.m_radioButtons.Count ? Text(o.Radio.m_radioButtons[at], 0) : "" : Text(o.Places[at], 0); if (s != "") return s; if (o.Value?.panel == null) o.Value = o.Root.Q("OlrValue", (string)null)?.TryCast<TextElement>(); return NowRule.Plain(o.Value?.text ?? ""); }
    private static string Text(VisualElement e, int deep)
    {
        if (e == null || deep > 8) return ""; if (e.TryCast<TextElement>() is { } t && !string.IsNullOrWhiteSpace(t.text)) return NowRule.Plain(t.text);
        for (int i = 0; i < e.hierarchy.childCount; i++) if (Text(e.hierarchy[i], deep + 1) is { Length: > 0 } s) return s; return "";
    }
}
