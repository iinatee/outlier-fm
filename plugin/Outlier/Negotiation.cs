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

// Contract and transfer talks (the design the owner picked on 22 Dec 2026: "this tidied version of FM's own page", and v6 of 19:04
// after "more analysis and a better idea about whether the transfer offer is worth it"). The page is FM's; its look is in the
// templates and the skin (negotiation.py, negotiation.uss). Outlier fills these places in it:
//  * under the offer, side by side: the player beside ours of the position (a staff member: beside ours in the job), and
//    "Deal Assessment" or "Promises Assessment", a verdict with what it comes from (DealRule);
//  * the player's key figures over them, where the terms leave the room for it; on the page of terms in the player's report;
//  * small notes in FM's own rows: the player's value before the fee, the wage against the present one, how much longer the
//    contract is, what a yearly rise comes to, what a bonus per appearance comes to in all, when the window opens; "None yet"
//    beside the heading of a list without a term;
//  * under each budget, and beside what a transfer costs, what this deal leaves of it (BudgetRule.cs);
//  * the data score, the average rating and the minutes in the player's report.
// Their room is part of FM's page from its first frame, so nothing moves when they are filled.
//
// A loan has no squad table: its terms need the whole page (negotiation.py keeps the place on the transfer page only).
//
// The page stays out of sight until FM's cards and fields and these places are filled and nothing on it moves any more, then
// fades in once (Fade.Whole). So does every page after the first: the terms after the promises, a loan after a transfer (PageTurn,
// 0.12; until then they were laid out in view: "Negotiations jitter in", the owner 23 Dec 03:22). What comes later than that fades in
// by itself. The squad's wages are read ahead, after each read of the squad; a player read for one page is there for the next.
//
// Read only. The terms are read off FM's own fields a few times a second, so everything follows the offer as it is changed;
// texts the page doesn't show are written by FM into hidden elements (olr-fig-*). The sums are OfferFigures. A fault takes
// the places away for the session. [Views] Negotiation.
internal static class Negotiation
{
    private const string Place = "olr-neg-squad", Over = "olr-neg-over", Frees = "olr-neg-frees", Score = "olr-neg-score";
    private const string Spent = "olr-neg-spent", AfterFee = "olr-nb-after-transfer", AfterWage = "olr-nb-after-wage", AfterRest = "olr-nb-after-rest";
    private const string RatingAt = "olr-np-rating", MinutesPlayed = "olr-np-minutes", FewAt = "olr-np-keys";
    // the longest a page is held by the clock, where screens aren't held by frames (Fade.Whole; PageReveal has that one's limits)
    private const float HoldCap = 0.45f;
    private static readonly string[] Panels = { "ContractNegotiationTool", "TransferOfferTool" };
    private static readonly string[] Pages = { "contract-promises-visible", "contract-negotiation-visible", "nonplayer-visible" };
    private static readonly string[] Sides = { "promises-state-speakto-visible", "negotiation-state-speakto-visible" };   // who you talk to, beside them
    private static readonly string[] Offers = { "transfer-offer-contents-visible", "loan-offer-contents-visible" };

    private enum Kind { Contract, Promises, Staff, Transfer }

    private static Color Bad => Hex(Olr.BadText); private static Color Good => Hex(Olr.GoodText);

    // ---- one place on the page: what it shows as text (Key; null: not known yet), drawn when that changes
    private sealed class Part
    {
        public VisualElement Box;
        public Func<string> Key;
        public Action<VisualElement> Draw;
        public string Shown;
        public bool Keeps;   // draws into what is there itself (the table)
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
        public Answers Asks;
        public bool Faced;                // the picture was asked for
        public float At, Ready;
        public readonly double[] StarHalves = { double.NaN, double.NaN, double.NaN, double.NaN };   // now: least, most; one day: least, most
        public DealRule.Stars Stars => new(StarHalves[0], StarHalves[1]);
        public DealRule.Stars OneDay => new(StarHalves[2], StarHalves[3]);
        public float[] Attrs;          // a staff member's measures, for every department (Staff.Depts, in order)
        public string Id => Faces.Id(Raw, Name);
        public float Minutes => Values == null ? float.NaN : Values[League.Measures.Length + 1];
    }

    private sealed class Pay
    {
        public string Name = "", Raw = "", Unique = "", Wage = "", Status = "";
        public readonly double[] StarHalves = { double.NaN, double.NaN };
        public DealRule.Stars Stars => new(StarHalves[0], StarHalves[1]);
        public Il2CppSystem.Object Obj;
        public int Asked, Got;
    }

    private static VisualElement _panel, _held, _place, _terms, _grid;   // FM's panel; what is held out of sight; our table's place, FM's offer round it, the page's cards
    private static PageTurn _turn;            // which of the panel's pages FM shows
    private static VisualElement[] _sheets;   // those pages, then the side parts; null: not found yet
    private static bool[] _dark;              // which of them are kept at no opacity now
    private static VisualElement _sheet;      // the page turned to last; null: the panel's first
    private static float _sheetsAt;
    private static Kind _kind;
    private static bool _broken, _ready, _logged;
    private static readonly List<VisualElement> Places = new();
    private static readonly List<Part> Parts = new();
    private static readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> Handles = new(), PayHandles = new(), CrewHandles = new();
    private static float _next, _find, _openedAt = -10f, _shownAt, _placeAt;
    private static float _tall, _high;   // the height the skin keeps for the table; the height it has now
    private static bool _own;            // that height is Outlier's, not the skin's
    private static int _fit;             // on the page of terms: the rows its terms leave the table (0: not known)
    private static bool _one;            // the cards at the left are one panel (negotiation.py: 21:9, a player's talks)
    private static bool _slim;           // the page as FM lays it out (16:9): the cards at the left 312 wide, no room for a verdict beside the table
    private static VisualElement _keys, _table, _deal;   // in the place: the key figures over it, the table, the verdict (null on a narrow page)
    private static readonly DealView.Table Squad_ = new();
    private static bool _answered;   // enough is known of the player
    // places in cards FM may make later than Outlier's own: the name, what is under it, the part it gets
    private static readonly List<(string Name, VisualElement Under, Func<string> Key, Action<VisualElement> Draw)> Awaited = new();
    private static float _quick, _slow;   // until when the fields are read often; when the ones that don't change were last read
    private static readonly float[] Gate = new float[4];   // when each thing the page waits for was there first (GateNames)
    private static readonly string[] GateNames = { "Outlier's parts", "FM's fields", "FM's cards", "all still" };
    private static string _heldBy = "";
    private static int _notes;
    private static readonly Standstill Stand = new();
    private static List<Standstill.Spot> _seen;   // where everything was when the page came into view
    private static float _lit;                    // when that was
    private static int _looked, _shifts;          // the looks taken since, and how often something had moved
    private static int _frames;                   // that the page has been waited for

    private static Person _who;
    private static string _promisedBy = "", _promised = "";   // the playing time agreed on the promises page, for the contract page after it
    private static string _name = "", _status = "", _wage = "", _now = "", _end = "", _length = "", _rise = "", _before = "", _after = "";
    private static string _takes = "", _present = "", _funds = "", _fees = "", _left = "", _later = "", _keeps = "";   // FM's budget figures (Read)
    private static string _fee = "", _value = "", _budget = "", _cost = "", _total = "", _club = "", _window = "";
    private static string _bonus = "", _agent = "", _average = "", _nextTime = "";   // what is paid at once; FM's average wage for the playing time; the playing time promised for next season
    private static bool _loan, _buying;

    private static bool Offered => _kind is Kind.Contract or Kind.Staff;   // a wage is on offer; else the present one is shown

    private static void Note(string s) { if (_notes++ < 60) Out.Line("negotiation: " + s); }

    // ---- FM opens the page ------------------------------------------------------------------------------------------------

    // True when element is one of the two talks pages: it is held out of sight then, until it is complete.
    public static bool Opened(VisualElement element)
    {
        if (element == null) return false;
        var panel = Named(element, 0);
        for (var e = element.hierarchy.parent; panel == null && e != null; e = e.hierarchy.parent) if (Array.IndexOf(Panels, e.name) >= 0) panel = e;
        if (panel == null) return false;
        Places.Clear();
        Forget();
        _panel = panel;
        if (!Off) TalksWheel.Listen(panel);
        Begin();
        return Hold(0.16f, Inside(panel), element, panel);
    }

    // what is in the card, not the card: FM fades some of its panels itself, and one with an opacity of FM's can't be held
    private static VisualElement Inside(VisualElement panel) { try { return panel.Q("CardContent", (string)null); } catch { return null; } }

    // FM shows a contract's promises and its terms by turns on one panel, and a transfer or a loan. Asked every frame a panel is
    // open: a few reads. The pages FM doesn't show are kept dark, so that one is out of sight from its first frame, however long FM
    // takes over it, until it is complete.
    private static void Turns(float now)
    {
        if (_panel == null) return;
        if (_sheets == null && !Sheets(now)) return;
        int to = _turn.Look(Shows, now);
        for (int i = 0; i < _sheets.Length; i++)
        {
            if (_turn.Dark(i) == _dark[i]) continue;
            var o = _sheets[i].style.opacity.keyword;
            if (_dark[i]) _sheets[i].style.opacity = new StyleFloat(StyleKeyword.Null);
            else if (o == StyleKeyword.Null) _sheets[i].style.opacity = 0f;
            else continue;   // a fade of ours still has it: at the next look
            _dark[i] = !_dark[i];
        }
        if (to >= 0)
        {
            bool held = Hidden;   // it came while the panel itself is still out of sight
            _sheet = _sheets[to];
            try { ScreenTime.Opened(_sheet, "tab page"); } catch { }   // reading ahead waits meanwhile
            Begin();
            if (held) return;
            // a contract's pages have cards of their own at the left, and their own side part: all of it turns. A transfer's have the
            // offer alone
            if (_panel.name == Panels[1]) Hold(0.14f, _sheet); else Hold(0.14f, Inside(_panel), _panel);
            return;
        }
        for (int i = Pages.Length; i < _sheets.Length; i++) if (_turn.Came(i) && !Hidden) Fade.Reveal(_sheets[i], 0.12f);   // later than its page
    }

    private static readonly Func<int, bool> Shows = i => _sheets[i].style.display.value != DisplayStyle.None;

    // FM makes them with the panel, or a few frames after
    private static bool Sheets(float now)
    {
        if (now < _sheetsAt) return false;
        float open = now - _openedAt;
        _sheetsAt = now + (open < 1.5f ? 0f : 0.5f);
        bool offer = _panel.name == Panels[1];
        var names = offer ? Offers : Pages.Concat(Sides).ToArray();
        var found = new VisualElement[names.Length];
        for (int i = 0; i < names.Length; i++) if ((found[i] = _panel.Q(names[i], (string)null)) == null) return false;
        _sheets = found; _dark = new bool[found.Length];
        _turn = new PageTurn(offer ? Offers.Length : Pages.Length, offer ? 0 : Sides.Length);
        return true;
    }

    // nothing of the panel stays dark: it is another's now, or gone, or Outlier's part in it is off
    private static void LetGo()
    {
        if (_sheets != null)
            for (int i = 0; i < _sheets.Length; i++) if (_dark[i]) try { _sheets[i].style.opacity = new StyleFloat(StyleKeyword.Null); } catch { }
        _sheets = null; _dark = null; _turn = null; _sheet = null; _sheetsAt = 0;
    }
    private static void Forget() { LetGo(); _panel = _held = null; }

