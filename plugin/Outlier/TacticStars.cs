using System;
using System.Collections.Generic;
using System.Linq;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// Nathan 25 Dec 2026 14:15 on 0.30: "The "unknown" ability bug is back. I've been switching between saves but that's it."
//
// The stars on a player's marker and in the Tactic Ability column are FM's tactic.PlayerContextTacticAbility. After a save is loaded
// over a running one FM sometimes has no such figure for anybody, and works a player's out again only when their role or position
// changes. Asked afresh it still has none, so it is no fault of a page; others report it without Outlier (SI's forum, 15 Dec 2026).
// The abilities in the player's two roles FM does still have, and its figure is the average of those two (TacticStarsRule).
//
// So where FM writes its word for "unknown" in one of these places, the stars are worked out here and stand in the word's place, inside
// FM's own element for it: as soon as FM has its figure again it hides that element, and ours with it. The table's cells FM leaves empty
// instead: there the stars stand where FM's would, for the eleven only, until FM draws its own. Reads only; the tactic is never touched.
// A player whose roles FM can't judge either (somebody else's, not scouted) keeps the word.
//
// The places are named in FM's templates by tactic_ability.py. FM makes what is inside an SIVisible or a switch only when that is first
// shown, some frames after the marker around it: 0.32 looked for it once, with the marker, and so found nothing on the first visit
// (Nathan 25 Dec 15:51: "Still no luck on the unknown issue"; on a later visit the parts were there, and all eleven had their stars).
// So a marker is kept from the moment it is met and its parts are looked for until they are there, and the page itself is searched too.
//
// Nothing is read from FM while the abilities show, but for one comparison a session of FM's figures with ours, for the log.
internal static class TacticStars
{
    private const string Part = "tacticstars", Root = "OlrTacticAbility", Switch = "OlrStarsOr", None = "RangeInvalidVisible", TipText = "TacticAbilityTooltipText",
        Tip = "TacticAbilityTooltip", Around = "tactics-draggable", Page = "TacticalPlannerTool", Pad = "padding-horizontal-global-padding-small";     // Pad: what FM's button in a cell keeps left of its stars
    private const int Most = 160, AFrame = 4;
    private const float High = 20f;                                             // our row's in a cell
    private const float Sure = 0.6f, Again = 2f, Rest = 3f, Every = 3f, WordSize = 10f;     // how long the word has stood before it counts; whose place it is looked up again; a reading nobody uses stops; FM asked anew

    // a place that shows this ability: where FM writes its word when it has none
    private sealed class Spot
    {
        public VisualElement At; public bool Bare, Pitch = true, Told;          // what was met: a marker (Pitch) or a cell of the table. Bare: FM draws stars, a word or nothing in one element there. Told: FM wrote its word in it
        public int Tries; public float TryAt;                                   // how often its parts were looked for, and when they are again
        public VisualElement Root, In, Here; public TextElement Word, Tip;      // Here: ours in a bare one
        public Reading Of; public int Slot = -1;
        public VisualElement Row; public string Key = "", Said;                // what we put there
        public float Since = -1f, WhoseAt;
    }
    private sealed class Man
    {
        public TypedValue Row, Who; public int Slot = -1;
        public readonly TypedValue[] Spot = new TypedValue[2], Role = new TypedValue[2];                                  // in possession, out of it
        public readonly (double Lo, double Hi)[] Is = { (double.NaN, double.NaN), (double.NaN, double.NaN) };
        public readonly string[] Said = { "", "" };                            // the same in FM's words
        public double Fm = double.NaN;
        public bool Whole => Slot >= 0 && Who != null && Spot.All(x => x != null) && Role.All(x => x != null);
        public DealRule.Stars Stars => TacticStarsRule.Of(Is[0], Is[1]);
    }
    // the eleven of one tactic
    private sealed class Reading
    {
        public TypedValue Tactic; public ClubAsk.Place At;
        public Pulse Eleven, Roles, Stars;
        public List<Man> Men = new(); public Dictionary<int, DealRule.Stars> Figures = new();
        public bool Missing(int slot) => !Men.Exists(m => m.Slot == slot && TacticStarsRule.Known(m.Fm));       // FM's own figure
        public bool New; public float Used, RowsAt = -100f; public int Heard;
    }

