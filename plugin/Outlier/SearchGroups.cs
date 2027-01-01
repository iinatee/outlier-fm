using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// Player Database with a search that has its attributes in groups (EditSearchGroups): FM was asked for as many of them as the groups need
// together, and who of its answer doesn't fit the groups is taken out of its list here.
//  * Nothing is done at all until groups were made once on Edit Search.
//  * Which search is on is asked of FM (its attributes and its "Match"), and its groups are the ones kept for it (GroupStore).
//  * Of each player only what is needed is asked (AttributeGroups.ToRead): what FM says of an attribute on his page, a range for one who
//    isn't known well. Where the answer hangs on which part of the range counts, FM's own way shows from those players (Reading); where
//    it doesn't show, they stay. So does a player FM says nothing of.
//  * FM's table gets a shorter list of the same players. Sorted anew by a heading it is shortened at once. The number above it follows, and
//    so does Outlier's data list, which goes by what this table has.
// A fault, or FM giving its list over and over: FM's list as it comes, the log says why. [Views] AttributeGroups. Log: "searchgroups:"
internal static class SearchGroups
{
    private const string Main = "main-container", Table = "playertable", Number = "numbers-text", Beside = "players-found-text";
    private const int Flight = 150, Doubted = 60, Most = 12;     // players asked about at a time; those by whom FM's way is told; lists given in five seconds
    private const float Wait = 1f, Short = 0.3f, NoWord = 4f;    // Short: FM did answer, with nothing

    private enum Is { None, Numbers, Ready, Judging, Doubts, Done }
    private sealed class Man
    {
        public TypedValue Of; public double[] Low, High; public byte[] Asked; public int Open, Gen; public float At; public bool Again, Whole, Done, Nothing; public bool? Fits;
        public readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> Asks = new();
    }

    private static VisualElement _root;
    private static StreamedListView _table;
    private static Il2CppSystem.Collections.IList _fm, _ours;    // FM's list, and ours, while that stands in its place
    private static int _n, _noAt, _mark, _next;
    private static int[] _no = Array.Empty<int>(), _keep;        // FM's numbers of the players; the places of those who stay
    private static Is _is;
    private static AttributeGroups _g; private static string _key;
    private static List<(AttributeGroups.Rule Of, int At, string Ask)> _need = new();
    private static AttributeGroups.Test _test;
    private static readonly Dictionary<string, (int At, string Ask)> Attr = new();
    private static readonly Dictionary<int, Man> Men = new();
    private static readonly HashSet<Man> Flying = new();
    private static readonly Queue<Man> Ready = new();
    private static readonly SearchRules Rules = new();
    private static readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> Asks = new();
    private static readonly List<(TextElement Of, string Fms, string Ours)> Numbers = new(), Words = new();
    private static string _number;
    private static int? _match;
    private static int _rulesN, _storeAt = -1, _times, _notes, _asked, _answers, _silent;
    private static bool _reading, _off, _plain; private static int _offAt;      // _plain: the table's own way of taking a list brought FM's whole one back
    private static float _filterAt, _look, _goneAt = -1f, _since, _clicked, _from, _late;
    private static AttributeGroups.End? _end;

    private static void Note(string s, bool always = false) { if (_notes++ < 40 || always) Out.Line("searchgroups: " + s); }

    // FM's whole list, while this shorter one stands in its place
    internal static Il2CppSystem.Collections.IList Whole(Il2CppSystem.Collections.IList l) => _ours != null && _fm != null && l.Pointer == _ours.Pointer ? _fm : null;

    // ---- the page ----

    internal static void Turned(VisualElement turner)
    {
        if (turner.name != Table || !Settings.On("AttributeGroups")) return;
        for (var (a, up) = (turner.hierarchy.parent, 0); up < 16 && a != null; up++, a = a.hierarchy.parent)
            if (a.name == Main) { if (_root == null || _root.Pointer != a.Pointer) { Drop(); _root = a; } return; }
    }

    private static void Drop()
    {
        try { Back(); } catch { }
        Halt(); Men.Clear(); _root = null; _table = null; _fm = _ours = null; _keep = null; _g = null; _key = null; _is = Is.None; _off = false; _storeAt = -1; _goneAt = -1f; _look = 0f;
    }

    internal static void NewSave() { Drop(); Numbers.Clear(); Words.Clear(); }

    private static void Halt()
    {
        Land(); Fm.Release(Asks); Rules.Drop(); _reading = false;
    }

