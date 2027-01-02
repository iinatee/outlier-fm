using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppInterop.Runtime;
using SI.Bindable;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// An attribute stands once on Edit Search, under Attributes (owner 28 Dec 2026, on 0.48.2: "Attributes shouldn't duplicate under
// conditions when filtering").
//  * FM's list of conditions (Filter.CompareRules) is its combined one: every rule of the search in one order, an attribute too. Its list
//    of attributes (Filter.AttributeRules) is a second view of the same rules. FM showed them on two tabs, here they stand side by side.
//  * Here the first list is given FM's rules without those the second one has. Nothing of the search changes with it: what is shown is
//    no part of it, and a rule is changed or taken away where it stands. FM's list is taken as it comes, at the end of the round of
//    FM's bindings that brought it (Flow), so the row isn't seen for a moment first.
//  * An attribute with "Or" before it stays where that word is seen and can be changed: a search that was saved so would find more
//    than the page says. Its first word, "Where", goes to the first row that shows.
//  * The arrows move a rule by one in FM's whole order. Where that only passed an attribute that isn't shown, the same arrow is
//    pressed once more, or the press would seem to do nothing.
//  * A name too long for its two lines is said shorter, or in smaller letters, and whole in a tooltip (after 0.57.0: "Assistant manager's
//    opinion of this player's best tactical role (In possession)" took three lines, cut at the top and the foot of its row).
// What FM's list has in all (All, Fms) is what "added" and the ticks in Add Condition go by.
internal static class EditSearchOwn
{
    private const string Row = "olr-es-row", Slim = "olr-es-slim";
    private const string UpArrow = "change-order-up-button", DownArrow = "change-order-down-button";
    private const int Most = 40;                                 // times a list is given in five seconds, with nothing pressed, before it is left to FM (GiveAgain)

    private sealed class Dressed { public VisualElement Of, Either, Where, Up, Down; public TextElement Name; public string Fms, Ours; public bool First, NoUp, NoDown, Tipped; }

    private static StreamedListView _conditions, _attributes;
    private static TextElement _title;                           // "Conditions (3)"
    private static Il2CppSystem.Collections.IList _fms, _theirs, _ours;      // FM's whole list, its attributes, what was given in place of the first
    private static int _many, _manyTheirs;                       // how long FM's two lists were when they were read
    private static int[] _shown;                                 // the places in FM's list of the rows that show; null: all of them, FM's own list
    private static readonly HashSet<int> Or = new();             // places in FM's list of attributes with "Or" before them
    private static readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> OrAsks = new(), NameAsks = new(), FirstAsk = new();
    private static (IntPtr, int, int, int Key) _firstRule; private static bool? _firstAnd; private static float _firstAsked;      // the first rule that shows, and whether FM has "And" before it; null: not said yet
    // By FM's number of a rule: "And" before it (true) or "Or", as FM last said. Its lists come anew with every change and all is asked again: until it is answered this stands
    private static readonly Dictionary<int, bool> Before = new();
    private static int _toldFirst;
    private static readonly Dictionary<IntPtr, Dressed> Rows = new();
    private static string[] _names, _their;                      // of the rules in both lists
    private static string _words, _said;                         // FM's title, and ours
    private static int _ors; private static bool _toldNames;
    private static bool _on, _again, _told, _ask, _stale;         // _stale: the same lists of FM's with other rules in them
    private static bool _byName;                                 // FM has other numbers for a rule in the second list: a rule is told by its name
    private static bool[] _them;                                 // which of FM's rules are attributes, told by their numbers
    private static GiveAgain _given = new(Most); private static bool _rests;
    private static float _soon, _doubt;
    private static string _asked = "";                          // for which rules the words before them were asked
    private static EventCallback<PointerDownEvent> _press;       // an arrow of a row pressed by the user
    private static readonly List<object> Kept = new();
    private static bool[] _left;                                 // which of FM's rows are left out
    private static bool _up;
    private static float _pressed = -9f, _pressAt;
    private static int _pressRow = -1, _times;                   // the row whose arrow is to be pressed once more

