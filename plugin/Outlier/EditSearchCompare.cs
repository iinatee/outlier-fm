using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppInterop.Runtime;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// How a condition or an attribute is compared on Edit Search stays as it was chosen (the run of 0.58.3: Pace set to "Is Between" had its two values, and
// its box went back to "Is At Least", the line under the attributes to "Pace 17+", until the page was opened again; the search itself was right).
//  * FM brings its lists anew with every change and fills the rows again. Alone it leaves the row that was chosen in as it is; here the conditions come
//    without the attributes and the attributes under the headings of their groups, so that row goes to another rule and comes back, and is told FM's
//    word from before the choice (why: ComparePicks.cs). What was chosen is taken from FM's own list as it is pressed, or from its box as it changes.
//  * Where a box says another than that, its words are put right in the same frame: the rows are still covered then (EditSearchStill). What FM's box has
//    chosen is left as it is, as FM writes down what a box is set to, and a second change in the same moment could be lost over it.
//    A line that its box has chosen already is taken by FM too (the run of 0.58.4): that it was chosen is then told by the line pressed and FM's lists.
//  * FM's box falls back to the first line of its list when that is filled, and FM then says that word to whoever asks: a new "Wage", which is "Is At
//    Most", said "Is At Least" with its list open, after another condition was changed, and with the page opened again (the runs of 0.58.3 to 0.59.0).
//    So FM's first word for a rule counts, its box keeps that while its list is open, and it is kept for when the page is opened again after "Apply".
//  * FM has a number for it beside that ("Operator"), which no box writes. Once it is proven to be the one of the comparison, it is asked before all else.
// Nothing is written to the search from here. Off: [Views] SteadyComparisons. Log: "editsearch: compare:"
internal static class EditSearchCompare
{
    private const string Row = "olr-es-row";
    private const float Busy = 1.5f, Settled = 0.5f;             // after a list of FM's: looked at in each frame; its values are there

    private sealed class Box { public VisualElement Of; public SIDropdown Drop; public SIVisible Two; public TextElement Name, Words; public string Ours, Fms; public List<string> All; public int AllOf; public int Rule, Seen = -1, SeenIn, SeenOf; }
    private sealed class Side { public StreamedListView List; public IntPtr Ptr; public int Many = -1; public readonly List<Box> Boxes = new(); }

    private static readonly Side[] Sides = { new(), new() };
    private static readonly Dictionary<IntPtr, Box> Known = new();
    private static readonly ComparePicks Picks = new();
    private static readonly HashSet<string> Words = new(StringComparer.OrdinalIgnoreCase);      // every comparison FM has named so far
    private static readonly HashSet<(int, string)> Noted = new();        // for the log
    private static readonly Dictionary<int, string> Shown = new();       // what stands in the box of each rule, for the line under the attributes
    private static readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> Asks = new();
    private static VisualElement _page, _root;
    private static bool _on, _again, _gone; private static int _frame, _cameIn;
    private static float _came = -9f, _chose = -9f, _next, _askedAt; private static int _lines;
    private static Box _open; private static int _rule, _from; private static string _name, _was, _has, _pressed; private static float _openedAt, _pressedAt, _closed; private static bool _moved, _away;
    private static readonly List<IntPtr> Heard = new();
    private static readonly List<object> Kept = new();
    private static EventCallback<PointerDownEvent> _press;
    private static bool _loads;                                  // "Save or load" or "Clear all" was the last thing pressed on the page
    private static string _last, _rules, _left; private static bool _first;      // the button under the page that was pressed last; the rules the search has, by their numbers, and had as it was applied
    private static readonly Dictionary<int, string> Left = new();
    private static readonly Dictionary<int, string> Names = new();
    private static readonly Dictionary<int, string[]> Facts = new(); private static int _facts;
    private static readonly string[] Asked = { "Name", "Operator", "FilterValue", "MinValue", "MaxValue", "CashMinValue", "CashMaxValue" };

