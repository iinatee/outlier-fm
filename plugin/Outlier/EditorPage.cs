using System;
using System.Collections.Generic;
using System.Linq;
using SI.Bindable;
using SI.Core;
using SI.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// The in-game editor's panel (EditorPlan draws it). Here: when, what FM's sections are, and what a press does.
//
//  * The page is FM's own, as ingameeditor.py lays it out: its fields, lists and buttons, and what they write, are FM's. FM's page shows the section in a name of the page's own
//    ("field"), which its rows of tabs fill. A press here fills that name with the section chosen, at whatever depth it stands, as FM's own tabs do: one press, and only that is made.
//    Sections read side by side (a page of attributes) go into places of ours beside it ("olrbeside1" to "olrbeside4").
//  * A part of a kit is a line of FM's list, chosen as its own button does.
//  * FM's tabs are there until the panel is, and stay where it isn't: switched off, FM says nothing, one section only, a value of another kind than FM's own, or a fault.
//  * FM leaves the names of some lines empty (a club's Conditional Fees and Sell On Clauses, the owner's pictures of 0.57.0): what it does say of the line stands there instead.
// Nothing here writes to the game. [Views] EditorPanel. Log: "editor:", with how long each section or part took to stand.
internal static class EditorPage
{
    private const string Panel = "IGEGenericCard", Part = "editor", Led = "olr-ige-led", Kits = "olr-ige-kits", Pictured = "olr-ige-pictured";
    private const float Every = 0.05f, Enough = 0.45f, GiveUp = 2.5f, Settle = 0.12f, Longest = 3f;

    private static VisualElement _root, _menu, _report, _page, _box, _tabs, _names, _left;
    private static ClubView _view; private static bool _broken, _kits, _led, _drawn, _first;
    private static ClubAsk _ask; private static (Bindings.Key Key, Bindings.ValueChangedCallback Cb) _watch; private static bool _watched;
    private static List<EdSection> _all = new(); private static List<EdGroup> _groups = new(); private static int _version = -1;
    private static string _chosen; private static readonly Dictionary<string, string> Was = new();      // the choice left on each page of the editor, by group and name, for the way back to it
    private static float _at, _pollAt, _next, _readAt, _w; private static int _faults, _lines, _again, _sections, _readings;
    private static bool Wanted => !_broken && Settings.On("EditorPanel") && !Settings.PartOff(Part);
    private static void Note(string s) { if (_lines++ < 80) Out.Line($"{Part}: {s}"); }

    // ---- where it is ---------------------------------------------------------------------------------------------------------------------------------------

    // Fade's hook for every screen FM opens
    internal static void Opened(VisualElement e)
    {
        if (!Wanted || e == null) return;
        if (_root?.panel == null) for (var a = e; a != null; a = a.hierarchy.parent) if (a.name == "MainUIDocument-container") { _root = a; _menu = _report = null; break; }
        if (e.name == Panel) Notice(e);
    }
    private static void Notice(VisualElement e)
    {
        if (_page != null && _page.Pointer == e.Pointer || _left != null && _left.Pointer == e.Pointer) return; Drop(); _page = e; _left = null; _at = Time.realtimeSinceStartup; _next = 0f; _pressed = _at; _what = "the editor"; _first = true;
    }

    // A page FM only brings back is announced by nothing
    private static void Poll(float now)
    {
        if (now < _pollAt || _page != null) return; _pollAt = now + 0.2f; if (_root?.panel == null) return;
        _menu ??= _root.Q("MenuBody", (string)null); _report ??= _root.Q("ReportBody", (string)null);
        foreach (var body in new[] { _report, _menu }) for (int i = (body?.hierarchy.childCount ?? 0) - 1; i >= 0; i--) if (body.hierarchy[i] is { } e && e.name == Panel && ClubStage.Showing(e)) { Notice(e); return; }
    }

