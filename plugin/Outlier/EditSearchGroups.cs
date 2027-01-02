using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppInterop.Runtime;
using SI.Bindable;
using SI.UI;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// The attributes of a search in groups (owner 1 Jan 2027, on 0.55.0: "I'd like to be able to say for example, "At least 15 finishing, and
// then any 2/3 of Long shots, First touch and Crossing at 15+""; chosen as drawn in v5-attribute-groups).
//  * FM has one number for all of them, "Match 2 / 4". Here each row says Must or Any, the rows stand under the heading of their group,
//    and a group says how many of it a player needs. What FM is asked for then, and why that is enough: AttributeGroups.cs. Who of FM's
//    answer doesn't fit is taken out behind the page (SearchGroups.cs).
//  * The rows are FM's own, in its own list, given to it in the order of the groups (as EditSearchOwn does for the conditions). For a
//    heading the list has one row more: an attribute's a second time, with nothing of it drawn. Nothing of the search changes with that.
//  * FM's "Match" is still there, out of sight, and is set as if a line of it had been pressed.
//  * FM keeps a search without its groups: they are kept beside it (GroupStore) and known again by what FM has of it.
//  * The search of staff is the same page with other attributes on it, and has all of this too. FM calls some of them otherwise in the list
//    than at the top ("Attack Coaching" for "Attacking"): here they have one name, the one at the top.
// Where any of it can't be done FM's own list and "Match" are back, and the log says why. Only where FM's names are English (the names say
// which attribute it is). [Views] AttributeGroups
internal static class EditSearchGroups
{
    private const string Row = "olr-es-row", Slim = "olr-es-slim";
    private const int Most = 40;                                 // times a list is given in five seconds, with nothing pressed, before it is left to FM (GiveAgain)
    private const float Settle = 0.35f;
    private static readonly string[] Letters = { "", "A", "B", "C" };

    private sealed class Dressed
    {
        public VisualElement Of, Name, How, Switch, Head, Tile, Box, Away;
        public readonly Label[] Parts = new Label[AttributeGroups.MostAny + 1];
        public Label Letter, Title, Number, Note;
        public readonly List<object> Keep = new();
        public TextElement Called; public string Fms, Ours; public bool Two, Tipped;      // its name: FM's, and ours in its place
        public int At = -1, Group = -1, Any = -1, Wide = -1; public bool IsHead; public string Said = "";
    }

    private static VisualElement _page, _half, _matchBox, _more, _foot, _root, _menu;
    private static Label _words, _moreWords;
    private static StreamedListView _list;
    private static Il2CppSystem.Collections.IList _fms, _ours;   // FM's attributes, and what was given in their place
    private static int _many;
    private static List<(int Group, int Row)> _order = new();    // what stands in our list
    private static string _given = "";
    private static AttributeGroups _g = new();
    private static readonly SearchRules Rules = new() { Chosen = EditSearchCompare.Says }; private static int _chosen;
    private static readonly Dictionary<int, string> NameOf = new();      // by FM's number of a rule
    private static readonly Dictionary<IntPtr, Dressed> Rows = new();
    private static readonly List<object> Kept = new(), MenuKeep = new();
    private static readonly List<IntPtr> Heard = new();
    private static EventCallback<PointerDownEvent> _press;
    private static List<string> _names;                          // the attributes as the groups know them; null: not begun
    private static bool _on, _off, _again, _needAsk;
    private static bool _staff; private static readonly bool[] English = new bool[2];      // whom the search is for; whose names were seen to be English ones
    private static GiveAgain _gives = new(Most); private static bool _rests, _told;      // _rests: FM's list stands for a while, then this is tried again
    private static int _version, _reads, _tries, _lines, _menuFor = -1, _wide;
    private static float _at, _soon, _next, _lookAt, _clicked, _inside, _beside, _pend = -1f, _ourPress = -9f;
    private static readonly float[] After = { 0.12f, 0.5f, 1.4f };       // asked anew so long after a press: some of FM's menus take a moment
    private static int _after = 9;
    private static float _scroll = -1f; private static bool _end;       // where the list stood before it was given anew; a group that was just added is at its end

    internal static bool On => _on;
    internal static bool Asks => _menu != null;                  // its small list of numbers is open
    internal static string Order { get; private set; } = "";     // of the rows, for EditSearchStill
    private static void Log(string s, bool always = false) { if (_lines++ < 30 || always) EditSearch.Tell("groups: " + s); }

    // FM's own list of the attributes, whether it or ours stands there
    internal static Il2CppSystem.Collections.IList Fms(StreamedListView attributes)
    {
        var l = attributes.SourceData;
        return l != null && _ours != null && _fms != null && l.Pointer == _ours.Pointer ? _fms : l;
    }

    // ---- the page comes and goes ----

