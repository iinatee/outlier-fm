using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using SI.Bindable;
using SI.Core;
using SI.Translation;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// Edit Search on one page (owner 23 Dec 2026, on 0.14: "Make the filter selection screen more intuitive"; he chose "Build it as
// drawn"). The page itself is FM's, rearranged by editsearch.py. Here are the three things FM's own parts can't do:
//  * "Any" in the two fields FM leaves empty while nothing is picked (Transfer Status, Loan Status), and a line in an empty list;
//  * "Add Condition" opens FM's list sorted into groups, and a search box beside it finds one by its name (EditSearchPanel.cs). A press
//    makes the choice in FM's drop-down, as a press in its own list does. The groups are the ones of FM's console page. On a PC most
//    conditions of FM's list stand under headings, in lists of their own: those are read too (his log of 0.16: 21 lines, 34 headings,
//    348 conditions). What was read is kept for the session: the page asks FM again for eight of the names and not for all 600.
//    Until they have come FM's own list opens as always;
//  * the pitch of positions: EditSearchPitch.cs.
// Nothing here is given up for longer than the page is open (owner 28 Dec 2026, on 0.47.2: "This is now back?"). From 0.17 to 0.47.2
// one "no" from FM put the panel and the search box away until FM was started again, on every page: FM's groups are those of players,
// so the first look at Edit Search in the staff search did it. Now each page is read for itself, what isn't there is looked for again,
// and staff have the panel too, in groups by FM's own headings. The log says each time why the panel isn't there.
// FM turns a switch named OlrAttributesSwitch when the page has its data (Fade's hook): nothing is searched for.
internal static class EditSearch
{
    private const string Switch = "OlrAttributesSwitch", Page = "OlrEditSearch";
    // FM's box for an amount keeps 150 units for the amount itself, whatever it is put in, and its - and + get what is left: of our 174
    // that was 24 for the two of them, of the 126 at 16:9 nothing. With this class of FM's own above it, it keeps 80
    private const string Narrow = "recruitment-attribute-value-combobox";
    private const float Every = 0.1f, After = 0.3f, Patience = 4f, Longer = 1f, AskMs = 1.5f;
    private static Color Clear => new(0, 0, 0, 0); private static Color Mark => Hex(Olr.Accent); private static Color White => new(1, 1, 1, 0.10f);

    private sealed class Field { public SIDropdown Of; public VisualElement Any; public int Was = -1; }
    private sealed class List_ { public StreamedListView Of; public VisualElement None; public int Was = -1; }
    private sealed class Heading { public TypedValue Of; public Heading Under; public string Name = ""; }
    private sealed class Choice { public TypedValue Of; public string Name = ""; public Heading Under; public int Top; public long Key; }      // Top: its line in FM's list, -1 under a heading. Key: by which they are in FM's order

    private static VisualElement _page, _cover;
    private static readonly List<Field> Fields = new();
    private static List_ _conditions, _attributes;
    private static SIDropdown _add;
    private static float _at, _next, _tick, _seek, _amounts;
    // The time FM has run since the page came. A second FM stands still, or he is away from it, is no second it had to answer in
    private static float _awake;
    private static float _asked = -1f, _named = -1f, _again;     // by that time: when FM was asked, when all the names had come, when to begin anew
    private static bool _off, _looked, _said, _shown;            // _off: presses did nothing, FM's own list for as long as this page is open
    private static int _errors, _lines, _choices, _tries, _dead;
    private static readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> GroupHandles = new(), GroupNames = new(), NameHandles = new(), SetHandles = new();
    private static readonly List<object> Keep = new();

    // FM's groups and its list, as their names come in
    private sealed class Group_ { public readonly List<string> Names = new(); public int Left; }      // Left: names still to come
    private static readonly Group_[] Said = new Group_[EditSearchRule.Groups.Length];      // null: FM hasn't said
    private static bool _console;                                // they are asked for
    private static List<Choice> _list;
    private static readonly List<Heading> Heads = new();
    private static readonly List<Bindings.Key> Places = new();
    private static int _late, _unread, _more;                    // headings whose list is asked for, or can't be read; conditions only FM's own list has
    private static readonly Queue<(TypedValue Of, Action<string> To, bool Need)> Asks = new(), GroupAsks = new();
    private static int _open;                                   // names asked for and not here yet
    private static readonly Queue<(TypedValue Of, Heading Under, int Top, int Depth, long Key)> Lines = new();     // lines of FM's list still to be looked at
    // Under: the heading each stands under, Tops: the one at the top of that
    private sealed class Kept_ { public List<string> Names, Under, Tops; public List<string>[] Groups; public int Whole; public HashSet<string> Ticks; public List<EditSearchRule.Block> Blocks; public int More; }
    private static readonly Dictionary<string, Kept_> Known = new();      // by the list's shape: players and staff have one each
    private static Kept_ _have;                                  // what the panel shows
    private static string _shape;
    private static bool _trying;                                 // the names are those of last time, and some are being looked at again
    private static int _set = -1;                                // conditions below as their names were last asked for
    private static int _before = -1;                             // what was set as a condition was added
    private static float _pressed;
    private static string _pressedName = "";
    private static bool _pressedSet, _toldHeading;