    private static void EndRead()
    {
        try { _ask?.End(); } catch { } _ask = null; if (_watched) { _watched = false; try { var l = new List<(Bindings.Key, Bindings.ValueChangedCallback)> { _watch }; Fm.Release(l); } catch { } } _watch = default;
        _all = new(); _groups = new(); _version = -1; _chosen = null; _drawn = false; _again = 0; _sections = 0; Wordless.Clear(); WordsAsk?.End(); WordsAsk = null; _part = -1;
    }
    private static void Lead(bool on) { _led = on; try { foreach (var e in new[] { _page, _tabs }) if (e != null) { if (on) e.AddToClassList(Led); else e.RemoveFromClassList(Led); } } catch { } try { if (_box != null) _box.style.display = on ? DisplayStyle.Flex : DisplayStyle.None; } catch { } }
    private static void Drop() { Lead(false); Show(true); EndRead(); try { _view?.Dispose(); } catch { } _view = null; _page = _box = _tabs = _names = null; _timing = false; _w = 0; _lostAt = _findAt = _keptAt = 0; _oddHeld = false; _lostTold = _fewTold = false; }
    private static void ToFm(string why) { Note(why + ": FM's own tabs stay"); var p = _page; Drop(); _left = p; }
    internal static void NewSave() { try { Drop(); } catch { } Was.Clear(); _left = _root = _menu = _report = null; _broken = false; _faults = 0; }

    // ---- each frame ----------------------------------------------------------------------------------------------------------------------------------------

    internal static void Tick(float now)
    {
        if (_broken) return;
        try
        {
            if (!Wanted) { if (_page != null) Drop(); return; }
            Poll(now); if (_page == null) return; if (_page.panel == null) { Drop(); return; }
            _ask?.Pump(Idle.ForPage(2)); WordsAsk?.Pump(Idle.ForPage(1)); if (_view != null && _drawn) _view.Pump(4);
            if (_timing) Timed(now); if (_part >= 0) Parted(now);
            if (now < _next) return; _next = now + Every;
            if (_box?.panel == null) { _box = _page.Q("OlrEditorPanel", (string)null); if (_box == null) { if (now - _at > GiveUp) ToFm("the page is not as Outlier makes it"); return; } }
            Find(now); if (_tabs == null || _page == null) return; if (_ask == null) { Read(now); return; } Made(now); if (_led) { Kept(now); Lines(now); Picture(); }
        }
        catch (Exception e)
        {
            _broken = ++_faults >= ClubStage.MaxFaults; Out.Line($"{Part}: {(_broken ? "off for this session" : "a fault")}: {Hover.FirstLine(e.Message)} {ClubPage.Where(e)}"); try { ToFm("a fault"); } catch { _page = null; }
        }
    }

