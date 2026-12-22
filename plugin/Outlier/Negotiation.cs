using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// Contract and transfer talks (the design Nathan picked on 22 Dec 2026: "this tidied version of FM's own page"). The page is
// FM's; its look is in the templates and the skin (negotiation.py, negotiation.uss). Outlier fills four places in it:
//  * the squad table under the offer: the player beside ours of the position (a staff member: beside ours in the job);
//  * small notes in FM's own rows: the fee against the player's value, the wage against the present one, how much longer the
//    contract is, what a yearly rise comes to, what a bonus per appearance comes to in all, when the window opens;
//  * beside what a transfer costs, how far it is over the budget;
//  * under the wage budget, what the deal frees of it, or how far it goes over.
// Their room is part of FM's page from its first frame, so nothing moves when they are filled.
//
// A loan has no squad table: its terms need the whole page (negotiation.py keeps the place on the transfer page only).
//
// The page stays out of sight until FM's cards and fields and these places are filled, then fades in once (Fade.Hold; HoldCap
// at the longest). What comes later than that fades in by itself. The squad's wages are read ahead, after each read of the squad.
//
// Read only. The terms are read off FM's own fields a few times a second, so the notes follow the offer as it is changed;
// texts the page doesn't show are written by FM into hidden elements (olr-fig-*). The sums are OfferFigures. A fault takes
// the places away for the session. [Views] Negotiation.
internal static class Negotiation
{
    private const string Place = "olr-neg-squad", Over = "olr-neg-over", Frees = "olr-neg-frees";
    private const float HoldCap = 0.9f;
    private static readonly string[] Panels = { "ContractNegotiationTool", "TransferOfferTool" };
    private static readonly string[] Pages = { "contract-promises-visible", "contract-negotiation-visible", "nonplayer-visible" };

    private enum Kind { Contract, Promises, Staff, Transfer }

    private static readonly Color Heading = Hex(0x9DB9DA), Range = Hex(0x6F93BD), Hair = Hex(0xE3E8EE, 0.055f), Bad = Hex(0xFF8E95), Good = Hex(0x8FD675);

    // ---- one place on the page: what it shows as text (Key; null: not known yet), drawn when that changes
    private sealed class Part
    {
        public VisualElement Box;
        public Func<string> Key;
        public Action<VisualElement> Draw;
        public string Shown;
    }

    private sealed class Person
    {
        public string Name = "", Raw = "", Unique = "";
        public float[] Values;
        public float Age = float.NaN;
        public readonly float[] Rates = Enumerable.Repeat(float.NaN, Ratings.Length).ToArray();   // the average rating, from each place FM keeps it
        public float Rating => Rates.FirstOrDefault(x => x > 0, float.NaN);
        public League.Template T;
        public OtherLeagues.Whose Whose;   // 0.10.14: their data score is against their own league, as on the hover card
        public PeerPool Pool;              // null: being read, the score comes in a moment
        public Il2CppSystem.Object Obj;   // FM's player, for the picture and the hover card
        public int Asked, Got, Needed, NeededGot;   // Needed: of what the table shows; a few of the rest FM never answers
        public readonly List<string> Silent = new();
        public float Changed, At, Ready;
        public float[] Attrs;          // a staff member's measures, for every department (Staff.Depts, in order)
        public string Id => Faces.Id(Raw, Name);
        public float Minutes => Values == null ? float.NaN : Values[League.Measures.Length + 1];
    }

    private sealed class Pay
    {
        public string Name = "", Raw = "", Unique = "", Wage = "", Status = "";
        public Il2CppSystem.Object Obj;
        public int Asked, Got;
    }

    private static VisualElement _panel, _held, _place, _terms, _grid;   // FM's panel; what is held out of sight; our table's place, FM's offer round it, the page's cards
    private static int _page = -1;   // the contract panel's page: promises, terms or a staff member's terms
    private static Kind _kind;
    private static bool _broken, _ready, _logged;
    private static readonly List<VisualElement> Places = new();
    private static readonly List<Part> Parts = new();
    private static readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> Handles = new(), PayHandles = new(), CrewHandles = new();
    private static float _next, _find, _openedAt = -10f, _shownAt, _placeAt;
    private static float _tall;   // the height the skin keeps for the table
    private static string _heldBy = "";
    private static int _notes;
    private static Rect _at;

    private static Person _who;
    private static string _promisedBy = "", _promised = "";   // the playing time agreed on the promises page, for the contract page after it
    private static string _name = "", _status = "", _wage = "", _now = "", _end = "", _length = "", _rise = "", _before = "", _after = "";
    private static string _fee = "", _value = "", _budget = "", _cost = "", _club = "", _window = "";
    private static bool _loan, _buying;

    private static bool Offered => _kind is Kind.Contract or Kind.Staff;   // a wage is on offer; else the present one is shown

    private static void Note(string s) { if (_notes++ < 40) Out.Line("negotiation: " + s); }

    // ---- FM opens the page ------------------------------------------------------------------------------------------------

    // True when element is one of the two talks pages: it is held out of sight then, until it is complete.
    public static bool Opened(VisualElement element)
    {
        if (element == null) return false;
        var panel = Named(element, 0);
        for (var e = element.hierarchy.parent; panel == null && e != null; e = e.hierarchy.parent) if (Array.IndexOf(Panels, e.name) >= 0) panel = e;
        if (panel == null) return false;
        Places.Clear();
        _panel = panel; _page = -1;
        Begin();
        // what is in the card, not the card: FM fades some of its panels itself, and one with an opacity of FM's can't be held
        VisualElement inside = null;
        try { inside = panel.Q("CardContent", (string)null); } catch { }
        return Hold(0.16f, inside, element, panel);
    }

    // FM shows a contract's promises and its terms by turns, on one panel: the page that comes is held like a new one.
    // Asked for every switch in the game, so it is quick to say no.
    public static bool Turned(VisualElement turner, int page)
    {
        if (_panel == null || turner.name != "negotiation-availability-switch") return false;
        int was = _page;
        _page = page;
        if (page < 0 || page >= turner.hierarchy.childCount) return false;
        var to = turner.hierarchy[page];
        if (!TalksRule.Turn(was, page, Hidden, _place != null && Seen(_place) && Within(_place, to))) return false;
        Begin();
        return Hold(0.14f, to, turner);
    }

    private static bool Within(VisualElement e, VisualElement box)
    {
        for (var a = e; a != null; a = a.hierarchy.parent) if (a.Pointer == box.Pointer) return true;
        return false;
    }

    private static void Begin() { Drop(); _openedAt = Time.realtimeSinceStartup; _next = _find = 0; }

    // the first of these that can be held out of sight
    private static bool Hold(float dur, params VisualElement[] of)
    {
        _held = null; _heldBy = "nothing";
        if (Off) return false;
        foreach (var e in of)
        {
            if (e == null || !Fade.Hold(e, () => _ready, HoldCap, dur)) continue;
            _held = e; _heldBy = "#" + e.name;
            return true;
        }
        return false;
    }

