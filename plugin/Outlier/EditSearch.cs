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
//  * "Add Condition" opens FM's list sorted into FM's own groups. A press makes the choice in FM's drop-down, as a press in its own
//    list does. The groups are the ones of FM's console page. On a PC most conditions of FM's list stand under headings, in lists of
//    their own (his log of 0.15: 21 lines, 15 of them headings): those are read too, some 220 conditions in all.
//    Until they have come, and for the session if a press ever adds nothing, FM's own list opens as always;
//  * the pitch of positions: EditSearchPitch.cs.
// FM turns a switch named OlrAttributesSwitch when the page has its data (Fade's hook): nothing is searched for.
internal static class EditSearch
{
    private const string Switch = "OlrAttributesSwitch", Page = "OlrEditSearch";
    private const float Every = 0.1f, After = 0.3f, Patience = 4f, AskMs = 1.5f;
    private static readonly Color Clear = new(0, 0, 0, 0), Mark = Hex(0x8FB4DE), Name_ = Hex(0xC3CDD8), Quiet = Hex(0x93A1B2), Used_ = Hex(0x7E8DA0);

    private sealed class Field { public SIDropdown Of; public VisualElement Any; public int Was = -1; }
    private sealed class List_ { public StreamedListView Of; public VisualElement None; public int Was = -1; }
    private sealed class Row_ { public Label Text; public VisualElement El; public string Name; public bool Set; }
    private sealed class Heading { public string Name = ""; }
    private sealed class Choice { public TypedValue Of; public string Name = ""; public Heading Under; public int Top; }      // Top: its line in FM's list, -1 under a heading

    private static VisualElement _page, _cover, _menu, _catcher;
    private static readonly List<Field> Fields = new();
    private static List_ _conditions, _attributes;
    private static SIDropdown _add;
    private static float _at, _next, _asked;
    private static bool _off, _looked, _said;
    private static int _errors, _lines, _choices;
    private static readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> Handles = new(), NameHandles = new(), MenuHandles = new();
    private static readonly List<object> Keep = new(), MenuKeep = new();
    private static readonly List<Row_> Rows = new();