    // As many lines for each time the page is opened: up to 0.47.2 it was 40 for the session, and the line that said why the panel had
    // gone came after them. Why it isn't there is said in any case (Tell)
    private static void Log(string s) { if (_lines++ < 40) Tell(s); }
    internal static void Tell(string s) => Out.Line("editsearch: " + s);

    // from Fade's hook on FM turning a switch
    public static void Turned(BindableSwitchElement turner)
    {
        if (turner.name != Switch || !Settings.On("EditSearch")) return;
        VisualElement e = turner;
        while (e != null && e.name != Page) e = e.hierarchy.parent;
        if (e == null) { if (!_said) { _said = true; Log("FM's own page, not the one of editsearch.py"); } return; }
        if (_page != null && _page.Pointer == e.Pointer && _page.panel != null && _looked) return;
        Drop();
        _page = e; _at = _tick = Time.realtimeSinceStartup; _next = 0; _errors = 0;
        e.AddToClassList(Narrow);
    }

    public static void NewSave() { Drop(); EditSearchCompare.NewSave(); EditSearchOwn.NewSave(); EditSearchGroups.NewSave(); _page = null; }

    private static void Drop()
    {
        EditSearchPanel.Drop();
        try { _cover?.RemoveFromHierarchy(); } catch { }
        Fm.Release(GroupHandles); Fm.Release(GroupNames); Fm.Release(SetHandles); Forget(); GroupAsks.Clear(); Array.Clear(Said);
        EditSearchPitch.Drop(); EditSearchStill.Drop(); EditSearchCompare.Drop(); EditSearchAmount.Drop(); EditSearchOwn.Drop(); EditSearchGroups.Drop(); EditSearchMatch.Drop();
        Keep.Clear(); Fields.Clear();
        _cover = null; _conditions = _attributes = null; _add = null; _console = false;
        _off = _looked = _shown = false; _before = -1; _choices = 0; _set = -1; _tries = _dead = _lines = 0; _again = _awake = _seek = _amounts = 0;
    }

    // FM's list as it was read
    private static void Forget()
    {
        Fm.Release(NameHandles); Asks.Clear(); Heads.Clear(); Lines.Clear();
        foreach (var p in Places) Fm.Leave(p);
        Places.Clear();
        _list = null; _have = null; _shape = null; _trying = false; _open = _late = _unread = _more = 0; _asked = _named = -1f;
    }

    internal static bool There => _page?.panel != null;
    // the page with the buttons under it
    internal static VisualElement Card { get { var e = _page; for (int i = 0; i < 8 && e?.hierarchy.parent is { } up; i++, e = up) if (e.Q("apply", (string)null) != null) return e; return _page; } }

    public static void Tick(float now)
    {
        EditSearchKeys.Hears();
        if (_page == null) return;
        try
        {
            _awake += Math.Clamp(now - _tick, 0f, Every); _tick = now;
            if (Asks.Count > 0 || Lines.Count > 0 || GroupAsks.Count > 0) Asking();
            EditSearchPanel.Tick(now); EditSearchGroups.Tick();
            if (EditSearchStill.Settling) { EditSearchOwn.Tick(); Amounts(); None(now); }
            EditSearchCompare.Tick(now); EditSearchStill.Tick(now);
            if (now < _next && !EditSearchPitch.Changed) return;
            _next = now + (now - _at < 1f ? 0f : Every);
            Look(now);
        }
        // all of it anew, a second later; after the third time in a row not before the page is opened again
        catch (Exception e)
        {
            if (_awake > 10f) _errors = 0;                       // it went well for a while
            Tell($"the page is begun anew{(++_errors > 2 ? " when it is next opened" : "")}: {Settings.FirstLine(e.Message)}");
            Drop();
            if (_errors > 2) _page = null; else _next = now + 1f;
        }
    }

