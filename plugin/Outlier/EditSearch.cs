using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// Edit Search on one page (Nathan 23 Dec 2026, on 0.14: "Make the filter selection screen more intuitive"; he chose "Build it as
// drawn"). The page itself is FM's, rearranged by editsearch.py. Here are the three things FM's own parts can't do:
//  * "Any" in the two fields FM leaves empty while nothing is picked (Transfer Status, Loan Status), and a line in an empty list;
//  * "Add Condition" opens FM's list sorted into groups, and a search box beside it finds one by its name (EditSearchPanel.cs). A press
//    makes the choice in FM's drop-down, as a press in its own list does. The groups are the ones of FM's console page. On a PC most
//    conditions of FM's list stand under headings, in lists of their own: those are read too (his log of 0.16: 21 lines, 34 headings,
//    348 conditions). What was read is kept for the session: the page asks FM again for eight of the names and not for all 600.
//    Until they have come, and for the session if a press ever adds nothing, FM's own list opens as always;
//  * the pitch of positions: EditSearchPitch.cs.
// FM turns a switch named OlrAttributesSwitch when the page has its data (Fade's hook): nothing is searched for.
internal static class EditSearch
{
    private const string Switch = "OlrAttributesSwitch", Page = "OlrEditSearch";
    private const float Every = 0.1f, After = 0.3f, Patience = 4f, AskMs = 1.5f;
    private static Color Clear => new(0, 0, 0, 0); private static Color Mark => Hex(Olr.Accent); private static Color White => new(1, 1, 1, 0.10f);

    private sealed class Field { public SIDropdown Of; public VisualElement Any; public int Was = -1; }
    private sealed class List_ { public StreamedListView Of; public VisualElement None; public int Was = -1; }
    private sealed class Heading { public TypedValue Of; public string Name = ""; }
    private sealed class Choice { public TypedValue Of; public string Name = ""; public Heading Under; public int Top; public long Key; }      // Top: its line in FM's list, -1 under a heading. Key: by which they are in FM's order

    private static VisualElement _page, _cover;
    private static readonly List<Field> Fields = new();
    private static List_ _conditions, _attributes;
    private static SIDropdown _add;
    private static float _at, _next, _asked;
    private static bool _off, _looked, _said;
    private static int _errors, _lines, _choices;
    private static readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> Handles = new(), NameHandles = new(), SetHandles = new();
    private static readonly List<object> Keep = new();

    // FM's groups and its list, as their names come in
    private static List<string>[] _groups;
    private static List<Choice> _list;
    private static readonly List<Heading> Heads = new();
    private static readonly List<Bindings.Key> Places = new();
    private static int _late, _unread, _more;                    // headings whose list is asked for, or can't be read; conditions only FM's own list has
    private static readonly Queue<(TypedValue Of, Action<string> To, bool Need)> Asks = new();
    private static int _open;                                   // names asked for and not here yet
    private static List<EditSearchRule.Block> _blocks;
    private static readonly Queue<(TypedValue Of, Heading Under, int Top, int Depth, long Key)> Lines = new();     // lines of FM's list still to be looked at
    private sealed class Kept_ { public List<string> Names; public List<EditSearchRule.Block> Blocks; public int More; }
    private static readonly Dictionary<string, Kept_> Known = new();      // by the list's shape: players and staff have one each
    private static string _shape;
    private static bool _trying;                                 // the names are those of last time, and some are being looked at again
    private static int _set = -1;                                // conditions below as their names were last asked for
    private static int _before = -1;                             // what was set as a condition was added
    private static float _pressed;
    private static string _pressedName = "";

    private static void Log(string s) { if (_lines++ < 40) Out.Line("editsearch: " + s); }

    // from Fade's hook on FM turning a switch
    public static void Turned(BindableSwitchElement turner)
    {
        if (_errors > 5 || turner.name != Switch || !Settings.On("EditSearch")) return;
        VisualElement e = turner;
        while (e != null && e.name != Page) e = e.hierarchy.parent;
        if (e == null) { if (!_said) { _said = true; Log("FM's own page, not the one of editsearch.py"); } return; }
        if (_page != null && _page.Pointer == e.Pointer && _page.panel != null && _looked) return;
        Drop();
        _page = e; _at = Time.realtimeSinceStartup; _next = 0;
    }