    private static bool Within(VisualElement e, VisualElement box)
    {
        for (var a = e; a != null; a = a.hierarchy.parent) if (a.Pointer == box.Pointer) return true;
        return false;
    }

    private static void Begin() { Drop(); if (!Off) AskSide(Time.realtimeSinceStartup); _openedAt = Time.realtimeSinceStartup; _next = _find = 0; }

    // the first of these that can be held out of sight, until the page is complete
    private static bool Hold(float dur, params VisualElement[] of)
    {
        _held = null; _heldBy = "nothing";
        if (Off) return false;
        foreach (var e in of)
        {
            if (e == null || !Fade.Whole(e, () => _ready, HoldCap, dur)) continue;
            _held = e; _heldBy = "#" + e.name;
            return true;
        }
        return false;
    }

    // something was changed from here (the scroll wheel): what follows from it is read at once
    public static void Poke() { _next = 0; _quick = Time.realtimeSinceStartup + 1.5f; }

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
        Drop(); Places.Clear(); Forget(); _kept = null;
        Pays = new(); Next.Clear(); PayAsk.Clear(); Fm.Release(PayHandles); _paysOf = -1; _payVer++;
        _us = _team = null; _sideAt = -99; _sideFor = -1;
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
        try { if (_panel.panel == null) return; } catch { Forget(); return; }
        if (_panel.Q(Place, (string)null) is not { } first) return;
        if (_panel.name == Panels[1]) { Notice(first); return; }
        foreach (var n in Pages) if (_panel.Q(n, (string)null)?.Q(Place, (string)null) is { } e) Notice(e);
    }

    private static void Drop()
    {
        Fm.Release(Handles);
        if (_who is { Ready: > 0, Attrs: null }) { _kept = _who; _keptAt = Time.realtimeSinceStartup; }
        foreach (var n in NotesOn.Values) try { n.Box?.RemoveFromHierarchy(); } catch { }
        foreach (var p in Parts) try { p.Box.Clear(); if (p.Box.name is AfterFee or AfterWage or AfterRest) DealView.AsItWas(p.Box); } catch { }
        try { if (_place != null) { _place.Clear(); _place.style.height = new StyleLength(StyleKeyword.Null); } } catch { }
        _keys = _table = _deal = null; Squad_.Forget(); Array.Clear(Gate, 0, Gate.Length); _slow = 0;
        NotesOn.Clear(); Parts.Clear(); Awaited.Clear(); Spots.Clear(); Rows.Clear(); Tights.Clear(); _tightsAt = 0; _loanAt = _loanOf = _loanCards = null; _loanLook = 0;
        _place = _terms = _grid = _staffCard = null; _tall = _high = 0; _own = _one = _slim = false; _fit = 0; _placeAt = 0; _room = _roomWas = float.NaN;
        _who = null; _ready = _logged = _answered = false; Stand.Clear(); _seen = null; _lit = 0; _looked = _shifts = _frames = 0; _last = null; Walk.Clear();
        _name = _status = _wage = _now = _end = _length = _rise = _before = _after = "";
        _fee = _value = _budget = _cost = _total = _club = _window = _job = _bonus = _agent = _average = _nextTime = "";
        _takes = _present = _funds = _fees = _left = _later = _keeps = ""; _wages = _spend = new();
        _loan = _buying = false; _dept = null; _deptOf = null; _rowsOf = _dealOf = _keysOf = null;
        _keysKey = _figured = _against = ""; _lines = 0; Figures.Clear();   // nobody else's figures on the next page
    }

    public static void Tick(float now)
    {
        if (Off) { Clear(now); return; }
        TalksWheel.Tick(now);
        try
        {
            AskPays(now);
            Turns(now);
            Find(now);
            if (Places.Count == 0) return;
            if (_kind == Kind.Staff && _place != null) AskCrew(now);
            // a tab of FM's took the transfer's page off: what came for it is looked for at once
            bool on = Seen(_place);
            if (_on && !on) { _next = 0; _quick = now + 1f; }
            _on = on;
            if (now < _next) return;
            // every frame until it is there, often while something is being changed, then a few times a second
            _next = _ready ? now + (now < _quick ? 0.05f : 0.2f) : now;
            if (!_ready) _frames++;
            var place = Shown();
            if (place == null) { Gone(now); return; }
            if (_place == null || _place.Pointer != place.Pointer) Mount(place, now);
            Read(now);
            if (_kind == Kind.Staff) FitStaffCard();
            _answered = WhoReady(now);
            float tall = _place.layout.height;
            if (!_own && tall > _tall) _tall = tall;
            if (_kind == Kind.Contract && _one && _tall > 1 && Mathf.Abs(_room - _roomWas) <= 0.5f) _fit = TalksRule.Fitting(tall, _room, TalksRule.Rows(_tall));
            // their picture is on its way while the page is still held; your own players' are there already (Faces.Yours)
            if (_who is { Faced: false, Raw: not "", Obj: not null } w) { w.Faced = true; Faces.Now(_place, w.Id, () => w.Obj); }
            bool all = DrawParts(now, out bool drawn);
            Notes();
            if (_slim) Tighten(now, _grid, !_ready);
            if (_ready) { After(now); return; }
            // complete: FM's fields and ours are filled, FM shows its cards, and a layout or two later everything is where it was
            bool Met(int i, bool there) { if (there && Gate[i] == 0) Gate[i] = now; return there; }
            if (drawn) Stand.Clear();
            // whether it stands still is looked at while FM's cards are still waited for (0.14): not one after the other
            bool filled = Met(0, all) & Met(1, Filled()), up = Met(2, CardsUp(_grid));
            bool still = filled && !drawn && Stand.Look(Survey());
            if (still && up && Met(3, true) || now - _openedAt > 2.5f) { Done(now); Log(now); }
        }
        catch (Exception e)
        {
            _broken = true;
            try { Drop(); } catch { }
            LetGo();         // nor dark
            _ready = true;   // nothing stays held
            Out.Line("negotiation: off for this session: " + Hover.FirstLine(e.ToString()));
        }
    }

    // Outlier's parts whose content is new. True when all of them are there
    private static bool DrawParts(float now, out bool drawn)
    {
        for (int i = Awaited.Count - 1; i >= 0; i--)
            if (Spot(Awaited[i].Under, Awaited[i].Name) is { } box) { Part_(box, Awaited[i].Key, Awaited[i].Draw); Awaited.RemoveAt(i); }
        bool all = true;
        drawn = false;
        foreach (var a in Awaited) all &= !TalksRule.Waits(a.Name == Spent, _answered, Ours, now - _openedAt);
        foreach (var p in Parts)
        {
            string k = p.Key();
            if (k == null) { all = false; continue; }
            if (k == p.Shown) continue;
            bool late = p.Shown == null && !Hidden;
            BlackBox.Made("negotiation");
            if (!p.Keeps) p.Box.Clear();
            p.Draw(p.Box);
            p.Shown = k; drawn = true;
            _quick = now + 1.5f;
            if (late && p.Box.hierarchy.childCount > 0) Fade.Reveal(p.Box.hierarchy[0], 0.12f);
        }
        return all;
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
        catch { Forget(); Places.Clear(); }
        if (_sheets != null) LetGo();
    }

    private static void Done(float now) { _ready = true; _shownAt = now; _quick = now + 1.5f; }

    // Where everything a layout can move is: the page's cards and what is in them, FM's terms, Outlier's parts. The first MostSpots of
    // them by depth: the cards' own rows, not each word's box. Looked at only while the page is out of sight, and four times after.
    private const int MostSpots = 220;
    private static readonly List<VisualElement> Walk = new();
    private static readonly HashSet<long> Known = new();
    private static List<Standstill.Spot> Survey()
    {
        var at = new List<Standstill.Spot>(MostSpots + 40);
        Known.Clear();   // the terms' rows and Outlier's parts are among the cards too, down to MostSpots
        void Add(VisualElement e, Rect b) { long id = e.Pointer.ToInt64(); if (Known.Add(id)) at.Add(new Standstill.Spot(id, b.x, b.y, b.width, b.height)); }
        Walk.Clear();
        if (_grid != null) Walk.Add(_grid);
        for (int i = 0; i < Walk.Count && i < MostSpots; i++)
        {
            var e = Walk[i];
            Add(e, e.worldBound);
            for (int k = 0, n = e.hierarchy.childCount; k < n && Walk.Count < MostSpots; k++)
            {
                var c = e.hierarchy[k];
                var b = c.layout;
                if (b.width > 1 && b.height > 1 && c.style.display.value != DisplayStyle.None) Walk.Add(c);
            }
        }
        foreach (var t in Rows.Values) if (t.Row is { } r && r.worldBound is { width: > 1 } b) Add(r, b);
        foreach (var p in Parts) if (p.Box.worldBound is { width: > 1 } b) Add(p.Box, b);
        return at;
    }

    // For the log: did anything move once the page was in view? Looked at when it comes, and at these times after.
    private static readonly float[] Looks = { 0.12f, 0.35f, 0.7f, 1.4f };
    private static void After(float now)
    {
        if (_looked >= Looks.Length) return;
        if (_seen == null)
        {
            _next = now;
            if (!Hidden) { _lit = now; _seen = Survey(); }
            return;
        }
        if (now - _lit < Looks[_looked]) return;
        _looked++;
        var s = Survey();
        var c = Standstill.Between(_seen, s);
        if (c.Any)
        {
            string What(long id) { foreach (var e in Walk) if (e.Pointer.ToInt64() == id) return $"#{e.name} in #{e.hierarchy.parent?.name}"; return "a term's row or a part"; }
            static string At(Standstill.Spot p) => $"{p.X:0},{p.Y:0} {p.W:0}x{p.H:0}";
            if (_shifts++ < 2) Note($"{(now - _lit) * 1000:0} ms after the page came into view: {c.Moved} moved, {c.Came} came, {c.Went} went; first {What(c.To.Id)}{(c.Moved > 0 ? " " + At(c.From) + " ->" : "")} {At(c.To)}");
            _seen = s;
        }
        if (_looked == Looks.Length) Note($"in view {(_lit - _openedAt) * 1000:0} ms after it opened; " + (_shifts == 0 ? "nothing on it moved after that" : $"something moved {_shifts} times after that (or was changed by hand)") + $"; {s.Count} places looked at");
    }

    // FM makes a page's cards over some frames and keeps the page and each card at no opacity until they are there. A card FM
    // has taken off the page altogether is waited for a few frames only, and what Outlier itself keeps out of sight not at all
    // (TalksRule.WaitedFor).
    private static bool CardsUp(VisualElement e, int depth = 0)
    {
        if (e == null || depth > 16) return true;
        bool faint = Faint(e), off = e.style.display.value == DisplayStyle.None;
        if (faint && TalksRule.WaitedFor(true, off, Hides(e), _frames, Time.realtimeSinceStartup - _openedAt)) { _last = e; return false; }
        if (off) return true;
        if (e.ClassListContains("grid-element--Block")) return true;
        for (int i = 0; i < e.hierarchy.childCount; i++) if (!CardsUp(e.hierarchy[i], depth + 1)) return false;
        return true;
    }

    private static bool Faint(VisualElement e) { var o = e.style.opacity; return o.keyword == StyleKeyword.Undefined && o.value < 0.99f; }
    private static VisualElement _last;   // the card FM showed last, for the log

    // held back or kept dark by Outlier (Hold, Turns)
    private static bool Hides(VisualElement e)
    {
        if (_held != null && e.Pointer == _held.Pointer) return true;
        for (int i = 0; _sheets != null && i < _sheets.Length; i++) if (_dark[i] && _sheets[i].Pointer == e.Pointer) return true;
        return false;
    }

    // for the log: FM keeps a tab's page at no opacity until it holds it for complete; is the one in view there?
    private static string Tab()
    {
        if (Spot(_terms, "TabsContent") is not { } tabs) return "";
        for (int i = 0; i < tabs.hierarchy.childCount; i++)
            if (tabs.hierarchy[i] is { } t && t.style.display.value != DisplayStyle.None && Faint(t)) return $", the terms still at {t.style.opacity.value:0.00}";
        return ", the terms in view";
    }

    // the page isn't there (yet, or any more), or it is a loan's
    private static void Gone(float now)
    {
        if (_panel != null && _panel.name == Panels[1] && Loan(now) is { } loan)
        {
            bool facts = LoanFacts(loan, now);
            if (_ready) { After(now); return; }
            // it is complete when FM's rows are there and lie still; the two facts of ours aren't waited for long
            bool there = (facts || now - _openedAt > 0.8f) && Spot(loan, "unity-content-container") is { } rows && rows.worldBound.height > 100 && CardsUp(_grid);
            if (there && Stand.Look(Survey()) || now - _openedAt > 2.5f) { Done(now); Note($"Loan complete after {(now - _openedAt) * 1000:0} ms; held {_heldBy}"); }
            return;
        }
        // hidden by FM's own tabs: it is as it was when they come back
        try { if ((_place ?? _terms) is { } was && was.panel == null) Drop(); } catch { Drop(); }   // (_terms alone: a loan's)
        if (now - _openedAt < 3f) return;
        _next = now + (now < _quick ? 0.03f : 0.2f);
        try { if (_panel != null && _panel.panel == null) Forget(); } catch { Forget(); }
    }

    // The loan's rows on show. FM has a second set of cards, with an offer of its own, for a player of yours who is offered on loan
    // (TransferOfferTool, IsLoanOut): the transfer's stays beside it, hidden, and is the one found first.
    private static VisualElement Loan(float now)
    {
        const string rows = "loan-offer-scroll";
        if (Seen(_loanAt) && _loanAt.panel != null) return _loanAt;
        if (Spot(_panel, rows) is not { } first) return null;
        if (Seen(first)) return _loanAt = first;
        if (now < _loanLook) return null;
        _loanLook = now + (now < _quick ? 0.03f : 0.5f);
        for (VisualElement e = first, up; e.Pointer != _panel.Pointer && (up = e.hierarchy.parent) != null; e = up)
            for (int i = 0; i < up.hierarchy.childCount; i++)
                if (up.hierarchy[i] is { } o && o.Pointer != e.Pointer && o.Q(rows, (string)null) is { } other && Seen(other)) return _loanAt = other;
        return null;
    }
    private static VisualElement _loanAt, _loanOf, _loanCards;   // its rows; those whose cards are being filled, and what holds these cards
    private static float _loanLook, _loanSince;
    private static bool _on;   // our table's place was in sight at the last frame

    // A loan's page has no place for the table, so nothing is mounted on it. The two facts of Outlier's in the player's card beside it
    // are filled all the same: they were an empty line there (run of 0.48.2, 28 Dec 2026). True when both are there
    private static bool LoanFacts(VisualElement loan, float now)
    {
        if (_loanOf == null || _loanOf.Pointer != loan.Pointer)
        {
            // the cards beside these rows: the first thing round them that has the player's card in it too. Not there yet (FM makes a card
            // over some frames) when that is what holds both sets: the card in it is the transfer's then
            var cards = loan.hierarchy.parent;
            while (cards != null && cards.Q(Score, (string)null) == null) cards = cards.Pointer == _panel.Pointer ? null : cards.hierarchy.parent;
            for (var e = loan; e != null && cards != null; e = e.Pointer == cards.Pointer ? null : e.hierarchy.parent) if (e.TryCast<MultiGridLayoutElement>() != null) cards = null;
            if (cards == null) return false;
            if (_grid == null)
            {
                for (var e = loan; e != null && _terms == null; e = e.hierarchy.parent) if (e.ClassListContains("olr-neg-on")) _terms = e;
                if (_terms == null || _panel.Q((string)null, "olr-neg-tool") is not { } tool) return true;
                _grid = cards; _kind = Kind.Transfer; _loan = true;
                _one = tool.ClassListContains("olr-neg-one"); _slim = !_one;
            }
            // (else the player is known from the transfer's page, which stays as it is)
            _loanOf = loan; _loanCards = cards; _loanSince = now; _quick = now + 1.5f;
            CardFacts(cards);
        }
        ReadWho(now);
        if (_who == null) return false;
        _answered = WhoReady(now);
        if (_who.Values != null) _who.Pool = OtherLeagues.For(_who.Whose, _who.T);
        bool all = DrawParts(now, out bool drawn);
        if (drawn) Stand.Clear();
        bool making = now - _loanSince < 0.5f;
        if (making) _next = now;
        if (_slim) Tighten(now, _loanCards, making);
        return all;
    }

    private static VisualElement Shown()
    {
        if (_place != null && _place.panel != null && _place.worldBound.width > 1) return _place;
        // (the page that was left keeps its size until FM has laid the panel out again)
        foreach (var p in Places) if (p.panel != null && p.worldBound.width > 1 && (_sheet == null || Within(p, _sheet))) return p;
        return null;
    }

    private static void Mount(VisualElement place, float now)
    {
        BlackBox.Made("negotiation");
        Drop();
        _place = place;
        if (now - _openedAt > 2.5f) _openedAt = now;   // it wasn't seen opening
        _placeAt = now;
        _kind = place.ClassListContains("olr-neg-squad-transfer") ? Kind.Transfer : Kind.Contract;
        for (var e = place; e != null; e = e.hierarchy.parent)
        {
            if (_terms == null && e.ClassListContains("olr-neg-on")) _terms = e;
            if (_grid == null && e.ClassListContains("olr-neg-tool")) _grid = e;
            if (e.name == Pages[0]) _kind = Kind.Promises;
            if (e.name == Pages[2]) { _kind = Kind.Staff; break; }
        }
        _terms ??= place; _grid ??= _terms;
        _one = _grid.ClassListContains("olr-neg-one");
        if (_panel == null) TalksWheel.Listen(_grid);   // the page wasn't seen opening
        // the table and the verdict side by side; on a narrow page (16:9) the table has the place to itself
        float wide = _place.layout.width;
        _slim = !_one && wide < TalksRule.Wide;
        var foot = Row(_place);
        foot.style.flexGrow = 1;
        _table = new VisualElement();
        _table.style.flexGrow = 1; _table.style.flexBasis = 0; _table.style.minWidth = 0;
        foot.Add(_table);
        if (_kind == Kind.Staff) Part_(_table, CrewKey, CrewDraw);
        else
        {
            Part_(_table, TableKey, TableDraw);
            if (wide >= TalksRule.Wide)
            {
                var line = Divider(foot, TalksRule.Apart);
                line.style.marginTop = 10;
                _deal = new VisualElement();
                _deal.style.width = TalksRule.Panel(wide); _deal.style.flexShrink = 0;
                foot.Add(_deal);
                Part_(_deal, DealKey, DealDraw);
                _keys = new VisualElement { name = "olr-neg-keys", pickingMode = PickingMode.Ignore };   // it lies over FM's page
                var s = _keys.style;
                s.position = Position.Absolute; s.left = 0; s.right = 0;
                _place.Add(_keys);
                if (!(_one && _kind == Kind.Contract)) Part_(_keys, KeysKey, KeysDraw);
            }
            CardFacts(_grid);
            if (_kind != Kind.Transfer && _one)
            {
                Awaited.Add((MinutesPlayed, _grid, () => _answered ? $"{_who.Minutes}|{Played}" : null, box => DealView.Fact(box, "Minutes", F(_who.Minutes, "#,0"), _who.Minutes > 0 ? Text : Muted, Played)));
                if (_kind == Kind.Contract) Awaited.Add((FewAt, _grid, FewKey, FewDraw));
            }
        }
        foreach (var p in Parts) p.Keeps = p.Box.Pointer == _table.Pointer;
        if (_kind == Kind.Transfer)
        {
            Awaited.Add((Over, _terms, OverKey, OverDraw));
            // one line, two halves, on a transfer always: the amounts would jump to the middle with the first fee
            if (_one)
            {
                Awaited.Add((AfterFee, _grid, () => _spend.Key + Halves, box => DealView.Budget(box, _spend, DealView.Place.First, Halves, SpendTip, Bad, Good)));
                Awaited.Add((AfterWage, _grid, () => _wages.Key + Halves, box => DealView.Budget(box, _wages, DealView.Place.Second, Halves, WagesTip, Bad, Good)));
                Awaited.Add((AfterRest, _grid, () => $"{Halves}", box => DealView.Budget(box, null, DealView.Place.Rest, Halves, null, Bad, Good)));
            }
            else
            {
                Awaited.Add((AfterFee, _grid, () => _spend.Key + Halves, box => DealView.Budget(box, _spend, Halves, SpendTip, Bad, Good)));
                Awaited.Add((AfterWage, _grid, () => _wages.Key + Halves, box => DealView.Budget(box, _wages, Halves, WagesTip, Bad, Good)));
                Awaited.Add((AfterRest, _grid, () => $"{Halves}", box => DealView.Budget(box, null, Halves, null, Bad, Good)));
            }
        }
        else if (_kind != Kind.Promises)
        {
            Awaited.Add((Frees, _grid, () => _wages.Key + Ours, WageDraw));
            Awaited.Add((Spent, _grid, () => _spend.Key + _left, FeeDraw));
        }
    }

    // the two facts in the player's card that are Outlier's
    private static void CardFacts(VisualElement cards)
    {
        Awaited.Add((Score, cards, ScoreKey, ScoreDraw));
        if (_kind == Kind.Transfer || _one)
            Awaited.Add((RatingAt, cards, () => _answered ? $"{_who.Rating}|{Scale.Version}" : null,
                box => DealView.Fact(box, "Average Rating", _who.Rating > 0 ? F(_who.Rating, "0.00") : "-", _who.Rating > 0 ? RatingCol(_who.Rating) : Muted, "", _who.Rating > 0)));
    }

    // FM's cards at 16:9 are 312 wide: a name, a club or a fact too long for its line there is written smaller, not cut
    private sealed class Tight { public TextElement Te; public string Text; public float Full, Room; public bool Small; }
    private static readonly Dictionary<IntPtr, Tight> Tights = new();
    private static readonly string[] Lines = { "olr-neg-band", "olr-nr-band", "olr-neg-facts" };
    private static float _tightsAt;

    private static void Tighten(float now, VisualElement cards, bool making)
    {
        // FM makes a card over some frames
        if (making || now >= _tightsAt)
        {
            _tightsAt = now + 1f;
            foreach (var gone in Tights.Where(t => t.Value.Te.panel == null).Select(t => t.Key).ToList()) Tights.Remove(gone);   // Outlier's own, drawn anew
            foreach (var c in Lines) if (cards.Q((string)null, c) is { } box) Texts(box, 0);
        }
        foreach (var t in Tights.Values)
        {
            var te = t.Te;
            string text = te.text ?? "";
            float room = te.layout.width, at = te.resolvedStyle.fontSize;
            if (text == "" || !(room > 1f) || !(at > 0f) || text == t.Text && Mathf.Abs(room - t.Room) < 0.5f) continue;
            if (t.Full == 0f) t.Full = at;
            bool other = text != t.Text && t.Small;
            t.Text = text; t.Room = room;
            // another text: at its own size first, and measured once it stands so
            if (other) { te.style.fontSize = new StyleLength(StyleKeyword.Null); t.Small = false; t.Room = 0f; continue; }
            if (te.resolvedStyle.whiteSpace != WhiteSpace.NoWrap) continue;
            float need = te.MeasureTextSize(Clean(text), 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x;
            if (need <= room + 0.5f) continue;
            te.style.fontSize = TalksRule.Smaller(t.Full, at, need, room); t.Small = true;
        }
    }

    private static void Texts(VisualElement e, int depth)
    {
        if (depth > 24 || e.style.display.value == DisplayStyle.None) return;
        if (e.TryCast<TextElement>() is { } te && !Tights.ContainsKey(te.Pointer)) Tights[te.Pointer] = new Tight { Te = te };
        for (int i = 0; i < e.hierarchy.childCount; i++) Texts(e.hierarchy[i], depth + 1);
    }

    // FM's staff card at the lower left of a staff member's contract makes the three departments and the responsibilities equally high,
    // and the responsibilities need more: their heading lay over the line under it (test run of 0.48.0, 28 Dec 2026). Now they are as
    // high as what is in them. The card's height stays, less a little between a department's two lines, for the lower rows of FM's page.
    private static VisualElement _staffCard;
    private static void FitStaffCard()
    {
        if (Spot(_grid, "AllStaffLarge") is not { } card || card.Pointer == _staffCard?.Pointer) return;
        if (Spot(card, "ResponsibilitiesSection") is not { } last || last.hierarchy.parent is not { } list) return;
        _staffCard = card;
        static bool Line(VisualElement e) => e.name?.StartsWith("layout-divider", StringComparison.Ordinal) == true;
        static void Whole(VisualElement e) { e.style.flexGrow = 0; e.style.flexShrink = 0; e.style.flexBasis = new StyleLength(StyleKeyword.Auto); }
        for (int i = 0; i < list.hierarchy.childCount; i++)
        {
            var k = list.hierarchy[i];
            if (!Line(k) && k.Pointer != last.Pointer && k.hierarchy.childCount > 1) k.hierarchy[0].style.marginBottom = 5;
        }
        Whole(last);
        for (int i = 0; i < last.hierarchy.childCount; i++) if (!Line(last.hierarchy[i])) Whole(last.hierarchy[i]);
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
        Note($"{_kind} complete after {(now - _openedAt) * 1000:0} ms, {_frames} frames: wage {_wage}, now {_now}, ends {_end}, length {_length}, rise {_rise}, status {_status}, budget {_before}, takes {_takes}, present {_present} -> {(_wages.Known ? (_wages.Over ? "over by " : "") + _wages.ThenText : "not known")} (FM's {_after}); transfer budget {_funds}, takes {_fees}, later {_later} -> {(_spend.Known ? (_spend.Over ? "over by " : "") + _spend.ThenText : "not known")} (FM's {_left}), share of sales kept {_keeps}; fee {_fee}, value {_value}, our budget {_budget}, cost {_cost}, window {_window}, loan {_loan}, buying {_buying}; {Pays.Count(p => p.Wage != "")} of {Pays.Count} wages; {_who?.Asks.Got ?? 0} of {_who?.Asks.Asked ?? 0} answers, missing {_who?.Asks.Missing()}; held {_heldBy}, place at {(_placeAt - _openedAt) * 1000:0} ms, who asked at {((_who?.At ?? 0) - _openedAt) * 1000:0}, enough at {((_who?.Ready ?? 0) - _openedAt) * 1000:0}; {string.Join(", ", GateNames.Select((n, i) => n + (Gate[i] == 0 ? " never" : $" {(Gate[i] - _openedAt) * 1000:0} ms")))}{(_last == null ? "" : $" (#{_last.name} last)")}{Tab()}; stars {_who?.Stars.Key} {_who?.OneDay.Key}, {Pays.Count(p => p.Stars.Known)} of the squad's, verdict {_verdict?.Word}, room over it {_room:0}, {People.Count} rows of {Room}, {Figures.Count} key figures; budgets card {Cards()}{(_kind == Kind.Staff ? $"; staff {_dept?.Key ?? "-"} {Crew.Count}" : "")}");
    }

    // what FM's own cards at the left make of it: the budgets it shows, and whether the playing time's window can be opened (FM greys
    // a card out when it can't)
    private static string Cards()
    {
        var said = Spot(_grid, AfterFee)?.hierarchy.parent?.hierarchy.parent is { } list ? TextsIn(list).Count(s => OfferFigures.Money(s, out _, out _)) + " amounts" : "none";
        if (_kind != Kind.Promises) return said;
        return said + (_grid.Q((string)null, "olr-np-mid")?.Q("layout-tile-interaction-button", (string)null) is { } e ? ", playing time " + (e.enabledInHierarchy ? "opens" : "can't be opened") : ", no playing time");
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

    // a text of our own that FM fills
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

    // whose talks these are, and what is asked about them
    private static void ReadWho(float now)
    {
        string name = Fig("olr-fig-name");
        if (name != "" && name != _name && !OfferFigures.Money(name, out _, out _)) { _name = name; if (!Out.Names) Out.AddPrivate(new[] { name }); AskWho(name, now); }
        if (_who != null && _who.T == null && _who.Values != null) { float p = _who.Values[League.Measures.Length]; if (!float.IsNaN(p) && !float.IsInfinity(p)) _who.T = League.For((int)p); }
    }

    private static void Read(float now)
    {
        ReadWho(now);
        bool slow = !_ready || now - _slow > 1f;   // what doesn't follow the offer
        if (slow) { _slow = now; _now = Fig("olr-fig-now"); _end = Fig("olr-fig-end"); _club = Fig("olr-fig-club"); }
        _roomWas = _room; _room = RoomOver();
        if (_kind == Kind.Transfer)
        {
            _wage = _now;
            _loan = On(Spot(_terms, "loan-offer-contents-visible"));
            _buying = !Ours && !On(Spot(_terms, "offer-to-clubs-visible"));
            _fee = _loan ? "" : List("transfer-base-clauses-list").Select(t => t.Amount).FirstOrDefault(a => a != "") ?? "";
            _cost = _loan ? "" : Cost("Text_TransferCostValue");
            _total = _loan ? "" : Cost("Text_TotalCostValue");
            if (slow) ReadTransfer();
            Budgets();
            return;
        }
        _before = Fig("olr-fig-before"); _after = Fig("olr-fig-after"); _takes = Fig("olr-fig-takes"); _present = Fig("olr-fig-present");
        _funds = Fig("olr-fig-funds"); _fees = Fig("olr-fig-fees"); _left = Fig("olr-fig-left"); _later = Fig("olr-fig-later");
        Budgets();
        if (slow) _value = Worth("tranfser-value");   // (FM's spelling)
        if (_kind == Kind.Promises)
        {
            _wage = _now;
            _status = OfferFigures.PlayingTime(Chosen(Fixed("playing-time-promise")));
            if (_status != "") { _promisedBy = _name; _promised = _status; }
            _nextTime = OfferFigures.PlayingTime(Chosen(List("future-playing-times-list").FirstOrDefault()));
            return;
        }
        _wage = Fixed("wage-term")?.Amount ?? "";
        _length = Fixed("contract-length-term")?.Chosen ?? "";
        if (_kind == Kind.Staff) { _status = Fixed("primary-job-term")?.Chosen ?? ""; if (_status == "") _status = _job; }
        else
        {
            if (_promisedBy == _name && _name != "") _status = _promised;
            _bonus = Fixed("loyalty-bonus-term")?.Amount ?? ""; _agent = Fixed("agent-fee-term")?.Amount ?? "";
            _average = Money(Fig("olr-fig-average"));
        }
        _rise = Rise()?.Chosen ?? "";
    }

    private static void ReadTransfer()
    {
        _value = Worth("TransferValueRow");
        _budget = _loan ? "" : Money(Fig("olr-fig-budget"));
        if (_buying && _budget == "") _budget = Money(Fig("olr-fig-budget-buyer"));
        _keeps = Ours ? Fig("olr-fig-keeps") : "";
        _window = "";
        foreach (var s in TextsIn(Spot(_grid, "comments-list"))) if (OfferFigures.WindowDate(s) is { Length: > 0 } d) { _window = d; break; }
    }

    // What the deal does to the two budgets. A transfer has no contract yet: it counts the present wage, and says so. A sale
    // gives the part of the fee the board lets the transfer budget keep, and the wage. A loan's costs aren't among these.
    private static BudgetRule.Impact _wages = new(), _spend = new();
    private static void Budgets()
    {
        // whose player it is isn't known before the squad is; a loan has its own costs
        if (_loan || !PaysReady) { _wages = new(); _spend = new(); return; }
        if (_kind != Kind.Transfer)
        {
            // one of ours: the present contract goes. When FM doesn't say what it takes nothing is shown, for it would be wrong
            _wages = BudgetRule.Of(_before, _takes, !Ours ? "" : _present == "" ? "?" : _present);
            _spend = Ours ? new() : BudgetRule.Of(_funds, _fees);
            return;
        }
        string wages = TextsIn(Spot(_grid, AfterWage)?.hierarchy.parent).FirstOrDefault(s => OfferFigures.Money(s, out _, out _)) ?? "";
        if (_buying) { _wages = BudgetRule.Of(wages, _now); _spend = BudgetRule.Of(_budget, _cost); }
        else if (!Ours) { _wages = new(); _spend = new(); }
        else { _wages = BudgetRule.Gain(wages, Amount(_now)); _spend = BudgetRule.Gain(_budget, Amount(_fee) * OfferFigures.Percent(_keeps) / 100); }
    }

    // the contract's yearly wage rise, among its clauses
    private static Term Rise() => List("add-on-list").FirstOrDefault(t => OfferFigures.YearlyRise(t.Name.text, t.Chosen));
    private static string Chosen(Term t) => t?.Chosen is { } s && s != "None Selected" ? s : "";
    private static string Cost(string name) => TextsIn(Spot(_terms, name)).FirstOrDefault(s => OfferFigures.Money(s, out _, out _)) ?? "";
    // the player's value, off FM's own card at the left
    private static string Worth(string row) => TextsIn(Spot(_grid, row)).FirstOrDefault(s => OfferFigures.Range(s, out _, out _)) ?? "";

    // The empty room between the last of FM's terms and Outlier's place, NaN while they are still being made. The key figures
    // stand in it if it is high enough; they are laid over it, so nothing moves.
    private static float _room = float.NaN, _roomWas = float.NaN;
    private static float RoomOver()
    {
        if (_keys == null) return float.NaN;
        float end = float.NaN;
        if (_kind == Kind.Transfer) { if (Spot(Spot(_terms, "transfer-offer-scroll"), "unity-content-container") is { } c && c.worldBound.height > 40) end = c.worldBound.yMax; }
        else if (Spot(_terms, "add-on-list") is { } list && list.worldBound.width > 1)
        {
            end = list.worldBound.y;
            if (Spot(list, "View") is { } view)
                for (int i = 0; i < view.hierarchy.childCount; i++) { var b = view.hierarchy[i].worldBound; if (b.width > 1 && b.height > 1) end = Mathf.Max(end, b.yMax); }
        }
        return _place.worldBound.y - end;
    }

    private static string Money(string s) => OfferFigures.Money(s, out _, out _) ? s : "";

    private static readonly string[] Ratings = { "SeasonStatsCombinedRow.AverageRating", "SeasonStatsSelectedCompetitionsData.AverageRating", "SeasonStats.AverageRating" };
    private static string _job = "";
    // FM's star ratings, in half stars: what the coaches and scouts make of the player beside our squad
    private static readonly string[] StarPaths = { "CurrentAbilityStarRange.MinValue", "CurrentAbilityStarRange.MaxValue", "PotentialAbilityStarRange.MinValue", "PotentialAbilityStarRange.MaxValue" };

    // Our manager and our team. FM never sends an ask for ability stars without both around it (tools/fm-names,
    // reference-contexts: a player is worth so many stars to a team), so in 0.10.15 and 0.10.16 no star was ever answered.
    private static TypedValue _us, _team;
    private static float _sideAt = -99;
    private static void AskSide(float now)
    {
        if (now - _sideAt < 2f) return;
        _sideAt = now;
        Fm.Once("game.GameCurrentManager", v => { if (v?.Get() != null) _us = Fm.Rewrap(v); });
        Fm.Once("game.GameCurrentManagerClubTeam", v => { if (v?.Get() != null) _team = Fm.Rewrap(v); });
    }

    // made anew for each reading: FM may have cleared one nothing is asked from any more
    private static Bindings.Key Side()
    {
        if (_us == null || _team == null) return default;
        try { return Fm.Place(null, ("team", _team), ("human", _us)); }
        catch (Exception e) { Note("no team to ask the stars for: " + Settings.FirstLine(e.Message)); return default; }
    }

    // The player's statistics, asked from FM as the comparison screen's are.
    private static Person _kept;     // the player of the page before this one, as read there
    private static float _keptAt;
    private static void AskWho(string name, float now)
    {
        Fm.Release(Handles);
        var fields = League.Fields;
        // the same player on the panel's next page: what was read for the page before stands, and is asked again only to follow it
        bool again = _kept != null && _kept.Name == name && _kind != Kind.Staff && now - _keptAt < 3f;
        var w = _who = again ? _kept : new Person { Name = name, Values = Enumerable.Repeat(float.NaN, fields.Length).ToArray() };
        w.At = now; w.Ready = again ? now : 0;
        _status = _job = "";
        string where = null;
        var from = Spot(_terms, "olr-neg-scope") ?? _place;
        var src = Fm.Context(from, "person", out where, true) ?? Fm.Context(_place ?? from, "player", out where, true);
        if (src == null) { Note("no player above the offer: no statistics"); return; }
        try { w.Obj = src.Get() ?? w.Obj; } catch { }
        // which of these FM answers at all is learned for the session, per kind of page (Answers): none of them is waited out
        w.Asks = new Answers("talks " + _kind);
        // counts: is it waited for? Not what FM has not answered once in five sessions of talks: it is taken if it comes
        void Q(string path, Action<TypedValue> sink, Bindings.Key scope = default, bool counts = true)
        {
            bool done = !counts, had = !again;
            if (counts) w.Asks.Sent(path);
            void Got() { if (done) return; done = true; w.Asks.In(path); }
            try { Handles.Add(Fm.Request(src, path, v =>
            {
                Got();
                if (!had && v?.Get() == null) return;   // FM's first word can be "nothing yet": not in place of what is known
                had = true;
                try { sink(v); } catch { }
            }, scope)); } catch { Got(); }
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
        if (!again) w.Whose = OtherLeagues.Ask(src, Handles);
        Q("UniqueId", v => w.Unique = Number(v));
        League.Asks(w.Values, (fi, what) => Q(what, v => { float x = (float)(Fm.Num(v) ?? double.NaN); w.Values[fi] = float.IsNaN(x) ? float.NegativeInfinity : x; }));
        Q("Age", v => w.Age = (float)(Fm.Num(v) ?? double.NaN));
        for (int i = 0; i < Ratings.Length; i++) { int ri = i; Q(Ratings[i], v => w.Rates[ri] = (float)(Fm.Num(v) ?? double.NaN), counts: Ratings[i] != "SeasonStats.AverageRating"); }
        var side = Side();
        if (side.IsValid()) for (int i = 0; i < StarPaths.Length; i++) { int si = i; Q(StarPaths[i], v => w.StarHalves[si] = Fm.Num(v) ?? double.NaN, side); }
        // the playing time on offer; without one, the present contract's
        if (_kind == Kind.Contract)
            foreach (var p in new[] { "ContractEditSession.agreedplayingtime.DisplayValue", "PreContractPromisesEditSession.agreedplayingtime.DisplayValue" })
                Q(p, v => { var s = Words(v); if (s != "" && _promisedBy != name) _status = s; }, counts: false);
        if (_kind != Kind.Promises) Q("FullContract.AgreedPlayingTime.DisplayValue", v => { var s = Words(v); if (_status == "" && s != "") _status = s; });
        if (_notes < 6) Note($"player from {where}: {w.Asks.Asked} asked{(again ? ", known from the page before" : "")}");
    }

    // a value's text, "" for a number or FM's name of a type
    private static string Words(TypedValue v)
    {
        string s = Fm.Text(v?.AsString() ?? "") ?? "";
        return s.Length is 0 or > 40 || s.StartsWith("FM.") || s.StartsWith("SI.") || s.StartsWith("Il2Cpp") || s.All(c => char.IsDigit(c) || c is '-' or '.') ? "" : s;
    }
    private static string Number(TypedValue v) { var s = v?.AsString() ?? ""; return s.Length is > 0 and < 21 && s.All(char.IsDigit) && s != "0" ? s : ""; }

    private const float Quiet = Answers.Quiet;
    private static bool WhoReady(float now)
    {
        if (_who?.Asks == null) return false;
        if (_who.Ready > 0) return true;
        // without the position there is no table to speak of
        bool enough = _who.Values == null ? _who.Asks.Got * 2 > _who.Asks.Asked : !float.IsNaN(_who.Values[League.Measures.Length]) && !float.IsNaN(_who.Values[League.Measures.Length + 1]);
        if (!_who.Asks.Settled(now, enough, 0.45f)) return false;
        _who.Ready = now;
        return true;
    }

    // ---- the squad's wages: read after each read of the squad, in quiet moments, page open or not ---------------------------

    private static List<Pay> Pays = new();          // the last complete reading
    private static readonly List<Pay> Next = new(); // the one under way
    private static readonly Queue<Pay> PayAsk = new();
    private static int _paysOf = -1, _payVer, _sideFor = -1;
    private static float _sideFrom;             // since when the wages wait for our team
    private static Bindings.Key _paySide;
    private static float _paysAt, _payChanged;

    private static void AskPays(float now)
    {
        if (Squad.Players.Count > 0 && PayAsk.Count == 0 && Next.Count == 0 && (_paysOf != Squad.Version || (_place != null && now - _paysAt > 120f)))
        {
            if (_us == null || _team == null) { AskSide(now); if (_sideFor != Squad.Version) { _sideFor = Squad.Version; _sideFrom = now; } if (now - _sideFrom < 1.5f) return; }
            _paysOf = Squad.Version; _paysAt = _payChanged = now;
            _paySide = Side();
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
            void Q(string path, Action<TypedValue> sink, bool needed = true, Bindings.Key scope = default)
            {
                bool done = !needed;
                if (needed) x.Asked++;
                try { PayHandles.Add(Fm.Request(src, path, v => { if (!done) { done = true; x.Got++; } _payChanged = Time.realtimeSinceStartup; try { sink(v); } catch { } }, scope)); } catch { if (needed) x.Got++; }
            }
            Q("FullContract.Wage.DisplayValue", v => { var s = Clean(v?.AsString()); if (OfferFigures.Money(s, out _, out _)) x.Wage = s; });
            Q("FullContract.AgreedPlayingTime.DisplayValue", v => { var s = Words(v); if (s != "") x.Status = s; });
            Q("UniqueId", v => x.Unique = Number(v), false);
            if (_paySide.IsValid()) for (int i = 0; i < 2; i++) { int si = i; Q(StarPaths[i], v => x.StarHalves[si] = Fm.Num(v) ?? double.NaN, false, _paySide); }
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
        public int Dept;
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

    private static Answers _crewIn = new("talks crew");
    // FM says a person's job only beside a team and who asks. Asked without them it never did (0.10.12 to 0.48.1): every job read "-",
    // the people with the same job weren't picked, and the table came 4 s after the page, as it waited for them.
    private static ClubAsk.Place _crewSide;

    private static void ForgetCrew() { _crewGen++; _crewAt = -1; Crew.Clear(); CrewAsk.Clear(); Fm.Release(CrewHandles); _crewSide = null; _dept = null; _deptOf = null; }

    private static void AskCrew(float now)
    {
        if (_crewAt >= 0 && now - _crewAt > 120f && now - _openedAt < 0.2f) ForgetCrew();   // read again for a new page, not under an open one
        if (_crewAt < 0)
        {
            _crewAt = _crewChanged = now; _lists = 0; _crewIn = new Answers("talks crew");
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
        if (CrewAsk.Count == 0 || _team == null && now - _crewAt < 1f || !Idle.Take(now, out long until)) return;
        bool first = true;
        while (CrewAsk.Count > 0 && (first || System.Diagnostics.Stopwatch.GetTimestamp() < until))
        {
            first = false;
            var (m, measures) = CrewAsk.Dequeue();
            var into = _crewIn;
            void Q(string path, Action<TypedValue> sink, ClubAsk.Place side = null)
            {
                bool done = false;
                into.Sent(path);
                void Got() { if (done) return; done = true; into.In(path); }
                try { CrewHandles.Add(Fm.Request(m.Src, path, v => { Got(); _crewChanged = Time.realtimeSinceStartup; try { sink(v); } catch { } }, side?.Key ?? default, side != null)); } catch { Got(); }
            }
            _crewChanged = now;
            if (measures)
            {
                var ms = Staff.Depts[m.Dept].Measures;
                for (int i = 0; i < ms.Length; i++) { int mi = i; Q(ms[i].Prop, v => { if (Fm.Num(v) is { } x && x >= 1 && x <= 20) m.Attrs[mi] = (float)x; }); }
                continue;
            }
            Q("Name", v => { var raw = v?.AsString() ?? ""; var s = Fm.Text(raw) ?? ""; if (s != "") { m.Name = s; m.Raw = raw; if (!Out.Names) Out.AddPrivate(new[] { s }); } });
            if (_team != null) _crewSide ??= ClubAsk.PlaceOf(null, _team, null, more: new[] { ("human", _us) });
            Q("JobString", v => { var s = Words(v); if (s != "") m.Job = s; }, _crewSide);
            Q("FullContract.Wage.DisplayValue", v => { var s = Clean(v?.AsString()); if (OfferFigures.Money(s, out _, out _)) m.Wage = s; });
        }
    }

    // What was asked is in, but for what FM leaves unanswered
    private static bool CrewIn(float now, float cap) => CrewAsk.Count == 0 && now - _crewChanged >= Quiet &&
        _crewIn.Settled(now, _dept == null ? Crew.Any(m => m.Wage != "") : Crew.All(m => m.Attrs == null) || Crew.Any(m => !float.IsNaN(m.Mean)), cap);

    // Everyone's job and wage is in; then the department of the job on offer, whose people's measures are asked.
    private static bool CrewReady(float now)
    {
        if (_crewAt < 0 || CrewAsk.Count > 0) return false;
        if (now - _crewAt < 5f && (_lists < Staff.Depts.Length || !CrewIn(now, 5f))) return false;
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

    // how many people fit in the place
    private static int Room => _fit > 0 ? _fit : TalksRule.Rows(_tall);

    // fewer rows than there is room for: the place closes up, as far as the verdict beside it allows, and the offer over it gets
    // the rest
    private static void Fit(int rows, int facts)
    {
        float full = _fit > 0 && _fit != TalksRule.Rows(_tall) ? TalksRule.Place(_fit) : _tall, h = TalksRule.Height(full, rows, facts);
        FitTo(float.IsNaN(h) ? full : h);
    }

    private static void FitTo(float high)
    {
        _high = high;
        _own = _high != _tall;
        _place.style.height = _own ? new StyleLength(_high) : new StyleLength(StyleKeyword.Null);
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
    private static readonly List<DealView.Entry> People = new();
    private static string _rowsOf, _rows = "", _title = "", _right = "", _nobody = "";

    // everything the table and the verdict come from
    private static string Sources(bool squad) =>
        $"{squad}|{_who.Id}|{_who.Pool?.League ?? "?"}|{Digest(_who.Values)}|{_who.Rating}|{_who.Age}|{_who.Stars.Key}{_who.OneDay.Key}|{_wage}|{_status}|{_club}|{Squad.Version}|{League.Reads}|{League.LensVersion}|{Scale.Version}|{_payVer}|{Room}";

    private static string TableKey()
    {
        float now = Time.realtimeSinceStartup;
        if (!_answered) return null;
        bool squad = PaysReady && Squad.Players.Count > 0;
        if (!squad && now - _openedAt < 4f) return null;
        if (_who.Values != null) _who.Pool = OtherLeagues.For(_who.Whose, _who.T);
        string of = Sources(squad);
        if (of == _rowsOf) return _rows;
        Gather(squad);
        _rowsOf = of;
        return _rows = $"{_title}|{_right}|{_nobody}|{Scale.Version}|{Room}|" + string.Join("|", People.Select(l => l.Name + string.Concat(l.Cells.Select(c => "," + c.Key))));
    }

    private static void Gather(bool squad)
    {
        var t = _who.T;
        var w = _who;
        bool ours = Ours;
        string me = OfferFigures.Surname(_name), group = Group(t);
        People.Clear();
        People.Add(Man(_name, c => PlayerIcon.For(c, w.Obj, () => WhoTip(w), FaceSize.Row, w.Id), t, w.Age, Offered || ours || _kind == Kind.Promises ? _status : TalksRule.At(_club), _wage, w.Values, w.Rating, w.Pool, w.Stars));
        if (squad && t != null)
            foreach (var p in Squad.Players.Where(p => p.Template == t && p.Minutes > 0).OrderByDescending(p => p.Minutes))
            {
                if (People.Count >= Room) break;
                var pay = PayOf(p);
                if (pay != null && Same(pay)) continue;
                var q = p;
                People.Add(Man(p.Name, c => PlayerIcon.For(c, q.Obj, () => PlayerTip(q), FaceSize.Row, Faces.Id(q.Raw, q.Name)), t, p.Age, pay?.Status ?? "", pay?.Wage ?? "", p.Values, p.Rating, League.Home, pay?.Stars ?? default));
            }
        _title = !squad || t == null ? me : $"{me} and Your {(ours ? "Other " : "")}{group}";
        _right = _deal != null ? "" : Standing(Pays.Where(p => !Same(p)).Select(p => p.Wage));   // the verdict says it
        _nobody = !squad ? "Your own players join the table once Outlier has read the squad, a moment after loading."
            : t != null && People.Count == 1 ? $"No {(ours ? "other " : "")}{group.ToLowerInvariant()} of yours have played this season." : "";
    }

    // (as wide as what is in them, but a playing time is cut before a player's name is)
    private static readonly (string, float)[] Columns = { ("Age", 0), ("Ability", 0), ("Playing Time", -84), ("Wage", 0), ("Minutes", 0), ("Rating", 0), ("Data Score", 0) };

    private const int MinutesAt = 4;
    // the narrow one says "Score", as wide as its figures: there "At Bayern M\u00fcnchen" and "Breakthrough Prospect" are whole
    private static readonly (string, float)[] Fewer = Columns.Where((_, i) => i != MinutesAt).Select(c => c.Item1 == "Data Score" ? ("Score", c.Item2) : c).ToArray();
    private static bool Narrow => _deal != null && _place.layout.width < TalksRule.Minutes;

    private static void TableDraw(VisualElement box)
    {
        bool narrow = Narrow;
        Squad_.Show(box, _title, _right, "Player", narrow ? Fewer : Columns,
            narrow ? People.Select(p => new DealView.Entry { Picture = p.Picture, Name = p.Name, Cells = p.Cells.Where((_, i) => i != MinutesAt).ToArray() }).ToList() : People, _nobody);
        Fit(People.Count + (_nobody == "" ? 0 : 1), _deal == null ? 0 : _kind == Kind.Contract ? 4 : 5);
    }

    private static DealView.Entry Man(string name, Action<VisualElement> picture, League.Template t, float age, string status, string wage, float[] raw, float rating, PeerPool pool, DealRule.Stars stars)
    {
        int? sc = ScoreOf(t, raw, pool);
        float mins = raw[League.Measures.Length + 1];
        return new DealView.Entry
        {
            Picture = picture, Name = name,
            Cells = new DealView.Cell[]
            {
                new(F(age, "0")), new(stars), new(status), new(Pounds(wage)), new(F(mins, "0")),
                new(rating > 0 ? F(rating, "0.00") : "-", rating > 0 ? RatingCol(rating) : Muted, true) { Rating = true },
                // while their league is read: nothing yet, not "none"
                new(sc is { } s ? s.ToString() : pool == null && t != null && mins >= League.MinMinutes ? "\u2026" : "-", sc is { } b ? Band(b) : Muted, true),
            },
        };
    }

    // the data score, from enough minutes on
    private static int? ScoreOf(League.Template t, float[] raw, PeerPool pool)
    {
        if (t == null || pool == null || raw == null || !(raw[League.Measures.Length + 1] >= League.MinMinutes)) return null;
        return League.Score(t, League.Trusted(raw), League.View(t), pool)?.score;
    }

    // ---- is it worth it, can the promises be kept ---------------------------------------------------------------------------------

    private static readonly List<DealRule.Line> Facts = new();
    private static DealRule.Verdict _verdict;
    private static string _dealOf, _dealKey = "";

    // their league is still being read (once a session, some seconds): the score comes then
    private static bool Waits => _who.T != null && _who.Pool == null && _who.Minutes >= League.MinMinutes;

    private static string DealKey()
    {
        float now = Time.realtimeSinceStartup;
        if (!_answered) return null;
        bool squad = PaysReady && Squad.Players.Count > 0;
        if (!squad && now - _openedAt < 4f) return null;
        string of = $"{Sources(squad)}|{_fee}|{_total}|{_value}|{_budget}|{_length}|{_rise}|{_end}|{_bonus}|{_agent}|{_average}|{_nextTime}|{_high}|{OverBudget}";
        if (of == _dealOf) return _dealKey;
        Weigh(squad);
        if (Waits) _verdict = new();   // one that changed as the score came in would be no verdict
        _dealOf = of;
        return _dealKey = $"{_verdict.Word}|{OverBudget}|{Scale.Version}|{_high}|" + string.Join("|", Facts.Select(l => $"{l.Label},{l.Fact},{l.Word},{(int)l.Tone},{l.Dot:0.000},{l.Lo:0.00},{l.Hi:0.00},{string.Join(";", l.Ticks.Select(t => t.ToString("0.00", CultureInfo.InvariantCulture)))},{string.Join(";", l.Tip.Select(t => t.Value))}"));
    }

    // Said beside the verdict, which stays about what the deal is worth (owner 22 Dec 2026 22:45: "Show both"). A bid counts
    // what it takes of the transfer budget now; its wage isn't agreed yet, so the wage budget has no say before the contract.
    private static bool OverBudget => _kind switch
    {
        Kind.Transfer => _buying && _spend.Breaks,
        Kind.Contract => _wages.Breaks || (_spend.Breaks && BudgetRule.Same(_spend, _left)),
        _ => false,
    };

    private static void DealDraw(VisualElement box) =>
        DealView.Verdict(box, _kind == Kind.Promises ? "Promises Assessment" : "Deal Assessment", _verdict, OverBudget ? "Over Budget" : "", Facts, TalksRule.Panel(_place.layout.width), TalksRule.Fact(_high, Facts.Count));

    private static double Amount(string s) => OfferFigures.Money(s, out double v, out _) ? v : double.NaN;

    private static void Weigh(bool squad)
    {
        var w = _who;
        var t = w.T;
        bool ours = Ours, selling = ours && _kind == Kind.Transfer;
        string pos = t?.Short ?? "", sign = OfferFigures.Sign(_wage);
        var mates = !squad || t == null ? new() : Squad.Players.Where(p => p.Template == t).Select(p => (P: p, Pay: PayOf(p))).Where(x => x.Pay == null || !Same(x.Pay)).ToList();
        // wages in the pay period of the one in question
        OfferFigures.Money(_wage, out double wage, out string unit);
        if (_wage == "") wage = double.NaN;
        List<double> Wages(IEnumerable<Pay> of) { var l = new List<double>(); foreach (var p in of) if (p != null && OfferFigures.Money(p.Wage, out double v, out string u) && u == unit) l.Add(v); return l; }
        var paid = Wages(mates.Select(x => x.Pay));
        var others = Wages(Pays.Where(p => !Same(p)));
        double lo = double.NaN, hi = double.NaN;
        if (_value != "" && OfferFigures.Range(_value, out double a, out double b)) { lo = a; hi = b; }
        var home = League.Home;
        double score = ScoreOf(t, w.Values, w.Pool) ?? double.NaN;
        var quality = DealRule.Quality(score, mates.Select(x => (double?)ScoreOf(t, x.P.Values, home) ?? double.NaN).ToList(), w.Pool?.League ?? home.League, Guards.Group(pos), selling);
        if (Waits) { quality.Fact = "Reading their league\u2026"; quality.Tip.Clear(); }
        Facts.Clear();
        if (_kind == Kind.Transfer)
        {
            var price = DealRule.Price(Amount(_fee), Amount(_total), lo, hi, OfferFigures.Sign(_fee), selling);
            if (_buying && OfferFigures.Money(_budget, out double left, out _)) price.Tip.Add(("Your transfer budget", OfferFigures.Exact(left, OfferFigures.Sign(_budget))));
            Facts.Add(price);
            Facts.Add(quality);
            Facts.Add(DealRule.Ability(w.Stars, mates.Select(x => x.Pay?.Stars ?? default).ToList(), selling));
            Facts.Add(DealRule.Age(w.Age, pos, DealRule.Room(w.Stars, w.OneDay), selling));
            Facts.Add(DealRule.WageNow(wage, paid, sign, selling));
            _verdict = DealRule.Judge(Facts, false, "Price");
            return;
        }
        if (_kind == Kind.Contract)
        {
            double average = OfferFigures.Money(_average, out double av, out string per) && per == unit ? av : double.NaN;
            Facts.Add(DealRule.WageOffer(wage, others, paid, average, sign, _status, true));
            Facts.Add(quality);
            bool set = OfferFigures.Length(_length, out int from, out int to);
            Facts.Add(set ? DealRule.Length(from, ours ? OfferFigures.EndMonth(_end) : 0, to, w.Age, pos) : DealRule.Length(0, 0, 0, w.Age, pos));
            double weekly = double.IsNaN(wage) ? wage : wage * OfferFigures.PerYear(unit) / 52, all = set && weekly > 0 ? OfferFigures.Seasons(weekly, OfferFigures.Percent(_rise), from, to).Sum(x => x.Cost) : double.NaN;
            double once = new[] { Amount(_bonus), Amount(_agent) }.Where(x => !double.IsNaN(x)).Sum();
            Facts.Add(DealRule.Cost(all, once, lo, hi, sign));
            _verdict = DealRule.Judge(Facts, false, "Wage");
            return;
        }
        float most = Most;
        double Share(float m) => TalksRule.Share(m, most);
        double share = ours ? Share(w.Minutes) : double.NaN;
        var minutes = DealRule.Minutes("Minutes", share, _status, false);
        if (!ours) minutes.Fact = "New to your squad";
        Facts.Add(minutes);
        Facts.Add(DealRule.Rivals(_status, pos, mates.Where(x => Here(x.Pay)).Select(x => (x.Pay.Status, Share(x.P.Minutes))).ToList(), share));
        Facts.Add(quality);
        if (_nextTime != "" && ours) Facts.Add(DealRule.Minutes("Next season", share, _nextTime, true));
        var pay = DealRule.WageOffer(wage, others, paid, double.NaN, sign, _status, false);
        pay.Points = double.NaN;   // what they earn, not whether they'd play
        Facts.Add(pay);
        _verdict = DealRule.Judge(Facts, true, "Rivals");
    }

    // minutes are counted against the most any player here has had, those out on loan left out
    private static bool Here(Pay p) => p != null && !p.Status.Contains("Loan", StringComparison.OrdinalIgnoreCase);
    private static string _mostOf = "";
    private static float _most;
    private static float Most
    {
        get
        {
            string of = $"{Squad.Version}|{_payVer}";
            if (of != _mostOf) { _mostOf = of; _most = Squad.Players.Where(p => Here(PayOf(p))).Select(p => p.Minutes).Where(m => m > 0).DefaultIfEmpty(0).Max(); }
            return _most;
        }
    }
    private static string Played => Ours ? TalksRule.Played(TalksRule.Share(_who.Minutes, Most)) : "";

    // ---- the key figures ----------------------------------------------------------------------------------------------------------

    private static readonly List<DealView.Figure> Figures = new();
    private static string _keysOf, _keysKey = "", _against = "";

    private static string KeysKey()
    {
        float now = Time.realtimeSinceStartup;
        if (!_answered) return null;
        // Someone who hasn't played has none. It is kept, too: what is drawn goes by it, and for an attacking midfielder without a
        // minute that was the last page's goalkeeper, laid over the first clause (owner 28 Dec 2026 23:37).
        if (_who.T == null || !(_who.Minutes > 0)) return _keysKey = "";
        // the terms are still being made, or changed
        if (float.IsNaN(_room) || Mathf.Abs(_room - _roomWas) > 0.5f) return now - _openedAt < 2.5f ? null : _keysKey;
        Compare(2 * TalksRule.KeysEach);
        _lines = TalksRule.KeyLines(_room, _kind == Kind.Transfer, Figures.Count);
        return _keysKey = _lines == 0 ? "" : _lines + _figured;
    }

    private static int _lines;   // of key figures over the place
    private static string _figured = "";

    private static string Peers => $"Your {(Ours ? "other " : "")}{Guards.Group(_who.T.Short)}";

    private static void KeysDraw(VisualElement box)
    {
        if (_keysKey == "") return;
        float h = TalksRule.Keys(_lines);
        box.style.height = h; box.style.top = -h - TalksRule.Line;
        string me = OfferFigures.Surname(_name);
        int each = TalksRule.Each(Figures.Count, _lines);
        DealView.Keys(box, $"{me}'s Key Figures", TalksRule.Measured(_against), me, Peers, Figures.Take(_lines * each).ToList(), each);
    }

    // On the page of terms they stand in the player's report, one a line; the offer has the room beside it.
    private static string FewKey()
    {
        if (!_answered) return null;
        if (_who.T == null || !(_who.Minutes > 0)) return "none";
        Compare(TalksRule.KeysEach);
        return _figured;
    }

    private static void FewDraw(VisualElement box)
    {
        bool any = _who.T != null && _who.Minutes > 0 && Figures.Count > 0;
        DealView.Few(box, "Key Figures", !any ? "No minutes this season yet" : TalksRule.MeasuredShort(_against), OfferFigures.Surname(_name), any ? Figures : new List<DealView.Figure>());
    }

    // worked out again when something they come from has changed
    private static void Compare(int figures)
    {
        string of = figures + Sources(Squad.Players.Count > 0 && PaysReady);
        if (of == _keysOf) return;
        Measure(figures);
        _keysOf = of;
        _figured = $"{_against}|{Scale.Version}|" + string.Join("|", Figures.Select(f => f.Label + f.Value + f.Pct + string.Concat(f.Ours.Select(o => "," + o.Name + o.Value + o.Pct))));
    }

    private static string Shown(int m, float v) => float.IsNaN(v) || float.IsInfinity(v) ? "-" : Num(v) + (League.Measures[m].Label.EndsWith("%") ? "%" : "");
    private static string Spelt(string label) => CultureInfo.InvariantCulture.TextInfo.ToTitleCase(label.Replace("Prog.", "Progressive").Replace("Poss.", "Possession")).Replace("Xg", "xG").Replace("Xa", "xA");

    // the measures that count most in the position, those FM has a figure for, then others to fill two lines
    private static readonly int Tackles = ScoreRule.At("Tck"), TacklePct = ScoreRule.At("Tck%"), SavePct = ScoreRule.At("xSv%");
    private static void Measure(int figures)
    {
        var w = _who;
        var t = w.T;
        var mine = League.Trusted(w.Values);
        bool enough = w.Minutes >= League.MinMinutes;
        Figures.Clear();
        var mates = Squad.Players.Where(p => p.Template == t && p.Minutes >= League.MinMinutes && (PayOf(p) is not { } pay || !Same(pay))).OrderByDescending(p => p.Minutes).Take(5).Select(p => (p.Name, V: League.Trusted(p.Values))).ToList();
        // a rate FM left at 0 beside what it counts is unknown, not none (as League.Trusted has it for passes and headers)
        float At(float[] of, int m) => m == TacklePct ? OfferFigures.Rate(of[m], of[Tackles]) : m == SavePct && of[m] <= 0f ? float.NaN : of[m];
        var key = KeyMeasures(t, League.Measures.Length);
        foreach (int m in key.Concat(TalksRule.Also(t.Short).Select(ScoreRule.At).Where(m => !key.Contains(m))))
        {
            if (Figures.Count == figures) break;
            float v = At(mine, m);
            if (float.IsNaN(v) || float.IsInfinity(v)) continue;
            var f = new DealView.Figure { Label = Spelt(League.Measures[m].Label), Value = Shown(m, v), Per90 = League.Measures[m].Field.EndsWith("Per90"), Pct = enough && w.Pool != null ? League.Pct(t, m, v, w.Pool) : null };
            foreach (var (name, values) in mates) f.Ours.Add((name, Shown(m, At(values, m)), League.Pct(t, m, At(values, m), League.Home)));
            Figures.Add(f);
        }
        string group = Guards.Group(t.Short);
        _against = !enough ? $"Under {League.MinMinutes} minutes, too few to compare" : World.Ready ? $"against {group} in {World.Leagues} leagues" : w.Pool == null ? "" : $"against {w.Pool.League} {group}";
    }

    // ---- the data score in the player's report -------------------------------------------------------------------------------------

    private static string ScoreKey()
    {
        if (!_answered) return null;
        return $"{Waits}{ScoreOf(_who.T, _who.Values, _who.Pool)}|{Scale.Version}|{_payVer}|{Squad.Version}";
    }

    private static void ScoreDraw(VisualElement box)
    {
        var t = _who.T;
        int? mine = ScoreOf(t, _who.Values, _who.Pool);
        var ours = t == null ? new() : Squad.Players.Where(p => p.Template == t && (PayOf(p) is not { } pay || !Same(pay))).Select(p => ScoreOf(t, p.Values, League.Home)).Where(x => x != null).ToList();
        string place = mine is not { } m ? (_who.Minutes > 0 && !Waits ? "too few minutes" : "") : ours.Count == 0 ? "" : ours.Count(x => x > m) is var over && over == 0 ? $"best of {ours.Count + 1}" : $"{OfferFigures.Nth(over + 1)} of {ours.Count + 1}";
        DealView.Fact(box, "Data Score", mine is { } s ? s.ToString() : Waits ? "\u2026" : "-", mine is { } b ? Band(b) : Muted, place);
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
        if (!_answered || !CrewReady(now)) return null;
        if (now - _openedAt < 4f && !CrewIn(now, 4f)) return null;
        return $"{_who.Id}|{Digest(_who.Attrs)}|{_wage}|{_status}|{string.Join(",", Mates().Select(m => m.Name + m.Job + m.Wage + Digest(m.Attrs)))}|{Scale.Version}";
    }

    private static void CrewDraw(VisualElement box)
    {
        int from = 0, n = _dept.Measures.Length;
        foreach (var d in Staff.Depts) { if (ReferenceEquals(d, _dept)) break; from += d.Measures.Length; }
        var mine = new float[n];
        Array.Copy(_who.Attrs, from, mine, 0, n);
        string me = OfferFigures.Surname(_name), title = CultureInfo.InvariantCulture.TextInfo.ToTitleCase(_dept.Title);
        DealView.Entry One(string name, string id, Func<Il2CppSystem.Object> obj, string job, string wage, float[] v) => new()
        {
            Picture = c => Faces.Add(c, FaceSize.Row, () => id, obj), Name = name,
            Cells = new DealView.Cell[] { new(job), new(Pounds(wage)) }.Concat(v.Select(x => new DealView.Cell(F(x, "0"), float.IsNaN(x) ? Muted : Hex(Scale.Attr(x)), true))).ToArray(),
        };
        var w = _who;
        var lines = new List<DealView.Entry> { One(_name, w.Id, () => w.Obj, _status, _wage, mine) };
        var ours = Mates();
        bool job = ours.Any(m => m.Job == _status);
        foreach (var m in ours.Where(m => !job || m.Job == _status).Where(m => !float.IsNaN(m.Mean)).OrderByDescending(m => m.Mean).Take(Room - 1))
        {
            var o = m;
            lines.Add(One(m.Name, Faces.Id(m.Raw, m.Name), () => o.Src?.Get(), m.Job, m.Wage, m.Attrs));
        }
        // at 16:9 the table is 920 wide: the jobs stand under the names, and two headings are shorter words. It ran out of its box, and
        // jobs were cut (run of 0.48.2 at 16:9, 28 Dec 2026)
        if (_slim) foreach (var l in lines) { l.Under = l.Cells[0].Text; l.Cells = l.Cells[1..]; }
        // every heading whole ("Goalkee..." in the test run of 0.48.1); a long job gives way before a name does
        var cols = (_slim ? new[] { ("Wage", 0f) } : new[] { ("Job", -84f), ("Wage", 0f) }).Concat(_dept.Measures.Select(m => (_slim ? TalksRule.Short(m.Name) : m.Name, 0.4f))).ToArray();
        string none = lines.Count == 1 ? $"You have no other {_dept.Title} staff." : "";
        Squad_.Show(box, $"{me} and Your {title} Staff", Standing(ours.Select(m => m.Wage)), "Staff", cols, lines, none);
        int rows = lines.Count + (none == "" ? 0 : 1);
        if (_slim) FitTo(TalksRule.Place(rows, TalksRule.Tall)); else Fit(rows, 0);
    }

    // ---- what the deal does to the budgets -----------------------------------------------------------------------------------

    // what is under the mouse on the transfer page: the sum, and what it leaves open
    private static Tip.Info SpendTip() => Sum("Transfer Budget", _spend, _buying ? "This offer" : $"{_keeps} of the fee", _buying
        ? "What this offer takes now. Later instalments and add-ons come on top." : "The part of the fee your board adds to the budget.");
    private static Tip.Info WagesTip() => Sum("Wage Budget", _wages, "The present wage", _buying ? "No contract is agreed yet, so this counts the present wage." : null);
    private static Tip.Info Sum(string title, BudgetRule.Impact i, string by, string note) =>
        new Tip.Info { Title = title, Accent = Pop, Note = note }.Row("Left now", i.NowText).Row(by, i.ByText).Row(i.Over ? "Over budget by" : "Left after", i.ThenText, i.Over ? Bad : i.Frees ? Good : Text);

    private static bool Halves => !_loan || _spend.Known || _wages.Known;

    private static string OverKey() => $"{_spend.Key}|{_buying}";
    private static void OverDraw(VisualElement box)
    {
        if (!_buying || !_spend.Known) return;
        var l = Lbl(DealView.Sheet(box), _spend.Over ? $"{_spend.ThenText} over budget" : $"{_spend.ThenText} left after this", 16, _spend.Over ? Bad : Soft, true);
        l.style.marginLeft = 12; l.style.whiteSpace = WhiteSpace.NoWrap;
    }

    // FM's rows that say the same as these are put away, and stay when there is nothing to show instead
    private static void WageDraw(VisualElement box)
    {
        Rows_(!_wages.Known, "olr-nb-remaining");
        Rows_(!_wages.Known || Ours, "olr-nb-cost", "olr-nb-present");
        // a signing has the transfer budget under it: in the one panel there is room for the two impacts, not for FM's average wage too
        if (_one) Rows_(!_wages.Known || Ours, "olr-nb-average");
        // FM's card at 16:9 has room for the impact alone, whoever it is: the rows lay over it (run of 0.48.2 at 16:9, 28 Dec 2026)
        if (_slim) Rows_(!_wages.Known, "olr-nb-cost", "olr-nb-present", "olr-nb-average");
        if (_wages.Known) DealView.Budget(box, _wages, Bad, Good, _one ? 0 : 10, _one && !Ours, _slim);
    }

    private static void FeeDraw(VisualElement box)
    {
        // FM has its own figure for what is left: were it another one, its rows are the ones to believe
        bool known = _spend.Known && BudgetRule.Same(_spend, _left);
        Rows_(!known, "olr-nb-fees", "olr-nb-funds", "olr-nb-left");
        if (known) DealView.Budget(box, _spend, Bad, Good, _one ? 0 : 10, _one);
    }

    private static void Rows_(bool shown, params string[] names)
    {
        foreach (var n in names) if (Spot(_grid, n) is { } e) e.style.display = shown ? new StyleEnum<DisplayStyle>(StyleKeyword.Null) : DisplayStyle.None;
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

    // They stand right before the field they belong to. The row is FM's: a note lies over it, takes no room and no clicks.
    private sealed class RowNote { public VisualElement Box; public string Shown = "", Name = ""; public float Ends; }
    private static readonly Dictionary<IntPtr, RowNote> NotesOn = new();
    private static readonly HashSet<IntPtr> Noted = new();

    private static void Notes()
    {
        Noted.Clear();
        if (_kind == Kind.Transfer) { if (!_loan) TransferNotes(); }
        else
        {
            if (Offered) ContractNotes();
            NoneYet("add-on-list");
        }
        foreach (var kv in NotesOn) if (!Noted.Contains(kv.Key) && kv.Value.Box != null) { kv.Value.Box.RemoveFromHierarchy(); kv.Value.Box = null; kv.Value.Shown = ""; }
    }

    private static void Say(Term t, string key, Action<VisualElement> draw)
    {
        if (t == null || key == "") return;
        var n = NoteOn(t.Row, t.Name);
        if (n == null || Field(t) is not { } f || float.IsNaN(f.worldBound.x) || f.worldBound.width < 1) return;
        if (f.worldBound.x - t.Name.worldBound.x - n.Ends < 270) return;   // a long name: no room beside it
        // before the field: as far from the row's end as the field is wide, and a gap
        Put(t.Row, n, float.NaN, t.Row.worldBound.xMax - f.worldBound.x + 14, key, draw);
    }

    // the row's note, with how wide the words are it stands after; null while they aren't there
    private static RowNote NoteOn(VisualElement row, TextElement words)
    {
        if (!NotesOn.TryGetValue(row.Pointer, out var n)) NotesOn[row.Pointer] = n = new RowNote();
        if (float.IsNaN(words.worldBound.x) || words.worldBound.width < 1) return null;
        string name = words.text ?? "";
        if (name != n.Name) { n.Name = name; n.Ends = words.MeasureTextSize(Clean(name), 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x; }
        return n;
    }

    // left, right: from the row's edges, NaN for the other one
    private static void Put(VisualElement row, RowNote n, float left, float right, string key, Action<VisualElement> draw)
    {
        Noted.Add(row.Pointer);
        key += "@" + (float.IsNaN(right) ? left : right).ToString("0", CultureInfo.InvariantCulture);
        if (n.Box != null && n.Shown == key && n.Box.panel != null) return;
        bool late = n.Box == null && !Hidden;
        n.Box?.RemoveFromHierarchy();
        var b = n.Box = new VisualElement { name = "olr-neg-note", pickingMode = PickingMode.Ignore };
        var s = b.style;
        b.AddToClassList("sitext");
        if (float.IsNaN(right)) s.left = left; else s.right = right;
        s.position = Position.Absolute; s.top = 0; s.bottom = 0; s.flexDirection = FlexDirection.Row; s.alignItems = Align.Center;
        draw(b);
        row.hierarchy.Add(b);
        n.Shown = key;
        if (late) Fade.In(b, 0.12f);
    }

    // the first of a row's fields: a choice, one FM has set, or an amount
    private static VisualElement Field(Term t)
    {
        VisualElement first = null;
        foreach (var at in new VisualElement[] { t.Pick, t.Set, t.Cash })
        {
            if (!Seen(at) || at.worldBound.x < t.Name.worldBound.x) continue;
            var e = at;
            for (int i = 0; e != null && i < 8 && e.Pointer != t.Row.Pointer; i++, e = e.hierarchy.parent)
                if (e.name == "SelectionField" || e.ClassListContains("si-combobox__selection-field")) { if (first == null || e.worldBound.x < first.worldBound.x) first = e; break; }
        }
        return first;
    }

    // Under a heading of FM's there can be nothing at all: said beside it.
    private static void NoneYet(string list)
    {
        if (Spot(_terms, list) is not { } l || !Seen(l) || Spot(l, "View") is not { } view) return;
        for (int i = 0; i < view.hierarchy.childCount; i++) if (Seen(view.hierarchy[i]) && view.hierarchy[i].worldBound.height > 1) return;
        VisualElement at = l, over = null;   // what stands over the list, whatever FM wraps it in
        for (int i = 0; i < 3 && over == null && at.hierarchy.parent is { } p; i++, at = p) if (p.hierarchy.IndexOf(at) is > 0 and var k) over = p.hierarchy[k - 1];
        if (over == null || Words(over) is not { } title || title.hierarchy.parent is not { } row || NoteOn(row, title) is not { } n) return;
        Put(row, n, title.worldBound.x - row.worldBound.x + n.Ends + 12, float.NaN, "None yet", b => Words_(b, new[] { ("None yet", false) }));
    }

    private static TextElement Words(VisualElement e, int depth = 0)
    {
        if (e.TryCast<TextElement>() is { } t && Seen(t) && Clean(t.text) != "") return t;
        for (int i = 0; depth < 6 && i < e.hierarchy.childCount; i++) if (Words(e.hierarchy[i], depth + 1) is { } inner) return inner;
        return null;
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
        Say(Rise(), amount + last.Season, b => Words_(b, new[] { (amount, true), (" by " + last.Season, false) }));
    }

    private static void TransferNotes()
    {
        NoneYet("fees-list"); NoneYet("clauses-list");
        var terms = List("transfer-base-clauses-list").ToList();
        if (OfferFigures.Range(_value, out double lo, out double hi))
        {
            string sign = OfferFigures.Sign(_value), range = lo == hi ? OfferFigures.Short(lo, sign) : $"{OfferFigures.Short(lo, sign)} to {OfferFigures.Short(hi, sign)}";
            Say(terms.FirstOrDefault(t => t.Amount != ""), range, b => Words_(b, new[] { ("Value ", false), (range, true) }));
        }
        if (_window != "") Say(terms.FirstOrDefault(t => t.Amount == "" && t.Chosen != ""), _window, b => Words_(b, new[] { ("The next window opens on ", false), (_window.Substring(0, _window.LastIndexOf(' ')), true) }));
        foreach (var t in List("fees-list"))
            if (OfferFigures.InAll(t.Name.text, t.Chosen, t.Amount) is { Length: > 0 } sum) { string many = t.Chosen; Say(t, sum + many, b => Words_(b, new[] { (sum, true), ($" in all, for {many}", false) })); }
    }
}