    internal static void Begin(VisualElement page, StreamedListView attributes)
    {
        _gives = new(Most); _told = false; _lines = 0;
        Open(page, attributes);
    }

    private static void Open(VisualElement page, StreamedListView attributes)
    {
        if (!Settings.On("AttributeGroups")) return;
        bool same = _list != null && _list.Pointer == attributes.Pointer;      // FM brought the same page back: our list may still be in it
        if (!same) { _fms = _ours = null; _given = ""; _order.Clear(); }
        _page = page; _list = attributes; _half = page.Q("OlrAttributes", (string)null);
        _matchBox = EditSearchMatch.Box;
        _at = Time.realtimeSinceStartup; _lookAt = 0f; _off = _on = _rests = false; _tries = 0; _names = null; _pend = -1f; _version = _reads = -1; _after = 9; _inside = _beside = -1f; _clicked = Expand.LastClickAt;
        _root = page.panel?.visualTree;
        if (_half == null || !EditSearchMatch.There) { _off = true; Log("FM's \"Match\" isn't there: no groups", true); return; }
        Decide(_at);
    }

    internal static void Drop()
    {
        if (_on) GroupStore.Keep();
        GroupStore.Gone();
        Shut(); Rules.Drop(); _on = false; _page = null; _names = null;
        try { foreach (var r in Rows.Values) Undress(r); } catch { }
        try { _more?.RemoveFromHierarchy(); _foot?.RemoveFromHierarchy(); if (_matchBox != null) Hide(_matchBox, false); } catch { }
        Rows.Clear(); Kept.RemoveAll(k => !ReferenceEquals(k, _press) && !ReferenceEquals(k, _pressed)); _more = _foot = _half = _matchBox = null; _words = _moreWords = null;
    }

    internal static void NewSave() { Drop(); _list = null; _fms = _ours = null; _given = ""; _order.Clear(); NameOf.Clear(); _g = new(); }

    // For as long as the page is open
    private static void Leave(string why)
    {
        Log("FM's own list and \"Match\" stay: " + why, true);
        try { if (_ours != null && _fms != null && _list?.SourceData?.Pointer == _ours.Pointer) _list.SetList(_fms); } catch { }
        _ours = null; _given = ""; _order.Clear();
        _on = false; GroupStore.Gone(); var page = _page; Drop(); _page = page; _off = true;
    }

    private static readonly string[] Tops = { "player-attributes", "non-player-attributes" };

    // Whom the search is for, and that FM's names are the English ones: by the names at the top of the page
    private static void Decide(float now)
    {
        if (now < _lookAt) return;
        if (now - _at > 4f) _lookAt = now + 1f;
        // FM makes the half with the attributes of whom the search is for
        int who = Array.FindIndex(Tops, t => _page.Q(t, (string)null)?.Query<VisualElement>("text", (string)null).ToList().Count > 0);
        if (who < 0) { Wait(now, "no attributes at the top"); return; }
        _staff = who == 1;
        if (!English[who])
        {
            // FM makes their rows over some frames. Some known ones are enough: on 0.56.0 four that weren't known (the headings) left all of it off
            var names = EditSearch.Ticks(); var odd = names.Where(n => AttributeGroups.Ask(n, _staff) == null).ToList();
            if (names.Count - odd.Count < Math.Max(8, odd.Count)) { Wait(now, $"{names.Count - odd.Count} of {names.Count} attributes are known by their names, not {string.Join(", ", odd.Take(6))}"); return; }
            if (odd.Count > 0) Log($"{string.Join(", ", odd)}: not known by name, so not read of anybody");
            English[who] = true;
        }
        _on = true; _again = _needAsk = true;
        Hide(_matchBox, true); Header(); Foot(); Listen();
        Round();
    }

    private static void Wait(float now, string why) { if (now - _at > 4f && !_told) { _told = true; Log(why + ": FM's own \"Match\""); } }

    private static void Hide(VisualElement e, bool hide)
    {
        // it stays in the page, bound as it is: not "display none"
        var s = e.style; s.visibility = hide ? Visibility.Hidden : StyleKeyword.Null; s.position = hide ? Position.Absolute : StyleKeyword.Null; s.top = hide ? 0 : StyleKeyword.Null;
    }