    internal static bool On => _on;
    internal static string Moved => _pressed.ToString("0.00", Sheet.Inv);      // another with every press on an arrow (EditSearchStill)
    // while it is on: what the search has in all, attributes too. -1: FM hasn't given its list
    internal static int All => _fms == null ? -1 : Fm.N(_fms);
    internal static Il2CppSystem.Collections.IList Fms => _fms;

    private static void Log(string s) => EditSearch.Tell("conditions: " + s);

    internal static void Begin(StreamedListView conditions, StreamedListView attributes, TextElement title)
    {
        bool same = _conditions != null && _conditions.Pointer == conditions.Pointer;      // FM brought the same page back: our list may still be in it
        if (!same) { _fms = _ours = null; _shown = null; }
        _conditions = conditions; _attributes = attributes; _title = title;
        _theirs = null; _words = _said = null; _on = _again = true; _told = _stale = false; _them = null; _given = new(Most); _rests = false; _doubt = 0; _asked = ""; _soon = Time.realtimeSinceStartup;
        _left = null; _pressed = -9f; _pressRow = -1; _toldFirst = 0;
        if (!same) Listen();
    }

    private static void Listen()
    {
        if (_press == null)
        {
            Action<PointerDownEvent> press = e =>
            {
                try
                {
                    if (!_on) return;
                    var at = e.target?.TryCast<VisualElement>();
                    for (int i = 0; at != null && i < 5; i++, at = at.hierarchy.parent)
                        if (at.name is UpArrow or DownArrow) { _up = at.name == UpArrow; _pressed = Time.realtimeSinceStartup; _times = 0; _pressRow = -1; return; }
                }
                catch { }
            };
            _press = DelegateSupport.ConvertDelegate<EventCallback<PointerDownEvent>>(press);
            Kept.Add(press); Kept.Add(_press);
        }
        _conditions.RegisterCallback(_press, TrickleDown.TrickleDown);
    }

    internal static void Drop()
    {
        _on = false;
        Fm.Release(OrAsks); Fm.Release(NameAsks); ForgetFirst(); Or.Clear(); Before.Clear(); _names = _their = null;
        try { foreach (var r in Rows.Values) Undress(r); if (_title != null && _said != null && _title.text == _said) _title.text = _words; } catch { }
        Rows.Clear(); _title = null;
    }

    internal static void NewSave() { Drop(); _conditions = _attributes = null; _fms = _theirs = _ours = null; _shown = null; }

    // At the end of each round of FM's bindings, and from the page's own look ten times a second
    internal static void Round()
    {
        if (!_on) return;
        try
        {
            if (_conditions.panel == null) return;
            var list = _conditions.SourceData; var theirs = EditSearchGroups.Fms(_attributes);
            if (list == null) { _fms = null; _shown = null; return; }
            if (_ours == null || list.Pointer != _ours.Pointer)
            {
                if (_shown != null || _fms == null || list.Pointer != _fms.Pointer) { _again = true; _soon = Time.realtimeSinceStartup + 0.5f; }
                if (_fms == null || list.Pointer != _fms.Pointer) { _fms = list; _ask = true; }
                _shown = null;                                   // it has all of FM's now
            }
            if (theirs == null != (_theirs == null) || theirs != null && theirs.Pointer != _theirs.Pointer) { _theirs = theirs; _ask = _again = true; _soon = Time.realtimeSinceStartup + 0.5f; }
            if (Fm.N(_fms) is var n && Fm.N(_theirs) is var m && (n != _many || m != _manyTheirs))      // the same lists with more or less in them
            {
                _many = n; _manyTheirs = m;
                // always, also where this look was going to give them anyway: with the names of the list as it was, the second attribute ticked stayed here (the runner on 0.49.0)
                _ask = _again = _stale = true; _soon = Time.realtimeSinceStartup + 0.5f;
            }
            if (_ask) { _ask = false; Ask(); }
            if (_again) { _again = false; Give(); }
            if (Time.realtimeSinceStartup < _soon) { Title(); Dress(); }
        }
        catch (Exception e) { Leave("FM's own list stays: " + Settings.FirstLine(e.Message)); }
    }

    internal static void Look()
    {
        if (_doubt > 0 && Time.realtimeSinceStartup > _doubt) _again = true;
        if (_rests && !_given.Resting(Time.realtimeSinceStartup)) { _rests = false; _again = true; }
        Round();
        if (!_on) return;
        try { Title(); Dress(); Onward(); } catch (Exception e) { Leave("FM's own list stays: " + Settings.FirstLine(e.Message)); }
    }