    // FM's page of sections that is open: each tab of the editor has its own. 0.58.0 went by the styles of everything above it (ClubStage.Showing) and only looked in the page that
    // was announced: on a club it found none in 12 s, and said nothing. Now it is the one that shows best (Seen), in whichever of FM's editor pages it stands. Each way out says why.
    private static void Find(float now)
    {
        if (_tabs != null && Seen(_tabs) == 3) { _lostAt = 0; return; } if (_lostAt == 0) { _lostAt = now; _findAt = 0; } if (now < _findAt) return; if (_tabs != null && !Stands(_page)) { _findAt = now + 0.2f; return; }      // the page was left, and FM or PageKeep has it aside
        float since = now - _lostAt; bool wide = since > 0.6f && _root?.panel != null; _findAt = now + (since < 0.6f ? 0.05f : since < 5f ? 0.3f : since < 15f ? 1f : 4f);      // at once in the announced page, then in all of them, less often the longer it takes
        var all = UQueryExtensions.Query(wide ? _root : _page, "OlrEditorTabs", (string)null).ToList(); var seen = new List<(int, bool, bool)>(); for (int i = 0; i < all.Count; i++) seen.Add((Seen(all[i]), In(all[i], _page), _tabs != null && all[i].Pointer == _tabs.Pointer));
        int at = EditorPlan.Open(seen, since > 0.6f ? 1 : 3); if (at < 0) { if (since > GiveUp && !_lostTold && _tabs == null) { _lostTold = true; Lost(all); } return; }
        var open = all[at]; if (_tabs != null && open.Pointer == _tabs.Pointer) { _findAt = now + 0.3f; return; }      // still the one, though something above it says hidden: another tab has to be noticed soon all the same
        if (!In(open, _page)) { VisualElement page = open; while (page != null && page.name != Panel) page = page.hierarchy.parent; if (page == null) { if (!_lostTold) { _lostTold = true; Note("the tabs on the screen are in no page of the editor"); } return; } Note("the page on the screen is another than the one FM announced"); float was = _at; Drop(); _page = page; _at = was; _box = _page.Q("OlrEditorPanel", (string)null); if (_box == null) return; }
        bool turned = _tabs != null; if (turned) { Lead(false); Show(true); EndRead(); } _tabs = open; _names = open.Q("SecondTabBindVariables", (string)null); _lostAt = 0;
        if (!ClubStage.Showing(open) && _oddly++ < 3) Note("the tabs are on the screen though " + Hides(open));
        _kits = false; for (var a = open; a != null && a.Pointer != _page.Pointer; a = a.hierarchy.parent) if (a.ClassListContains(Kits)) _kits = true;
        if (turned) { _pressed = Time.realtimeSinceStartup; _first = true; } _what = _kits ? "Kit Details" : "a page of sections"; _timing = false;
    }
    private static float _lostAt, _findAt; private static bool _lostTold; private static int _oddly;

    private static bool Stands(VisualElement e)
    {
        if (e?.panel == null) return false; var r = e.worldBound; if (!(r.width > 400 && r.height > 40)) return false; var all = e.panel.visualTree.worldBound;      // (false for NaN too: not laid out yet)
        return r.center.x > all.xMin && r.center.x < all.xMax && r.yMin < all.yMax && r.yMax > all.yMin;      // a page that is kept stands beside the screen (PageKeep)
    }
    // 3: on the screen and nothing above it hidden. 2: nothing hidden up to its page. 1: it has a size on the screen, though something in the page says hidden (a tab that was left can keep its size). 0: no
    private static int Seen(VisualElement e)
    {
        if (!Stands(e)) return 0; if (ClubStage.Showing(e)) return 3; for (var a = e; a != null; a = a.hierarchy.parent) { if (a.resolvedStyle.display == DisplayStyle.None) return 1; if (a.name == Panel) return 2; } return 1;
    }
    private static bool In(VisualElement e, VisualElement page) { for (var a = e; a != null; a = a.hierarchy.parent) if (a.Pointer == page.Pointer) return true; return false; }
    private static string Hides(VisualElement e)
    {
        for (var a = e; a != null; a = a.hierarchy.parent) { string who = $"{Fm.Cls(a)} #{a.name}"; if (a.resolvedStyle.display == DisplayStyle.None) return who + " above them is hidden"; if (PageKeep.Away(a)) return who + " above them is a page that is kept aside"; }
        return "nothing above them is hidden";
    }
    private static void Lost(Il2CppSystem.Collections.Generic.List<VisualElement> all)
    {
        int pages = 0; try { pages = UQueryExtensions.Query(_root ?? _page, Panel, (string)null).ToList().Count; } catch { }
        var said = new List<string>(); for (int i = 0; i < all.Count && i < 4; i++) { var r = all[i].worldBound; said.Add($"{r.width:0} x {r.height:0} at {r.x:0}, {r.y:0}{(In(all[i], _page) ? "" : " in another page")}, {Hides(all[i])}"); }
        Note($"no section of the page is on the screen after {GiveUp} s, FM's own tabs stay until one is: {pages} pages of the editor, {all.Count} places for sections{(said.Count == 0 ? "" : ": " + string.Join("; ", said))}");
    }