    public static void NewSave() { Drop(); _page = null; }

    private static void Drop()
    {
        EditSearchPanel.Drop();
        try { _cover?.RemoveFromHierarchy(); } catch { }
        Fm.Release(Handles); Fm.Release(SetHandles); Forget();
        EditSearchPitch.Drop();
        Keep.Clear(); Fields.Clear();
        _cover = null; _conditions = _attributes = null; _add = null; _groups = null;
        _looked = false; _before = -1; _asked = 0; _choices = 0; _set = -1;
    }

    // FM's list as it was read
    private static void Forget()
    {
        Fm.Release(NameHandles); Asks.Clear(); Heads.Clear(); Lines.Clear();
        foreach (var p in Places) Fm.Leave(p);
        Places.Clear();
        _list = null; _blocks = null; _shape = null; _trying = false; _open = _late = _unread = _more = 0;
    }

    public static void Tick(float now)
    {
        if (_page == null || _errors > 5) return;
        try
        {
            if (Asks.Count > 0 || Lines.Count > 0) Asking();
            EditSearchPanel.Tick(now);
            if (now < _next && !EditSearchPitch.Changed) return;
            _next = now + (now - _at < 1f ? 0f : Every);
            Look(now);
        }
        catch (Exception e) { if (_errors++ < 4) Log(Settings.FirstLine(e.Message)); Drop(); _page = null; }
    }

    private static void Look(float now)
    {
        if (_page.panel == null) { if (_looked) Drop(); _at = now; _next = now + Every; return; }     // closed. FM may bring the same page back
        if (!_looked) Parts();
        EditSearchPitch.Look(_conditions?.Of, now);
        bool stood = now - _at > After;                          // FM fills the fields a moment after the page is up: no "Any" before a choice
        foreach (var f in Fields)
        {
            int blank = stood && f.Of.SelectedIndex < 0 && !Says(f.Of) ? 1 : 0;
            if (blank == f.Was) continue;
            f.Was = blank; f.Any.style.visibility = blank == 1 ? Visibility.Visible : Visibility.Hidden;
        }
        foreach (var l in new[] { _conditions, _attributes })
        {
            if (l == null) continue;
            int n = Count(l), none = n == 0 && stood || n == -1 && now - _at > 1f ? 1 : 0;      // -1: FM gave the list nothing, which can also mean not yet
            if (none == l.Was) continue;
            l.Was = none; l.None.style.visibility = none == 1 ? Visibility.Visible : Visibility.Hidden;
        }
        if (_conditions != null && stood && Count(_conditions) is var set && set != _set) { _set = set; SetNow(); }
        if (_before >= 0) Pressed(now);
        if (_off || _add == null || !stood) return;
        if (!EditSearchPanel.IsOpen && _blocks != null && _add.ChoicesCount is > 0 and var c && c != _choices) { Forget(); _asked = now; }      // FM has another list: its names anew
        if (_blocks == null)
            try { Learn(now); }
            catch (Exception e) { Give("the list can't be read: " + Settings.FirstLine(e.Message)); }      // the pitch and the fields go on
    }

    private static void Parts()
    {
        _looked = true;
        var all = _page.Query<VisualElement>("OlrAny", (string)null).ToList();
        for (int k = 0; k < all.Count; k++)
        {
            var any = all[k];
            SIDropdown of = null;
            var box = any.hierarchy.parent;
            for (int i = 0; box != null && of == null && i < box.hierarchy.childCount; i++) of = First(box.hierarchy[i], 0);
            if (of != null) Fields.Add(new Field { Of = of, Any = any });
        }
        List_ One(string half, string list)
        {
            var h = _page.Q(half, (string)null);
            var l = h?.Q(list, (string)null)?.TryCast<StreamedListView>();
            var none = h?.Q("OlrNone", (string)null);
            return l == null || none == null ? null : new List_ { Of = l, None = none };
        }
        _conditions = One("OlrConditions", "conditions-list"); _attributes = One("OlrAttributes", "attributes-list");
        var place = _page.Q("add-condition-variables", (string)null);
        _add = place == null ? null : First(place, 0);
        EditSearchPitch.Find(_page);
        if (!_off && _add != null) EditSearchPanel.Find(_page);
        Log($"the page is up: {Fields.Count} of 2 fields for \"Any\", conditions {(_conditions == null ? "missing" : "there")}, attributes {(_attributes == null ? "missing" : "there")}, Add Condition {(_add == null ? "missing" : "there")}");
    }