    private static readonly List<Spot> Spots = new();
    private static readonly HashSet<IntPtr> Met = new();
    private static readonly List<Reading> Readings = new();
    private static readonly Dictionary<int, string> Words = new();             // FM's word for each number of half stars, as it gives them
    private static int _i, _errors, _lines, _loads, _readings;
    private static float _checkAt = -1f, _sayAt = -1f; private static bool _checked; private static int _placed;
    private static VisualElement _page; private static float _searchAt = -1f, _faultAt = -100f; private static int _searches, _found, _opened;     // the page that is searched; when FM last had no figure in a place we know

    public static void NewSave()
    {
        foreach (var r in Readings) Stop(r);
        Readings.Clear(); Spots.Clear(); Met.Clear(); _checkAt = _sayAt = _searchAt = -1f; _faultAt = -100f; _page = null; _check = null; _loads++;
    }

    // ---- where it is shown --------------------------------------------------------------------------------------------------------

    // from PitchNames: a marker on a pitch has got its player. What it shows of the ability may not be made yet
    public static void Marker(VisualElement inside)
    {
        if (_errors <= 5 && Above(inside, Around, 30) is { } at) Add(at);
    }

    // from Fade's hook on FM turning a switch: FM's own template for stars, now showing its word for none
    public static void Turned(BindableSwitchElement turner, int index)
    {
        if (index != 1 || _errors > 5 || turner.name != Switch || Above(turner.hierarchy.parent, Root, 10) is not { } root || Above(root, Around, 30) != null) return;
        if (!Add(root, true)) foreach (var s in Spots) if (s.At.Pointer == root.Pointer) { s.Told = true; return; }
        if (Spots.Count > 0 && Spots[^1].At.Pointer == root.Pointer) Spots[^1].Told = true;
    }

    private static VisualElement Above(VisualElement e, string name, int most)
    {
        for (int i = 0; e != null && i < most; i++, e = e.hierarchy.parent) if (e.name == name) return e;
        return null;
    }

    private static bool Add(VisualElement at, bool cell = false)
    {
        if (!Met.Add(at.Pointer)) return false;
        if (Spots.Count >= Most)
        {
            for (int i = 0; i < Spots.Count && Spots.Count > Most / 2; ) if (Spots[i].At.panel == null) Forget(i); else i++;
            if (Spots.Count >= Most) Forget(0);
        }
        Spots.Add(new Spot { At = at, Bare = cell, Pitch = !cell, Root = cell ? at : null });
        return true;
    }
    private static void Forget(int i) { Met.Remove(Spots[i].At.Pointer); Spots.RemoveAt(i); }

    // Tactics has opened: its markers are looked for by name too, and once a session FM's figures are compared with ours
    public static void Opened(VisualElement page)
    {
        if (page?.name != Page) return;
        float now = Time.realtimeSinceStartup;
        _page = page; _searches = 0; _searchAt = now + 1f;
        if (!_checked) _checkAt = now + 6f;
    }