    internal static int Version { get; private set; }            // up with every change of what Says gives
    private static void Log(string s, bool always = false) { if (_lines++ < 30 || always) EditSearch.Tell("compare: " + s); }

    // How FM's rule with this number is compared, where more is known than FM says
    internal static string Says(int rule) => _on && Shown.TryGetValue(rule, out string s) ? s : null;

    internal static void Begin(VisualElement page, StreamedListView conditions, StreamedListView attributes)
    {
        Drop();
        if (!Settings.On("SteadyComparisons")) return;
        _page = page; _root = page.panel?.visualTree; Sides[0].List = conditions; Sides[1].List = attributes;
        foreach (var s in Sides) { s.Ptr = IntPtr.Zero; s.Many = -1; }
        _on = _first = true; _lines = _facts = 0; _came = Time.realtimeSinceStartup; _next = 0f;
        Listen();
    }

    internal static void Drop()
    {
        // shut another way than with its buttons: FM gives the search back as it was, as far as is known. What was chosen in the meantime isn't counted on
        if (_on && _last is not ("apply" or "cancel")) foreach (int rule in Left.Keys.Where(k => Picks.Chosen(k) is { } s && !ComparePicks.Same(s, Left[k])).ToList()) Left.Remove(rule);
        Picks.Loaded = false;
        _on = false; Fm.Release(Asks); Facts.Clear(); _last = _rules = null;
        foreach (var b in Known.Values) try { Back(b); } catch { }
        foreach (var s in Sides) { s.List = null; s.Boxes.Clear(); }
        Known.Clear(); Picks.Clear(); Shown.Clear(); _open = null; Noted.Clear(); _page = _root = null; _loads = _again = false; Version++;
    }

    private static void Off(Exception e) { string why = Settings.FirstLine(e.Message); Drop(); Log("FM's own words stay: " + why, true); }

    // ---- what is pressed ----

    private static void Listen()
    {
        if (_press == null)
        {
            Action<PointerDownEvent> press = e => { if (_on) try { Pressed(e.target?.TryCast<VisualElement>()); } catch (Exception x) { Off(x); } };
            _press = DelegateSupport.ConvertDelegate<EventCallback<PointerDownEvent>>(press);
            Kept.Add(press); Kept.Add(_press);
        }
        if (_root == null || Heard.Contains(_root.Pointer)) return;
        Heard.Add(_root.Pointer); _root.RegisterCallback(_press, TrickleDown.TrickleDown);      // before FM's list hears of it
    }

    private static void Pressed(VisualElement at)
    {
        if (_page?.panel == null) return;
        bool own = false; if (_open != null) for (var e = at; e != null && !own; e = e.hierarchy.parent) own = e.Pointer == _open.Drop.Pointer;      // the box itself, to shut its list: its words are no line
        if (_open != null && !own && _open.Drop.IsOpen && _open.Drop.ChoicesCount > 0)
        {
            // a line of FM's list, by its words: the first of what was pressed and what that lies in that says what a choice says
            var all = Choices(_open.Drop); var e = at;
            for (int i = 0; e != null && i < 7 && EditSearchMatch.Words(e) is { Length: < 80 } s; i++, e = e.hierarchy.parent)
                if (all.Find(c => ComparePicks.Same(c, s)) is { } hit) { _pressed = hit; _pressedAt = Time.realtimeSinceStartup; return; }
        }
        string what = null;
        for (var e = at; e != null; e = e.hierarchy.parent)
        {
            if (e.name is "options-dropdown" or "clear-button" or "clear-all" or "apply" or "cancel") what = e.name;
            if (e.Pointer == _page.Pointer) { _last = null; _loads = what != null; _away = true; return; }
        }
        if (what == null) return;
        _last = what; _loads = what == "clear-all"; _away = true;      // the buttons under the page
        if (what == "apply") { Left.Clear(); _left = _rules; foreach (var (rule, words) in Shown) Left[rule] = words; }
    }