    private static SIDropdown First(VisualElement e, int depth)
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

    // ---- FM's list of conditions, and its groups of them ----

    private static void Learn(float now)
    {
        if (_asked == 0)
        {
            _asked = now;
            if (_add.ChoicesCount == 0) _add.LazyBindChoices();
            var scope = Fm.Scope(_add, out string found, "personsearch");
            if (!scope.IsValid() || found == "none") { Give($"no search to ask from ({found})"); return; }
            if (Known.Count == 0) Consoles();
            // for a figure of how many are found while the search is being set: does FM count before Apply? Said a few times, not shown
            int told = 0;
            Handles.Add(Fm.Within(scope, "personsearch.PersonListCount", v => { if (told++ < 6) Log($"FM counts {Fm.Num(v)?.ToString() ?? "nothing"}, with {(_conditions == null ? -1 : Count(_conditions))} conditions and {(_attributes == null ? -1 : Count(_attributes))} attributes set"); }));
            return;
        }
        bool late = now - _asked > Patience;
        if (_list == null && !_add.ChoicesPending && _add.ChoicesCount > 0)
        {
            var l = _add.m_choices;
            if (l == null) return;
            _list = new(); _choices = l.Count;
            for (int i = 0; i < _choices; i++) Lines.Enqueue((l[i], null, i, 0, i + 1));
            _asked = now;                                        // the names have their own time to come
            return;
        }
        if (_list != null && _shape == null && (Lines.Count == 0 && _late == 0 || late))
        {
            Lines.Clear(); _unread += _late; _late = 0;
            _list = _list.OrderBy(c => c.Key).ToList();          // headings whose list came later stand where FM has them
            _shape = $"{_choices}/{_unread}/" + string.Join(",", _list.Select(c => c.Key));
            _trying = Known.ContainsKey(_shape);
            if (_trying) for (int i = 0; i < 8; i++) Ask(_list[i * (_list.Count - 1) / 7]);
            else { Consoles(); foreach (var h in Heads) Named(h.Of, s => h.Name = s, false); foreach (var c in _list) Ask(c); }
            _asked = now;
            return;
        }
        if (_list != null && _shape == null) return;
        bool all = _list != null && Asks.Count == 0 && _open == 0 && (_trying || _groups.All(g => g != null));
        if (!all && !late) return;
        Asks.Clear(); _open = 0;
        Fm.Release(NameHandles);
        if (_list == null) { Give($"FM gave no list of conditions ({_add.ChoicesCount}{(_add.ChoicesPending ? ", pending" : "")})"); return; }
        if (_trying)
        {
            var kept = Known[_shape];
            for (int i = 0; i < _list.Count; i++)
                if (_list[i].Name != "" && _list[i].Name != kept.Names[i])
                {
                    Known.Remove(_shape); _shape = null; _trying = false; _asked = now;      // another list of the same length: all of it anew
                    foreach (var c in _list) c.Name = "";
                    return;
                }
            for (int i = 0; i < _list.Count; i++) _list[i].Name = kept.Names[i];
            Log($"FM's conditions are those read before: {_list.Count}");
            Have(kept);
            return;
        }
        var names = _list.Select(c => c.Name).ToList();
        var groups = _groups.Select(g => (IReadOnlyList<string>)g ?? Array.Empty<string>()).ToList();
        var ticks = Ticks();
        var blocks = EditSearchRule.Sort(names, groups, _list.Select(c => c.Under?.Name ?? "").ToList(), ticks);
        int nameless = names.Count(s => s == "");
        string what = $"{_choices} lines, {Heads.Count} of them headings ({_unread} can't be read), {names.Count} conditions, {nameless} without a name, {ticks.Count} attributes to tick; groups " + string.Join(", ", EditSearchRule.Groups.Select((g, i) => $"{g} {(_groups[i] == null ? "no answer" : _groups[i].Count.ToString())}"))
            + "; sorted " + string.Join(", ", blocks.Select(b => $"{b.Head} {b.Items.Count}"));
        if (Heads.Any(h => h.Name != "")) Log("headings: " + string.Join(", ", Heads.Select(h => h.Name == "" ? "(no name)" : h.Name)));
        if (_list.FirstOrDefault(c => c.Name == "") is { } dumb) Log("without a name: " + Cut(Fm.Describe(dumb.Of)));
        if (!EditSearchRule.Good(names, groups)) { Give(what); return; }
        Log(what);
        if (blocks.FirstOrDefault(b => b.Head == EditSearchRule.Rest) is { } rest) Log(Cut("under Other: " + string.Join(", ", rest.Items.Select(i => i.Of)), 3000));      // for a better place for them
        var now_ = new Kept_ { Names = names, Blocks = blocks, More = nameless + _unread };
        if (nameless == 0 && _unread == 0 && _groups.All(g => g != null)) Known[_shape] = now_;
        Have(now_);
    }