    // Each frame while FM fills the rows (EditSearchStill): what is ours in them is right before they are seen
    internal static void Tick()
    {
        if (!_on) return;
        try { Title(); Dress(); } catch (Exception e) { Leave("FM's own list stays: " + Settings.FirstLine(e.Message)); }
    }

    // For as long as the page is open
    private static void Leave(string why)
    {
        Log(why);
        try { if (_shown != null && _fms != null) _conditions.SetList(_fms); _shown = null; Title(); } catch { }
        Drop();
    }

    // ---- which of FM's rules are attributes ----

    private static int Key(Il2CppSystem.Object rule) => Fm.AsTyped(rule)?.Get()?.GetHashCode() ?? 0;      // FM's rule by its number: InteropReference

    // null: not known yet, FM is still to say the names
    private static bool[] Attributes(int n)
    {
        var them = new bool[n];
        int m = _theirs == null ? 0 : Fm.N(_theirs), found = 0;
        if (m == 0) return them;
        if (!_byName)
        {
            var keys = new HashSet<int>();
            for (int i = 0; i < m; i++) if (Key(_theirs[i]) is var k && k != 0) keys.Add(k);
            for (int i = 0; i < n; i++) if (them[i] = keys.Contains(Key(_fms[i]))) found++;
            _them = them;
            if (found == m && !Wrong()) { _doubt = 0; Tell(n, m, found); return them; }
            // the two lists may come one after the other. If they still don't agree a moment later, FM has other numbers in the one: by name
            float now = Time.realtimeSinceStartup;
            if (_doubt == 0) _doubt = now + 0.3f;
            if (found != m && now <= _doubt) return them;
            _doubt = 0; _byName = true;
        }
        if (ByName() is not { } named || named.Length != n) return null;
        if (!_toldNames) { _toldNames = true; _told = false; }
        Tell(n, m, named.Count(x => x));
        return named;
    }

    // null while FM hasn't said all the names
    private static bool[] ByName() => _names == null || _their == null || _names.Contains(null) || _their.Contains(null) ? null : _names.Select(x => x != "" && _their.Contains(x)).ToArray();

    // Were FM's numbers only places in each of its lists, they would tell the wrong rule: the names have the last word
    private static bool Wrong() => _them != null && ByName() is { } named && named.Length == _them.Length && named.Count(x => x) == _their.Length && !named.SequenceEqual(_them);

    private static void Named()
    {
        if (!_byName && Wrong()) { _byName = true; _told = false; }
        if (_byName) _again = true;
    }