    // Nobody is being asked about any more. What didn't come is asked anew when it is needed
    private static void Land() { foreach (var m in Flying) Land(m); Flying.Clear(); Ready.Clear(); }
    private static void Land(Man m)
    {
        m.Gen++; m.Open = 0; Fm.Release(m.Asks);
        for (int i = 0; i < m.Asked.Length; i++) m.Asked[i] = (byte)((double.IsNaN(m.Low[i]) ? 0 : 1) | (double.IsNaN(m.High[i]) ? 0 : 2));
    }

    // Until the page or the groups are others
    private static void Leave(string why) { Note("FM's list stays as it is: " + why, true); try { Back(); } catch { } Halt(); _is = Is.Done; _off = true; _offAt = GroupStore.Version; }

    internal static void Tick(float now)
    {
        if (_root == null || !GroupStore.Any && _g == null) return;
        try
        {
            if (_off && (_offAt != GroupStore.Version || _root.panel == null)) { _off = false; _fm = null; _is = Is.None; _g = null; _key = null; _storeAt = -1; }
            if (_off) return;
            if (_root.panel == null)
            {
                // off the screen: FM may bring the same page back
                if (_goneAt < 0f) { _goneAt = now; Halt(); _storeAt = -1; if (_is is Is.Judging or Is.Doubts) _is = Is.Ready; }
                else if (now - _goneAt > 20f) Drop();
                return;
            }
            _goneAt = -1f;
            if (EditSearchGroups.On || PageKeep.Beside(_root)) return;
            if (now >= _look) { _look = now + 0.25f; Look(now); }
            if (_table == null || _off) return;
            Round();
            long until = Idle.ForPage(2.5);
            if (_is == Is.Numbers) Count(until, now);
            if (_reading) Filter(now);
            if (_is is Is.Judging or Is.Doubts) Judge(until, now);
        }
        catch (Exception e) { Leave(Settings.FirstLine(e.Message)); }
    }

    private static void Look(float now)
    {
        if (_table == null || _table.panel == null)
        {
            _table = null; int most = -1;
            var found = _root.Query<VisualElement>(Table, (string)null).ToList();
            for (int i = 0; i < found.Count; i++) if (found[i].TryCast<StreamedListView>() is { } l && Fm.N(l.SourceData) is var n && n > most) { _table = l; most = n; }
            if (_table == null) return;
            _fm = _ours = null; _is = Is.None; _storeAt = -1;
        }
        if (_is == Is.None || _is == Is.Numbers) return;
        if (_fm != null && (Fm.N(_fm) != _n || FmSearch.Mark(_n, i => RecruitData.NoOf(_fm[i])) != _mark)) { Fresh(_fm, now); return; }      // FM wrote over it in place
        // the search may be another one: groups changed, or something was pressed
        bool pressed = Expand.LastClickAt > _clicked && now - Expand.LastClickAt > 0.6f;
        if (!_reading && (_storeAt != GroupStore.Version || pressed)) Read(now);
        if (_is is Is.Judging or Is.Doubts && now - _from > 0.5f) Say(null, $"players matched, {Done()}% checked");
    }

    private static int Done() => _n == 0 ? 100 : Math.Clamp((int)(100L * Math.Max(0, _next - Flying.Count) / _n), 0, 99);

    // At the end of each round of FM's bindings too: a list FM just brought is shortened before it is drawn, if all in it are known
    internal static void Round()
    {
        if (_root == null || _table == null || _off || !GroupStore.Any && _g == null) return;
        try
        {
            if (_table.panel == null || EditSearchGroups.On) return;
            var list = _table.SourceData;
            if (list == null) return;
            if (_ours != null && list.Pointer == _ours.Pointer) { if (_keep != null) Say(_number, null); return; }
            float now = Time.realtimeSinceStartup;
            if (_fm != null && list.Pointer == _fm.Pointer && Fm.N(list) == _n) { if (_is == Is.Done && _keep != null) Give(now); return; }
            _ours = null; Fresh(list, now);
        }
        catch (Exception e) { Leave(Settings.FirstLine(e.Message)); }
    }

    // ---- FM's list ----

    private static void Fresh(Il2CppSystem.Collections.IList list, float now)
    {
        Land();
        _fm = list; _keep = null; _n = Fm.N(list); _no = new int[_n]; _noAt = 0; _is = Is.Numbers;
        Count(Idle.ForPage(3), now);
    }