    private static bool Hidden => _held != null && Fade.Holding(_held);

    private static VisualElement Named(VisualElement e, int depth)
    {
        if (Array.IndexOf(Panels, e.name) >= 0) return e;
        if (depth >= 3) return null;
        for (int i = 0; i < e.hierarchy.childCount && i < 6; i++) if (Named(e.hierarchy[i], depth + 1) is { } hit) return hit;
        return null;
    }

    // Census: a talks page that was not seen opening
    public static bool Wants(string nm) => nm == Place;
    public static void Notice(VisualElement e)
    {
        foreach (var p in Places) if (p.Pointer == e.Pointer) return;
        Places.RemoveAll(p => { try { return p.panel == null; } catch { return true; } });
        if (Places.Count < 8) Places.Add(e);
    }

    public static void NewSave()
    {
        Drop(); Places.Clear(); _panel = _held = null;
        Pays = new(); Next.Clear(); PayAsk.Clear(); Fm.Release(PayHandles); _paysOf = -1; _payVer++;
        ForgetCrew();
        _promisedBy = "";
    }

    // the places are found by name as soon as FM has made them (it makes a page's cards over some frames)
    private static void Find(float now)
    {
        // (for as long as the panel is open: a page can come late, or without a word of it)
        if (_panel == null || now < _find || (_place != null && Seen(_place))) return;
        float open = now - _openedAt;
        _find = now + (open < 1.5f ? 0f : open < 6f ? 0.25f : 0.5f);
        try { if (_panel.panel == null) return; } catch { _panel = null; return; }
        if (_panel.Q(Place, (string)null) is not { } first) return;
        if (_panel.name == Panels[1]) { Notice(first); return; }
        foreach (var n in Pages) if (_panel.Q(n, (string)null)?.Q(Place, (string)null) is { } e) Notice(e);
    }

    private static void Drop()
    {
        Fm.Release(Handles);
        foreach (var n in NotesOn.Values) try { n.Box?.RemoveFromHierarchy(); } catch { }
        foreach (var p in Parts) try { p.Box.Clear(); } catch { }
        try { if (_place != null) _place.style.height = new StyleLength(StyleKeyword.Null); } catch { }
        NotesOn.Clear(); Parts.Clear(); Spots.Clear(); Rows.Clear();
        _place = _terms = _grid = null; _tall = 0; _placeAt = 0;
        _who = null; _ready = _logged = false; _at = default;
        _name = _status = _wage = _now = _end = _length = _rise = _before = _after = "";
        _fee = _value = _budget = _cost = _club = _window = _job = "";
        _loan = _buying = false; _dept = null; _deptOf = null; _rowsOf = null;
    }

    public static void Tick(float now)
    {
        if (Off) { Clear(now); return; }
        try
        {
            AskPays(now);
            Find(now);
            if (Places.Count == 0) return;
            if (_kind == Kind.Staff && _place != null) AskCrew(now);
            if (now < _next) return;
            // every frame until it is there, often while FM's fields settle, then a few times a second
            _next = _ready ? now + (now - _shownAt < 1.5f ? 0.05f : 0.2f) : now;
            var place = Shown();
            if (place == null) { Gone(now); return; }
            if (_place == null || _place.Pointer != place.Pointer) Mount(place, now);
            Read(now);
            float tall = _place.layout.height;
            if (tall > _tall) _tall = tall;
            bool all = true;
            foreach (var p in Parts)
            {
                string k = p.Key();
                if (k == null) { all = false; continue; }
                if (k == p.Shown) continue;
                bool late = p.Shown == null && !Hidden;
                p.Box.Clear();
                p.Draw(p.Box);
                p.Shown = k;
                if (late && p.Box.hierarchy.childCount > 0) Fade.Reveal(p.Box.hierarchy[0], 0.14f);
            }
            Notes();
            if (_ready) return;
            // complete: FM's fields and ours are filled, FM shows its cards and has stopped laying the page out
            var r = _place.worldBound;
            bool still = r == _at; _at = r;
            if (now - _openedAt > 2.5f || (all && still && Filled() && CardsUp(_grid, now))) { _ready = true; _shownAt = now; Log(now); }
        }
        catch (Exception e)
        {
            _broken = true;
            try { Drop(); } catch { }
            _ready = true;   // nothing stays held
            Out.Line("negotiation: off for this session: " + Hover.FirstLine(e.ToString()));
        }
    }

    // Switched off, or after a fault: FM's page without the empty place for the table
    private static bool Off => _broken || !Settings.On("Negotiation");
    private static void Clear(float now)
    {
        try
        {
            Find(now);
            foreach (var p in Places) if (p.style.display.value != DisplayStyle.None) p.style.display = DisplayStyle.None;
        }
        catch { _panel = null; Places.Clear(); }
    }

    // FM makes a page's cards over some frames and keeps the page and each card at no opacity until they are there. A card FM
    // has taken off the page altogether is not waited for long.
    private static bool CardsUp(VisualElement e, float now, int depth = 0)
    {
        if (e == null || depth > 16) return true;
        var o = e.style.opacity;
        bool faint = o.keyword == StyleKeyword.Undefined && o.value < 0.99f;
        if (e.style.display.value == DisplayStyle.None) return !faint || now - _openedAt > 0.4f;
        if (faint) return false;
        if (e.ClassListContains("grid-element--Block")) return true;
        for (int i = 0; i < e.hierarchy.childCount; i++) if (!CardsUp(e.hierarchy[i], now, depth + 1)) return false;
        return true;
    }

    // the page isn't there (yet, or any more), or it is a loan's
    private static void Gone(float now)
    {
        if (!_ready && _panel != null && _panel.name == Panels[1] && Spot(_panel, "loan-offer-scroll") is { } loan && Seen(loan))
        {
            // nothing of ours on it: it is complete when FM's rows are there and lie still
            var r = loan.Q("unity-content-container", (string)null)?.worldBound ?? default;
            bool still = r == _at && r.height > 100; _at = r;
            if (now - _openedAt > 2.5f || (still && CardsUp(_panel.Q((string)null, "olr-neg-tool"), now))) { _ready = true; _shownAt = now; Note($"Loan complete after {(now - _openedAt) * 1000:0} ms; held {_heldBy}"); }
            return;
        }
        // hidden by FM's own tabs: it is as it was when they come back
        try { if (_place != null && _place.panel == null) Drop(); } catch { Drop(); }
        if (now - _openedAt < 3f) return;
        _next = now + 0.2f;
        try { if (_panel != null && _panel.panel == null) _panel = _held = null; } catch { _panel = _held = null; }
    }

    private static VisualElement Shown()
    {
        if (_place != null && _place.panel != null && _place.worldBound.width > 1) return _place;
        foreach (var p in Places) if (p.panel != null && p.worldBound.width > 1) return p;
        return null;
    }

