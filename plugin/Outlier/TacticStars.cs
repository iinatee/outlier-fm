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
// FM's own element for it: as soon as FM has its figure again it hides that element, and ours with it. Reads only; the tactic is never
// touched. A player whose roles FM can't judge either (somebody else's, not scouted) keeps the word.
//
// The places are named in FM's templates by tactic_ability.py. Nothing is read from FM while the abilities show, but for one comparison
// a session of FM's figures with ours, for the log.
internal static class TacticStars
{
    private const string Part = "tacticstars", Root = "OlrTacticAbility", Switch = "OlrStarsOr", None = "RangeInvalidVisible", TipText = "TacticAbilityTooltipText";
    private const int Most = 160, AFrame = 4;
    private const float Sure = 0.6f, Again = 2f, Rest = 3f, Every = 3f, WordSize = 10f;     // how long the word has stood before it counts; whose place it is looked up again; a reading nobody uses stops; FM asked anew

    // a place that shows this ability: where FM writes its word when it has none
    private sealed class Spot
    {
        public VisualElement Root, In; public TextElement Word, Tip;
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
        public bool New; public float Used, RowsAt = -100f; public int Heard;
    }

    private static readonly List<Spot> Spots = new();
    private static readonly HashSet<IntPtr> Met = new();
    private static readonly List<Reading> Readings = new();
    private static readonly Dictionary<int, string> Words = new();             // FM's word for each number of half stars, as it gives them
    private static int _i, _errors, _lines, _loads, _readings;
    private static float _checkAt = -1f, _sayAt = -1f; private static bool _checked;

    public static void NewSave()
    {
        foreach (var r in Readings) Stop(r);
        Readings.Clear(); Spots.Clear(); Met.Clear(); _checkAt = _sayAt = -1f; _check = null; _loads++;
    }

    // ---- where it is shown --------------------------------------------------------------------------------------------------------

    // from PitchNames: a marker on a pitch has got its player
    public static void Marker(VisualElement inside)
    {
        if (_errors > 5) return;
        VisualElement e = inside;
        for (int i = 0; e != null && i < 30 && e.name != "tactics-draggable"; i++) e = e.hierarchy.parent;
        if (e?.Q(Root, (string)null) is { } at && at.Q(None, (string)null) is { } none) Add(at, none);      // the other pitches' have the switch below
    }

    // from Fade's hook on FM turning a switch: FM's own template for stars, now showing its word for none
    public static void Turned(BindableSwitchElement turner, int index)
    {
        if (index != 1 || _errors > 5 || turner.name != Switch) return;
        VisualElement e = turner.hierarchy.parent;
        for (int i = 0; e != null && i < 10; i++, e = e.hierarchy.parent) if (e.name == Root) { Add(e, turner); return; }
    }

    private static void Add(VisualElement root, VisualElement within)
    {
        if (!Met.Add(within.Pointer)) return;
        if (Spots.Count >= Most)
        {
            for (int i = 0; i < Spots.Count && Spots.Count > Most / 2; ) if (Spots[i].In.panel == null) Forget(i); else i++;
            if (Spots.Count >= Most) Forget(0);
        }
        Spots.Add(new Spot { Root = root, In = within });
    }
    private static void Forget(int i) { Met.Remove(Spots[i].In.Pointer); Spots.RemoveAt(i); }

    // Tactics has opened: once a session FM's figures are compared with ours
    public static void Opened(VisualElement page) { if (!_checked && page?.name == "TacticalPlannerTool") _checkAt = Time.realtimeSinceStartup + 6f; }

    // ---- a frame ------------------------------------------------------------------------------------------------------------------

    public static void Tick(float now)
    {
        if (Spots.Count == 0 || _errors > 5) return;
        try
        {
            for (int n = Math.Min(AFrame, Spots.Count); n > 0; n--) { if (_i >= Spots.Count) _i = 0; Look(Spots[_i++], now); }
            if (_checkAt > 0f && now > _checkAt) Check(now);
            if (Readings.Count == 0) return;
            long until = Idle.ForPage(1.0);
            for (int i = 0; i < Readings.Count; i++) Read(Readings[i], now, until);
            if (_sayAt > 0f && now > _sayAt) Tell(now);
        }
        catch (Exception e) { if (_errors++ < 3) Out.Line($"{Part}: {Settings.FirstLine(e.Message)}"); }
    }