    // Markers the names didn't tell of; and, while FM has no figures, the table's cells, which FM leaves empty without a word to anybody.
    // The same cells are used again as the table is scrolled; another view or page has others.
    private static void Search(float now)
    {
        bool fault = now - _faultAt < 3f;
        if (_page?.panel == null) { _page = null; if (!fault) { _searchAt = -1f; return; } }
        if (_page == null)      // a match's Tactics is another page: whatever its markers stand on
        {
            var e = Spots.FirstOrDefault(s => s.Since > 0f && s.At.panel != null)?.At;
            for (int i = 0; e?.hierarchy.parent != null && i < 60; i++) e = e.hierarchy.parent;
            _page = e; if (e == null) { _searchAt = -1f; return; }
        }
        int found = 0; _searches++;
        var all = _page.Query<VisualElement>(Around, (string)null).ToList();
        for (int i = 0; i < all.Count; i++) if (Add(all[i])) found++;
        if (fault)
        {
            all = _page.Query<VisualElement>(Root, (string)null).ToList();
            for (int i = 0; i < all.Count; i++) if (Above(all[i], Around, 30) == null && Add(all[i], true)) found++;
        }
        _found += found;
        if (_searches == 3 && _opened++ < 8)      // said whatever was found, so that a log without the rest is no riddle (0.32)
        {
            var here = Spots.Where(x => x.Pitch && x.At.panel != null && x.At.areAncestorsAndSelfDisplayed).ToList();
            Out.Line($"{Part}: Tactics is open: {here.Count} markers, {here.Count(x => x.Root != null)} with a place for the ability, {here.Count(x => x.Since > 0f)} of those without one from FM, {here.Count(x => x.Row != null)} with ours; {_found} places found by searching so far");
        }
        if (_page.name != Page) _page = null;
        _searchAt = fault ? now + (_page == null && found == 0 ? 8f : 2f) : _searches < 3 ? now + 2f : -1f;
    }

    // ---- a frame ------------------------------------------------------------------------------------------------------------------

    public static void Tick(float now)
    {
        if (_errors > 5 || Spots.Count == 0 && _searchAt < 0f) return;
        try
        {
            if (_searchAt > 0f && now > _searchAt) Search(now);
            for (int n = Math.Min(AFrame, Spots.Count); n > 0; n--) { if (_i >= Spots.Count) _i = 0; Look(Spots[_i++], now); }
            if (_checkAt > 0f && now > _checkAt) Check(now);
            if (_sayAt > 0f && now > _sayAt) Tell(now);
            if (Readings.Count == 0) return;
            long until = Idle.ForPage(1.0);
            for (int i = 0; i < Readings.Count; i++) Read(Readings[i], now, until);
        }
        catch (Exception e) { if (_errors++ < 3) Out.Line($"{Part}: {Settings.FirstLine(e.Message)}"); }
    }

    private static bool Seen(VisualElement e) => e.areAncestorsAndSelfDisplayed && e.resolvedStyle.visibility == Visibility.Visible;

    private static void Look(Spot s, float now)
    {
        if (s.At.panel == null) { s.Since = -1f; return; }                    // FM keeps a page it left, and brings it back
        if (s.Bare) { LookBare(s, now); return; }
        if (s.In == null)
        {
            if (now < s.TryAt) return;
            s.TryAt = now + TacticStarsRule.Wait(s.Tries++);
            s.Root ??= s.At.Q(Root, (string)null);
            if (s.Root == null) return;                                        // not made yet
            s.In = s.Root.Q(None, (string)null); if (s.In == null) { s.Bare = true; s.TryAt = 0f; return; }      // another pitch's than Combined
        }
        if (s.Word == null)
        {
            s.Word = Text(s.In); if (s.Word == null) return;
            s.Tip = s.Root.Q(TipText, (string)null)?.TryCast<TextElement>();
            if (s.Tip == null) s.Word.style.fontSize = WordSize;               // a marker, where the word at its own size runs under the feet
        }
        if (s.Word.panel == null || !Seen(s.Word)) { s.Since = -1f; s.WhoseAt = 0f; if (s.Row != null) Clear(s); return; }
        if (s.Since < 0f) s.Since = now;
        // a page that opens may show it for a moment; once the eleven are known there is nothing to wait for
        if (s.Of == null && now - s.Since < Sure && !Readings.Exists(r => r.Figures.Count > 0)) return;
        if (now >= s.WhoseAt) { s.WhoseAt = now + Again; Whose(s, s.Word, now); }
        if (s.Of == null) { if (s.Row != null) Clear(s); return; }
        s.Of.Used = now; Fault(now);
        if (s.Of.Figures.TryGetValue(s.Slot, out var stars) && stars.Known) Show(s, stars); else if (s.Row != null) Clear(s);
    }

    private static void Fault(float now) { _faultAt = now; if (_searchAt < 0f) _searchAt = now; }