    private static void Count(long until, float now)
    {
        while (_noAt < _n)
        {
            _no[_noAt] = RecruitData.NoOf(_fm[_noAt]); _noAt++;
            if ((_noAt & 31) == 0 && _noAt < _n && Stopwatch.GetTimestamp() >= until) return;
        }
        _mark = FmSearch.Mark(_n, i => _no[i]); _is = Is.Ready;
        // the same players in another order
        if (_g != null && _n > 0 && _storeAt == GroupStore.Version && _no.All(no => no < 0 || Men.TryGetValue(no, out var m) && m.Done && m.Fits != null)) { Settle(now); return; }
        Read(now);
    }

    // ---- which search it is ----

    private static void Read(float now)
    {
        Fm.Release(Asks); _reading = true; _filterAt = now; _clicked = Math.Max(_clicked, Expand.LastClickAt); _match = null; _rulesN = -1; _storeAt = GroupStore.Version;
        var at = Fm.Scope(_table, out _, "personsearch");
        if (!at.IsValid()) { Leave("its search can't be asked for"); return; }
        Asks.Add(Fm.Within(at, "personsearch.PersonFilter.AttributeRules", v => { if (_reading && Fm.AsList(v) is { } l) { _rulesN = Fm.N(l); Rules.Ask(l, Time.realtimeSinceStartup); } }));
        Asks.Add(Fm.Within(at, "personsearch.FilterMatchAttributesValue", v => { if (_reading && SearchRules.Match(v) is { } m) _match = m; }));
    }

    private static void Filter(float now)
    {
        Rules.Look(now);
        if (_rulesN < 0 && now - _filterAt < NoWord) return;
        if (_rulesN > 0 && (!Rules.Known || Rules.Asking || Rules.Count != _rulesN || _match == null && now - _filterAt < 1.5f)) return;
        _reading = false; Fm.Release(Asks);
        if (_rulesN < 0) Note("FM doesn't say which attributes the search has");
        var g = _rulesN > 0 ? GroupStore.Find(Rules.Says(), _match) : null;
        if (g != null && g.ToRead().Count == 0) g = null;         // FM's own answer is right
        // one that isn't known by its name counts as met: FM found the player with it
        var odd = g?.Rules.Where(r => r.On && AttributeGroups.Ask(r.Name) == null).Select(r => r.Name).ToHashSet();
        if (odd?.Count > 0 && g.ToRead().All(r => odd.Contains(r.Name))) g = null;
        string key = g?.Keep();
        if (key == _key && _is is not Is.Ready) return;
        bool other = key != _key;
        _g = g; _key = key;
        if (g == null) { Back(); if (_is != Is.Numbers) _is = Is.Done; return; }
        if (other)
        {
            if (odd.Count > 0) Note($"{string.Join(", ", odd)} can't be asked of a player: taken as FM has it");
            var read = g.Rules.Where(r => r.On && !odd.Contains(r.Name)).ToList();
            if (read.Count != Attr.Count || !read.All(r => Attr.ContainsKey(r.Name)))
            {
                Attr.Clear(); Men.Clear();
                foreach (var r in read) Attr[r.Name] = (Attr.Count, AttributeGroups.Ask(r.Name));
            }
            foreach (var m in Men.Values) { m.Fits = null; m.Done = m.Whole = m.Again = false; }
            _need = g.ToRead().Where(r => !odd.Contains(r.Name)).Select(r => (r, Attr[r.Name].At, Attr[r.Name].Ask)).ToList(); _test = new(g, name => Attr.TryGetValue(name, out var a) ? a.At : -1);
        }
        if (_is != Is.Numbers) Begin(now);
    }

    // ---- who fits ----

    private static void Begin(float now)
    {
        Land();
        _is = Is.Judging; _next = 0; _from = now; _asked = _answers = _silent = 0; _end = null;
        Judge(Idle.ForPage(3), now);                              // a short list is there with this frame, or the next
    }

    private static (double, double) Value(Man m, string name) => Attr.TryGetValue(name, out var a) ? (m.Low[a.At], m.High[a.At]) : (double.NaN, double.NaN);