    // ---- what FM's sections are ----------------------------------------------------------------------------------------------------------------------------

    private static Bindings.Key Names() { var v = _names?.TryCast<BindingVariables>(); return v != null ? v.Key : default; }
    private static Bindings.Key? Of(string name) { var k = Names(); var span = Fm.Span(name); return k.IsValid() && Fm.B.Exists(ref k, ref span) ? Bindings.MakeKey(ref k, ref span) : null; }

    private static void Read(float now)
    {
        var from = Names(); if (!from.IsValid()) { if (now - Math.Max(_at, _pressed) > GiveUp) ToFm("the page has no names of its own"); return; }
        _ask = new ClubAsk(Part) { Stays = true }; _readAt = now; _readings++;
        _watch = Fm.Within(from, "sections", v => { if (Fm.AsList(v) is { } l) Sections(l); }); _watched = true;
    }

    private static void Sections(Il2CppSystem.Collections.IList l)
    {
        var a = _ask; if (a == null) return; var o = new List<EdSection>(); if (_all.Count > 0 && Fm.N(l) == _all.Count && Same(l)) return;      // the same ones said once more
         for (int i = 0, n = Math.Min(Fm.N(l), 24); i < n; i++) if (Fm.AsTyped(l[i]) is { } t) o.Add(Section(a, t, 0)); if (o.Count == 0) return; _all = o; if (_sections++ == 0) _readAt = Time.realtimeSinceStartup; _version = -1;
    }

    private static bool Same(Il2CppSystem.Collections.IList l) { for (int i = 0; i < _all.Count; i++) if (!One((_all[i].Ref as TypedValue)?.Get(), Fm.AsTyped(l[i])?.Get())) return false; return true; }

    // The same thing of FM's. Never by the object alone: FM keeps the one it has when it is given another that means the same, so in 0.58.1 the section we had just put there never was "ours"
    private static bool One(Il2CppSystem.Object a, Il2CppSystem.Object b)
    {
        if (a == null || b == null) return false; if (a.Pointer == b.Pointer) return true;
        try { return a.TryCast<SI.Interop.InteropReference>() is { } x && b.TryCast<SI.Interop.InteropReference>() is { } y && x.Equals(y); } catch { return false; }
    }

    private static EdSection Section(ClubAsk a, TypedValue v, int depth)
    {
        var s = new EdSection { Ref = v }; a.Text(v, "Name", x => s.Name = Dump.Plain(x));
        void In(string path, List<EdSection> into) => a.List(v, path, rows => { into.Clear(); foreach (var r in rows) into.Add(Section(a, r, depth + 1)); }, most: 16);
        if (depth == 0) In("Sections", s.In); if (depth <= 1) In("SegmentedSections", s.Beside); bool kits = _kits;
        // a list is a section with lines of its own, or one of one field that has them
        void Rows(TypedValue of) => a.List(of, "Rows", rows =>
        {
            s.Lines = rows.Count; if (!kits) return; s.Parts.Clear(); for (int i = 0; i < rows.Count; i++) { int at = i; s.Parts.Add(""); a.Text(rows[i], "RowName", x => { if (at < s.Parts.Count) s.Parts[at] = Dump.Plain(x); }); }
        });
        Rows(v); a.List(v, "Fields", f => { if (f.Count == 1) Rows(f[0]); }, most: 3);
        return s;
    }