    private static void Mount(VisualElement place, float now)
    {
        Drop();
        _place = place;
        if (now - _openedAt > 2.5f) _openedAt = now;   // it wasn't seen opening
        _placeAt = now;
        _kind = place.ClassListContains("olr-neg-squad-transfer") ? Kind.Transfer : Kind.Contract;
        for (var e = place; e != null; e = e.hierarchy.parent)
        {
            if (_terms == null && e.ClassListContains("olr-neg-on")) _terms = e;
            if (_grid == null && e.ClassListContains("olr-neg-tool")) _grid = e;
            if (e.hierarchy.parent is { } turner && turner.name == "negotiation-availability-switch") _page = turner.hierarchy.IndexOf(e);
            if (e.name == Pages[0]) _kind = Kind.Promises;
            if (e.name == Pages[2]) { _kind = Kind.Staff; break; }
        }
        _terms ??= place; _grid ??= _terms;
        if (_kind == Kind.Staff) Part_(_place, CrewKey, CrewDraw); else Part_(_place, TableKey, TableDraw);
        if (_kind == Kind.Transfer) { if (Spot(_terms, Over) is { } o) Part_(o, OverKey, OverDraw); }
        else if (Spot(_grid, Frees) is { } f) Part_(f, FreesKey, FreesDraw);
    }

    private static void Part_(VisualElement box, Func<string> key, Action<VisualElement> draw) { box.Clear(); Parts.Add(new Part { Box = box, Key = key, Draw = draw }); }

    // FM has written its own fields
    private static bool Filled() => _name != "" && _kind switch
    {
        Kind.Transfer => _loan || !_buying || (_fee != "" && _value != ""),
        Kind.Promises => Spot(_terms, "playing-time-promise") is { } p && TextsIn(p).Skip(1).Any(),
        _ => _wage != "",
    };

    private static void Log(float now)
    {
        if (_logged) return;
        _logged = true;
        Note($"{_kind} complete after {(now - _openedAt) * 1000:0} ms: wage {_wage}, now {_now}, ends {_end}, length {_length}, rise {_rise}, status {_status}, budget {_before} -> {_after}; fee {_fee}, value {_value}, our budget {_budget}, cost {_cost}, window {_window}, loan {_loan}, buying {_buying}; {Pays.Count(p => p.Wage != "")} of {Pays.Count} wages; {_who?.Got ?? 0} of {_who?.Asked ?? 0} answers{(_who == null || _who.Silent.Count is 0 or > 6 ? "" : ", none to " + string.Join(", ", _who.Silent))}; held {_heldBy}, place at {(_placeAt - _openedAt) * 1000:0} ms, who asked at {((_who?.At ?? 0) - _openedAt) * 1000:0}, enough at {((_who?.Ready ?? 0) - _openedAt) * 1000:0}{(_kind == Kind.Staff ? $"; staff {_dept?.Key ?? "-"} {Crew.Count}" : "")}");
    }

    // ---- reading ------------------------------------------------------------------------------------------------------------

    // The texts under an element, in order (hidden ones too)
    private static IEnumerable<string> TextsIn(VisualElement e, int depth = 0)
    {
        if (e == null || depth > 30) yield break;
        var t = e.TryCast<TextElement>();
        if (t != null) { var s = Clean(t.text); if (s.Length > 0) yield return s; }
        for (int i = 0; i < e.hierarchy.childCount; i++) foreach (var s in TextsIn(e.hierarchy[i], depth + 1)) yield return s;
    }

    private static string Clean(string s) => OfferFigures.Plain(Fm.Text(s ?? "") ?? "");

    private static readonly Dictionary<(IntPtr, string), VisualElement> Spots = new();
    private static VisualElement Spot(VisualElement under, string name)
    {
        if (under == null) return null;
        var key = (under.Pointer, name);
        if (Spots.TryGetValue(key, out var e) && e != null) { try { if (e.panel != null) return e; } catch { } }
        e = under.Q(name, (string)null);
        Spots[key] = e;
        return e;
    }

    // what a row of a card says beside its label, or a text of our own that FM fills
    private static string Beside(VisualElement under, string row) => string.Join(" ", TextsIn(Spot(under, row)).Skip(1).Take(2));
    private static string Fig(string name) { foreach (var s in TextsIn(Spot(_terms, name))) return s; return ""; }

    private static bool On(VisualElement e) => e != null && e.resolvedStyle.display != DisplayStyle.None && e.worldBound.height > 1;
    private static bool Seen(VisualElement e) => e != null && e.worldBound.width > 1;

    // One row of FM's terms: its name, its drop-down's choice, its amount. FM uses a list's rows again for other terms, so the
    // texts are read each time and only the elements are kept.
    private sealed class Term
    {
        public VisualElement Row;
        public TextElement Name, Pick, Set, Cash;   // a drop-down, a term FM has set, a field for money
        public string Chosen => Seen(Pick) ? Clean(Pick.text) : Seen(Set) ? Clean(Set.text) : "";
        public string Amount { get { var s = Seen(Cash) ? Clean(Cash.text) : Chosen; return OfferFigures.Sign(s) != "" && OfferFigures.Money(s, out _, out _) ? s : ""; } }
    }
    private static readonly Dictionary<IntPtr, Term> Rows = new();

    private static Term Term_(VisualElement row)
    {
        if (row == null) return null;
        if (Rows.TryGetValue(row.Pointer, out var t) && t.Name?.panel != null && (t.Pick ?? t.Set ?? t.Cash) != null) return t;
        t = new Term { Row = row, Name = row.Q("primary-text", (string)null)?.TryCast<TextElement>() };
        if (t.Name == null) return null;   // still being made
        t.Pick = row.Q("text", (string)null)?.TryCast<TextElement>();
        t.Set = row.Q("fixed-text", (string)null)?.TryCast<TextElement>();
        t.Cash = row.Q((string)null, "si-combobox__preview-element")?.TryCast<TextElement>();
        if (Rows.Count > 200) Rows.Clear();
        return Rows[row.Pointer] = t;
    }

    private static Term Fixed(string name) => Term_(Spot(_terms, name));

    private static IEnumerable<Term> List(string name)
    {
        var view = Spot(Spot(_terms, name), "View");
        if (view == null) yield break;
        for (int i = 0; i < view.hierarchy.childCount; i++) if (Seen(view.hierarchy[i]) && Term_(view.hierarchy[i]) is { } t) yield return t;
    }