    // FM's groups and its list, as their names come in
    private static List<string>[] _groups;
    private static List<Choice> _list;
    private static readonly List<Heading> Heads = new();
    private static readonly List<Bindings.Key> Places = new();
    private static int _late, _unread, _more;                    // headings whose list is asked for, or can't be read; conditions only FM's own list has
    private static readonly Queue<(TypedValue Of, Action<string> To, bool Need)> Asks = new();
    private static int _open;                                   // names asked for and not here yet
    private static Label _ruler;
    private static List<EditSearchRule.Block> _blocks;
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
        Close();
        try { _cover?.RemoveFromHierarchy(); } catch { }
        try { _ruler?.RemoveFromHierarchy(); } catch { }
        Fm.Release(Handles); Forget();
        EditSearchPitch.Drop();
        Keep.Clear(); Fields.Clear();
        _cover = null; _ruler = null; _conditions = _attributes = null; _add = null; _groups = null;
        _looked = false; _before = -1; _asked = 0; _choices = 0;
    }

    // FM's list as it was read
    private static void Forget()
    {
        Fm.Release(NameHandles); Asks.Clear(); Heads.Clear();
        foreach (var p in Places) Fm.Leave(p);
        Places.Clear();
        _list = null; _blocks = null; _open = _late = _unread = _more = 0;
    }

    public static void Tick(float now)
    {
        if (_page == null || _errors > 5) return;
        try
        {
            if (Asks.Count > 0) Asking();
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
        if (_before >= 0) Pressed(now);
        if (_off || _add == null || !stood) return;
        if (_menu == null && _blocks != null && _add.ChoicesCount is > 0 and var c && c != _choices) { Forget(); _asked = now; }      // FM has another list: its names anew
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
            _groups = new List<string>[EditSearchRule.Groups.Length];
            var scope = Fm.Scope(_add, out string found, "personsearch");
            if (!scope.IsValid() || found == "none") { Give($"no search to ask from ({found})"); return; }
            for (int g = 0; g < _groups.Length; g++)
            {
                int at = g;
                Handles.Add(Fm.Within(scope, $"personsearch.Conditions{EditSearchRule.Groups[g]}FiltersAndCount.CategoryData", v => { if (_groups != null && _groups[at] == null && Fm.AsList(v) is { } l && Fm.N(l) > 0) Group(at, l); }));
            }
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
            for (int i = 0; i < _choices; i++) Collect(l[i], null, i, 0);
            _asked = now;                                        // the names have their own time to come
            return;
        }
        bool all = _list != null && _late == 0 && _groups.All(g => g != null) && Asks.Count == 0 && _open == 0;
        if (!all && !late) return;
        Asks.Clear(); _open = 0;
        Fm.Release(NameHandles);
        if (_list == null) { Give($"FM gave no list of conditions ({_add.ChoicesCount}{(_add.ChoicesPending ? ", pending" : "")})"); return; }
        _unread += _late; _late = 0;
        var names = _list.Select(c => c.Name).ToList();
        var blocks = EditSearchRule.Sort(names, _groups.Select(g => (IReadOnlyList<string>)g ?? Array.Empty<string>()).ToList(), _list.Select(c => c.Under?.Name ?? "").ToList());
        int nameless = names.Count(s => s == "");
        _more = nameless + _unread;
        string what = $"{_choices} lines, {Heads.Count} of them headings ({_unread} can't be read), {names.Count} conditions, {nameless} without a name; groups " + string.Join(", ", EditSearchRule.Groups.Select((g, i) => $"{g} {(_groups[i] == null ? "no answer" : _groups[i].Count.ToString())}"))
            + "; sorted " + string.Join(", ", blocks.Select(b => $"{b.Head} {b.Items.Count}"));
        if (Heads.Count > 0) Log("headings: " + string.Join(", ", Heads.Select(h => h.Name == "" ? "(no name)" : h.Name)));
        if (_list.FirstOrDefault(c => c.Name == "") is { } dumb) Log("without a name: " + Cut(Fm.Describe(dumb.Of)));
        if (!EditSearchRule.Good(names, blocks)) { Give(what); return; }
        Log(what);
        _blocks = blocks;
        if (_cover == null) Cover();
    }

    private static string Cut(string s) => s.Length > 300 ? s[..300] : s;

    // A line of FM's list: a condition, or a heading with a list of its own. That one is there already, or FM gets it as the mouse comes
    // to the heading (SIDropdown.GetInlineChildren, HasLazyChildren)
    private static void Collect(TypedValue of, Heading under, int top, int depth)
    {
        if (of == null) return;
        var row = depth < 4 ? of.Get()?.TryCast<DynamicReference>() : null;
        if (row == null || !SIDropdown.DoesChoiceHaveASublist(row))
        {
            if (row != null && !SIDropdown.IsLeafChoice(of)) return;       // a heading with nothing under it
            var c = new Choice { Of = of, Under = under, Top = top };
            _list.Add(c);
            Named(of, s => c.Name = s);
            return;
        }
        var head = new Heading();
        Heads.Add(head);
        Named(of, s => head.Name = s, false);
        var kids = SIDropdown.GetInlineChildren(row);
        if (kids is { Count: > 0 }) { for (int i = 0; i < kids.Count; i++) Collect(kids[i], head, -1, depth + 1); return; }
        Later(row, head, depth);
    }

    // Asked for as FM does it (SIDropdown.TryLoadLazyChildren): the row says of what, by which name, and what goes beside the ask
    private static void Later(DynamicReference row, Heading head, int depth)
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
            for (int i = 0; i < Fm.N(l); i++) Collect(Fm.AsTyped(l[i]), head, -1, depth + 1);
        }, scope, beside != null));
    }

    private static void Give(string why)
    {
        _off = true;
        Log("FM's own list for Add Condition: " + why);
        try { _cover?.RemoveFromHierarchy(); } catch { }
        _cover = null;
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

    // some names a frame
    private static void Asking()
    {
        long until = Idle.ForPage(AskMs);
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

    // ---- the panel ----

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
        _ruler = Lbl(_page, "", EditSearchRule.Size, Clear);
        _ruler.style.position = Position.Absolute; _ruler.style.visibility = Visibility.Hidden; _ruler.style.whiteSpace = WhiteSpace.NoWrap;
        Slots.Click(_cover, () => { if (_menu != null) Close(); else Open(); }, Keep);
        Tip.Hot(_cover, Clear, new Color(1, 1, 1, 0.10f), Clear, Mark);
    }

    private static void Close()
    {
        foreach (var e in new[] { _menu, _catcher }) try { e?.RemoveFromHierarchy(); } catch { }
        _menu = _catcher = null; Rows.Clear();
        Fm.Release(MenuHandles); MenuKeep.Clear();
    }

    private static void Open()
    {
        if (_blocks == null || _page?.panel == null) return;
        Close();
        if (Another()) { _add.ShowDropdown(); return; }          // its own, this once
        BlackBox.Made("editsearch");
        long began = Stopwatch.GetTimestamp();
        float pageW = _page.layout.width, pageH = _page.layout.height;
        var at = _page.WorldToLocal(_cover.worldBound);
        var fit = EditSearchRule.Fit(_blocks.Select(b => (IReadOnlyList<float>)b.Items.Select(i => Wide(i.Name)).ToList()).ToList(), pageW, pageH);
        float width = fit.Wide, high = fit.Scrolls ? Mathf.Min(fit.High, pageH - 8f) : fit.High;
        float top = Mathf.Clamp(at.yMax + 6f, 4f, Mathf.Max(4f, pageH - high - 4f));

        _catcher = new VisualElement { name = "olr-es-away" };
        var cs = _catcher.style;
        cs.position = Position.Absolute; cs.left = -400; cs.right = -400; cs.top = -400; cs.bottom = -400;
        _page.hierarchy.Add(_catcher);
        Slots.Click(_catcher, Close, MenuKeep);
        _catcher.RemoveFromClassList("HasSIClickable");         // it only puts the panel away: no hand over the whole page

        _menu = new VisualElement { name = "olr-es-conditions" };
        var s = _menu.style;
        s.position = Position.Absolute; s.width = width; s.height = high; s.top = top; s.left = Mathf.Max(0, Mathf.Min(at.x, pageW - width - 4f));
        s.backgroundColor = Hex(0x212B38);
        Border(_menu, 1, Hex(0x56687E)); Radius(_menu, 6);
        _page.hierarchy.Add(_menu);
        var head = Row(_menu);
        head.style.height = EditSearchRule.Head - 1f; head.style.alignItems = Align.Center; head.style.justifyContent = Justify.SpaceBetween; head.style.paddingLeft = 18; head.style.paddingRight = 18; head.style.flexShrink = 0;
        head.style.borderBottomWidth = 1; head.style.borderBottomColor = Hex(0x35424F);
        Lbl(head, "ADD A CONDITION", 13.5f, Mark, true).style.whiteSpace = WhiteSpace.NoWrap;
        var note = Lbl(head, _more == 0 ? "One press adds it to the list" : $"{_more} more in FM's own list", 14f, _more == 0 ? Quiet : Mark);
        note.style.whiteSpace = WhiteSpace.NoWrap;
        if (_more > 0) Slots.Click(note, () => { Close(); _add?.ShowDropdown(); }, MenuKeep);

        VisualElement into = _menu;
        if (fit.Scrolls)
        {
            var sv = new ScrollView(ScrollViewMode.Vertical);
            sv.style.flexGrow = 1; sv.style.flexShrink = 1; sv.style.minHeight = 0;
            SlimScroll(sv);
            _menu.Add(sv);
            into = sv.contentContainer;
        }
        var line = Row(into);
        line.style.paddingLeft = 8; line.style.paddingRight = 8; line.style.paddingTop = 6; line.style.paddingBottom = 6; line.style.flexShrink = 0; line.style.alignItems = Align.Stretch;
        for (int i = 0; i < fit.Cols.Count; i++) Column(line, fit.Cols[i], fit, fit.Widths[i], i > 0 && (fit.Flows || fit.Cols[i][0].From == 0));
        UsedNow();
        Log($"Add Condition opened: {Rows.Count} conditions in {fit.Cols.Count} columns, {width:0} x {high:0} of {pageW:0} x {pageH:0}{(fit.Scrolls ? ", with a scroll bar" : "")}, in {(Stopwatch.GetTimestamp() - began) * 1000.0 / Stopwatch.Frequency:0.0} ms");
    }

    // FM's own letters measured; the guess is for a page without them yet
    private static float Wide(string name)
    {
        float guess = PizzaLabels.TextW(name, EditSearchRule.Size), w = float.NaN;
        try { w = _ruler.MeasureTextSize(name, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x; } catch { }
        return w > guess * 0.4f && w < guess * 2f ? w + 2f : guess;
    }

    private static void Column(VisualElement into, List<EditSearchRule.Part> parts, EditSearchRule.Shape fit, float wide, bool begins)
    {
        var c = new VisualElement();
        c.style.width = wide; c.style.flexShrink = 0; c.style.paddingLeft = 5; c.style.paddingRight = 5;
        c.style.borderLeftWidth = 1; c.style.borderLeftColor = begins ? Hex(0x2C3846) : Clear;
        into.Add(c);
        foreach (var p in parts)
        {
            if (p.From == 0 || !fit.Flows)                       // a group's second column begins as low as its first
            {
                var h = Lbl(c, p.From == 0 ? _blocks[p.Block].Head : "", 14f, Color.white, true);
                h.style.height = fit.Flows ? fit.RowH : EditSearchRule.BlockHead; h.style.marginTop = p == parts[0] ? 0 : fit.RowH;
                h.style.paddingLeft = 9; h.style.unityTextAlign = TextAnchor.MiddleLeft; h.style.flexShrink = 0; h.style.whiteSpace = WhiteSpace.NoWrap;
            }
            foreach (var item in _blocks[p.Block].Items.GetRange(p.From, p.Count)) Line(c, item, fit);
        }
    }

    private static void Line(VisualElement into, EditSearchRule.Item item, EditSearchRule.Shape fit)
    {
        var r = Row(into);
        r.style.height = fit.RowH; r.style.alignItems = Align.Center; r.style.flexShrink = 0; r.style.paddingLeft = 6; r.style.paddingRight = 6;
        r.style.borderLeftWidth = 3; r.style.borderLeftColor = Clear;
        var t = Lbl(r, item.Name, fit.Text, Name_);
        t.style.whiteSpace = WhiteSpace.NoWrap; t.style.flexShrink = 1; t.style.overflow = Overflow.Hidden; t.style.textOverflow = TextOverflow.Ellipsis; t.style.height = fit.RowH; t.style.unityTextAlign = TextAnchor.MiddleLeft;
        Tip.Hot(r, Clear, Hex(0x30415A), Clear, Mark);
        Slots.Click(r, () => Pick(item), MenuKeep);
        Rows.Add(new Row_ { Text = t, Name = item.Of, El = r });
    }

    // What is in the list below already: quieter, with a tick. It can be added again: "Nationality is ... or Nationality is ..."
    private static void UsedNow()
    {
        if (_conditions == null) return;
        try
        {
            var l = _conditions.Of.SourceData;
            for (int i = 0; l != null && i < Fm.N(l) && i < 40; i++)
                if (Fm.AsTyped(l[i]) is { } rule)
                    MenuHandles.Add(Fm.Request(rule, "Name", v =>
                    {
                        string s = Fm.Text(v?.AsString() ?? "");
                        foreach (var r in Rows) if (r.Name == s && !r.Set) { r.Set = true; r.Text.style.color = Used_; TickOn(r.El); }
                    }));
        }
        catch (Exception e) { Log("what is set can't be read: " + Settings.FirstLine(e.Message)); }
    }

    // the right and bottom edges of a narrow box, turned 45 degrees
    private static void TickOn(VisualElement row)
    {
        var t = new VisualElement { pickingMode = PickingMode.Ignore };
        var s = t.style;
        s.width = 5; s.height = 9; s.marginLeft = 10; s.marginBottom = 7; s.flexShrink = 0;
        s.borderRightWidth = 2; s.borderBottomWidth = 2; s.borderRightColor = Mark; s.borderBottomColor = Mark;
        s.rotate = new Rotate(new Angle(45f, AngleUnit.Degree));
        row.Add(t);
    }

    // FM's list is not the one that was read. None at all is no other list: FM lets it go when its own closes
    private static bool Another() => _add.ChoicesCount > 0 && _add.ChoicesCount != _choices;

    private static void Pick(EditSearchRule.Item item)
    {
        Close();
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