    // whose ability stands there: the tactic, and the place in it
    private static void Whose(Spot s, VisualElement at, float now)
    {
        s.Slot = Slot(at); var tactic = s.Slot < 0 ? null : Fm.Rewrap(Fm.Context(at, "tactic", out _, true));
        s.Of = tactic == null ? null : For(tactic, at, now);
        if (_sayAt < 0f) _sayAt = now + 4f;
    }
    private static int Slot(VisualElement at) { double slot = ClubAsk.Number(Fm.Context(at, "teamselectionindex", out _, true)); return double.IsNaN(slot) ? -1 : (int)slot; }

    // A cell of the table, or a marker of another pitch than Combined: FM draws its stars, writes its word, or, where it has lost the
    // figures, draws nothing at all. A cell is looked at only while FM is known to have none, or has written its word there
    private static void LookBare(Spot s, float now)
    {
        if (now < s.TryAt) return;
        s.TryAt = now + 0.1f;
        if (!Seen(s.Root) || !s.Pitch && !s.Told && s.Row == null && now - _faultAt > 3f) { s.Since = -1f; return; }
        TextElement word = null; VisualElement room = null; bool drawn = Drawn(s.Root, ref word, ref room);
        int slot = drawn ? s.Slot : Slot(s.Root);
        if (slot != s.Slot || drawn) { s.Since = -1f; s.WhoseAt = 0f; s.Slot = slot; if (s.Row != null) Clear(s); }      // FM's own; or scrolled, sorted: somebody else's now
        if (drawn) { s.TryAt = now + 0.4f; return; }
        if (s.Since < 0f) s.Since = now;
        if (s.Of == null && now - s.Since < Sure && !Readings.Exists(r => r.Figures.Count > 0)) return;
        if (now >= s.WhoseAt) { s.WhoseAt = now + Again; Whose(s, s.Root, now); }
        if (s.Of == null) { if (s.Row != null) Clear(s); return; }
        if (s.Pitch || s.Told || now - _faultAt < 3f) s.Of.Used = now;
        s.Of.Figures.TryGetValue(s.Slot, out var stars);
        if (!TacticStarsRule.Fills(s.Of.Missing(s.Slot), stars.Known, now - s.Since)) { if (s.Row != null) Clear(s); return; }
        Fault(now);
        if (s.Word?.Pointer != word?.Pointer) { if (s.Word != null) s.Word.style.color = new StyleColor(StyleKeyword.Null); s.Word = word; if (word != null) word.style.color = Color.clear; }
        if (s.Row != null && s.Key == stars.Key) return;
        s.Row?.RemoveFromHierarchy();
        s.Here ??= Place(s, room ?? word); if (s.Here == null) { s.Row = null; return; }
        s.Row = DealView.Stars(s.Here, stars); s.Key = stars.Key;
    }

    // Do FM's own stars stand in it? word: its word for none, if that does; room: its stars that have their place on the page and no figure
    private static bool Drawn(VisualElement e, ref TextElement word, ref VisualElement room, int depth = 0)
    {
        for (int i = 0, n = e.hierarchy.childCount; depth < 12 && i < n; i++)
        {
            var k = e.hierarchy[i];
            if (k.name == Ours || k.name == Tip || k.resolvedStyle.display == DisplayStyle.None) continue;
            if (k.TryCast<FM.UI.FMStarRatingTemp>() is { } st)
            {
                if (!(st.layout.width > 1f)) continue;
                if (st.m_minValueReady && st.m_maxValueReady && st.m_maxValue > 0 && Seen(st)) return true;
                room ??= st; continue;
            }
            if (word == null && k.TryCast<TextElement>() is { } t && t.layout.width > 1f && !string.IsNullOrWhiteSpace(t.text) && Seen(t)) word = t;
            if (Drawn(k, ref word, ref room, depth + 1)) return true;
        }
        return false;
    }