    private static void Judge(long until, float now)
    {
        while (Ready.Count > 0) { Step(Ready.Dequeue(), now); if (Stopwatch.GetTimestamp() >= until) return; }
        while (_next < _n && Flying.Count < Flight)
        {
            int no = _no[_next]; var at = _next++;
            if (no < 0) continue;
            if (!Men.TryGetValue(no, out var m))
            {
                if (Fm.AsTyped(_fm[at]) is not { } of) continue;
                m = Men[no] = new Man { Of = of, Low = new double[Attr.Count], High = new double[Attr.Count], Asked = new byte[Attr.Count] };
                Array.Fill(m.Low, double.NaN); Array.Fill(m.High, double.NaN);
            }
            if (!m.Done && m.Open == 0) Step(m, now);
            if (Stopwatch.GetTimestamp() >= until) break;
        }
        if (now >= _late && Flying.Count > 0)
        {
            _late = now + 0.1f;
            foreach (var m in Flying.Where(m => now - m.At > (m.Nothing ? Short : Wait)).ToList()) Silent(m, now);
            if (_answers == 0 && now - _from > NoWord) { Leave($"FM doesn't say what the players have ({_asked} asked)"); return; }
        }
        if (_next < _n || Flying.Count > 0 || Ready.Count > 0) return;
        if (_is == Is.Judging && Doubts() is { Count: > 0 } some)
        {
            // it depends on which part of a range counts: these show which one FM goes by
            _is = Is.Doubts;
            foreach (var m in some.Take(Doubted)) { m.Whole = true; m.Done = false; Ready.Enqueue(m); }
            Judge(until, now);
            return;
        }
        if (_is == Is.Doubts)
        {
            var some2 = Doubts(); var full = some2.Where(m => m.Whole && !m.Low.Any(double.IsNaN) && !m.High.Any(double.IsNaN)).ToList();
            _end = full.Count == 0 ? null : _g.Reading(full.Select(m => (Func<string, (double, double)>)(name => Value(m, name))));
            foreach (var m in some2) m.Fits = _end is not { } end || _test.Fits(m.Low, m.High, end);
            Note($"{some2.Count} players with a range that could go either way: FM counts by {(_end == null ? "neither end of it, they stay" : _end.ToString().ToLowerInvariant())}");
        }
        Settle(now);
    }

    private static List<Man> Doubts() => _no.Where(no => no >= 0 && Men.TryGetValue(no, out var m) && m.Fits == null).Select(no => Men[no]).Distinct().ToList();

    // What is still to be asked of a player, or what follows
    private static void Step(Man m, float now)
    {
        int gen = ++m.Gen; m.Open = 1; m.Nothing = false;
        foreach (var (r, i, ask) in m.Whole ? _g.Rules.Where(r => Attr.ContainsKey(r.Name)).Select(r => (r, Attr[r.Name].At, Attr[r.Name].Ask)) : _need)
        {
            bool low = AttributeGroups.LowFirst(r); double first = low ? m.Low[i] : m.High[i];
            if (m.Whole || double.IsNaN(first)) One(m, i, ask, low, gen);
            if (m.Whole || !double.IsNaN(first) && !AttributeGroups.Enough(r, first)) One(m, i, ask, !low, gen);
        }
        if (--m.Open > 0) { m.At = now; Flying.Add(m); return; }
        Fm.Release(m.Asks);
        // all answered with the asking itself: once more, there may be another end to ask for
        if (m.Gen == gen && _need.Any(r => (m.Asked[r.At] & 4) != 0)) { for (int i = 0; i < m.Asked.Length; i++) m.Asked[i] &= 3; Ready.Enqueue(m); return; }
        m.Done = true;
        if (_need.Any(r => Open(m, r.Of, r.At))) { m.Fits = true; _silent++; return; }      // FM found him, and that is all there is to go by
        m.Fits = _test.Sure(m.Low, m.High);
    }

    private static bool Open(Man m, AttributeGroups.Rule r, int at)
    {
        var (first, other) = AttributeGroups.LowFirst(r) ? (m.Low[at], m.High[at]) : (m.High[at], m.Low[at]);
        return double.IsNaN(first) || !AttributeGroups.Enough(r, first) && double.IsNaN(other);
    }

    // Asked: 1 and 2 = an end was asked for, 4 = one came since the last look
    private static void One(Man m, int i, string ask, bool low, int gen)
    {
        byte bit = (byte)(low ? 1 : 2);
        if ((m.Asked[i] & bit) != 0) return;
        m.Asked[i] |= bit; m.Open++; _asked++;
        bool came = false;
        m.Asks.Add(Fm.Request(m.Of, ask + (low ? ".AttributeMinValue" : ".AttributeMaxValue"), v =>
        {
            if (came || m.Gen != gen) return;
            if (Fm.Num(v) is not { } d || double.IsNaN(d) || double.IsInfinity(d)) { m.Nothing = true; return; }
            came = true; _answers++;
            (low ? m.Low : m.High)[i] = d; m.Asked[i] |= 4;
            if (--m.Open > 0) return;
            Flying.Remove(m); Fm.Release(m.Asks); for (int k = 0; k < m.Asked.Length; k++) m.Asked[k] &= 3;
            Ready.Enqueue(m);
        }));
    }

