using System;
using System.Collections.Generic;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;
using Panel = SI.Bindable.Panel;

namespace Outlier;

// After 0.40 (the test page of 26 Dec 2026, "Choose another tab or a filter on a page, go somewhere else and come back. Does the page jump, or lose what you chose, as it
// opens?": The owner marked it as a problem): a page FM makes anew under its picture is put back to how it was left, before the picture goes.
//  * Which tab was open inside it. FM keeps that in a value of the page's own (selectedTabIndex), and its Back button puts it back only on the few pages that are asked
//    for with one. On the Data Hub the way back from a page has it already (BackTo).
//  * How far its lists were scrolled.
// What was chosen in FM's drop-downs has a value of another name on every page, and some of those make FM do something: they are left to FM, which keeps its tables' views.
internal sealed class PageLeft
{
    private const string Hub = "Data Hub";
    private int _hub = -1, _tab = -1; private string _name;
    private readonly List<(string Place, int Number)> _lists = new(); private readonly List<float> _at = new();

    internal bool OnHub => _hub >= 0;
    internal bool Any => _hub > 0 || _tab >= 0 || _lists.Count > 0;
    internal string Said => $"{(_hub > 0 ? $"tab {_hub}" : _tab >= 0 ? $"tab {_tab}" : "its first tab")}{(_lists.Count > 0 ? $", {_lists.Count} scrolled ({string.Join(", ", _at.ConvertAll(a => a.ToString("0", System.Globalization.CultureInfo.InvariantCulture)))})" : "")}";
    internal bool Scrolled => _lists.Count > 0;
    // Does a picture taken with that one show what this one is?
    internal bool Same(PageLeft then) => then != null && then._hub == _hub && then._tab == _tab && PagePlacesRule.Same(_lists, _at, then._lists, then._at);
    // How far the list of this name was scrolled
    internal float At(string list) { for (int i = 0; i < _lists.Count; i++) if (PagePlacesRule.In(_lists[i].Place, list)) return _at[i]; return 0f; }

    internal bool Strays(string key) => PagePictureRule.Strays(key, _hub >= 0 ? "selectedTabIndex" : _name, _hub >= 0 ? _hub : _tab);

    internal static PageLeft Of(VisualElement page)
    {
        var o = new PageLeft();
        if (page.name == Hub) o._hub = CompStats.HubOn ? CompStats.HubTab : Expand.TabOnScreen();
        else
            foreach (string name in new[] { "selectedTabIndex", "selectedFormationSubTabIndex" })
                if (o._tab < 0 && Tab(page, name) is { } k && Number(k) is { } n && n >= 0) { o._tab = n; o._name = name; }
        var now = Lists(page, out var places); var seen = new Dictionary<string, int>();
        for (int i = 0; i < now.Count; i++)
        {
            int n = seen.TryGetValue(places[i], out int was) ? was : 0; seen[places[i]] = n + 1;
            float at = now[i].value - now[i].lowValue;
            if (at > 1f && !float.IsInfinity(at)) { o._lists.Add((places[i], n)); o._at.Add(at); }
        }
        return o;
    }

    // Before the page is there
    internal void Ahead() { if (_hub > 0) BackTo.Want(_hub); }

    // The page is there: its tab. True: FM has more to make now
    internal bool PutTab(VisualElement page)
    {
        if (_tab < 0 || Tab(page, _name) is not { } k || Number(k) is not { } now || now == _tab) return false;
        if (Fm.B.Get(ref k).DataType?.FullName != "System.Int32") return false;      // written in FM's own kind only: another could be a fault inside FM, which closes it
        Fm.B.Set(ref k, TypedValue.Create(_tab));
        return true;
    }
    // The Data Hub's comes by itself
    internal bool TabThere => _hub <= 0 || (_hub == CompStats.HubTab ? CompStats.HubOn : Expand.TabOnScreen() == _hub);

    // Its lists. False: not all of them are long enough yet. far: one that is shorter now goes to its end
    internal bool PutLists(VisualElement page, bool far = false)
    {
        if (_lists.Count == 0) return true;
        var now = Lists(page, out var places); var which = PagePictureRule.Match(places, _lists); bool all = true;
        for (int i = 0; i < which.Length; i++)
        {
            if (which[i] < 0) { all = false; continue; }
            var s = now[which[i]]; float to = s.lowValue + _at[i];
            if (s.highValue < to - 2f) { all = false; if (!far || !(s.highValue > s.lowValue) || float.IsInfinity(s.highValue)) continue; to = s.highValue; }
            if (Math.Abs(s.value - to) > 1f) s.value = to;
        }
        return all;
    }

    // The upright scroll bars of the lists that are on show, and the names each stands in
    private static List<Scroller> Lists(VisualElement page, out List<string> places)
    {
        var o = new List<Scroller>(); var at = new List<string>();
        page.Query(null, "unity-scroller--vertical").ForEach((Il2CppSystem.Action<VisualElement>)(Action<VisualElement>)(e =>
        {
            if (o.Count >= 60 || e.TryCast<Scroller>() is not { } s || !ClubStage.Showing(e.hierarchy.parent)) return;      // the bar itself is out of sight where all of a list fits, or where it has none to be seen
            string place = ""; int named = 0;
            for (var a = e.hierarchy.parent; a != null && a.Pointer != page.Pointer && named < 4; a = a.hierarchy.parent) if (!string.IsNullOrEmpty(a.name)) { place += "/" + a.name; named++; }
            o.Add(s); at.Add(place);
        }));
        places = at; return o;
    }

    // Where FM keeps a value of this name for the page: with what the page was asked for, or in the first of its parts that hold values. Not further up: that would be
    // another page's
    private static Bindings.Key? Tab(VisualElement page, string name)
    {
        var span = Fm.Span(name);
        Bindings.Key? In(Bindings.Key k) => k.IsValid() && Fm.B.Exists(ref k, ref span) ? Bindings.MakeKey(ref k, ref span) : null;
        if (page.TryCast<Panel>() is { } p && In(p.Key) is { } own) return own;
        var next = new Queue<VisualElement>(); next.Enqueue(page);
        for (int n = 0; next.Count > 0 && n < 160; n++)
        {
            var e = next.Dequeue();
            if (e.TryCast<BindingVariables>() is { } v && In(v.Key) is { } k) return k;
            for (int i = 0; i < e.hierarchy.childCount; i++) next.Enqueue(e.hierarchy[i]);
        }
        return null;
    }
    private static int? Number(Bindings.Key k) { double n = ClubAsk.Number(Fm.B.Get(ref k)); return double.IsNaN(n) || n < 0 || n > 60 ? null : (int)n; }
}