    private static void Have(Kept_ k)
    {
        _blocks = k.Blocks; _more = k.More;
        if (_cover == null) Cover();
        if (_cover != null) EditSearchPanel.Ready(_blocks, _more, _cover);
    }

    // FM's own groups of them, those of its console page
    private static void Consoles()
    {
        if (_groups != null) return;
        _groups = new List<string>[EditSearchRule.Groups.Length];
        var scope = Fm.Scope(_add, out _, "personsearch");
        for (int g = 0; g < _groups.Length; g++)
        {
            int at = g;
            Handles.Add(Fm.Within(scope, $"personsearch.Conditions{EditSearchRule.Groups[g]}FiltersAndCount.CategoryData", v => { if (_groups != null && _groups[at] == null && Fm.AsList(v) is { } l && Fm.N(l) > 0) Group(at, l); }));
        }
    }

    private static void Ask(Choice c) => Named(c.Of, s => c.Name = s);

    // the attributes to tick at the top of the page, by the names FM draws there
    private static HashSet<string> Ticks()
    {
        var all = new HashSet<string>();
        try
        {
            var rows = _page.Q("player-attributes", (string)null)?.Query<VisualElement>("text", (string)null).ToList();
            for (int i = 0; rows != null && i < rows.Count; i++) if (rows[i].TryCast<TextElement>() is { } t && !string.IsNullOrWhiteSpace(t.text)) all.Add(t.text);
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
        var head = new Heading { Of = of };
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

    private static void Give(string why)
    {
        _off = true;
        Log("FM's own list for Add Condition: " + why);
        try { _cover?.RemoveFromHierarchy(); } catch { }
        _cover = null;
        EditSearchPanel.Off();
    }

    // a group: a list for each of its parts, each a list of conditions
    private static void Group(int at, Il2CppSystem.Collections.IList parts)
    {
        var into = _groups[at] = new List<string>();
        for (int i = 0; i < Fm.N(parts); i++)
        {
            var part = Fm.AsTyped(parts[i]);
            if (Fm.AsList(part) is not { } l) { Named(part, s => into.Add(s)); continue; }
            for (int k = 0; k < Fm.N(l); k++) Named(Fm.AsTyped(l[k]), s => into.Add(s));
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
        while (Asks.Count > 0)
        {
            var (of, to, need) = Asks.Dequeue();
            bool here = false;
            if (need) _open++;
            NameHandles.Add(Fm.Request(of, "Name", v =>
            {
                string s = here ? "" : Fm.Text(v?.AsString() ?? "");
                if (string.IsNullOrWhiteSpace(s)) return;         // FM can answer with nothing first
                here = true; if (need) _open--;
                to(s);
            }));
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
            var l = _conditions.Of.SourceData;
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
        if (_add == null || _list == null || item.At >= _list.Count) return;
        if (Another()) { _add.ShowDropdown(); return; }
        _before = _conditions == null ? -1 : Math.Max(0, Count(_conditions)); _pressed = Time.realtimeSinceStartup; _pressedName = item.Name;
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

    // A press that added nothing would leave him with a dead button: FM's own list from then on, and it opens at once
    private static void Pressed(float now)
    {
        int n = Count(_conditions);
        switch (EditSearchRule.Added(_before, n, now - _pressed))
        {
            case EditSearchRule.Came.Yes: Log($"\"{_pressedName}\" added after {now - _pressed:0.0} s, {n} set"); _before = -1; break;
            case EditSearchRule.Came.No:
                _before = -1;
                Give($"\"{_pressedName}\" was pressed and nothing was added");
                _add.ShowDropdown();
                break;
        }
    }
}