    private static void Read(float now)
    {
        string name = Fig("olr-fig-name");
        if (name != "" && name != _name && !OfferFigures.Money(name, out _, out _)) { _name = name; if (!Out.Names) Out.AddPrivate(new[] { name }); AskWho(name, now); }
        if (_who != null && _who.T == null && _who.Values != null) { float p = _who.Values[League.Measures.Length]; if (!float.IsNaN(p) && !float.IsInfinity(p)) _who.T = League.For((int)p); }
        _now = Fig("olr-fig-now"); _end = Fig("olr-fig-end"); _club = Fig("olr-fig-club");
        if (_kind == Kind.Transfer)
        {
            _wage = _now;
            _loan = On(Spot(_terms, "loan-offer-contents-visible"));
            _buying = !Ours && !On(Spot(_terms, "offer-to-clubs-visible"));
            _fee = _loan ? "" : List("transfer-base-clauses-list").Select(t => t.Amount).FirstOrDefault(a => a != "") ?? "";
            _cost = _loan ? "" : TextsIn(Spot(_terms, "Text_TransferCostValue")).FirstOrDefault(s => OfferFigures.Money(s, out _, out _)) ?? "";
            _value = Beside(_grid, "TransferValueRow");
            _budget = _buying ? Money(Fig("olr-fig-budget")) : "";
            if (_buying && _budget == "") _budget = Money(Fig("olr-fig-budget-buyer"));
            _window = "";
            foreach (var s in TextsIn(Spot(_grid, "comments-list"))) if (OfferFigures.WindowDate(s) is { Length: > 0 } d) { _window = d; break; }
            return;
        }
        _before = Fig("olr-fig-before"); _after = Fig("olr-fig-after");
        if (_kind == Kind.Promises)
        {
            _wage = _now;
            _status = Fixed("playing-time-promise")?.Chosen ?? "";
            if (_status == "None Selected") _status = "";
            if (_status != "") { _promisedBy = _name; _promised = _status; }
            return;
        }
        _wage = Fixed("wage-term")?.Amount ?? "";
        _length = Fixed("contract-length-term")?.Chosen ?? "";
        if (_kind == Kind.Staff) { _status = Fixed("primary-job-term")?.Chosen ?? ""; if (_status == "") _status = _job; }
        else if (_promisedBy == _name && _name != "") _status = _promised;
        // the only bare percentage among the clauses is the yearly rise
        var rises = List("add-on-list").Select(t => t.Chosen).Where(OfferFigures.BarePercent).ToList();
        _rise = rises.Count == 1 ? rises[0] : "";
    }

    private static string Money(string s) => OfferFigures.Money(s, out _, out _) ? s : "";

    private static readonly string[] Ratings = { "SeasonStatsCombinedRow.AverageRating", "SeasonStatsSelectedCompetitionsData.AverageRating", "SeasonStats.AverageRating" };
    private static string _job = "";

    // The player's statistics, asked from FM as the comparison screen's are.
    private static void AskWho(string name, float now)
    {
        Fm.Release(Handles);
        var fields = League.Fields;
        var w = _who = new Person { Name = name, At = now, Changed = now, Values = Enumerable.Repeat(float.NaN, fields.Length).ToArray() };
        _status = _job = "";
        string where = null;
        var from = Spot(_terms, "olr-neg-scope") ?? _place;
        var src = Fm.Context(from, "person", out where, true) ?? Fm.Context(_place, "player", out where, true);
        if (src == null) { Note("no player above the offer: no statistics"); return; }
        try { w.Obj = src.Get(); } catch { }
        void Q(string path, Action<TypedValue> sink, bool needed = true)
        {
            w.Asked++; if (needed) w.Needed++;
            bool done = false;
            w.Silent.Add(path);
            void Got() { if (done) return; done = true; w.Got++; if (needed) w.NeededGot++; w.Silent.Remove(path); }
            try { Handles.Add(Fm.Request(src, path, v => { Got(); w.Changed = Time.realtimeSinceStartup; try { sink(v); } catch { } })); } catch { Got(); }
        }
        Q("Name", v => { var s = v?.AsString() ?? ""; if (s != "") w.Raw = s; });
        if (_kind == Kind.Staff)
        {
            w.Values = null;
            w.Attrs = Enumerable.Repeat(float.NaN, Staff.Depts.Sum(d => d.Measures.Length)).ToArray();
            int at = 0;
            foreach (var d in Staff.Depts) foreach (var m in d.Measures) { int ai = at++; Q(m.Prop, v => { if (Fm.Num(v) is { } x && x >= 1 && x <= 20) w.Attrs[ai] = (float)x; }); }
            Q("JobString", v => { var s = Words(v); if (s != "") _job = s; });
            return;
        }
        w.Whose = OtherLeagues.Ask(src, Handles);
        Q("UniqueId", v => w.Unique = Number(v), false);
        for (int i = 0; i < fields.Length; i++) { int fi = i; Q(fields[i], v => { float x = (float)(Fm.Num(v) ?? double.NaN); w.Values[fi] = float.IsNaN(x) ? float.NegativeInfinity : x; }); }
        Q("Age", v => w.Age = (float)(Fm.Num(v) ?? double.NaN));
        for (int i = 0; i < Ratings.Length; i++) { int ri = i; Q(Ratings[i], v => w.Rates[ri] = (float)(Fm.Num(v) ?? double.NaN), false); }
        // the playing time on offer; without one, the present contract's
        if (_kind == Kind.Contract)
            foreach (var p in new[] { "ContractEditSession.agreedplayingtime.DisplayValue", "PreContractPromisesEditSession.agreedplayingtime.DisplayValue" })
                Q(p, v => { var s = Words(v); if (s != "" && _promisedBy != name) _status = s; });
        if (_kind != Kind.Promises) Q("FullContract.AgreedPlayingTime.DisplayValue", v => { var s = Words(v); if (_status == "" && s != "") _status = s; });
        if (_notes < 6) Note($"player from {where}: {w.Asked} asked");
    }

    // a value's text, "" for a number or FM's name of a type
    private static string Words(TypedValue v)
    {
        string s = Fm.Text(v?.AsString() ?? "") ?? "";
        return s.Length is 0 or > 40 || s.StartsWith("FM.") || s.StartsWith("SI.") || s.StartsWith("Il2Cpp") || s.All(c => char.IsDigit(c) || c is '-' or '.') ? "" : s;
    }
    private static string Number(TypedValue v) { var s = v?.AsString() ?? ""; return s.Length is > 0 and < 21 && s.All(char.IsDigit) && s != "0" ? s : ""; }

    private const float Quiet = TalksRule.Quiet;
    private static bool WhoReady(float now)
    {
        if (_who == null) return false;
        if (_who.Ready > 0) return true;
        if (!TalksRule.Answered(_who.Needed, _who.NeededGot, now - _who.At, now - _who.Changed)) return false;
        _who.Ready = now;
        return true;
    }

    // ---- the squad's wages: read after each read of the squad, in quiet moments, page open or not ---------------------------

    private static List<Pay> Pays = new();          // the last complete reading
    private static readonly List<Pay> Next = new(); // the one under way
    private static readonly Queue<Pay> PayAsk = new();
    private static int _paysOf = -1, _payVer;
    private static float _paysAt, _payChanged;