    // No answer: asked once more, then he stays
    private static void Silent(Man m, float now)
    {
        Flying.Remove(m); Land(m);
        if (m.Again) Array.Fill(m.Asked, (byte)3); else m.Again = true;
        Step(m, now);
    }

    // ---- what stays ----

    private static void Settle(float now)
    {
        _keep = Enumerable.Range(0, _n).Where(i => _no[i] < 0 || !Men.TryGetValue(_no[i], out var m) || m.Fits != false).ToArray();
        bool told = _is is Is.Judging or Is.Doubts; _is = Is.Done;
        if (told) Note($"{_g.InWords()}: {_keep.Length} of {_n} players FM found stay, {_silent} of them unread; {_asked} asks in {now - _from:0.00} s{Gone()}");
        if (_keep.Length == _n) { Back(); return; }
        Give(now);
    }

    // the first who goes, with what he has: for the log
    private static string Gone()
    {
        int i = Array.FindIndex(_no, no => no >= 0 && Men.TryGetValue(no, out var m) && m.Fits == false);
        if (i < 0) return "";
        var man = Men[_no[i]];
        return "; the first to go has " + string.Join(", ", _need.Select(r => Value(man, r.Of.Name) is var (a, b) ? $"{r.Of.Name} {a:0.#}{(double.IsNaN(b) || b == a ? "" : $" to {b:0.#}")}" : ""));
    }

    private static void Give(float now)
    {
        if (now - _since > 5f) { _since = now; _times = 0; }
        if (now - Expand.Pressed > GiveAgain.After && ++_times > Most) { Leave("FM gives it anew all the time"); return; }
        if (_times > 3 && !_plain && now - Expand.LastClickAt > 1f) { _plain = true; Note("the table asks FM for its list after each of ours: given past that", true); }
        var list = EditSearchOwn.Of(_fm, _keep);
        if (_plain) Fm.ListOnly(_table, list); else _table.SetList(list);
        var taken = _table.SourceData;
        if (taken == null || Fm.N(taken) != _keep.Length) { Leave("FM didn't take the shorter one"); return; }
        _ours = taken;
        _number = _keep.Length.ToString("N0", CultureInfo.InvariantCulture);
        Say(_number, null);
    }

    private static void Back()
    {
        bool ours = _ours != null && _fm != null && _table?.panel != null && _table.SourceData?.Pointer == _ours.Pointer;
        _ours = null; _keep = null; _number = null;
        Say(null, null);
        if (ours) _table.SetList(_fm);
    }

    // The number above the table and the words beside it; null: FM's own
    private static void Say(string number, string word)
    {
        Put(Numbers, Number, number, true); Put(Words, Beside, word, false);
    }

    private static void Put(List<(TextElement Of, string Fms, string Ours)> all, string name, string text, bool tip)
    {
        if (text == null)
        {
            foreach (var (of, fms, ours) in all) { try { if (of.text == ours) of.text = fms; if (tip) Tip.Gone(of); } catch { } }      // or FM has written its new one
            all.Clear(); return;
        }
        if (all.Count == 0)
        {
            var found = _root.Query<VisualElement>(name, (string)null).ToList();
            for (int i = 0; i < found.Count; i++) if (found[i].TryCast<TextElement>() is { } t) { all.Add((t, t.text, null)); if (tip) Tip.Add(t, (_, _) => _g == null || _ours == null ? null : new Tip.Info { Title = "Attribute groups", Accent = KeyFindings.Hex(Olr.Accent), Note = $"{_g.InWords()}. {_number} of the {_n.ToString("N0", CultureInfo.InvariantCulture)} players FM finds fit." }); }
        }
        for (int i = 0; i < all.Count; i++)
        {
            string now = all[i].Of.text;
            if (now == text) continue;
            all[i] = (all[i].Of, now == all[i].Ours ? all[i].Fms : now, text); all[i].Of.text = text;     // FM wrote its own anew, or ours is another
        }
    }
}