    private static void Look(Spot s, float now)
    {
        if (s.In.panel == null) { s.Since = -1f; return; }                    // FM keeps a page it left, and brings it back
        if (s.Word == null)
        {
            s.Word = Text(s.In); if (s.Word == null) return;
            s.Tip = s.Root.Q(TipText, (string)null)?.TryCast<TextElement>();
            if (s.Tip == null) s.Word.style.fontSize = WordSize;               // a marker, where the word at its own size runs under the feet
        }
        if (s.Word.panel == null || !s.Word.areAncestorsAndSelfDisplayed) { s.Since = -1f; s.WhoseAt = 0f; if (s.Row != null) Clear(s); return; }
        if (s.Since < 0f) s.Since = now;
        // a page that opens may show it for a moment; once the eleven are known there is nothing to wait for
        if (s.Of == null && now - s.Since < Sure && !Readings.Exists(r => r.Figures.Count > 0)) return;
        if (now >= s.WhoseAt)
        {
            s.WhoseAt = now + Again;
            var tactic = Fm.Rewrap(Fm.Context(s.Word, "tactic", out _, true));
            double slot = ClubAsk.Number(Fm.Context(s.Word, "teamselectionindex", out _, true));
            s.Slot = double.IsNaN(slot) ? -1 : (int)slot; s.Of = tactic == null || s.Slot < 0 ? null : For(tactic, s.Word, now);
            if (_sayAt < 0f && s.Of != null) _sayAt = now + 4f;
        }
        if (s.Of == null) { if (s.Row != null) Clear(s); return; }
        s.Of.Used = now;
        if (s.Of.Figures.TryGetValue(s.Slot, out var stars) && stars.Known) Show(s, stars); else if (s.Row != null) Clear(s);
    }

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
        s.Row.RemoveFromHierarchy(); s.Row = null; s.Key = ""; s.Word.style.color = new StyleColor(StyleKeyword.Null);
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
            p.Record(m.Row, "Player", v => { m.Who = Fm.Rewrap(v); r.New = true; });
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
        var up = Spots.Where(s => s.Since > 0f && s.In.panel != null).ToList();
        if (up.Count == 0) { _sayAt = -1f; return; }
        _sayAt = now + 120f;
        var r = up.Select(s => s.Of).FirstOrDefault(x => x != null);
        if (_lines++ < 40) Out.Line($"{Part}: FM has no ability in {up.Count} places after {_loads} loading screens; {up.Count(s => s.Row != null)} show it from the two roles"
            + $"; the eleven, in and out of possession > shown (FM's): {(r == null ? "not read" : Men(r))}; against FM's own: {(r == null ? "-" : Against(r))}");
    }
    private static string Men(Reading r) => string.Join(", ", r.Men.Select(m => $"{TacticStarsRule.Say(m.Is[0].Hi)} {TacticStarsRule.Say(m.Is[1].Hi)} > {TacticStarsRule.Say(TacticStarsRule.Both(m.Is[0].Hi, m.Is[1].Hi))} ({TacticStarsRule.Say(m.Fm)})"));
    private static string Against(Reading r) => TacticStarsRule.Compare(r.Men.Select(m => (m.Fm, TacticStarsRule.Both(m.Is[0].Hi, m.Is[1].Hi))).ToList());

    private static Reading _check;
    private static void Check(float now)
    {
        if (_check == null)
        {
            var s = Spots.FirstOrDefault(x => x.In.panel != null && x.Root.areAncestorsAndSelfDisplayed);
            if (s == null || Spots.Any(x => x.Of != null)) { _checkAt = -1f; return; }      // the page has gone; or FM has none, and Tell says it
            if (Fm.Rewrap(Fm.Context(s.In, "tactic", out _, true)) is not { } tactic) { _checkAt = -1f; return; }
            _check = For(tactic, s.In, now); return;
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