    private static Action<PointerDownEvent> _pressed;
    private static void Listen()
    {
        if (_press == null)
        {
            _pressed = e =>
            {
                try
                {
                    if (!_on) return;
                    var at = e.target?.TryCast<VisualElement>(); float now = Time.realtimeSinceStartup;
                    if (_menu != null && !In(at, _menu) && !(_menuFor > 0 && at != null && at.name == "olr-es-need")) Shut();
                    if (In(at, _menu)) return;
                    if (In(at, _page)) _inside = now; else _beside = now;
                    if (!In(at, _half) && !In(at, _page.Q(Tops[_staff ? 1 : 0], (string)null))) GroupStore.Keep();      // "Apply", "Save or load"
                }
                catch { }
            };
            _press = DelegateSupport.ConvertDelegate<EventCallback<PointerDownEvent>>(_pressed);
            Kept.Add(_pressed); Kept.Add(_press);
        }
        if (_root == null || Heard.Contains(_root.Pointer)) return;
        Heard.Add(_root.Pointer); _root.RegisterCallback(_press, TrickleDown.TrickleDown);
    }

    private static bool In(VisualElement at, VisualElement of) { for (; of != null && at != null; at = at.hierarchy.parent) if (at.Pointer == of.Pointer) return true; return false; }

    // ---- each look ----

    // each frame: what was pressed stands in its place with this one
    internal static void Tick()
    {
        if (!_on) return;
        if (_again) Round();
        if (!_on || !EditSearchStill.Settling) return;
        try { Dress(); if (_scroll >= 0f) Scrolled(); } catch (Exception e) { Leave(Settings.FirstLine(e.Message)); }
    }

    internal static void Look(float now)
    {
        if (_page == null) return;
        if (_off) { if (_rests && !_gives.Resting(now)) Open(_page, _list); return; }
        try
        {
            if (!_on) { Decide(now); return; }
            if (EditSearchCompare.Version != _chosen) { _chosen = EditSearchCompare.Version; _needAsk = true; }
            if (Expand.LastClickAt > _clicked) { _clicked = Expand.LastClickAt; _after = 0; }
            if (_after < After.Length && now - _clicked >= After[_after]) { while (_after < After.Length && now - _clicked >= After[_after]) _after++; _needAsk = true; }
            Round();
            if (!_on) return;
            Rules.Look(now); Facts(now);
            if (_on && (!Rules.Asking || _inside > _beside)) Set(now);      // not while another search may be coming in
            if (_on && _scroll >= 0f) Scrolled();
        }
        catch (Exception e) { Leave(Settings.FirstLine(e.Message)); }
    }

    // At the end of each round of FM's bindings too: FM's list is taken as it comes
    internal static void Round()
    {
        if (!_on) return;
        try
        {
            if (_list.panel == null) return;
            var list = _list.SourceData; float now = Time.realtimeSinceStartup;
            if (list == null) { _fms = null; _ours = null; _given = ""; return; }
            if (_ours == null || list.Pointer != _ours.Pointer)
            {
                if (_fms == null || list.Pointer != _fms.Pointer) { _fms = list; _needAsk = true; }
                _ours = null; _given = ""; _again = true; _soon = now + 0.5f;
            }
            if (Fm.N(_fms) is var n && n != _many) { _many = n; _needAsk = _again = true; _given = ""; _soon = now + 0.5f; }      // the same list with more or less in it
            if (_needAsk) { _needAsk = false; Rules.Ask(_fms, now); }
            if (_again) { _again = false; Give(now); }
            if (now < _soon) Dress();
        }
        catch (Exception e) { Leave(Settings.FirstLine(e.Message)); }
    }

    // ---- what the search has ----

    private static int Key(Il2CppSystem.Object rule) => Fm.AsTyped(rule)?.Get()?.GetHashCode() ?? 0;