    private static void AskPays(float now)
    {
        if (Squad.Players.Count > 0 && PayAsk.Count == 0 && Next.Count == 0 && (_paysOf != Squad.Version || (_place != null && now - _paysAt > 120f)))
        {
            _paysOf = Squad.Version; _paysAt = _payChanged = now;
            Fm.Release(PayHandles);
            foreach (var p in Squad.Players) { var x = new Pay { Name = p.Name, Raw = p.Raw, Obj = p.Obj }; Next.Add(x); PayAsk.Enqueue(x); }
        }
        if (Next.Count == 0) return;
        if (PayAsk.Count == 0)
        {
            if ((Next.All(p => p.Got >= p.Asked) && now - _payChanged > 0.25f) || now - _payChanged > 4f)
            {
                Pays = new List<Pay>(Next); Next.Clear(); _payVer++;
                Fm.Release(PayHandles);
            }
            return;
        }
        if (!Idle.Take(now, out long until)) return;
        bool first = true;
        while (PayAsk.Count > 0 && (first || System.Diagnostics.Stopwatch.GetTimestamp() < until))
        {
            first = false;
            var x = PayAsk.Dequeue();
            var src = Fm.AsTyped(x.Obj);
            if (src == null) continue;
            void Q(string path, Action<TypedValue> sink, bool needed = true)
            {
                bool done = !needed;
                if (needed) x.Asked++;
                try { PayHandles.Add(Fm.Request(src, path, v => { if (!done) { done = true; x.Got++; } _payChanged = Time.realtimeSinceStartup; try { sink(v); } catch { } })); } catch { if (needed) x.Got++; }
            }
            Q("FullContract.Wage.DisplayValue", v => { var s = Clean(v?.AsString()); if (OfferFigures.Money(s, out _, out _)) x.Wage = s; });
            Q("FullContract.AgreedPlayingTime.DisplayValue", v => { var s = Words(v); if (s != "") x.Status = s; });
            Q("UniqueId", v => x.Unique = Number(v), false);
            _payChanged = now;
        }
    }

    private static bool PaysReady => Pays.Count > 0;

    // the player in the talks and one of ours are the same person (FM writes one name in full and the other short)
    private static bool Same(Pay p) => _who != null && OfferFigures.SamePerson((_who.Unique, _who.Id, _who.Name), (p.Unique, Faces.Id(p.Raw, p.Name), p.Name));
    private static bool Ours => _who != null && Pays.Any(Same);
    private static Pay PayOf(Squad.Player p) => Pays.FirstOrDefault(x => x.Raw == p.Raw && x.Name == p.Name);

    // ---- our staff, for a staff contract: their jobs and wages, then the measures of the job's own department ----------------

    private sealed class Mate
    {
        public string Name = "", Raw = "", Job = "", Wage = "";
        public int Dept, Asked, Got;
        public TypedValue Src;
        public float[] Attrs;   // of its department, null until asked
        public float Mean { get { var v = Attrs?.Where(x => !float.IsNaN(x)).ToList(); return v == null || v.Count == 0 ? float.NaN : v.Average(); } }
    }

    private static readonly List<Mate> Crew = new();
    private static readonly Queue<(Mate M, bool Measures)> CrewAsk = new();
    private static int _crewGen, _lists;
    private static float _crewAt = -1, _crewChanged;
    private static Staff.Dept _dept;
    private static string _deptOf;   // the job the department was found for

    private static void ForgetCrew() { _crewGen++; _crewAt = -1; Crew.Clear(); CrewAsk.Clear(); Fm.Release(CrewHandles); _dept = null; _deptOf = null; }

    private static void AskCrew(float now)
    {
        if (_crewAt >= 0 && now - _crewAt > 120f && now - _openedAt < 0.2f) ForgetCrew();   // read again for a new page, not under an open one
        if (_crewAt < 0)
        {
            _crewAt = _crewChanged = now; _lists = 0;
            int gen = _crewGen;
            for (int d = 0; d < Staff.Depts.Length; d++)
            {
                int di = d; bool had = false;
                Fm.Once("game.GameCurrentManagerClubTeam." + Staff.Depts[d].Sub + ".StaffSubGroupPersonList", v =>
                {
                    var list = Fm.AsList(v);
                    if (gen != _crewGen || had || list == null) return;
                    had = true; _lists++;
                    for (int i = 0; i < Fm.N(list) && i < 80; i++)
                    {
                        var m = new Mate { Dept = di, Src = Fm.AsTyped(list[i]) };
                        if (m.Src == null) continue;
                        Crew.Add(m); CrewAsk.Enqueue((m, false));
                    }
                });
            }
        }
        if (CrewAsk.Count == 0 || !Idle.Take(now, out long until)) return;
        bool first = true;
        while (CrewAsk.Count > 0 && (first || System.Diagnostics.Stopwatch.GetTimestamp() < until))
        {
            first = false;
            var (m, measures) = CrewAsk.Dequeue();
            void Q(string path, Action<TypedValue> sink)
            {
                bool done = false;
                m.Asked++;
                try { CrewHandles.Add(Fm.Request(m.Src, path, v => { if (!done) { done = true; m.Got++; } _crewChanged = Time.realtimeSinceStartup; try { sink(v); } catch { } })); } catch { m.Got++; }
            }
            _crewChanged = now;
            if (measures)
            {
                var ms = Staff.Depts[m.Dept].Measures;
                for (int i = 0; i < ms.Length; i++) { int mi = i; Q(ms[i].Prop, v => { if (Fm.Num(v) is { } x && x >= 1 && x <= 20) m.Attrs[mi] = (float)x; }); }
                continue;
            }
            Q("Name", v => { var raw = v?.AsString() ?? ""; var s = Fm.Text(raw) ?? ""; if (s != "") { m.Name = s; m.Raw = raw; if (!Out.Names) Out.AddPrivate(new[] { s }); } });
            Q("JobString", v => { var s = Words(v); if (s != "") m.Job = s; });
            Q("FullContract.Wage.DisplayValue", v => { var s = Clean(v?.AsString()); if (OfferFigures.Money(s, out _, out _)) m.Wage = s; });
        }
    }

    // Everyone's job and wage is in; then the department of the job on offer, whose people's measures are asked.
    private static bool CrewReady(float now)
    {
        if (_crewAt < 0 || CrewAsk.Count > 0) return false;
        if (now - _crewAt < 5f && (_lists < Staff.Depts.Length || now - _crewChanged < Quiet || Crew.Any(m => m.Got < m.Asked))) return false;
        if (_status == "" && now - _openedAt < 4f) return false;
        if (_deptOf == _status) return true;
        _deptOf = _status;
        int at = OfferFigures.Department(_status, Crew.Select(m => (m.Job, m.Dept)));
        _dept = Staff.Depts[at];
        foreach (var m in Crew) if (m.Dept == at && m.Attrs == null) { m.Attrs = Enumerable.Repeat(float.NaN, _dept.Measures.Length).ToArray(); CrewAsk.Enqueue((m, true)); }
        return CrewAsk.Count == 0;
    }