    private static void Look(float now)
    {
        if (_page.panel == null) { if (_looked) Drop(); _at = now; _next = now + Every; _errors = 0; return; }     // closed. FM may bring the same page back
        if (!_looked || !Whole && _awake >= _seek) Parts();
        EditSearchPitch.Look(_conditions?.Of, now);
        if (EditSearchOwn.On) EditSearchOwn.Look();
        EditSearchGroups.Look(now); EditSearchMatch.Look(now);
        if (_awake >= _amounts) Amounts();
        bool stood = now - _at > After;                          // FM fills the fields a moment after the page is up: no "Any" before a choice
        foreach (var f in Fields)
        {
            int blank = stood && f.Of.SelectedIndex < 0 && !Says(f.Of) ? 1 : 0;
            if (blank == f.Was) continue;
            f.Was = blank; f.Any.style.visibility = blank == 1 ? Visibility.Visible : Visibility.Hidden;
        }
        None(now);
        if (_conditions != null && stood && InAll is var set && set != _set) { _set = set; SetNow(); }
        if (_before >= 0) Pressed();
        if (_off || _add == null || !stood) return;
        try
        {
            if (_have != null && !EditSearchPanel.IsOpen)
            {
                if (_add.ChoicesCount is > 0 and var c && c != _choices) { Forget(); Away(); }      // FM has another list: its names anew
                else if (_cover?.panel == null) Have(_have);         // FM made its button again
                else if (Groups > _have.Whole) { Sort(_have); Have(_have); Told("FM's groups have come"); }
            }
            if (_have == null) Learn();
            else if (GroupNames.Count > 0 && Groups == Said.Length) Fm.Release(GroupNames);
        }
        catch (Exception e) { Again("it can't be read: " + Settings.FirstLine(e.Message)); }      // the pitch and the fields go on
    }

    // "None yet" in a half
    private static void None(float now)
    {
        bool stood = now - _at > After;
        foreach (var l in new[] { _conditions, _attributes })
        {
            if (l == null) continue;
            int n = Count(l), none = n == 0 && stood || n == -1 && now - _at > 1f ? 1 : 0;      // -1: FM gave the list nothing, which can also mean not yet
            if (none == l.Was) continue;
            l.Was = none; l.None.style.visibility = none == 1 ? Visibility.Visible : Visibility.Hidden;
        }
    }

    private static int Groups => Said.Count(g => g is { Left: 0 });      // those of FM's groups whose names are all here

    // ---- what the page has ----

    private static bool Whole => _add?.panel != null && _conditions != null && _attributes != null && EditSearchPanel.HasBox;

    // Looked for again until all of it is there: ten times a second at first, then every two. FM can put a part in late, or make it anew
    private static void Parts()
    {
        _seek = _awake + (_awake < 3f ? Every : 2f);
        if (!_looked)
        {
            var all = _page.Query<VisualElement>("OlrAny", (string)null).ToList();
            for (int k = 0; k < all.Count; k++)
            {
                var any = all[k];
                SIDropdown of = null;
                var box = any.hierarchy.parent;
                for (int i = 0; box != null && of == null && i < box.hierarchy.childCount; i++) of = First(box.hierarchy[i], 0);
                if (of != null) Fields.Add(new Field { Of = of, Any = any });
            }
            EditSearchPitch.Find(_page);
        }
        List_ One(string half, string list)
        {
            var h = _page.Q(half, (string)null);
            var l = h?.Q(list, (string)null)?.TryCast<StreamedListView>();
            var none = h?.Q("OlrNone", (string)null);
            return l == null || none == null ? null : new List_ { Of = l, None = none };
        }
        bool both = _conditions != null && _attributes != null;
        _conditions ??= One("OlrConditions", "conditions-list"); _attributes ??= One("OlrAttributes", "attributes-list");
        if (!both && _conditions != null && _attributes != null) { EditSearchStill.Begin(_page, _conditions.Of, _attributes.Of); EditSearchOwn.Begin(_conditions.Of, _attributes.Of, Title(_page.Q("OlrConditions", (string)null), 0)); EditSearchMatch.Begin(_page, _attributes.Of); EditSearchGroups.Begin(_page, _attributes.Of); EditSearchCompare.Begin(_page, _conditions.Of, _attributes.Of); }
        if (_add?.panel == null) _add = _page.Q("add-condition-variables", (string)null) is { } place ? First(place, 0) : null;
        if (_add != null) EditSearchPanel.Find(_page);
        if (_looked && !(Whole && !_shown)) return;
        _shown = Whole;
        string Has(object o) => o == null ? "missing" : "there";
        Log($"the page is {(_looked ? "whole now" : "up")}: {Fields.Count} of 2 fields for \"Any\", conditions {Has(_conditions)}, attributes {Has(_attributes)}, Add Condition {Has(_add)}, search box {(EditSearchPanel.HasBox ? "there" : "missing")}");
        _looked = true;
    }