    internal static void Away() => _away = true;                 // its list was put away by Escape (EditSearchKeys)
    internal static void NewSave() { Left.Clear(); _left = null; }

    private static List<string> Choices(SIDropdown d)
    {
        var all = new List<string>(); var l = d.ChoicesCount > 0 ? d.m_choices : null;
        for (int i = 0; l != null && i < l.Count; i++) { string s = SearchRules.Words(l[i]); all.Add(s); if (!string.IsNullOrEmpty(s) && Words.Add(s) && SearchRules.Id(l[i]) is { } id) Picks.Id(s, id); }
        Picks.Lines(all);
        return all;
    }

    private static string Choice(SIDropdown d, int at) => at >= 0 && at < d.ChoicesCount ? SearchRules.Words(d.m_choices[at]) : null;

    // ---- FM's lists ----

    // At the end of each round of FM's bindings, when ours have been given (Flow)
    internal static void Round()
    {
        if (!_on) return;
        try
        {
            if (_page.panel == null) return;
            float now = Time.realtimeSinceStartup; bool came = false;
            foreach (var s in Sides)
            {
                var l = s.List.SourceData; var ptr = l?.Pointer ?? IntPtr.Zero; int n = l == null ? 0 : Fm.N(l);
                if (ptr == s.Ptr && n == s.Many) continue;
                s.Ptr = ptr; s.Many = n; came = true;
            }
            if (came)
            {
                _came = now; _cameIn = _frame; _again = _gone = true;
                if (_loads) { _loads = false; if (Picks.Count > 0) Log("another search: FM's words count"); Picks.Clear(); Shown.Clear(); Picks.Loaded = true; Version++; }
                if (_open != null) { _moved = true; Chosen(now); }
                Again(); Ask(false);
            }
            Watch(now);
            if (now - _came < Busy || _open != null) Right(now);
        }
        catch (Exception e) { Off(e); }
    }

    internal static void Tick(float now)
    {
        if (!_on) return;
        try
        {
            if (_page.panel == null) return;
            _frame++; Round();
            if (!_on) return;
            if (now - _came < Busy || _open != null || now >= _next) { _next = now + 0.25f; Right(now); }
            if (_gone && now - _came > 0.15f) { _gone = false; Gone(); }
            if (_again && now - _came > Settled) { _again = false; _askedAt = now; Ask(true); }      // once more when it has settled: the game has done it all by now
            else if (!_again && Asks.Count > 0 && now - _askedAt > Settled) { Fm.Release(Asks); Picks.Loaded = false; Said(); }    // and let go: FM works a word out anew only once nobody has it
        }
        catch (Exception e) { Off(e); }
    }

    private static int Key(Il2CppSystem.Object rule) => Fm.AsTyped(rule)?.Get()?.GetHashCode() ?? 0;      // FM's rule by its number: InteropReference

    // FM's whole lists, ours or not
    private static IEnumerable<Il2CppSystem.Collections.IList> Lists() { yield return EditSearchOwn.On ? EditSearchOwn.Fms : Sides[0].List.SourceData; yield return EditSearchGroups.Fms(Sides[1].List); }

    // The page is opened again on the search that was applied: how its rules were compared then is known, and FM's boxes may have said otherwise by now
    private static void Again()
    {
        string all = null;
        foreach (var l in Lists()) { if (l == null || Fm.N(l) == 0) return; var of = new List<int>(); for (int i = 0; i < Fm.N(l); i++) of.Add(Key(l[i])); all = string.Join(",", of); break; }
        if (all == null) return;
        _rules = all;
        if (!_first) return;
        _first = false;
        if (all == _left) foreach (var (rule, words) in Left) Picks.Was(rule, words);
    }