    private static bool SameMate(Mate m) => OfferFigures.SamePerson(("", _who.Id, _who.Name), ("", Faces.Id(m.Raw, m.Name), m.Name));
    private static List<Mate> Mates() => _dept == null || _who == null ? new() : Crew.Where(m => ReferenceEquals(Staff.Depts[m.Dept], _dept) && m.Name != "" && !SameMate(m)).ToList();

    // ---- the table ------------------------------------------------------------------------------------------------------------

    private const float HeadH = TalksRule.Head, LabelsH = TalksRule.Labels, RowH = TalksRule.Row;

    private struct Cell_ { public string Text; public Color Col; public bool Bold; public Cell_(string text, Color? col = null, bool bold = false) { Text = string.IsNullOrEmpty(text) ? "-" : text; Col = Text == "-" ? Muted : col ?? KeyFindings.Text; Bold = bold; } }

    private sealed class Line_ { public Action<VisualElement> Picture; public string Name; public Cell_[] Cells; }

    // how many people fit in the place the skin keeps
    private static int Room => TalksRule.Rows(_tall);

    private static VisualElement Table(VisualElement box, string title, string right, string first, (string Label, float W)[] cols, List<Line_> lines, string none)
    {
        var all = new VisualElement();
        box.Add(all);
        var head = Row(all);
        head.style.height = HeadH; head.style.alignItems = Align.Center; head.style.justifyContent = Justify.SpaceBetween;
        Clip(Lbl(head, title, 16, Text, true));
        if (right != "") Lbl(head, right, 13, Muted).style.flexShrink = 0;
        VisualElement Line(float h, bool rule)
        {
            var r = Row(all);
            r.style.height = h; r.style.alignItems = Align.Center;
            if (rule) { r.style.borderTopWidth = 1; r.style.borderTopColor = Hair; }
            return r;
        }
        VisualElement First(VisualElement row)
        {
            var c = Row(row);
            c.style.flexGrow = 1; c.style.flexBasis = 0; c.style.minWidth = 0; c.style.alignItems = Align.Center;
            return c;
        }
        void Put(VisualElement row, string text, float w, float size, Color col, bool bold)
        {
            var l = Lbl(row, text, size, col, bold);
            l.style.width = new StyleLength(new Length(w, LengthUnit.Percent));
            l.style.flexShrink = 0; l.style.paddingLeft = 10; l.style.unityTextAlign = TextAnchor.MiddleRight;
            l.style.overflow = Overflow.Hidden; l.style.whiteSpace = WhiteSpace.NoWrap; l.style.textOverflow = TextOverflow.Ellipsis;
        }
        var labels = Line(LabelsH, false);
        Lbl(First(labels), first, 12.5f, Muted);
        foreach (var (label, w) in cols) Put(labels, label, w, 12.5f, Muted, false);
        for (int i = 0; i < lines.Count; i++)
        {
            var r = Line(RowH, true);
            var c = First(r);
            var mark = new VisualElement();
            mark.style.width = 3; mark.style.height = 22; mark.style.marginRight = 6; mark.style.flexShrink = 0;
            if (i == 0) { mark.style.backgroundColor = Pop; Radius(mark, 2); }
            c.Add(mark);
            lines[i].Picture?.Invoke(c);
            Fill(Lbl(c, lines[i].Name, 14, i == 0 ? Color.white : Text, true));
            for (int k = 0; k < cols.Length; k++) Put(r, lines[i].Cells[k].Text, cols[k].W, 14, lines[i].Cells[k].Col, lines[i].Cells[k].Bold);
        }
        if (none != "") { var l = Lbl(Line(RowH, true), none, 13, Muted); l.style.marginLeft = 9; }
        // fewer rows than there is room for: the place closes up, and the offer over it gets the rest
        float h = TalksRule.Height(_tall, lines.Count + (none == "" ? 0 : 1));
        _place.style.height = float.IsNaN(h) ? new StyleLength(StyleKeyword.Null) : new StyleLength(h);
        return all;
    }

    private static string Group(League.Template t) => t?.Short switch
    {
        "GK" => "Goalkeepers", "CB" => "Centre-Backs", "FB" => "Full-Backs", "DM" => "Holding Midfielders", "CM" => "Central Midfielders", "W" => "Wingers", "AM" => "Attacking Midfielders", "ST" => "Strikers", _ => "Squad",
    };

    private static string Pounds(string wage) => OfferFigures.Money(wage, out var v, out _) ? OfferFigures.Exact(v, OfferFigures.Sign(wage)) : "-";
    private static string F(float v, string f) => float.IsNaN(v) || float.IsInfinity(v) ? "-" : v.ToString(f, CultureInfo.InvariantCulture);
    private static string Digest(float[] v) { if (v == null) return ""; var h = new HashCode(); foreach (var x in v) h.Add(x); return h.ToHashCode().ToString(); }

    // where the wage stands among the others': "Wage would be 5th highest of 34"
    private static string Standing(IEnumerable<string> others)
    {
        var got = OfferFigures.SamePeriod(others.Where(s => s != "").ToList(), out string unit, out _).Where(x => x != null).Select(x => x.Value).ToList();
        if (got.Count == 0 || !OfferFigures.Money(_wage, out double mine, out string my) || my != unit) return "";
        var (place, of) = OfferFigures.Place(got, mine);
        return $"Wage {(Offered || !Ours && _kind != Kind.Staff ? "would be" : "is")} {(place == 1 ? "the highest" : OfferFigures.Nth(place) + " highest")} of {of}";
    }

    // The rows are put together when something they come from has changed, and drawn only when they say something else then:
    // a new reading of the same wages doesn't make the table blink.
    private static readonly List<Line_> People = new();
    private static string _rowsOf, _rows = "", _title = "", _right = "", _nobody = "";

    private static string TableKey()
    {
        float now = Time.realtimeSinceStartup;
        if (!WhoReady(now)) return null;
        bool squad = PaysReady && Squad.Players.Count > 0;
        if (!squad && now - _openedAt < 4f) return null;
        if (_who.Values != null) _who.Pool = OtherLeagues.For(_who.Whose, _who.T);
        string of = $"{squad}|{_who.Id}|{_who.Pool?.League ?? "?"}|{Digest(_who.Values)}|{_who.Rating}|{_who.Age}|{_wage}|{_status}|{_club}|{Squad.Version}|{League.Reads}|{League.LensVersion}|{Scale.Version}|{_payVer}|{Room}";
        if (of == _rowsOf) return _rows;
        Gather(squad);
        _rowsOf = of;
        return _rows = $"{_title}|{_right}|{_nobody}|{Scale.Version}|{Room}|" + string.Join("|", People.Select(l => l.Name + string.Concat(l.Cells.Select(c => "," + c.Text + c.Col.GetHashCode()))));
    }