    private static void Tell(int n, int m, int found)
    {
        if (_told) return;
        _told = true;
        string Id(Il2CppSystem.Object o) { try { return Fm.AsTyped(o).Get().TryCast<SI.Interop.InteropReference>()?.GetPersistentIdentity() ?? "?"; } catch { return "?"; } }
        string kind; try { kind = _fms.Cast<Il2CppSystem.Object>().GetIl2CppType().Name; } catch { kind = "?"; }
        Log($"{found} of FM's {n} ({kind}) stand under Attributes, which has {m}, told by {(_byName ? "their names" : "FM's numbers")}. FM's last ones: {Id(_fms[n - 1])} and {Id(_theirs[m - 1])}");
    }

    // The names of both lists
    private static void Ask()
    {
        Fm.Release(NameAsks); _names = _their = null; _them = null;
        if (_fms == null || _theirs == null || Fm.N(_theirs) == 0) return;
        string[] Of(Il2CppSystem.Collections.IList l)
        {
            var names = new string[Fm.N(l)];
            for (int i = 0; i < names.Length; i++)
            {
                int at = i;
                if (Fm.AsTyped(l[i]) is not { } rule) { names[i] = ""; continue; }
                NameAsks.Add(Fm.Request(rule, "Name", v => { if (Fm.Text(v?.AsString() ?? "") is { Length: > 0 } s) { names[at] = s; Named(); } }));
            }
            return names;
        }
        _names = Of(_fms); _their = Of(_theirs);
    }

    // Changed to "And" its row stays until the list changes, so that a slip can be put right where it was made
    private static void AskOr(bool[] them)
    {
        Fm.Release(OrAsks); float asked = Time.realtimeSinceStartup;
        for (int i = 1; i < them.Length; i++)                    // the first has no word before it
        {
            int at = i, key = them[i] ? Key(_fms[i]) : 0;
            if (!them[i] || Fm.AsTyped(_fms[i]) is not { } rule) continue;
            OrAsks.Add(Fm.Request(rule, "LogicalOperatorSelection", v =>
            {
                // on is "And" (the switch in FM's own row too), and FM may say "off" first, before it knows
                if (v == null || EditSearchRule.And(ClubAsk.Number(v), ClubAsk.Str(v)) is not { } and) return;
                Keep(key, and);
                if (and) { if (Time.realtimeSinceStartup - asked < 1f && Or.Remove(at)) _again = true; }
                else if (Or.Add(at)) { _again = true; if (_ors++ < 6) Log($"the attribute at place {at} has \"Or\" before it: it stays among the conditions"); }
            }));
        }
    }

    private static void Give()
    {
        int n = Fm.N(_fms);
        if (Attributes(n) is not { } them) return;
        string which = string.Concat(them.Select(x => x ? '1' : '0')), of = _fms.Pointer + ":" + which;
        if (of != _asked)
        {
            // as FM last said of each, until it says it again: with one more condition those with "Or" went from here for a moment and came back
            _asked = of; Or.Clear();
            for (int i = 1; i < n; i++) if (them[i] && Before.TryGetValue(Key(_fms[i]), out bool and) && !and) Or.Add(i);
            AskOr(them);
        }
        var show = EditSearchRule.Own(them, Or);
        var left = new bool[n];
        if (show != null) { Array.Fill(left, true); foreach (int i in show) left[i] = false; }
        float now = Time.realtimeSinceStartup;
        if (now - _pressed < 1.5f && _times < n && EditSearchRule.Passed(_left, left, _up) is var row && row >= 0) { _pressRow = row; _pressAt = now + 0.05f; }
        _left = left;
        if (show == null)                                        // nothing to leave out: FM's own list
        {
            _shown = null; _stale = false;
            if (_ours != null && _conditions.SourceData?.Pointer == _ours.Pointer) _conditions.SetList(_fms);
            return;
        }
        if (_shown != null && !_stale && _shown.AsSpan().SequenceEqual(show)) return;
        _stale = false;
        if (_given.Resting(now) || !_given.More(now, Expand.Pressed))
        {
            if (!_rests) Log($"FM gives its list anew all the time, the last press was {now - Expand.Pressed:0.0} s ago: its own stays {_given.Rest}");
            _rests = true; _shown = null;
            if (_ours != null && _conditions.SourceData?.Pointer == _ours.Pointer) _conditions.SetList(_fms);
            return;
        }
        _conditions.SetList(Of(_fms, show));
        var taken = _conditions.SourceData;
        if (taken == null || Fm.N(taken) != show.Length) throw new InvalidOperationException("FM didn't take the list");
        _ours = taken; _shown = show;
    }

    // Those of FM's rules in a list of the kind FM's is
    internal static Il2CppSystem.Collections.IList Of(Il2CppSystem.Collections.IList fms, IReadOnlyList<int> show)
    {
        try
        {
            var like = Il2CppSystem.Activator.CreateInstance(fms.Cast<Il2CppSystem.Object>().GetIl2CppType())?.TryCast<Il2CppSystem.Collections.IList>();
            if (like is { IsFixedSize: false })
            {
                foreach (int i in show) like.Add(fms[i]);
                if (Fm.N(like) == show.Count) return like;
            }
        }
        catch { }
        var own = new Il2CppSystem.Collections.Generic.List<Il2CppSystem.Object>();
        foreach (int i in show) own.Add(fms[i]);
        return own.Cast<Il2CppSystem.Collections.IList>();
    }

    // The arrow that was pressed, once more: it only passed an attribute that isn't shown
    private static void Onward()
    {
        if (_pressRow < 0 || Time.realtimeSinceStartup < _pressAt) return;
        int row = _pressRow; _pressRow = -1;
        var rows = _conditions.Query<VisualElement>((string)null, Row).ToList();
        for (int i = 0; i < rows.Count; i++)
            if (At(rows[i]) == row && rows[i].Q(_up ? UpArrow : DownArrow, (string)null)?.TryCast<SIButton>() is { } b)
            {
                _pressed = Time.realtimeSinceStartup; _times++;
                b.SimulateButtonClick(false);
                return;
            }
    }

    // ---- the title and the rows ----

    private static void Title()
    {
        if (_title == null) return;
        string t = _title.text;
        if (t != _said) _words = t;
        string want = _shown == null ? _words : EditSearchRule.Counted(_words, _shown.Length);
        _said = want;
        if (t != want) _title.text = want;
    }

    // FM's first rule has "Where" before it and no arrow up, its last none down. Where those are left out, the first and the last that show. And each
    // name in the room it has
    private static void Dress()
    {
        int n = _shown?.Length ?? 0;
        bool first = n > 0 && _shown[0] > 0, last = n > 0 && _shown[n - 1] < All - 1;
        if (!first) ForgetFirst();
        if (first) AskFirst(_fms[_shown[0]]);
        var rows = _conditions.Query<VisualElement>((string)null, Row).ToList();
        if (Rows.Count > 60) foreach (var gone in Rows.Where(x => x.Value.Of.panel == null).Select(x => x.Key).ToList()) Rows.Remove(gone);      // FM made others in their place
        for (int i = 0; i < rows.Count; i++)
        {
            if (!Rows.TryGetValue(rows[i].Pointer, out var r))
                r = Rows[rows[i].Pointer] = new Dressed { Of = rows[i], Up = rows[i].Q(UpArrow, (string)null), Down = rows[i].Q(DownArrow, (string)null) };
            Called(r);
            int at = first || last ? At(rows[i]) : -1;
            bool up = first && at == 0, down = last && at == n - 1;
            // "Where" never came on 0.49.0 with attributes ticked before the first condition, though the arrow was dimmed. The two words may
            // not be there yet when the row is first looked at: looked for until they are
            if (up && r.Either == null) r.Either = rows[i].Q("OlrEither", (string)null) ?? rows[i].Q((string)null, "olr-es-either");
            bool lit = up && r.Either?.TryCast<SICheckBox>() is { value: true };
            bool where = up && r.Either != null && EditSearchRule.Where(_firstAnd, lit, Time.realtimeSinceStartup - _firstAsked);      // an "Or" is still said
            if (up && r.First != where && _toldFirst++ < 4) Log($"the first that shows is at place {_shown[0]}: FM says {(_firstAnd switch { true => "\"And\"", false => "\"Or\"", _ => "nothing yet" })}, its switch is {(lit ? "on" : "off")}, so it has {(where ? "\"Where\"" : "the two words")}");
            if (r.First != where) { r.First = where; Word(r); }
            if (r.NoUp != up) { r.NoUp = up; Still(r.Up, up); }
            if (r.NoDown != down) { r.NoDown = down; Still(r.Down, down); }
        }
    }

    // ---- a name in its two lines ----

    private static readonly Dictionary<(string, int), (string Text, float Size)> Names = new();      // and the width they are for

    private static void Called(Dressed r)
    {
        r.Name ??= r.Of.Q("condition-name-text", (string)null)?.TryCast<TextElement>();
        if (r.Name == null || r.Name.text is not { Length: > 0 } t || t == r.Ours) return;
        float room = EditSearchAmount.NameRoom(r.Of); if (room == 0f) room = r.Name.hierarchy.parent.layout.width;
        if (!(room > 20f)) return;                               // not laid out yet: in the next frame
        if (!Names.TryGetValue((t, (int)room), out var say))
        {
            if (Names.Count > 400) Names.Clear();
            bool slim = r.Of.ClassListContains(Slim); float full = slim ? EditSearchRule.NameSlim : EditSearchRule.NameSize, has = r.Name.resolvedStyle.fontSize;
            if (!(has > 1f)) return;
            say = Names[(t, (int)room)] = EditSearchRule.Called(t, room - 1f, slim, s => r.Name.MeasureTextSize(s, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x * full / has);
            if (say.Text != t && _toldNames2++ < 6) Log($"\"{t}\" is said as \"{say.Text}\"");
        }
        r.Fms = t; r.Ours = say.Text;
        r.Name.style.fontSize = say.Size > 0f ? say.Size : StyleKeyword.Null;
        if (say.Text == t) return;
        r.Name.text = say.Text;
        if (r.Tipped) return;
        r.Tipped = true;
        Tip.Add(r.Name.hierarchy.parent, (_, _) => r.Name.text == r.Ours && r.Ours != r.Fms ? new Tip.Info { Title = r.Fms, Accent = KeyFindings.Hex(Olr.Accent) } : null);
    }
    private static int _toldNames2;

    // with nothing hidden before it the word can be changed: what FM said of it doesn't hold any more
    private static void ForgetFirst() { if (FirstAsk.Count > 0) Fm.Release(FirstAsk); _firstRule = default; _firstAnd = null; }

    private static void Keep(int key, bool and) { if (key == 0) return; if (Before.Count > 300) Before.Clear(); Before[key] = and; }

    // What FM has before the first rule that shows. Its list comes anew with every change and FM is asked again (an answer from before a pick isn't put
    // right), so what it said last of that rule stands until it has answered
    private static void AskFirst(Il2CppSystem.Object rule)
    {
        int key = Key(rule); var which = (_fms.Pointer, _many, _shown[0], key);             // not by the rule's own pointer: FM's list may hand it over in a new box each time
        if (rule == null || which == _firstRule) return;
        Fm.Release(FirstAsk);
        if (key == 0 || key != _firstRule.Key) { _firstAnd = Before.TryGetValue(key, out bool was) ? was : null; _firstAsked = Time.realtimeSinceStartup; }
        _firstRule = which;
        if (Fm.AsTyped(rule) is not { } of) return;
        FirstAsk.Add(Fm.Request(of, "LogicalOperatorSelection", v => { if (v != null && EditSearchRule.And(ClubAsk.Number(v), ClubAsk.Str(v)) is { } and) { _firstAnd = and; Keep(key, and); } }));
    }

    private static void Undress(Dressed r)
    {
        if (r.First) { r.First = false; Word(r); }
        if (r.NoUp) { r.NoUp = false; Still(r.Up, false); }
        if (r.NoDown) { r.NoDown = false; Still(r.Down, false); }
        r.Where?.RemoveFromHierarchy();
        if (r.Name != null && r.Ours != null) { r.Name.style.fontSize = StyleKeyword.Null; if (r.Ours != r.Fms && r.Name.text == r.Ours) r.Name.text = r.Fms; }
    }

    // the row's place in the list
    private static int At(VisualElement row)
    {
        var of = _conditions.m_boundElements;
        for (var e = row; of != null && e != null && e.Pointer != _conditions.Pointer; e = e.hierarchy.parent) if (of.TryGetValue(e, out int at)) return at;
        return -1;
    }

    private static void Word(Dressed r)
    {
        if (r.Either == null) return;
        r.Either.style.display = r.First ? DisplayStyle.None : StyleKeyword.Null;
        if (r.Where == null)
        {
            // as wide as the two words and as the template's own "Where" (editsearch.py, columns)
            var w = new Label("Where") { name = "OlrWhere", pickingMode = PickingMode.Ignore }; var s = w.style; bool slim = r.Of.ClassListContains(Slim);
            w.AddToClassList("body-sm"); w.AddToClassList("global-text-secondary");
            s.width = slim ? 72 : 88; s.marginRight = slim ? 6 : 10; s.marginLeft = s.marginTop = s.marginBottom = 0; s.paddingLeft = 10; s.paddingRight = s.paddingTop = s.paddingBottom = 0;
            s.unityTextAlign = TextAnchor.MiddleLeft; s.flexShrink = 0;
            r.Either.hierarchy.parent.hierarchy.Add(w); r.Where = w;
        }
        r.Where.style.display = r.First ? DisplayStyle.Flex : DisplayStyle.None;
    }

    // An arrow that would only pass a rule that isn't shown
    private static void Still(VisualElement arrow, bool still)
    {
        if (arrow == null) return;
        arrow.style.opacity = still ? 0.35f : StyleKeyword.Null; arrow.pickingMode = still ? PickingMode.Ignore : PickingMode.Position;
    }
}