    private static void Ask(bool settled)
    {
        Fm.Release(Asks); var had = new HashSet<int>(); settled &= Time.realtimeSinceStartup - _chose > Settled && _open == null;
        foreach (var l in Lists())
            for (int i = 0; l != null && i < Fm.N(l); i++)
            {
                int key = Key(l[i]);
                if (key == 0 || !had.Add(key) || Fm.AsTyped(l[i]) is not { } rule) continue;
                Asks.Add(Fm.Request(rule, "SelectedCompareFlag", v =>
                {
                    if (!_on || SearchRules.Words(v) is not { Length: > 0 } s) return;
                    Words.Add(s); if (SearchRules.Id(v) is { } id) Picks.Id(s, id);
                    if (Picks.Said(key, s)) Log($"FM says \"{s}\" of one that was chosen otherwise: it counts");
                    if (Picks.Kept(key) is { } kept && !ComparePicks.Same(kept, s) && Noted.Add((key, "!" + kept + s))) Log($"{Name(key)}: FM says \"{s}\" now, and nobody has chosen that: \"{kept}\" stays");
                }));
                if (settled || Picks.Proven) Asks.Add(Fm.Request(rule, "Operator", v => { if (_on) Picks.Op(key, Number(v), settled); }));
                if (!settled || _facts >= 8 || !Noted.Add((key, "#" + Picks.Chosen(key)))) continue;
                _facts++; var facts = Facts[key] = new string[Asked.Length];
                for (int f = 0; f < Asked.Length; f++) { int at = f; Asks.Add(Fm.Request(rule, Asked[f], v => facts[at] = Cut(at == 0 ? v.AsString() : Fm.Describe(v)))); }
            }
    }

    private static int? Number(TypedValue v)
    {
        string words = SearchRules.Words(v);
        return words.Length > 0 && Words.Contains(words) && Picks.IdOf(words) is { } n ? n : SearchRules.Id(v) ?? (Fm.Num(v) is { } d ? (int)d : null);
    }

    private static string Cut(string s) { s = Fm.Text(s ?? ""); return s.Length > 90 ? s[..90] : s; }
    private static string Name(int rule) { if (Names.TryGetValue(rule, out string n)) return $"\"{n}\""; foreach (var s in Sides) foreach (var b in s.Boxes) if (b.Rule == rule) return $"\"{b.Name?.text}\""; return "one"; }