    private static void Gather(bool squad)
    {
        var t = _who.T;
        var w = _who;
        bool ours = Ours;
        string me = OfferFigures.Surname(_name), group = Group(t);
        People.Clear();
        People.Add(Man(_name, c => PlayerIcon.For(c, w.Obj, () => WhoTip(w), FaceSize.Row, w.Id), t, w.Age, Offered || ours || _kind == Kind.Promises ? _status : _club == "" ? "" : "At " + _club, _wage, w.Values, w.Rating, w.Pool));
        if (squad && t != null)
            foreach (var p in Squad.Players.Where(p => p.Template == t && p.Minutes > 0).OrderByDescending(p => p.Minutes))
            {
                if (People.Count >= Room) break;
                var pay = PayOf(p);
                if (pay != null && Same(pay)) continue;
                var q = p;
                People.Add(Man(p.Name, c => PlayerIcon.For(c, q.Obj, () => PlayerTip(q), FaceSize.Row, Faces.Id(q.Raw, q.Name)), t, p.Age, pay?.Status ?? "", pay?.Wage ?? "", p.Values, p.Rating, League.Home));
            }
        _title = !squad || t == null ? me : $"{me} and Your {(ours ? "Other " : "")}{group}";
        _right = Standing(Pays.Where(p => !Same(p)).Select(p => p.Wage));
        _nobody = !squad ? "Your own players join the table once Outlier has read the squad, a moment after loading."
            : t != null && People.Count == 1 ? $"No {(ours ? "other " : "")}{group.ToLowerInvariant()} of yours have played this season." : "";
    }

    private static void TableDraw(VisualElement box) => Table(box, _title, _right, "Player",
        new[] { ("Age", 8f), ("Playing Time", 18f), ("Wage", 12f), ("Minutes", 12f), ("Average Rating", 14f), ("Data Score", 12f) }, People, _nobody);

    private static Line_ Man(string name, Action<VisualElement> picture, League.Template t, float age, string status, string wage, float[] raw, float rating, PeerPool pool)
    {
        var values = League.Trusted(raw);
        float mins = values[League.Measures.Length + 1];
        var sc = t != null && pool != null && mins >= League.MinMinutes ? League.Score(t, values, League.View(t), pool) : null;
        return new Line_
        {
            Picture = picture, Name = name,
            Cells = new[]
            {
                new Cell_(F(age, "0")), new Cell_(status), new Cell_(Pounds(wage)), new Cell_(F(mins, "0")),
                new Cell_(rating > 0 ? F(rating, "0.00") : "-", rating > 0 ? RatingCol(rating) : Muted, true),
                new Cell_(sc is { } s ? s.score.ToString() : "-", sc is { } b ? Band(b.score) : Muted, true),
            },
        };
    }

    // used by the hover icon only if FM's own card can't be shown
    private static Tip.Info WhoTip(Person w)
    {
        var i = new Tip.Info { Title = w.Name, Accent = Pop };
        if (_club != "") i.Row("Club", _club);
        i.Row("Age", F(w.Age, "0")).Row("Minutes", F(w.Minutes, "0"));
        if (w.Rating > 0) i.Row("Average rating", F(w.Rating, "0.00"), RatingCol(w.Rating));
        return i;
    }

    private static string CrewKey()
    {
        float now = Time.realtimeSinceStartup;
        if (!WhoReady(now) || !CrewReady(now)) return null;
        if (now - _openedAt < 4f && (CrewAsk.Count > 0 || now - _crewChanged < Quiet || Crew.Any(m => m.Got < m.Asked))) return null;
        return $"{_who.Id}|{Digest(_who.Attrs)}|{_wage}|{_status}|{string.Join(",", Mates().Select(m => m.Name + m.Wage + Digest(m.Attrs)))}|{Scale.Version}";
    }

    private static void CrewDraw(VisualElement box)
    {
        int from = 0, n = _dept.Measures.Length;
        foreach (var d in Staff.Depts) { if (ReferenceEquals(d, _dept)) break; from += d.Measures.Length; }
        var mine = new float[n];
        Array.Copy(_who.Attrs, from, mine, 0, n);
        string me = OfferFigures.Surname(_name), title = CultureInfo.InvariantCulture.TextInfo.ToTitleCase(_dept.Title);
        Line_ One(string name, string id, Func<Il2CppSystem.Object> obj, string job, string wage, float[] v) => new()
        {
            Picture = c => Faces.Add(c, FaceSize.Row, () => id, obj), Name = name,
            Cells = new[] { new Cell_(job), new Cell_(Pounds(wage)) }.Concat(v.Select(x => new Cell_(F(x, "0"), float.IsNaN(x) ? Muted : Hex(Scale.Attr(x)), true))).ToArray(),
        };
        var w = _who;
        var lines = new List<Line_> { One(_name, w.Id, () => w.Obj, _status, _wage, mine) };
        var ours = Mates();
        bool job = ours.Any(m => m.Job == _status);
        foreach (var m in ours.Where(m => !job || m.Job == _status).Where(m => !float.IsNaN(m.Mean)).OrderByDescending(m => m.Mean).Take(Room - 1))
        {
            var o = m;
            lines.Add(One(m.Name, Faces.Id(m.Raw, m.Name), () => o.Src?.Get(), m.Job, m.Wage, m.Attrs));
        }
        float each = Mathf.Min(54f / n, 13f);
        var cols = new[] { ("Job", 17f), ("Wage", 8f) }.Concat(_dept.Measures.Select(m => (m.Name, each))).ToArray();
        Table(box, $"{me} and Your {title} Staff", Standing(ours.Select(m => m.Wage)), "Staff", cols, lines, lines.Count == 1 ? $"You have no other {_dept.Title} staff." : "");
    }

    // ---- over the budget, freed of the budget -----------------------------------------------------------------------------------

    private static string OverKey() => $"{_cost}|{_budget}|{_loan}";
    private static void OverDraw(VisualElement box)
    {
        if (_loan || !OfferFigures.Money(_cost, out double c, out _) || !OfferFigures.Money(_budget, out double b, out _) || c <= b) return;
        var l = Lbl(box, $"{OfferFigures.Short(c - b, OfferFigures.Sign(_cost))} over budget", 16, Bad, true);
        l.style.marginLeft = 12; l.style.whiteSpace = WhiteSpace.NoWrap;
    }

    private static string FreesKey() => $"{_before}|{_after}";
    private static void FreesDraw(VisualElement box)
    {
        var (amount, state) = OfferFigures.Budget(_before, _after);
        if (state == OfferFigures.Left.Fits) return;
        var r = Row(box);
        r.style.marginTop = 6; r.style.marginLeft = 10; r.style.marginRight = 10; r.style.alignItems = Align.Center;
        bool frees = state == OfferFigures.Left.Frees;
        Words_(r, frees ? new[] { ($"Frees {amount}", true), (" of the wage budget", false) } : new[] { ($"{amount} over", true), (" the wage budget", false) }, frees ? Good : Bad);
    }