    private static void Made(float now)
    {
        if (_sections == 0) { if (now - _readAt > GiveUp) ToFm("FM did not say which sections there are"); return; }
        if (!_ask.Settled(now, false, Enough) && !_led && now - _readAt < Enough) return;
        float w = _tabs.hierarchy.parent == null ? 0 : _box.hierarchy.parent.contentRect.width; if (float.IsNaN(w) || w < 400) { Few(now, $"its place is {w:0} wide"); return; }
        bool wide = Math.Abs(w - _w) > 1; if (_version == _ask.Version && !wide && _view != null) return; _version = _ask.Version; _w = w;
        var was = _groups; _groups = EditorPlan.Groups(_all, _kits); if (EditorPlan.Choices(_groups) < 2) { if (_led) Lead(false); if (now - _readAt > Enough) { _view?.Dispose(); _view = null; _box.style.display = DisplayStyle.None; } Few(now, $"{_all.Count} sections and {EditorPlan.Choices(_groups)} choices, which needs none"); return; }
        var on = _chosen == null ? null : EditorPlan.Again(was, _groups, _chosen); bool first = _chosen == null;
        if (on == null) { string left = Was.TryGetValue(Page(), out var x) ? x : null; on = _groups.SelectMany(g => g.All.Select(c => (g, c))).Where(q => Said(q.g, q.c) == left).Select(q => q.c).FirstOrDefault() ?? _groups[0].All[0]; }
        bool other = !first && EditorPlan.Find(was, _chosen) is { } o && !One(Ref(o), Ref(on)); _chosen = on.Key;
        if (_view == null) { _view = new ClubView("olr-editor-panel", Part, Clicked); ClubStage.Dress(_view.Root); _box.Add(_view.Root); }
        _view.Show(EditorPlan.Build(_groups, _chosen, w)); _drawn = true; _view.Pump(8);
        if (first) { if (!Open(on, true)) return; Lead(true); Note($"{_groups.Count} groups, {EditorPlan.Choices(_groups)} choices, {(now - _readAt) * 1000:0} ms after FM said its sections: {string.Join("; ", _groups.Select(g => $"{g.Name}: {string.Join(", ", g.All.Select(c => c.Count >= 0 ? $"{c.Name} {c.Count}" : c.Name))}"))}"); }
        else if (other) Open(on, false);                                    // FM gave its sections anew: the one chosen is another thing of FM's now
    }
    private static bool _fewTold; private static void Few(float now, string why) { if (_fewTold || now - _readAt < GiveUp) return; _fewTold = true; Note($"no panel after {GiveUp} s, FM's own tabs stay: {why}"); }
    private static string Said(EdGroup g, EdChoice c) => g.Name + "/" + c.Name;
    private static string Page() => (_kits ? "kits" : "page") + ":" + string.Join(",", _all.Select(s => s.Name));
    private static Il2CppSystem.Object Ref(EdChoice c) { try { return c.Shows.Count > 0 ? (c.Shows[0].Ref as TypedValue)?.Get() : null; } catch { return null; } }

    // ---- what a press does ---------------------------------------------------------------------------------------------------------------------------------

    private static void Clicked(string what)
    {
        try
        {
            if (!what.StartsWith("open:") || _view == null) return; var c = EditorPlan.Find(_groups, what.Substring(5)); if (c == null || c.Key == _chosen && _again == 0) return;
            _chosen = c.Key; var g = _groups.Find(x => x.All.Contains(c)); Was[Page()] = Said(g, c); _first = false; _pressed = Time.realtimeSinceStartup; _what = _kits ? $"{g.Name}: {c.Name}" : c.Name; _again = 0;
            _view.Show(EditorPlan.Build(_groups, _chosen, _w)); if (!Open(c, false)) ToFm($"{_what} can't be opened from the panel");
        }
        catch (Exception e) { Note($"{what}: {Hover.FirstLine(e.Message)}"); }
    }

    // True: FM's page shows it, or is about to
    private static bool Open(EdChoice c, bool first)
    {
        var show = c.Shows; if (show.Count == 0) return false; bool same = Same("field", show[0]);
        if (!same && !Put("field", show[0])) { if (first) ToFm("FM's page takes no section"); return false; }
        for (int i = 1; i < EditorPlan.Together; i++) { var s = i < show.Count ? show[i] : null; if (!Same("olrbeside" + i, s) && !Put("olrbeside" + i, s)) { if (s != null) { if (first) ToFm("FM's page has no place for a second section"); return false; } } }
        try { if (_tabs.Q("OlrEditorScroll", (string)null)?.TryCast<ScrollView>() is { } sv && !same) sv.scrollOffset = Vector2.zero; } catch { }
        _part = c.Part; _partAt = Time.realtimeSinceStartup; if (_part > 0) Show(false); Watch(); return true;
    }