    // ---- amounts: "£100M", with FM's - and + in the same box ----

    private static bool _measured;

    // The amount takes all the room beside the buttons: its arrow stands at the end of it as in the other boxes, and a press anywhere in it
    // opens the list. FM's own is as wide as its words here. New rows come with a condition, and "Is Between" brings a second box
    private static void Amounts()
    {
        _amounts = _awake + 0.5f;
        foreach (var l in new[] { _conditions, _attributes })
        {
            if (l == null) continue;
            var words = l.Of.Query<VisualElement>((string)null, "si-combobox__selection-field").ToList();
            var typed = l.Of.Query<VisualElement>((string)null, "si-combobox__input-field").ToList();
            for (int i = 0; i < words.Count && !_measured; i++) Measure(words[i]);
            for (int i = 0; i < words.Count; i++) words[i].style.width = Length.Percent(100);
            for (int i = 0; l == _conditions && i < words.Count; i++) EditSearchAmount.Add(words[i]);
            if (l == _conditions) EditSearchAmount.Fit();
            for (int i = 0; i < typed.Count; i++) typed[i].style.width = Length.Percent(100);
        }
    }

    // once a session, for the log: how the first one stands that has been laid out since
    private static void Measure(VisualElement words)
    {
        if (!(words.layout.width > 0f) || words.style.width.value.unit != LengthUnit.Percent) return;
        var box = words;
        while (box != null && !box.ClassListContains("si-combobox")) box = box.hierarchy.parent;
        if (box == null) return;
        var buttons = box.Query<VisualElement>((string)null, "si-combobox__button").ToList();
        if (buttons.Count == 0) return;
        _measured = true;
        string of = "";
        for (int i = 0; i < buttons.Count; i++) of += $", button {buttons[i].layout.width:0} in {buttons[i].hierarchy.parent.layout.width:0}";
        Log($"an amount's box is {box.layout.width:0} wide: words {words.layout.width:0} in {words.hierarchy.parent.layout.width:0}{of}");
    }

    // the first words of a half: its title
    internal static TextElement Title(VisualElement e, int depth)
    {
        if (e == null) return null;
        if (e.TryCast<TextElement>() is { } t) return t;
        for (int i = 0; depth < 5 && i < e.hierarchy.childCount; i++) if (Title(e.hierarchy[i], depth + 1) is { } f) return f;
        return null;
    }

    internal static SIDropdown First(VisualElement e, int depth)
    {
        if (e.TryCast<SIDropdown>() is { } d) return d;
        if (depth > 6) return null;
        for (int i = 0; i < e.hierarchy.childCount; i++) if (First(e.hierarchy[i], depth + 1) is { } f) return f;
        return null;
    }

    // a word is drawn in it
    private static bool Says(VisualElement e)
    {
        if (e.resolvedStyle.display == DisplayStyle.None) return false;
        if (e.TryCast<TextElement>() is { } t && t.worldBound.width > 1f && !string.IsNullOrWhiteSpace(t.text)) return true;
        for (int i = 0; i < e.hierarchy.childCount; i++) if (Says(e.hierarchy[i])) return true;
        return false;
    }

    private static int Count(List_ l)
    {
        try { var s = l.Of.SourceData; return s == null ? -1 : Fm.N(s); } catch { return -2; }
    }

    // all that the search has, the attributes too, which the list of conditions leaves out
    private static int InAll => EditSearchOwn.On ? EditSearchOwn.All : Count(_conditions);

    // ---- FM's list of conditions, and its groups of them ----