    // Ours there; the mouse goes through it. Where FM keeps a place for its stars or its word, on that. In an empty marker it is laid out
    // as FM's stars are, so the footprints make room. In an empty cell it stands as far from the left as FM's button keeps its stars, in
    // the middle of the row whatever height FM gives the cell.
    private const string Ours = "OlrStarsHere";
    private static VisualElement Place(Spot s, VisualElement on)
    {
        var here = new VisualElement { name = Ours, pickingMode = PickingMode.Ignore }; var st = here.style; st.flexDirection = FlexDirection.Row; st.alignItems = Align.Center;
        VisualElement mid = on;
        if (on == null && !s.Pitch)
        {
            mid = s.Root;
            for (int i = 0; i < 6 && mid != null && !(mid.layout.height >= High); i++) mid = mid.hierarchy.parent;
            if (mid == null) return null;                                       // not laid out yet
            here.AddToClassList(Pad);
        }
        if (mid != null)
        {
            var c = s.Root.WorldToLocal(mid.worldBound.center);
            st.position = Position.Absolute; st.height = High; st.top = c.y - High / 2; st.left = on == null ? 0f : c.x - on.layout.width / 2;
        }
        if (_placed++ < 3) Out.Line($"{Part}: {(s.Pitch ? "a marker" : "a cell of the table")}, {(on == null ? "empty" : on == s.Word ? "with FM's word" : "with room for stars")}: {Size(s.Root)}{(mid == null ? "" : $", ours in the middle of {Size(mid)}")}");
        s.Root.Add(here); return here;
    }
    private static string Size(VisualElement e) { var r = e.worldBound; return $"{r.x:0},{r.y:0} {r.width:0}x{r.height:0}"; }

    // FM's word: the text of its element for none, which FM makes when it is first needed
    private static TextElement Text(VisualElement e, int depth = 0)
    {
        if (e.TryCast<TextElement>() is { } t) return t;
        for (int i = 0; depth < 3 && i < e.hierarchy.childCount; i++) if (Text(e.hierarchy[i], depth + 1) is { } found) return found;
        return null;
    }

    private static void Show(Spot s, DealRule.Stars stars)
    {
        if (s.Row == null || s.Key != stars.Key)
        {
            s.Row?.RemoveFromHierarchy();
            s.Word.style.color = Color.clear;                                   // the word stays FM's to write and to hide
            s.Row = DealView.Stars(s.Word, stars); s.Key = stars.Key;
        }
        // the column's hover text says the same in one word, and is as empty
        if (s.Tip != null && Words.TryGetValue(Halves(stars), out string word) && s.Said != word && string.IsNullOrWhiteSpace(s.Tip.text)) { s.Tip.text = word; s.Said = word; }
    }
    private static void Clear(Spot s)
    {
        s.Row.RemoveFromHierarchy(); s.Row = null; s.Key = "";
        if (s.Word != null) s.Word.style.color = new StyleColor(StyleKeyword.Null);
        if (s.Bare) { s.Word = null; s.Here?.RemoveFromHierarchy(); s.Here = null; }      // placed afresh next time
        if (s.Said != null && s.Tip != null && s.Tip.text == s.Said) s.Tip.text = "";
        s.Said = null;
    }
    private static int Halves(DealRule.Stars s) => (int)Math.Round(s.Value * 2) + (s.Youth ? 0 : 10);

    // ---- what FM knows of the eleven ------------------------------------------------------------------------------------------------

    private static Reading For(TypedValue tactic, VisualElement at, float now)
    {
        foreach (var r in Readings) try { if (r.Tactic.Equals(tactic)) return r; } catch { }
        if (Readings.Count >= 4) { var old = Readings.OrderBy(r => r.Used).First(); Stop(old); foreach (var s in Spots) if (s.Of == old) s.Of = null; Readings.Remove(old); }
        var made = new Reading { Tactic = tactic, Used = now, At = Names(("tactic", tactic), ("team", Fm.Rewrap(Fm.Context(at, "team", out _, true)) ?? ClubOurs.Team)) };
        Readings.Add(made); return made;
    }

    // Names to ask from, on a node of our own (Fm.Place)
    private static ClubAsk.Place Names(params (string Name, TypedValue Value)[] names)
    {
        var p = new ClubAsk.Place { Ours = true };
        foreach (var (_, v) in names) if (v != null) p.Held.Add(v);
        if (ClubOurs.Human is { } human) { p.Held.Add(human); names = names.Append(("human", human)).ToArray(); }
        p.Key = Fm.Place((name, e) => { if (_lines++ < 40) Out.Line($"{Part}: '{name}' set, but: {Settings.FirstLine(e.Message)}"); }, names);
        return p;
    }

    private static void Read(Reading r, float now, long until)
    {
        if (now - r.Used > Rest) { if (r.Eleven != null) Stop(r); return; }     // what it found stays, for when the page is back
        if (r.Eleven == null)
        {
            _readings++; r.Eleven = Asks("the eleven", r); r.RowsAt = -100f;
            r.Eleven.List(r.Tactic, "TacticalPositionsCombined", rows => Rows(r, rows, Time.realtimeSinceStartup), null, 11);
        }
        long mark = (long)(now * 10);
        r.Eleven.Tick(now, until, mark, "", true);
        r.Roles?.Tick(now, until, mark, "", true);
        if (r.New && r.Roles.Rounds > 0 && r.Men.Any(m => m.Whole)) { r.New = false; Ask(r); }      // an empty place has nobody to ask for
        r.Stars?.Tick(now, until, mark, "", true);
        if (r.Stars == null || r.Stars.Rounds == 0 || r.Stars.Version == r.Heard) return;
        r.Heard = r.Stars.Version;
        var all = new Dictionary<int, DealRule.Stars>();
        foreach (var m in r.Men)
        {
            if (m.Whole) all[m.Slot] = m.Stars;
            for (int k = 0; k < 2; k++) if (m.Said[k] != "" && TacticStarsRule.Known(m.Is[k].Hi)) Words[(int)m.Is[k].Hi] = m.Said[k];
        }
        r.Figures = all;
    }

    private static Pulse Asks(string what, Reading r) => new(Part, what, Every, r.At) { Silent = _readings > 3 };       // the log needs no more than the first ones

    // FM's list of the places in the tactic. Whoever stands in one is asked for again and again (Roles), so the list itself matters only
    // when it is another one, and where FM should make a new one each time it is still not read more than now and then
    private static void Rows(Reading r, List<TypedValue> rows, float now)
    {
        if (rows.Count == 0 || rows.Count == r.Men.Count && r.Roles != null && now - r.RowsAt < 20f) return;
        r.RowsAt = now; r.Roles?.End(); r.New = false;
        var men = rows.Select(x => new Man { Row = x }).ToList(); r.Men = men;
        var p = r.Roles = Asks("their places and roles", r);
        foreach (var m in men)
        {
            p.Num(m.Row, "TeamSelectionIndex", x => { m.Slot = (int)x; r.New = true; });
            p.Record(m.Row, "Player", v => { if (m.Who != null) r.Figures.Remove(m.Slot); m.Who = Fm.Rewrap(v); r.New = true; });      // another one: the last one's stars go at once
            for (int k = 0; k < 2; k++)
            {
                int side = k; string of = side == 0 ? "IP" : "OOP";
                // FM's own values, as FM made them: it takes the ones it hands us back once the ask is let go
                p.Any(m.Row, of + "Position", v => { m.Spot[side] = TypedValue.CreateCopyFrom(v); r.New = true; });
                p.Any(m.Row, of + "Role", v => { m.Role[side] = TypedValue.CreateCopyFrom(v); r.New = true; });
            }
        }
    }

    private static void Ask(Reading r)
    {
        r.Stars?.End(); r.Heard = 0;
        var p = r.Stars = Asks("their abilities", r);
        foreach (var m in r.Men.Where(m => m.Whole))
        {
            m.Fm = double.NaN;
            for (int k = 0; k < 2; k++)
            {
                int side = k; m.Is[side] = (double.NaN, double.NaN); m.Said[side] = "";
                var at = Names(("tactic", r.Tactic), ("person", m.Who), ("positionmask", m.Spot[side]), ("rolemask", m.Role[side]));
                p.Num(r.Tactic, "PlayerContextRoleAbility.MinValue", x => m.Is[side].Lo = x, at);
                p.Num(r.Tactic, "PlayerContextRoleAbility.MaxValue", x => m.Is[side].Hi = x, at);
                p.Text(r.Tactic, "PlayerContextRoleAbilityRatingString", w => m.Said[side] = w, at);
            }
            p.Num(r.Tactic, "PlayerContextTacticAbility.MaxValue", x => m.Fm = x, Names(("tactic", r.Tactic), ("teamselectionindex", TypedValue.Create(m.Slot))));
        }
    }

    private static void Stop(Reading r) { r.Eleven?.End(); r.Roles?.End(); r.Stars?.End(); r.Eleven = r.Roles = r.Stars = null; r.New = false; }

    // ---- the log --------------------------------------------------------------------------------------------------------------------

    private static void Tell(float now)
    {
        var up = Spots.Where(s => s.Pitch && s.Since > 0f && s.At.panel != null).ToList();
        if (up.Count == 0) { _sayAt = -1f; return; }
        var cells = Spots.Where(s => !s.Pitch && s.At.panel != null && Seen(s.Root)).ToList();
        _sayAt = now + 120f;
        var r = up.Select(s => s.Of).FirstOrDefault(x => x != null);
        if (_lines++ < 40) Out.Line($"{Part}: FM has no ability in {up.Count} places after {_loads} loading screens; {up.Count(s => s.Row != null)} show it from the two roles{(up.All(s => s.Row != null) ? "" : " (of the others " + string.Join(", ", up.Where(s => s.Row == null).Select(Why).GroupBy(w => w).Select(g => $"{g.Count()} {g.Key}")) + ")")}"
            + $"; the table: {cells.Count} cells, {cells.Count(s => s.Row != null)} show it, {cells.Count(s => s.Row == null && s.Since > 0f && s.Of?.Figures.ContainsKey(s.Slot) == true)} of the eleven's empty, {cells.Count(s => s.Slot < 0)} without a place; {_searches} searches, {_found} found by them"
            + $"; the eleven, in and out of possession > shown (FM's): {(r == null ? "not read" : Men(r))}; against FM's own: {(r == null ? "-" : Against(r))}");
    }
    private static string Why(Spot s) => s.Slot < 0 ? "without a place" : s.Of == null ? "without a tactic" : !s.Of.Figures.ContainsKey(s.Slot) ? "not read" : "without the two";
    private static string Men(Reading r) => string.Join(", ", r.Men.Select(m => $"{TacticStarsRule.Say(m.Is[0].Hi)} {TacticStarsRule.Say(m.Is[1].Hi)} > {TacticStarsRule.Say(TacticStarsRule.Both(m.Is[0].Hi, m.Is[1].Hi))} ({TacticStarsRule.Say(m.Fm)})"));
    private static string Against(Reading r) => TacticStarsRule.Compare(r.Men.Select(m => (m.Fm, TacticStarsRule.Both(m.Is[0].Hi, m.Is[1].Hi))).ToList());

    private static Reading _check;
    private static void Check(float now)
    {
        if (_check == null)
        {
            var s = Spots.FirstOrDefault(x => x.At.panel != null && x.Root != null && Seen(x.Root));
            if (s == null || Spots.Any(x => x.Of != null)) { _checkAt = -1f; return; }      // the page has gone; or FM has none, and Tell says it
            if (Fm.Rewrap(Fm.Context(s.Root, "tactic", out _, true)) is not { } tactic) { _checkAt = -1f; return; }
            _check = For(tactic, s.Root, now); return;
        }
        if (_check.Stars is { Rounds: > 0 })
        {
            _checked = true; Out.Line($"{Part}: FM's ability in the tactic and the average of the two roles: {Against(_check)}; the eleven, in and out of possession > ours (FM's): {Men(_check)}");
        }
        else if (now < _checkAt + 6f && Readings.Contains(_check)) { _check.Used = now; return; }
        else if (_lines++ < 40) Out.Line($"{Part}: the eleven could not be read to compare ({_check.Men.Count} men, {_check.Men.Count(m => m.Whole)} with places and roles)");
        _check = null; _checkAt = -1f;
    }
}