    private static TypedValue Now(string name) { if (Of(name) is not { } k) return null; try { return Fm.B.Get(ref k); } catch { return null; } }
    private static bool Same(string name, EdSection s) { var v = Now(name)?.Get(); var to = (s?.Ref as TypedValue)?.Get(); return v == null ? to == null : One(v, to); }
    private static bool Put(string name, EdSection s)
    {
        if (Of(name) is not { } k) return false; var to = s == null ? ClubAsk.Nothing() : s.Ref as TypedValue; if (to == null) return false;
        // in FM's own kind only: another could be a fault inside FM, which closes it
        if (s != null && to.Get()?.TryCast<FM.UI.EditorFieldReference>() == null) { Note($"{name}: {Fm.Cls(to.Get())} is no section"); return false; }
        Fm.B.Set(ref k, to); return true;
    }

    // FM's page was bound anew, or FM filled the name itself: what was chosen goes back, a few times. Only if FM holds another of the page's sections, or none. The panel stays whatever comes
    // of it: when FM keeps another one, that is the one lit.
    private static void Kept(float now)
    {
        if (now < _keptAt || _chosen == null || EditorPlan.Find(_groups, _chosen) is not { Shows.Count: > 0 } c) return; var (held, other) = Holds(c);
        switch (EditorPlan.Keep(held, _again))
        {
            case EdKeep.Fine: if (now - _pressed > 5f) _again = 0; return;
            case EdKeep.Back: _again++; _keptAt = now + 0.15f; if (_again == 1) Note($"FM's page shows {(other == null ? "no section" : other.Name)}: {c.Name} is put back"); Put("field", c.Shows[0]); _part = c.Part; _partAt = now; return;
            case EdKeep.Follow: _again = 0; Note($"FM keeps showing {other.Name}, so the panel does too"); _chosen = other.Key; Show(true); _view?.Show(EditorPlan.Build(_groups, _chosen, _w)); Open(other, false); return;
            default: if (!_oddHeld) { _oddHeld = true; Note($"what FM's page shows can't be told ({(Now("field")?.Get() is { } v ? Fm.Cls(v) + ", none of the page's sections" : "nothing")}), {c.Name} stays lit"); } return;
        }
    }
    private static float _keptAt; private static bool _oddHeld;

    private static (EdHeld, EdChoice) Holds(EdChoice c)
    {
        var v = Now("field")?.Get(); if (v == null) return (EdHeld.Nothing, null); if (One(v, Ref(c))) return (EdHeld.It, c);
        foreach (var g in _groups) foreach (var x in g.All) if (One(v, Ref(x))) return (EdHeld.Another, x); return (EdHeld.Unknown, null);
    }

    // ---- a part of a kit: a line of FM's list ---------------------------------------------------------------------------------------------------------------

    private static int _part = -1; private static float _partAt; private static bool _hidden;
    private static void Show(bool on) { if (on && !_hidden) return; _hidden = !on; try { if (_tabs?.Q("OlrEditorScroll", (string)null) is { } c) { if (on) c.style.opacity = StyleKeyword.Null; else c.style.opacity = 0f; } } catch { } }

    private static List<SIRadioGroup> Listed()
    {
        var o = new List<SIRadioGroup>(); var at = _tabs?.Q("OlrEditorScroll", (string)null); void In(VisualElement e, int d) { if (e == null || d > 60 || e.resolvedStyle.display == DisplayStyle.None && d > 0 && !e.ClassListContains("olr-ige-left")) return; if (e.TryCast<SIRadioGroup>() is { } r) { o.Add(r); return; } for (int i = 0; i < e.hierarchy.childCount; i++) In(e.hierarchy[i], d + 1); } In(at, 0); return o;
    }

    private static void Parted(float now)
    {
        if (now - _partAt > 1.2f) { Note($"part {_part + 1} of the kit did not come in {1.2f} s"); _part = -1; Show(true); return; }
        var c = EditorPlan.Find(_groups, _chosen ?? ""); if (c == null || Holds(c).Item1 == EdHeld.Another) return; var l = Listed(); if (l.Count != 1) return; var b = l[0].m_radioButtons; if (b == null || b.Count != c.Shows[0].Parts.Count || _part >= b.Count) return;
        if (b[_part].TryCast<SIRadioButton>() is not { } one) { _part = -1; Show(true); return; }
        if (!one.value) { one.value = true; return; } _part = -1; Show(true);      // seen chosen a frame later: then it is the one
    }

    // A kit's style stands at the left of its fields, as high as they are, wherever FM has it among them
    private static float _pictureAt;
    private static void Picture()
    {
        if (!_kits || Time.realtimeSinceStartup < _pictureAt) return; _pictureAt = Time.realtimeSinceStartup + 0.05f; var style = _tabs.Q("OlrKitStyle", (string)null); bool on = style != null && style.panel != null;
        if (on != _tabs.ClassListContains(Pictured)) { if (on) _tabs.AddToClassList(Pictured); else _tabs.RemoveFromClassList(Pictured); }
        if (!on) return; var list = style; float y = 0; while (list != null && list.name != "OlrEditorFields" && list.Pointer != _tabs.Pointer) { if (list.Pointer != style.Pointer) y += list.layout.y; list = list.hierarchy.parent; }
        if (list?.name == "OlrEditorFields" && !float.IsNaN(y) && Math.Abs((style.style.top.keyword == StyleKeyword.Undefined ? style.style.top.value.value : 9999f) + y) > 0.5f) style.style.top = -y;
    }

    // ---- lines without a name ------------------------------------------------------------------------------------------------------------------------------

    private sealed class Line { public TypedValue Of; public string Row = "", Display = ""; public readonly List<string[]> Fields = new(); }
    private static readonly Dictionary<string, List<Line>> Wordless = new(); private static ClubAsk WordsAsk; private static float _linesAt; private static int _told;

    private static void Lines(float now)
    {
        if (_kits || now < _linesAt) return; _linesAt = now + 0.25f; var c = EditorPlan.Find(_groups, _chosen ?? ""); if (c == null || c.Shows.Count != 1 || c.Count <= 0) return;
        var l = Listed(); if (l.Count != 1) return; var b = l[0].m_radioButtons; if (b == null || b.Count == 0) return; string key = c.Key + ":" + b.Count; List<Line> say = null;
        for (int i = 0; i < b.Count; i++)
        {
            if (b[i].Q("RowName", (string)null)?.TryCast<TextElement>() is not { } name) continue; var ours = name.hierarchy.parent?.Q("olr-ige-words", (string)null)?.TryCast<Label>();
            if (!string.IsNullOrWhiteSpace(Dump.Plain(name.text ?? ""))) { if (ours != null) { ours.RemoveFromHierarchy(); name.style.display = StyleKeyword.Null; } continue; }
            if (say == null && !Wordless.TryGetValue(key, out say)) { Wordless[key] = say = Ask(c.Shows[0]); return; } if (i >= say.Count) continue;
            string words = EditorPlan.Words(say[i].Row, say[i].Display, say[i].Fields.Select(f => (f[0], f[1]))); if (words == null) { if (now - _pressed < 1.5f) continue; words = $"{c.Name} {i + 1}"; }
            if (ours == null) { ours = new Label { name = "olr-ige-words", pickingMode = PickingMode.Ignore }; foreach (string q in new[] { "body-md", "global-text-primary", "content-no-wrap" }) ours.AddToClassList(q); var s = ours.style; s.flexGrow = 1; s.flexShrink = 1; s.minWidth = 0; s.overflow = Overflow.Hidden; s.textOverflow = TextOverflow.Ellipsis; s.marginLeft = 8; name.hierarchy.parent.hierarchy.Insert(name.hierarchy.parent.hierarchy.IndexOf(name) + 1, ours); name.style.display = DisplayStyle.None; }
            if (ours.text != words) ours.text = words;
        }
        // the chosen line's name over its fields is as empty
        if (_tabs.Q(null, "olr-ige-chosen") is { } head) { if (say != null) head.style.display = DisplayStyle.None; else head.style.display = StyleKeyword.Null; }
        if (say != null && say.Count > 0 && _told < 6 && now - _pressed > 1.5f && Told.Add(c.Name)) { _told++; var x = say[0]; Note($"{c.Name}: FM has no name for its lines; of the first it says RowString \"{x.Row}\", DisplayString \"{x.Display}\", {string.Join(", ", x.Fields.Select(f => $"{f[0]} = {f[1]}"))}"); }
    }
    private static readonly HashSet<string> Told = new();

    private static List<Line> Ask(EdSection s)
    {
        WordsAsk ??= new ClubAsk(Part) { Stays = true }; var a = WordsAsk; var o = new List<Line>();
        void Rows(TypedValue of) => a.List(of, "Rows", rows =>
        {
            if (rows.Count == 0) return; o.Clear(); foreach (var r in rows)
            {
                var x = new Line { Of = r }; o.Add(x); a.Text(r, "RowString", t => x.Row = Dump.Plain(t)); a.Text(r, "DisplayString", t => x.Display = Dump.Plain(t));
                a.List(r, "Fields", all => { x.Fields.Clear(); foreach (var q in all) { var p = new[] { "", "" }; x.Fields.Add(p); a.Text(q, "Name", t => p[0] = Dump.Plain(t)); a.Text(q, "PropertyValue", t => { if (p[1] == "") p[1] = Dump.Plain(t); }); a.Text(q, "DisplayString", t => { if (t != "") p[1] = Dump.Plain(t); }); } }, most: 3);
            }
        }, most: 60);
        Rows(s.Ref as TypedValue); a.List(s.Ref as TypedValue, "Fields", f => { if (f.Count == 1) Rows(f[0]); }, most: 2);
        return o;
    }

    // ---- how long it took (the owner on 0.57.0: "Kit details takes too long to load") -------------------------------------------------------------------------

    private static bool _timing; private static float _pressed, _still, _longest, _before; private static int _count; private static string _what = "";
    private static void Watch() { _timing = true; _still = Time.realtimeSinceStartup; _longest = 0; _before = _still; _count = -1; }

    // It stands once nothing has come to it for a little, and every picture in it is there
    private static void Timed(float now)
    {
        _longest = Math.Max(_longest, now - _before); _before = now; int n = 0, none = 0; var at = _tabs?.Q("OlrEditorScroll", (string)null); if (at == null) { _timing = false; return; }
        void In(VisualElement e, int d) { n++; if (e.name is "ShirtFrontImage" or "ShirtOutfieldImage" or "SocksImage" or "ShortsImage" && e.resolvedStyle.display != DisplayStyle.None && e.TryCast<SIImage>() is { } p && p.image == null && p.sprite == null) none++; if (d < 60) for (int i = 0; i < e.hierarchy.childCount; i++) In(e.hierarchy[i], d + 1); }
        In(at, 0); if (n != _count) { _count = n; _still = now; } bool over = now - _pressed > Longest; if (!over && (now - _still < Settle || none > 0 || _part >= 0)) return; _timing = false;
        Note($"{_what}{(_first ? " opened" : "")}: stands {(_still - _pressed) * 1000:0} ms after the press, {n} elements, longest frame {_longest * 1000:0} ms{(none > 0 ? $", {none} pictures not there (or not told)" : "")}{(over ? ", given up on" : "")}");
    }
}