    private static void Learn()
    {
        if (_awake < _again) return;
        if (_asked < 0)
        {
            _asked = _awake;
            if (_add.ChoicesCount == 0 && !_add.ChoicesPending) _add.LazyBindChoices();
            if (Known.Count == 0) Consoles();
            return;
        }
        bool late = _awake - _asked > Patience;
        if (_list == null)
        {
            var l = _add.ChoicesPending || _add.ChoicesCount == 0 ? null : _add.m_choices;
            if (l == null) { if (late) Again($"FM gave no list of conditions ({_add.ChoicesCount}{(_add.ChoicesPending ? ", pending" : "")})"); return; }
            _list = new(); _choices = l.Count;
            for (int i = 0; i < _choices; i++) Lines.Enqueue((l[i], null, i, 0, i + 1));
            _asked = _awake;                                     // the names have their own time to come
            return;
        }
        if (_shape == null)
        {
            if ((Lines.Count > 0 || _late > 0) && !late) return;
            Lines.Clear(); _unread += _late; _late = 0;
            if (_list.Count == 0) { Again("FM's list of conditions is empty"); return; }
            _list = _list.OrderBy(c => c.Key).ToList();          // headings whose list came later stand where FM has them
            _shape = $"{_choices}/{_unread}/" + string.Join(",", _list.Select(c => c.Key));
            _trying = Known.ContainsKey(_shape);
            if (_trying) for (int i = 0; i < 8; i++) Ask(_list[i * (_list.Count - 1) / 7]);
            else { Consoles(); foreach (var h in Heads) Head(h); foreach (var c in _list) Ask(c); }
            _asked = _awake;
            return;
        }
        if (Asks.Count == 0 && _open == 0 && _named < 0) _named = _awake;
        // the groups have a second longer than the names: for staff FM has none, and the panel doesn't wait for them
        bool all = _named >= 0 && (_trying || Groups == Said.Length || _awake - _named > Longer);
        if (!all && !late) return;
        if (_trying)
        {
            var kept = Known[_shape];
            for (int i = 0; i < _list.Count; i++)
                if (_list[i].Name != "" && _list[i].Name != kept.Names[i])
                {
                    Known.Remove(_shape); _shape = null; _trying = false; _named = -1f; _asked = _awake;      // another list of the same length: all of it anew
                    foreach (var c in _list) c.Name = "";
                    return;
                }
            for (int i = 0; i < _list.Count; i++) _list[i].Name = kept.Names[i];
            Read();
            if (kept.Ticks.Count == 0 && (kept.Ticks = Ticks()).Count > 0) Sort(kept);
            Have(kept);
            Told("known from before");
            if (kept.Whole < Said.Length) Consoles();      // FM may name them this time
            return;
        }
        var names = _list.Select(c => c.Name).ToList();
        if (!EditSearchRule.Enough(names, _tries > 1)) { Again($"{names.Count(s => s == "")} of {names.Count} conditions have no name"); return; }
        string Top(Heading h) { while (h?.Under != null) h = h.Under; return h?.Name ?? ""; }
        var now = new Kept_ { Names = names, Under = _list.Select(c => c.Under?.Name ?? "").ToList(), Tops = _list.Select(c => Top(c.Under)).ToList(), Ticks = Ticks() };
        Sort(now);
        int nameless = names.Count(s => s == "");
        now.More = nameless + _unread;
        if (nameless == 0 && _unread == 0) Known[_shape] = now;
        if (_list.FirstOrDefault(c => c.Name == "") is { } dumb) Log("without a name: " + Cut(Fm.Describe(dumb.Of)));
        if (Heads.Count > 0 && !_toldHeading) { _toldHeading = true; Tell("FM's headings: " + (Heads.Any(h => h.Name != "") ? string.Join(", ", Heads.Select(h => h.Name == "" ? "(no name)" : h.Name)) : "none has a name; the first is " + Cut(Fm.Describe(Heads[0].Of), 600))); }
        Log($"{_choices} lines, {Heads.Count} of them headings ({_unread} can't be read), {names.Count} conditions, {nameless} without a name, {now.Ticks.Count} attributes to tick; groups " + string.Join(", ", EditSearchRule.Groups.Select((g, i) => $"{g} {(Said[i] == null ? "no answer" : Said[i].Names.Count.ToString())}")));
        if (now.Blocks.FirstOrDefault(b => b.Head == EditSearchRule.Rest) is { } rest) Log(Cut("under Other: " + string.Join(", ", rest.Items.Select(i => i.Of)), 3000));      // for a better place for them
        Read();
        Have(now);
        Told("read");
    }

    // The names are here: nothing more of them is waited for
    private static void Read() { Asks.Clear(); _open = 0; Fm.Release(NameHandles); }

    private static void Told(string how) => Tell($"the panel is ready after {_awake:0.0} s ({how}): {string.Join(", ", _have.Blocks.Select(b => $"{b.Head} {b.Items.Count}"))}");