    private static void Words_(VisualElement row, (string Text, bool Strong)[] words, Color? strong = null)
    {
        foreach (var (text, s) in words)
        {
            // a label drops the space at its end: it goes into the margin
            var l = Lbl(row, text.Trim(), 13, s ? strong ?? Text : Muted, s);
            if (text.StartsWith(" ")) l.style.marginLeft = 4;
            if (text.EndsWith(" ")) l.style.marginRight = 4;
            l.style.flexShrink = 0; l.style.whiteSpace = WhiteSpace.NoWrap;
        }
    }

    // ---- notes in FM's rows -------------------------------------------------------------------------------------------------------

    // They stand at one line down the page, between a row's name and its field. The row is FM's: a note lies over it, takes no
    // room and no clicks (but for the value line, which has a tip).
    private sealed class RowNote { public VisualElement Box; public string Shown = "", Name = ""; public float Ends; }
    private static readonly Dictionary<IntPtr, RowNote> NotesOn = new();
    private static readonly HashSet<IntPtr> Noted = new();

    private static float NoteAt => _kind == Kind.Transfer ? 340f : 400f;   // from the start of the row's name

    private static void Notes()
    {
        Noted.Clear();
        if (_kind == Kind.Transfer) { if (!_loan) TransferNotes(); }
        else if (Offered) ContractNotes();
        foreach (var kv in NotesOn) if (!Noted.Contains(kv.Key) && kv.Value.Box != null) { kv.Value.Box.RemoveFromHierarchy(); kv.Value.Box = null; kv.Value.Shown = ""; }
    }

    private static void Say(Term t, string key, Action<VisualElement> draw)
    {
        if (t == null || key == "") return;
        var ptr = t.Row.Pointer;
        if (!NotesOn.TryGetValue(ptr, out var n)) NotesOn[ptr] = n = new RowNote();
        string name = t.Name.text ?? "";
        var at = t.Name.worldBound;
        float left = at.x - t.Row.worldBound.x;
        if (float.IsNaN(left) || at.width < 1) return;
        if (name != n.Name) { n.Name = name; n.Ends = t.Name.MeasureTextSize(Clean(name), 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x; }
        if (n.Ends + 16 > NoteAt) return;   // a long name (another language): no room beside it
        Noted.Add(ptr);
        if (n.Box != null && n.Shown == key && n.Box.panel != null) return;
        bool late = n.Box == null && !Hidden;
        n.Box?.RemoveFromHierarchy();
        var b = n.Box = new VisualElement { name = "olr-neg-note", pickingMode = PickingMode.Ignore };
        var s = b.style;
        s.position = Position.Absolute; s.top = 0; s.bottom = 0; s.left = left + NoteAt; s.flexDirection = FlexDirection.Row; s.alignItems = Align.Center;
        draw(b);
        t.Row.hierarchy.Add(b);
        n.Shown = key;
        if (late) Fade.In(b, 0.14f);
    }

    private static void ContractNotes()
    {
        if (OfferFigures.Change(_now, _wage) is { Length: > 0 } less) Say(Fixed("wage-term"), less, b => Words_(b, new[] { (less, true), (less.StartsWith("The same") ? "" : " than now", false) }));
        if (OfferFigures.Longer(_length, _end) is { Length: > 0 } more) Say(Fixed("contract-length-term"), more, b => Words_(b, new[] { (more, true), (" than the present contract", false) }));
        double rise = OfferFigures.Percent(_rise);
        if (double.IsNaN(rise) || rise <= 0 || !OfferFigures.Money(_wage, out var wage, out var unit) || !OfferFigures.Length(_length, out int from, out int to)) return;
        var last = OfferFigures.Seasons(wage, rise, from, to).LastOrDefault();
        if (string.IsNullOrEmpty(last.Season)) return;
        string amount = $"{OfferFigures.Short(last.Weekly, OfferFigures.Sign(_wage))} {OfferFigures.Period(unit)}".Trim();
        Say(List("add-on-list").FirstOrDefault(t => OfferFigures.BarePercent(t.Chosen)), amount + last.Season, b => Words_(b, new[] { (amount, true), (" by " + last.Season, false) }));
    }

    private static void TransferNotes()
    {
        var terms = List("transfer-base-clauses-list").ToList();
        if (OfferFigures.Range(_value, out double lo, out double hi))
        {
            string sign = OfferFigures.Sign(_value), range = lo == hi ? OfferFigures.Short(lo, sign) : $"{OfferFigures.Short(lo, sign)} to {OfferFigures.Short(hi, sign)}";
            Say(terms.FirstOrDefault(t => t.Amount != ""), $"{range}|{_fee}|{_budget}", b => { Words_(b, new[] { (range, true), (" value", false) }); ValueLine(b, lo, hi, range); });
        }
        if (_window != "") Say(terms.FirstOrDefault(t => t.Amount == "" && t.Chosen != ""), _window, b => Words_(b, new[] { ("The next window opens on ", false), (_window, true) }));
        foreach (var t in List("fees-list"))
            if (OfferFigures.InAll(t.Chosen, t.Amount) is { Length: > 0 } sum) { string many = t.Chosen; Say(t, sum + many, b => Words_(b, new[] { (sum, true), ($" in all, for {many}", false) })); }
    }

    private const float ValueW = 150f;
    // from nothing to a round figure: the value's range, our budget as a tick, the fee as a dot
    private static void ValueLine(VisualElement parent, double lo, double hi, string range)
    {
        bool fee = OfferFigures.Money(_fee, out double f, out _), budget = OfferFigures.Money(_budget, out double b, out _) && b > 0;
        double most = Math.Max(hi, fee ? f : 0);
        budget &= b <= most * 1.6;   // one far beyond the fee would squeeze the rest to the left
        double end = OfferFigures.AxisTop(Math.Max(most, budget ? b : 0));
        float X(double v) => (float)(v / end) * ValueW;
        var line = new VisualElement();
        line.style.width = ValueW; line.style.height = 20; line.style.marginLeft = 16; line.style.flexShrink = 0;
        void Bit(float x, float w, float h, Color c, float r)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            var s = e.style;
            s.position = Position.Absolute; s.left = x; s.width = w; s.height = h; s.top = 10 - h / 2; s.backgroundColor = c;
            Radius(e, r);
            line.Add(e);
        }
        Bit(0, ValueW, 4, Track, 2);
        Bit(X(lo), Mathf.Max(X(hi) - X(lo), 3), 4, Range, 2);
        if (budget) Bit(X(b) - 1, 2, 12, Color.white, 0);
        if (fee) Bit(Mathf.Clamp(X(f) - 4, 0, ValueW - 8), 8, 8, Pop, 4);
        parent.Add(line);
        string sign = OfferFigures.Sign(_value);
        Tip.Add(line, (mouse, area) =>
        {
            var i = new Tip.Info { Title = "Fee against value", Accent = Heading };
            if (OfferFigures.Money(_fee, out double x, out _)) i.Row("Fee offered", OfferFigures.Short(x, sign), Pop);
            i.Row("Transfer value", range);
            if (OfferFigures.Money(_budget, out double y, out _)) i.Row("Your transfer budget", OfferFigures.Short(y, sign));
            return i;
        });
    }
}