    private static void Facts(float now)
    {
        if (!Rules.Known || Rules.Asking || Rules.Count != Fm.N(_fms)) { Dress(); return; }
        int? cur = Shown();
        bool foreign = _names != null && _beside >= _inside && cur is > 0 and var c && c != _g.Match && now - _ourPress > 1f && now - _beside < 20f && _tries == 0;      // FM's "Match" changed, and not by us
        if (Rules.Version == _version && _pend < 0f && !foreign)
        {
            if (Rules.Reads != _reads && Named(Says().Select(s => s.Name).ToList())) { _again = true; _soon = now + 0.3f; }       // the same attributes, and other rules of FM's
            Dress(); return;
        }
        var says = Says();
        if (says.Any(s => s.Name == "")) { Leave("an attribute has no name"); return; }
        var names = says.Select(s => s.Name).ToList();
        var rules = says.Select(s => new AttributeGroups.Rule(s.Name, s.How ?? AttributeGroups.Way.Unknown, s.Value ?? 0, s.To ?? 0, s.On ?? true)).ToList();
        int changed = _names == null ? 99 : names.Except(_names).Count() + _names.Except(names).Count();
        // opened, or another search was loaded: what it was made with. An attribute ticked, added or taken away on the page: the groups as they are
        bool load = _names == null || (changed > 1 || foreign) && _beside >= _inside, maybe = !load && changed == 1 && _beside > _inside;
        if (load || maybe)
        {
            if (_pend < 0f) { _pend = now + (_names == null ? 0f : Settle); if (now < _pend) return; }
            if (now < _pend || cur == null && rules.Count > 0 && now - _pend < 1.5f) return;      // FM's "Match" comes after its list
            _pend = -1f;
            var kept = GroupStore.Find(says, cur is > 0 ? cur : null);
            if (kept != null) { _g = AttributeGroups.Read(kept.Keep()); _g.Set(rules); Log($"groups kept for this search: {_g.InWords()}"); }
            else if (load) { _g.From(rules, cur ?? rules.Count); if (rules.Count > 0) Log($"{rules.Count} attributes, FM's \"Match\" {(cur == null ? "can't be read" : cur)}: {_g.InWords()}"); }
            else _g.Set(rules);
        }
        else { _pend = -1f; if (rules.Count == 0) _g.Clear(); else _g.Set(rules); }
        if (_staff && names.Where(n => AttributeGroups.Ask(n, true) == null).ToList() is { Count: > 0 } unknown) Log($"{string.Join(", ", unknown)}: not known by name");
        _version = Rules.Version; _names = names; Named(names);
        Changed(now);
    }

    // Which of FM's rules is which attribute. True: others than before
    private static bool Named(List<string> names)
    {
        _reads = Rules.Reads; bool other = false;
        for (int i = 0; i < names.Count; i++)
        {
            int k = Key(_fms[i]);
            if (k == 0 || NameOf.TryGetValue(k, out string had) && had == names[i]) continue;
            if (!other && NameOf.Count > 200) NameOf.Clear();
            NameOf[k] = names[i]; other = true;
        }
        return other;
    }

    // FM's words for a comparison that an ask didn't bring, from the row that shows it
    private static List<AttributeGroups.Says> Says()
    {
        var says = Rules.Says();
        if (says.All(s => s.How != AttributeGroups.Way.Unknown)) return says;
        foreach (var r in Rows.Values)
            if (!r.IsHead && r.At >= 0 && r.At < says.Count && says[r.At].How == AttributeGroups.Way.Unknown && r.How != null && EditSearchMatch.Words(r.How) is var s && AttributeGroups.HowOf(s) is var how && how != AttributeGroups.Way.Unknown) says[r.At] = says[r.At] with { How = how };
        return says;
    }

    private static void Changed(float now)
    {
        _again = true; _soon = now + 0.3f;
        GroupStore.Shown(_g); Say();
        Set(now);
    }

    // ---- FM's "Match" ----

    // 0: under 1, as FM leaves it once attributes were taken away (EditSearchMatch). null: not known
    private static int? Shown()
    {
        // "2 / 4": of four, or it is from before an attribute came or went
        if (EditSearchMatch.Says is { } n) return Counts(n.Of) ? Math.Max(n.Need, 0) : null;
        return EditSearchMatch.Picked;
    }

    private static bool Counts(int of) => of == 0 || of == Fm.N(_fms) || Rules.Known && of == Rules.Says().Count(s => s.On != false);

    private static void Set(float now)
    {
        if (_names == null || _pend >= 0f || _g.Match == 0) return;
        int want = _g.Match; int? cur = Shown();
        if (cur == want) { if (_tries > 0) { Log($"FM's \"Match\" is {want} now"); _tries = 0; _ourPress = now; } return; }
        if (now < _next) return;
        _next = now + 0.1f;
        if (_tries > 8) { Leave($"FM's \"Match\" stays at {(cur == null ? "nothing" : cur)}, {want} was asked for"); return; }
        if (EditSearchMatch.Press(want, _tries, Counts) is not { } done) return;
        _tries++; _next = now + (done ? 0.5f : 0.25f);
        if (done) _ourPress = now;
    }

    // ---- the list ----

    private static void Give(float now)
    {
        int n = Fm.N(_fms);
        var groups = new int[n];
        for (int i = 0; i < n; i++) groups[i] = NameOf.TryGetValue(Key(_fms[i]), out string name) ? _g.GroupOf(name) : AttributeGroups.Must;      // one that is new is a must
        _order = AttributeGroups.Order(groups, _g.Any);
        Order = string.Join(",", _order.Select(o => o.Group + "/" + o.Row)); string what = _fms.Pointer + ":" + Order;
        if (n == 0) { if (_ours != null) { _list.SetList(_fms); _ours = null; _given = ""; } return; }
        if (what == _given) { Dress(); return; }
        if (!_gives.More(now, Expand.Pressed))
        {
            GroupStore.Keep();                                   // to be found again
            Leave($"FM gives its list anew all the time, the last press was {now - Expand.Pressed:0.0} s ago: {_gives.Rest}"); _rests = true;
            return;
        }
        float scroll = EditSearchStill.Stands(_list) ?? Scroll?.scrollOffset.y ?? 0f;      // as it was before FM's came
        // a heading has the row of what stands under it
        var show = new int[_order.Count];
        for (int i = show.Length - 1; i >= 0; i--) show[i] = _order[i].Row >= 0 ? _order[i].Row : i + 1 < show.Length ? show[i + 1] : 0;
        _list.SetList(EditSearchOwn.Of(_fms, show));
        var taken = _list.SourceData;
        if (taken == null || Fm.N(taken) != show.Length) throw new InvalidOperationException("FM didn't take the list");
        _ours = taken; _given = what; _soon = now + 0.5f; _scroll = _end ? 1e5f : scroll > 1f ? scroll : -1f; _end = false;
        Dress();
    }

    private static ScrollView Scroll { get { try { return _list.m_scrollView; } catch { return null; } } }

    // a list that is given anew begins at its top: back to where it was
    private static void Scrolled()
    {
        float to = _scroll; _scroll = -1f;
        if (Scroll is not { } s) return;
        to = Math.Min(to, s.contentContainer.layout.height - s.layout.height);
        if (to > 1f && Math.Abs(s.scrollOffset.y - to) > 1f) s.scrollOffset = new Vector2(0, to);
    }

    // ---- a row ----

    private static void Dress()
    {
        if (!_on || _ours == null) return;
        var rows = _list.Query<VisualElement>((string)null, Row).ToList();
        bool two = false;
        for (int i = 0; i < rows.Count; i++)
        {
            int at = At(rows[i]);
            if (at < 0 || at >= _order.Count) continue;
            if (!Rows.TryGetValue(rows[i].Pointer, out var r)) r = Rows[rows[i].Pointer] = Make(rows[i]);
            var (group, row) = _order[at];
            r.At = row; r.Group = group;
            if (r.IsHead != row < 0) { r.IsHead = row < 0; r.Of.style.display = r.IsHead ? DisplayStyle.None : StyleKeyword.Null; if (r.IsHead && r.Head == null) Heading(r); if (r.Head != null) r.Head.style.display = r.IsHead ? DisplayStyle.Flex : DisplayStyle.None; }
            if (r.IsHead) { Title(r, group); continue; }
            Light(r, group);
            if (r.Of.Q("attribute-combobox-value-max-visible", (string)null)?.TryCast<SIVisible>() is { Value: true }) two = true;
        }
        _wide = two ? 1 : 0;
        foreach (var r in Rows.Values) if (!r.IsHead && r.Wide != _wide) { r.Wide = _wide; Columns(r, two); }
        foreach (var r in Rows.Values) if (!r.IsHead) Called(r, two);
    }

    // the row's place in the list
    private static int At(VisualElement row)
    {
        var of = _list.m_boundElements;
        for (var e = row; of != null && e != null && e.Pointer != _list.Pointer; e = e.hierarchy.parent) if (of.TryGetValue(e, out int at)) return at;
        return -1;
    }

    private static Label Says(VisualElement into, string text, float size, uint ink, string face = "body-sm")
    {
        var l = Lbl(into, text, size, Hex(ink)); l.AddToClassList(face); l.style.whiteSpace = WhiteSpace.NoWrap; l.style.unityTextAlign = TextAnchor.MiddleLeft; l.style.flexShrink = 0;
        return l;
    }

    private static Dressed Make(VisualElement row)
    {
        var r = new Dressed { Of = row, Name = row.Q("condition-name-visible", (string)null), How = row.Q("compare-flag-visible", (string)null) };
        bool slim = row.ClassListContains(Slim);
        var s = (r.Switch = new VisualElement { name = "olr-es-group" }).style;
        s.flexDirection = FlexDirection.Row; s.height = 26; s.flexShrink = 0; s.alignItems = Align.Stretch; s.overflow = Overflow.Hidden;
        Border(r.Switch, 1, Hex(Olr.EdgeStrong)); Radius(r.Switch, Olr.Chip);
        for (int g = 0; g < r.Parts.Length; g++)
        {
            int to = g; var p = r.Parts[g] = Says(r.Switch, "", slim ? 12f : 13f, Olr.Mute);
            p.style.unityTextAlign = TextAnchor.MiddleCenter; p.style.flexShrink = g == 0 ? 0 : 1; p.style.minWidth = 0;
            if (g == 0) p.style.width = slim ? 33 : 42; else { p.style.flexGrow = 1; p.style.flexBasis = 0; }
            if (g > 0) { p.style.borderLeftWidth = 1; p.style.borderLeftColor = Hex(Olr.Edge); }
            Slots.Click(p, () => Put(r, to), r.Keep);
        }
        // after the box to tick, before the name
        var held = row.Q("enabled-checkbox", (string)null); int at = 0;
        while (held != null && held.hierarchy.parent != null && held.hierarchy.parent.Pointer != row.Pointer) held = held.hierarchy.parent;
        if (held?.hierarchy.parent != null) at = row.hierarchy.IndexOf(held) + 1;
        row.hierarchy.Insert(at, r.Switch);
        return r;
    }

    private static void Light(Dressed r, int group)
    {
        if (r.Any == _g.Any * 10 + group) return;
        r.Any = _g.Any * 10 + group;
        for (int g = 0; g < r.Parts.Length; g++)
        {
            var p = r.Parts[g]; bool there = g <= _g.Any, lit = g == group;
            p.style.display = there ? DisplayStyle.Flex : DisplayStyle.None;
            if (!there) continue;
            p.text = g == 0 ? "Must" : _g.Any == 1 ? "Any" : Letters[g];
            p.style.backgroundColor = lit ? Hex(Olr.Main) : new Color(0, 0, 0, 0); p.style.color = Hex(lit ? Olr.White : Olr.Mute);
        }
    }

    // Every row the same, so that they stand in columns. With "Is Between" a second value has to fit beside the switch
    private static void Columns(Dressed r, bool two)
    {
        bool slim = r.Of.ClassListContains(Slim);
        var w = EditSearchRule.GroupColumns(slim, two);
        r.Switch.style.width = w.Switch; r.Switch.style.marginRight = w.Gap;
        if (r.Name != null && r.Name.hierarchy.childCount > 0) { r.Name.hierarchy[0].style.width = w.Name; r.Name.hierarchy[0].style.marginRight = w.Gap; }
        if (slim) for (var e = r.How; e != null && e.TryCast<SIDropdown>() == null; e = e.hierarchy.childCount == 1 ? e.hierarchy[0] : null) { e.style.width = w.How; e.style.minWidth = w.How; }
        if (slim && r.Of.Q("and-text", (string)null) is { } and) and.style.width = w.And;
    }

    // An attribute's name in the room there is: in two lines, in smaller letters, or shorter. One of the staff's by the name it has at the
    // top. FM writes its own again with each list
    private static void Called(Dressed r, bool two)
    {
        r.Called ??= r.Name?.Q("condition-name-text", (string)null)?.TryCast<TextElement>();
        if (r.Called == null || r.Called.text is not { Length: > 0 } t || t == r.Ours && r.Two == two) return;
        string fms = t == r.Ours ? r.Fms : t; float has = r.Called.resolvedStyle.fontSize;
        if (!(has > 1f)) return;                                 // not laid out yet: with the next look
        bool slim = r.Of.ClassListContains(Slim); float full = slim ? EditSearchRule.NameSlim : EditSearchRule.NameSize;
        float Wide(string s) => r.Called.MeasureTextSize(s, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x * full / has;
        var (text, size) = EditSearchRule.Attribute(AttributeGroups.Called(fms, _staff), EditSearchRule.GroupColumns(slim, two).Name - 1f, slim, Wide);
        r.Fms = fms; r.Ours = text; r.Two = two;
        r.Called.style.fontSize = size > 0f ? size : StyleKeyword.Null;
        if (r.Called.text != text) r.Called.text = text;
        if (r.Tipped || text == AttributeGroups.Called(fms, _staff)) return;
        r.Tipped = true;
        Tip.Add(r.Name, (_, _) => r.Called.text == r.Ours && AttributeGroups.Called(r.Fms, _staff) is var whole && whole != r.Ours ? new Tip.Info { Title = whole, Accent = Hex(Olr.Accent) } : null);
    }

    private static void Undress(Dressed r)
    {
        if (r.Ours != null) { r.Called.style.fontSize = StyleKeyword.Null; if (r.Called.text == r.Ours) r.Called.text = r.Fms; r.Ours = null; }
        r.Switch?.RemoveFromHierarchy(); r.Head?.RemoveFromHierarchy();
        r.Of.style.display = StyleKeyword.Null;
        bool slim = r.Of.ClassListContains(Slim); var w = EditSearchRule.GroupColumns(slim, null);
        if (r.Wide < 0) return;
        if (r.Name != null && r.Name.hierarchy.childCount > 0) { r.Name.hierarchy[0].style.width = w.Name; r.Name.hierarchy[0].style.marginRight = w.Gap; }
        if (slim) for (var e = r.How; e != null && e.TryCast<SIDropdown>() == null; e = e.hierarchy.childCount == 1 ? e.hierarchy[0] : null) { e.style.width = w.How; e.style.minWidth = w.How; }
        if (slim && r.Of.Q("and-text", (string)null) is { } and) and.style.width = w.And;
    }

    private static void Put(Dressed r, int group)
    {
        if (!_on || r.IsHead || r.At < 0 || _names == null || r.At >= Fm.N(_fms) || !NameOf.TryGetValue(Key(_fms[r.At]), out string name) || _g.GroupOf(name) == group) return;
        Shut(); _g.Put(name, group); Changed(Time.realtimeSinceStartup);
    }

    // ---- a group's heading ----

    private static void Heading(Dressed r)
    {
        var h = r.Head = new VisualElement { name = "olr-es-heading" }; var s = h.style;
        s.flexDirection = FlexDirection.Row; s.alignItems = Align.Center; s.height = 40; s.paddingLeft = 8; s.paddingRight = 2; s.flexGrow = 1; s.flexShrink = 0;
        r.Tile = new VisualElement(); s = r.Tile.style; s.width = 22; s.height = 22; s.marginRight = 9; s.flexShrink = 0; s.alignItems = Align.Center; s.justifyContent = Justify.Center; s.backgroundColor = Hex(Olr.Main); Radius(r.Tile, Olr.Chip); h.Add(r.Tile);
        r.Letter = Says(r.Tile, "", 13f, Olr.White, "body-sm-strong");
        r.Title = Says(h, "", 14f, Olr.Text, "body-sm-strong");
        var b = r.Box = new VisualElement { name = "olr-es-need" }; s = b.style;
        s.flexDirection = FlexDirection.Row; s.alignItems = Align.Center; s.justifyContent = Justify.SpaceBetween; s.width = 58; s.height = 30; s.marginLeft = 9; s.paddingLeft = 10; s.paddingRight = 10; s.flexShrink = 0; s.backgroundColor = Hex(Olr.Lifted); Border(b, 1, Hex(Olr.EdgeStrong)); Radius(b, Olr.Chip); h.Add(b);
        r.Number = Says(b, "", 14f, Olr.White);
        b.Add(Arrow());
        Slots.Click(b, () => Menu(r), r.Keep); Tip.Hot(b, Hex(Olr.Lifted), Hex(Olr.Rule), Hex(Olr.EdgeStrong), Hex(Olr.Accent));
        r.Note = Says(h, "", 14f, Olr.Soft); r.Note.style.marginLeft = 9; r.Note.style.flexShrink = 1; r.Note.style.overflow = Overflow.Hidden; r.Note.style.textOverflow = TextOverflow.Ellipsis;
        var a = r.Away = Button(h, "Remove", out _, 26f); a.style.marginLeft = 12;
        Slots.Click(a, () => { if (_g.Close(r.Group)) Changed(Time.realtimeSinceStartup); }, r.Keep); Tip.Hot(a, Hex(Olr.Lifted), Hex(Olr.Rule), Hex(Olr.EdgeStrong), Hex(Olr.Accent));
        r.Of.hierarchy.parent.hierarchy.Add(h);
    }

    // the right and bottom edges of a small box, turned 45 degrees
    private static VisualElement Arrow()
    {
        var t = new VisualElement { pickingMode = PickingMode.Ignore }; var s = t.style;
        s.width = 7; s.height = 7; s.marginTop = -4; s.borderRightWidth = 2; s.borderBottomWidth = 2; s.borderRightColor = Hex(Olr.Second); s.borderBottomColor = Hex(Olr.Second);
        s.rotate = new Rotate(new Angle(45f, AngleUnit.Degree));
        return t;
    }

    private static VisualElement Button(VisualElement into, string text, out Label words, float high)
    {
        var b = new VisualElement(); var s = b.style;
        s.height = high; s.flexShrink = 0; s.flexDirection = FlexDirection.Row; s.alignItems = Align.Center; s.justifyContent = Justify.Center; s.paddingLeft = 12; s.paddingRight = 12; s.backgroundColor = Hex(Olr.Lifted);
        Border(b, 1, Hex(Olr.EdgeStrong)); Radius(b, Olr.Chip);
        words = Says(b, text, 14f, Olr.White); into?.Add(b);
        return b;
    }

    private static void Title(Dressed r, int g)
    {
        int n = _g.Count(g); bool any = g != AttributeGroups.Must, none = !_g.Rows(g).Any(), several = _g.Any > 1;
        string note = !any ? "all of these" : none ? $"no attribute yet: press {Letters[g]} beside one" : n == 0 ? "of these, none is ticked" : $"of these {n}";
        string said = $"{g}|{several}|{note}|{_g.Need(g)}";
        if (said == r.Said) return;
        r.Said = said;
        r.Tile.style.display = any && several ? DisplayStyle.Flex : DisplayStyle.None; r.Letter.text = Letters[g];
        r.Title.text = any ? "Any" : "Must have"; r.Note.text = note; r.Number.text = _g.Need(g).ToString(Outlier.Sheet.Inv);
        r.Box.style.display = any && n > 0 ? DisplayStyle.Flex : DisplayStyle.None; r.Away.style.display = any && none && several ? DisplayStyle.Flex : DisplayStyle.None;
    }

    // how many of a group: a small list under (or over) its number
    private static void Menu(Dressed r)
    {
        int g = r.Group, n = _g.Count(g); bool was = _menu != null && _menuFor == g;
        Shut();
        if (was || n == 0 || _root == null) return;
        const float high = 28f; var b = _root.WorldToLocal(r.Box.worldBound); float all = n * high + 10f;
        var m = _menu = new VisualElement { name = "olr-es-needs" }; var s = m.style; _menuFor = g;
        s.position = Position.Absolute; s.left = b.x; s.top = b.yMax + 4f + all < _root.layout.height ? b.yMax + 4f : Math.Max(4f, b.y - 4f - all); s.width = b.width; s.height = all; s.paddingTop = 4; s.backgroundColor = Hex(Olr.Tile);
        Border(m, 1, Hex(Olr.EdgeStrong)); Radius(m, Olr.Box);
        for (int i = 1; i <= n; i++)
        {
            int k = i; bool on = k == _g.Need(g);
            var l = new VisualElement(); l.style.height = high; l.style.paddingLeft = 10; l.style.justifyContent = Justify.Center; l.style.flexShrink = 0;
            var back = on ? Hex(Olr.Picked) : new Color(0, 0, 0, 0); l.style.backgroundColor = back; m.Add(l); Says(l, k.ToString(Outlier.Sheet.Inv), 14f, on ? Olr.White : Olr.Second);
            Slots.Click(l, () => { Shut(); _g.Needs(g, k); Changed(Time.realtimeSinceStartup); }, MenuKeep); Tip.Hot(l, back, Hex(Olr.Lifted), new Color(0, 0, 0, 0), new Color(0, 0, 0, 0));
        }
        _root.Add(m); Tip.Font(r.Number, m); m.BringToFront();
    }

    internal static void Away() => Shut();                       // Escape (EditSearchKeys)
    private static void Shut() { try { _menu?.RemoveFromHierarchy(); } catch { } _menu = null; _menuFor = -1; Lent.Over(MenuKeep); }

    // ---- over and under the list ----

    // "+ Another group" in the place of FM's "Match"
    private static void Header()
    {
        var at = _matchBox.hierarchy.parent;
        _more = Button(null, "+  Another group", out _moreWords, 32f); _more.name = "olr-es-more"; _more.style.marginLeft = 8;
        at.hierarchy.Insert(at.hierarchy.IndexOf(_matchBox), _more);
        Slots.Click(_more, () => { if (!_g.More()) return; _end = true; Changed(Time.realtimeSinceStartup); }, Kept);
        Tip.Add(_more, (_, _) => _g.CanMore ? null : new Tip.Info { Title = "Another group", Accent = Hex(Olr.Accent), Note = _g.Any >= AttributeGroups.MostAny ? $"{AttributeGroups.MostAny} groups are the most there can be." : $"A second group of which some are needed. First press {(_g.Any == 1 ? "Any" : Letters[_g.Any])} beside an attribute." });
    }

    private static void Foot()
    {
        _foot = new VisualElement { name = "olr-es-words" }; var s = _foot.style;
        s.height = 33; s.flexShrink = 0; s.marginLeft = s.marginRight = 8; s.justifyContent = Justify.Center; s.borderTopWidth = 1; s.borderTopColor = Hex(Olr.Rule); s.visibility = Visibility.Hidden;
        _words = Says(_foot, "", 14f, Olr.Soft); _words.style.overflow = Overflow.Hidden; _words.style.textOverflow = TextOverflow.Ellipsis; _words.enableRichText = true;
        _half.hierarchy.Add(_foot);
        Tip.Add(_foot, (_, _) => _g.InWords(n => AttributeGroups.Called(n, _staff)) is { Length: > 0 } all && PizzaLabels.TextW(all, 14f) > _foot.layout.width - 4f ? new Tip.Info { Title = "Attributes", Accent = Hex(Olr.Accent), Note = all } : null);
    }

    private static void Say()
    {
        string ink = Theme.Map(Olr.Text).ToString("X6");
        string all = _g.InWords(n => $"<color=#{ink}>{AttributeGroups.Called(n, _staff)}</color>");
        _words.text = all; _foot.style.visibility = all == "" ? Visibility.Hidden : Visibility.Visible;
        bool can = _g.CanMore; _moreWords.style.color = Hex(can ? Olr.White : Olr.Dim);
        if (can) Tip.Hot(_more, Hex(Olr.Lifted), Hex(Olr.Rule), Hex(Olr.EdgeStrong), Hex(Olr.Accent)); else { Tip.NotHot(_more); Border(_more, 1, Hex(Olr.Edge)); _more.style.backgroundColor = Hex(Olr.Tile); }
    }
}