    private static void Sort(Kept_ k)
    {
        k.Groups = Said.Select((g, i) => g?.Names ?? k.Groups?[i]).ToArray(); k.Whole = Math.Max(k.Whole, Groups);
        k.Blocks = EditSearchRule.Sort(k.Names, k.Groups, k.Under, k.Ticks, k.Tops);
    }

    private static void Have(Kept_ k)
    {
        _have = k; _more = k.More;
        if (_cover?.panel == null) Cover();
        if (_cover != null) EditSearchPanel.Ready(k.Blocks, _more, _cover);
    }

    // FM had no answer: asked again, a little later each time, for as long as the page is open. Its own list opens until then
    private static void Again(string why)
    {
        float wait = Math.Min(30f, 1 << Math.Min(_tries, 5));
        if (_tries++ < 6) Tell($"FM's own list for Add Condition, for now: {why}; asked again in {wait:0} s");
        Forget();
        _again = _awake + wait;
        Away();
    }

    // Two presses that added nothing: a dead button is worse than FM's menu. The next time the page is opened it is ours again
    private static void Give(string why)
    {
        _off = true;
        Tell("FM's own list for Add Condition while this page is open: " + why);
        Away();
    }

    private static void Away()
    {
        try { _cover?.RemoveFromHierarchy(); } catch { }
        _cover = null;
        EditSearchPanel.Off();
    }

    // FM's own groups of them, those of its console page
    private static void Consoles()
    {
        if (_console) return;
        var scope = Fm.Scope(_add, out string found, "personsearch");
        if (!scope.IsValid() || found == "none") { Log($"no search to ask for FM's groups ({found})"); return; }
        _console = true;
        for (int g = 0; g < Said.Length; g++)
        {
            int at = g;
            GroupHandles.Add(Fm.Within(scope, $"personsearch.Conditions{EditSearchRule.Groups[g]}FiltersAndCount.CategoryData", v => { if (Said[at] == null && Fm.AsList(v) is { } l && Fm.N(l) > 0) Group(at, l); }));
        }
    }

    // What FM draws as a heading is the "Name" of its row. An ask for it was never answered (34 of 34, his logs of 0.16 and 0.17), so it
    // is taken from the row as it lies there: a text, or the number of one in FM's language files. Else what the row stands for is asked
    private static void Head(Heading h)
    {
        try { if (h.Of.Get()?.TryCast<DynamicReference>() is { } row && NameIn(row, 0) is { Length: > 0 } s) { h.Name = s; return; } }
        catch (Exception e) { Log("a heading of FM's list: " + Settings.FirstLine(e.Message)); }
        void Got(string s) { if (h.Name == "") h.Name = s; }
        try { if (SIDropdown.GetChoiceSelectionValue(h.Of) is { } what && what.Pointer != h.Of.Pointer && what.Get()?.TryCast<Record>() != null) Named(Fm.Rewrap(what), Got, false); }
        catch (Exception e) { Log("what a heading of FM's list stands for: " + Settings.FirstLine(e.Message)); }
        Named(h.Of, Got, false);
    }

    private static string NameIn(DynamicReference row, int depth)
    {
        foreach (var kv in row) if (Fm.PropName(kv.Key) == "Name" && Word(kv.Value) is { Length: > 0 } s) return s;
        if (depth == 0) foreach (var kv in row) if (kv.Value?.Get()?.TryCast<DynamicReference>() is { } r && NameIn(r, 1) is { Length: > 0 } s) return s;
        return "";
    }

    private static string Word(TypedValue v)
    {
        var o = v?.Get();
        if (o == null) return "";
        try { if (o.GetIl2CppType()?.Name == nameof(TranslationID)) return Fm.Text(o.Unbox<TranslationID>().GetTranslatedString() ?? ""); } catch { }
        string s = Fm.Text(v.AsString() ?? "");
        return s.StartsWith("SI.", StringComparison.Ordinal) || s.StartsWith("Il2Cpp", StringComparison.Ordinal) || double.TryParse(s, out _) ? "" : s;      // a kind of value, or a number
    }

    private static void Ask(Choice c) => Named(c.Of, s => c.Name = s);