    // For the log, once for each rule and after each choice: what FM has of it beside the words
    private static void Said()
    {
        foreach (var (rule, f) in Facts) if (!string.IsNullOrEmpty(f[0])) Names[rule] = f[0];
        foreach (var (rule, f) in Facts) Log($"\"{f[0]}\" is \"{Picks.Chosen(rule) ?? Picks.Kept(rule)}\", and FM has of it: {string.Join("; ", Asked.Skip(1).Select((n, i) => $"{n} {f[i + 1] ?? "-"}"))}{(Picks.Proven ? $". By its number it is \"{Picks.Numbered(rule)}\"" : "")}", true);
        Facts.Clear();
    }

    private static void Gone()
    {
        var there = new HashSet<int>(); bool any = false;
        foreach (var l in Lists()) { if (l == null) continue; any = true; for (int i = 0; i < Fm.N(l); i++) there.Add(Key(l[i])); }
        if (!any) return;
        Picks.Keep(there); foreach (int k in Shown.Keys.Where(k => !there.Contains(k)).ToList()) Shown.Remove(k);
    }

    // ---- what is chosen ----

    private static void Watch(float now)
    {
        if (_open == null)
        {
            foreach (var s in Sides) foreach (var b in s.Boxes)
                if (b.Rule != 0 && b.Drop.IsOpen)
                {
                    _open = b; _rule = b.Rule; _name = b.Name?.text; _from = b.Drop.SelectedIndex; _has = Choice(b.Drop, _from); _was = Picks.Want(b.Rule, null, null, true) ?? EditSearchMatch.Words(b.Drop); _pressed = null; _openedAt = now; _closed = 0f; _moved = _away = false;
                    Picks.Opens(_rule, _was); return;
                }
                else ByItself(b, now);
            return;
        }
        Chosen(now);
    }

    // Changed without its list: by a key or a gamepad. Not in the first moment after FM's lists, when its box is only told what it has
    private static void ByItself(Box b, float now)
    {
        int at = b.Drop.SelectedIndex, had = b.Seen; bool same = b.SeenIn == _cameIn && b.SeenOf == b.Rule; b.Seen = at; b.SeenIn = _cameIn; b.SeenOf = b.Rule;
        if (!same || at == had || at < 0 || had < 0 || b.Rule == 0 || now - _came < 0.6f || Choice(b.Drop, at) is not { Length: > 0 } to) return;
        Picks.Chose(b.Rule, to); _chose = now; Log($"\"{b.Name?.text}\": \"{to}\", its list wasn't open");
    }

    // While its list is open and for a moment after. From its box for as long as FM has brought no lists: with those the row goes to other rules. They
    // also say that FM has taken what was pressed
    private static void Chosen(float now)
    {
        var d = _open.Drop; string to = null, how = "its box"; bool up = d.panel != null && d.IsOpen;
        if (!_moved)
        {
            int at = d.panel != null ? d.SelectedIndex : _from;
            // FM fills its list as it opens, and its box is told then what it has: nobody has chosen that
            if (at != _from && _pressed == null && (_from < 0 || now - _openedAt < 0.2f)) { _from = at; _has = Choice(d, at); }
            else if (at != _from) to = Choice(d, at);
        }
        else if (_pressed != null) { if (now - _pressedAt < 1.5f) { to = _pressed; how = "the line pressed"; } }
        // closed by a press that wasn't beside it, and FM brings its lists: the line its box had already
        else if (!up && !_away && _closed > 0f && now - _closed < 0.3f) { to = _has; how = "the line it had"; }
        if (!string.IsNullOrEmpty(to))
        {
            Picks.Chose(_rule, to);
            if (!ComparePicks.Same(to, _was)) { _chose = now; Log($"\"{_name}\": \"{to}\", was \"{_was}\" (by {how})"); }
            if (!_moved) { _open.Seen = d.SelectedIndex; _open.SeenIn = _cameIn; _open.SeenOf = _rule; }
            _open = null; return;
        }
        if (up) { _closed = 0f; return; }
        if (_closed == 0f) _closed = now;
        bool comes = _pressed != null && now - _pressedAt < 1.5f;      // FM's lists for it are on their way
        if (comes || !_moved && now - _closed <= 1.5f) return;
        if (!_moved) Picks.Shut(_rule);                                // nothing of it was taken, or FM had brought its lists
        _open = null;
    }

    // ---- the boxes ----

    private static int At(Side s, VisualElement row)
    {
        var of = s.List.m_boundElements;
        for (var e = row; of != null && e != null && e.Pointer != s.List.Pointer; e = e.hierarchy.parent) if (of.TryGetValue(e, out int at)) return at;
        return -1;
    }

    private static void Find(Side s)
    {
        s.Boxes.Clear();
        var rows = s.List.Query<VisualElement>((string)null, Row).ToList(); var l = s.List.SourceData; int n = l == null ? 0 : Fm.N(l);
        for (int i = 0; i < rows.Count; i++)
        {
            if (!rows[i].areAncestorsAndSelfDisplayed) continue;  // a heading stands in its place (EditSearchGroups)
            if (!Known.TryGetValue(rows[i].Pointer, out var b))
            {
                if (rows[i].Q("compare-flag-visible", (string)null) is not { } place || EditSearch.First(place, 0) is not { } drop) continue;      // not made yet
                if (Known.Count > 80) foreach (var gone in Known.Where(x => x.Value.Of.panel == null).Select(x => x.Key).ToList()) Known.Remove(gone);
                b = Known[rows[i].Pointer] = new Box { Of = rows[i], Drop = drop, Two = rows[i].Q("and-text-visible", (string)null)?.TryCast<SIVisible>(), Name = rows[i].Q("condition-name-text", (string)null)?.TryCast<TextElement>() };
            }
            int at = At(s, rows[i]), rule = at >= 0 && at < n ? Key(l[at]) : 0;
            if (rule != b.Rule) { Back(b); b.Rule = rule; }
            s.Boxes.Add(b);
        }
    }

    // FM's own words again where ours stand: the row is another rule's now, and FM only draws a word that is another than its last
    private static void Back(Box b)
    {
        if (b.Ours == null) return;
        if (b.Words != null && b.Words.text == b.Ours) b.Words.text = b.Fms;
        b.Ours = null;
    }

    private static void Right(float now)
    {
        float still = now - Math.Max(_came, _chose);      // what was chosen comes before the game has done it
        foreach (var s in Sides)
        {
            Find(s);
            foreach (var b in s.Boxes)
            {
                bool open = _open != null && b.Rule == _rule;
                if (b.Rule == 0 || (open ? _pressed != null : b.Drop.IsOpen)) continue;      // a line of its list has been pressed
                if (b.All == null || b.AllOf != b.Rule || b.All.Count != b.Drop.ChoicesCount || _frame - _cameIn < 12) { b.All = Choices(b.Drop); b.AllOf = b.Rule; }
                var all = b.All; bool none = all.Count == 0;      // never opened: FM hasn't filled its list yet
                string between = none ? Words.FirstOrDefault(c => AttributeGroups.HowOf(c) == AttributeGroups.Way.Between) : all.Find(c => AttributeGroups.HowOf(c) == AttributeGroups.Way.Between);
                bool? two = !open && still > Settled && b.Two != null ? b.Two.Value : null;
                if (still > 2f * Settled && two != null && Picks.Chosen(b.Rule) is { } had && !ComparePicks.Fits(had, two, between)) { Picks.Undo(b.Rule); Log($"\"{b.Name?.text}\" has {(two == true ? "two values" : "one value")}, \"{had}\" doesn't count any more"); }
                // two values, and no word known for that: FM's own word is as good as any
                if (Picks.Want(b.Rule, two, between, open && !_moved) is not { } want || two == true && between == null && AttributeGroups.HowOf(want) is AttributeGroups.Way.AtLeast or AttributeGroups.Way.AtMost) { Back(b); Told(b.Rule, null); continue; }
                Told(b.Rule, want);
                if (b.Words?.panel == null) b.Words = Text(b.Drop, 0);
                if (b.Words == null) { if (still > 1f && Noted.Add((b.Rule, want))) Log($"\"{b.Name?.text}\" is \"{want}\", its box says \"{EditSearchMatch.Words(b.Drop)}\": no comparison, left"); continue; }
                bool right = ComparePicks.Same(Fm.Text(b.Words.text), want);
                if (open) { if (!right && Noted.Add((b.Rule, "open"))) Log($"\"{b.Name?.text}\": its box says \"{Fm.Text(b.Words.text)}\" with its list open: \"{want}\" stays"); }
                else if (Picks.Chosen(b.Rule) == null && b.Name?.text is { Length: > 0 } && Noted.Add((b.Rule, want))) Log($"\"{b.Name.text}\": FM says \"{want}\", its box \"{Fm.Text(b.Words.text)}\"{(none ? ", its list isn't filled yet" : "")}{(right ? "" : ": put right")}");
                if (right) continue;
                b.Fms = b.Words.text; b.Words.text = b.Ours = want;
            }
        }
    }

    private static void Told(int rule, string words)
    {
        if (Shown.TryGetValue(rule, out string had) ? had == words : words == null) return;
        if (words == null) Shown.Remove(rule); else Shown[rule] = words;
        Version++;
    }

    // where a box says what is chosen in it
    private static TextElement Text(VisualElement e, int depth)
    {
        if (e.TryCast<TextElement>() is { } t && Fm.Text(t.text) is { Length: > 0 } s && Words.Contains(s.Trim())) return t;
        for (int i = 0; depth < 14 && i < e.hierarchy.childCount; i++) if (Text(e.hierarchy[i], depth + 1) is { } hit) return hit;
        return null;
    }
}