    // the attributes to tick at the top of the page, by the names FM draws there
    // Their names. Each column has a heading above its list that FM calls "text" too: on 0.56.0 those four were taken for attributes nobody knows
    internal static HashSet<string> Ticks()
    {
        var all = new HashSet<string>();
        try
        {
            foreach (string who in new[] { "player-attributes", "non-player-attributes" })      // FM makes the half that is shown
            {
                var rows = _page.Q(who, (string)null)?.Query<VisualElement>("text", (string)null).ToList();
                for (int i = 0; rows != null && i < rows.Count; i++) if (rows[i].TryCast<TextElement>() is { } t && !string.IsNullOrWhiteSpace(t.text) && t.hierarchy.parent?.name?.StartsWith(who + "-", StringComparison.Ordinal) != true) all.Add(t.text);
            }
        }
        catch (Exception e) { Log("the attributes at the top can't be read: " + Settings.FirstLine(e.Message)); }
        return all;
    }

    private static string Cut(string s, int most = 300) => s.Length > most ? s[..most] : s;

    // A line of FM's list: a condition, or a heading with a list of its own. That one is there already, or FM gets it as the mouse comes
    // to the heading (SIDropdown.GetInlineChildren, HasLazyChildren)
    private static void Collect(TypedValue of, Heading under, int top, int depth, long key)
    {
        if (of == null) return;
        var row = depth < 4 ? of.Get()?.TryCast<DynamicReference>() : null;
        if (row == null || !SIDropdown.DoesChoiceHaveASublist(row))
        {
            if (row == null || SIDropdown.IsLeafChoice(of)) _list.Add(new Choice { Of = of, Under = under, Top = top, Key = key });      // else a heading with nothing under it
            return;
        }
        var head = new Heading { Of = of, Under = under };
        Heads.Add(head);
        var kids = SIDropdown.GetInlineChildren(row);
        if (kids is { Count: > 0 }) { for (int i = 0; i < kids.Count; i++) Lines.Enqueue((kids[i], head, -1, depth + 1, key * 1000 + i + 1)); return; }
        Later(row, head, depth, key);
    }

    // Asked for as FM does it (SIDropdown.TryLoadLazyChildren): the row says of what, by which name, and what goes beside the ask
    private static void Later(DynamicReference row, Heading head, int depth, long key)
    {
        TypedValue from = null, beside = null; double? name = null;
        foreach (var kv in row)
            if (kv.Key == 0x7074766C) from = kv.Value; else if (kv.Key == 0x62624776) name = Fm.Num(kv.Value); else if (kv.Key == 0x70516378) beside = kv.Value;
        if (from == null || name == null) { _unread++; return; }
        Bindings.Key scope = default;
        if (beside != null) { Keep.Add(beside); Places.Add(scope = Fm.Place((n, e) => Log($"{n}: {Settings.FirstLine(e.Message)}"), ("Context", beside))); }
        var mine = _list; bool here = false;
        _late++;
        NameHandles.Add(Fm.Request(Fm.Rewrap(from) ?? from, Fm.PropName((uint)name.Value), v =>
        {
            if (here || mine != _list || Fm.AsList(v) is not { } l || Fm.N(l) == 0) return;
            here = true; _late--;
            for (int i = 0; i < Fm.N(l); i++) Lines.Enqueue((Fm.AsTyped(l[i]), head, -1, depth + 1, key * 1000 + i + 1));
        }, scope, beside != null));
    }

    // a group: a list for each of its parts, each a list of conditions
    private static void Group(int at, Il2CppSystem.Collections.IList parts)
    {
        var into = Said[at] = new Group_();
        void One(TypedValue of) { if (of == null) return; into.Left++; GroupAsks.Enqueue((of, s => { into.Names.Add(s); into.Left--; }, false)); }
        for (int i = 0; i < Fm.N(parts); i++)
        {
            var part = Fm.AsTyped(parts[i]);
            if (Fm.AsList(part) is not { } l) { One(part); continue; }
            for (int k = 0; k < Fm.N(l); k++) One(Fm.AsTyped(l[k]));
        }
    }

    private static void Named(TypedValue of, Action<string> to, bool need = true) { if (of != null) Asks.Enqueue((of, to, need)); }

    // some lines and names a frame
    private static void Asking()
    {
        long until = Idle.ForPage(AskMs);
        while (Lines.Count > 0)
        {
            var x = Lines.Dequeue();
            Collect(x.Of, x.Under, x.Top, x.Depth, x.Key);
            if (Stopwatch.GetTimestamp() >= until) return;
        }
        while (Asks.Count + GroupAsks.Count > 0)
        {
            bool group = Asks.Count == 0;
            var (of, to, need) = (group ? GroupAsks : Asks).Dequeue();
            bool here = false;
            if (need) _open++;
            try
            {
                (group ? GroupNames : NameHandles).Add(Fm.Request(of, "Name", v =>
                {
                    string s = here ? "" : need || group ? Fm.Text(v?.AsString() ?? "") : Word(v);
                    if (string.IsNullOrWhiteSpace(s)) return;     // FM can answer with nothing first
                    here = true; if (need) _open--;
                    to(s);
                }));
            }
            catch (Exception e) when (!need) { Log("a name FM can't be asked for: " + Settings.FirstLine(e.Message)); }
            if (Stopwatch.GetTimestamp() >= until) break;
        }
    }

    // ---- the button ----

    // over FM's button, which stays as it is under it: a press opens ours in place of FM's list
    private static void Cover()
    {
        var on = _add.hierarchy.parent;
        if (on == null) return;
        _cover = new VisualElement { name = "olr-es-add" };
        var s = _cover.style;
        s.position = Position.Absolute; s.left = 0; s.top = 0; s.right = 0; s.bottom = 0;
        Radius(_cover, 4);
        on.hierarchy.Add(_cover);
        Slots.Click(_cover, EditSearchPanel.Toggle, Keep);
        Tip.Hot(_cover, Clear, White, Clear, Mark);
    }

    internal static void Fms() => _add?.ShowDropdown();

    // What is in the list below already, for the panel: asked for as it changes, so that the ticks are there when the panel opens
    private static void SetNow()
    {
        Fm.Release(SetHandles);
        try
        {
            var l = EditSearchOwn.On ? EditSearchOwn.Fms : _conditions.Of.SourceData;
            int n = l == null ? 0 : Math.Min(Fm.N(l), 40), open = n;
            var names = new string[n];
            if (n == 0) EditSearchPanel.Set(names);
            for (int i = 0; i < n; i++)
            {
                int at = i;
                if (Fm.AsTyped(l[i]) is not { } rule) { open--; continue; }
                SetHandles.Add(Fm.Request(rule, "Name", v =>
                {
                    string s = Fm.Text(v?.AsString() ?? "");
                    if (string.IsNullOrWhiteSpace(s) || names[at] != null) return;
                    names[at] = s;
                    if (--open == 0) EditSearchPanel.Set(names.Where(x => x != null));
                }));
            }
        }
        catch (Exception e) { Log("what is set can't be read: " + Settings.FirstLine(e.Message)); }
    }

    // FM's list is not the one that was read. None at all is no other list: FM lets it go when its own closes
    internal static bool Another() => _add.ChoicesCount > 0 && _add.ChoicesCount != _choices;

    internal static void Pick(EditSearchRule.Item item)
    {
        if (_add == null || _list == null || item.At >= _list.Count) { Tell($"\"{item.Name}\" was pressed while FM's list was read again: FM's own opens"); Fms(); return; }
        if (Another()) { _add.ShowDropdown(); return; }
        _before = _conditions == null ? -1 : Math.Max(0, InAll); _pressed = _awake; _pressedName = item.Name; _pressedSet = EditSearchPanel.IsSet(item);
        // what a press on a line of FM's own list and its keyboard step do (27.2.1): the choice is set and FM's event of the drop-down
        // goes off, also when the same line was the last one pressed. It works with the list closed
        var c = _list[item.At];
        if (c.Top >= 0 && _add.ChoicesCount == _choices) { _add.TriggerSelectionEvent(c.Top); return; }
        // under a heading: FM's list of its own there writes the same value and sends the same event (27.2.1, both are the first list's).
        // So does a line of the first list, for when FM has let that go: it does as its own list closes
        _add.UpdateDropdownSelectionBinding(SIDropdown.GetChoiceSelectionValue(c.Of));
        _add.m_hasPendingSelectionEvents = true;
        _add.ProcessSelectionEvents();
    }

    // A press that added nothing: FM's own list opens at once, that the press isn't lost. The panel is there for the next one, and goes
    // for as long as the page is open if that does nothing either. One that is set already FM may leave as it is
    private static void Pressed()
    {
        int n = InAll;
        switch (EditSearchRule.Added(_before, n, _awake - _pressed))
        {
            case EditSearchRule.Came.Yes: Log($"\"{_pressedName}\" added after {_awake - _pressed:0.0} s, {n} set"); _before = -1; _dead = 0; break;
            case EditSearchRule.Came.No:
                _before = -1;
                if (_pressedSet) { Log($"\"{_pressedName}\" is set already, and FM added no second one"); break; }
                string why = $"\"{_pressedName}\" was pressed and nothing was added";
                if (++_dead > 1) Give(why); else Tell("FM's own list opens: " + why);
                Fms();
                break;
        }
    }
}
