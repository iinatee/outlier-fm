using System;
using System.Collections.Generic;
using System.Linq;
using FM.UI;
using Il2CppInterop.Runtime;
using SI.Bindable;
using SI.Core;
using SI.Translation;
using SI.UI;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// Tactics while a match is on (owner 24 Dec 2026 01:57 on 0.20: "Why is this so zoomed out, and untidy"; 02:15 "Build all as drawn": v3, drawing 7). MatchShapePlan says
// what goes where, ShapeRule what is said, MatchNow knows the match; here is what FM is asked beside it, what of FM's is moved, and what is pressed.
//
//  * The pitch stays FM's, with its drag and drop, its places and its roles, in a tile like ours; so do the row over it (the two rows of FM's as one, on your
//    club's colours) and the bar under it. Only styles written on the elements and a picture behind them: all of it can be taken back.
//  * FM's table stays where it is, out of sight under our two lists, and does the work: a swap is a press in FM's own list of who takes a man's
//    place (the arrow beside his name), a role is chosen in FM's own list of roles, which is opened under our button.
//  * It never empties: what FM hasn't said yet, or says no more for a moment, stays as it was (NowBook), and each part is changed in place.
//  * Off, too little room, a fault: FM's table as 0.19 has it (MatchTable.cs).
//  * On the grid ([Views] MatchGrid; MatchGridShape.cs) the lists are replaced by every instruction and the match's own figures: FM's lists of choices for them
//    are read and pressed by MatchSet.cs. Too little room for that, or a fault in it: the two lists as before.
// [Views] TacticsPage. Log: "matchshape:".
internal static partial class MatchShape
{
    private const string Part = "matchshape";
    private const float Hold = 0.12f, Patient = 6f, Veil = 1.4f;

    private sealed class Said { public readonly NowSaid N = new(); public int Slot = ShapeMan.Unsaid, Step, Out = -1; public bool Sub; public string Plays = ""; public double Season = double.NaN; }

    // Who stands where, by the markers on FM's own pitch: Marks[i] is about the place At[i], and that is the man with the number No[i]
    private sealed class Field { public List<VisualElement> Marks; public List<TypedValue> At; public Pulse P; public int[] No, Slot; public int Heard = -1; }

    // What is known of one match's tactic; it stays while the page comes and goes
    private sealed class State
    {
        public MatchNow.Match M; public readonly ShapeFacts F = new(); public TypedValue Tactic; public ClubAsk A = new(Part) { Stays = true }, Tweaks; public Pulse Now; public ClubAsk.Place At;
        public MatchNow.Feed<Said> Men; public Field Field; public Dictionary<int, int> Stand; public float FieldAt, MarksAt; public int Pitches; public readonly HashSet<string> New = new(); public readonly Dictionary<string, float> Due = new();
        public int Squad = -1, MenAt = -1, Pitch = -1, Asked = -1, Mentality = -1; public float StillAt = -1, ReadAt;
        public void Mark(params string[] parts) { foreach (string p in parts) New.Add(p); }
        public void Up() { Field?.P.End(); Field = null; Stand = null; FieldAt = 0; Healed(); }                           // FM's pitch is gone, and with it the places it was asked from
        public void End() { A.End(); Now?.End(); Tweaks?.End(); Men?.End(); Up(); }
    }

    // FM's page and ours on it
    private sealed class Page
    {
        public StreamedTable List; public VisualElement Panel, First, Table, Pitch, Nav, NavL, NavR, Band, Host, Line; public ClubView Under; public MatchLift Lift; public int Heard = -1; public string BandAt = ""; public TextElement Words, Who; public ClubView View; public StageCard Card;
        public float X, Y, W, H, K = 1, PH, SmallAt = -1, Edge, OutAt = -1, From, Since, NextFind, NextRoom, NextRows, GoneAt = -1, NavAt; public bool Early, Dressed, Shown, Built, Veiled, Wide, Hid, Far; public int Still; public bool? TweaksOut; public float Col, OverAt = -1, RoomAt; public List<VisualElement> Grass, Frames; public readonly HashSet<IntPtr> Tiles = new(); public float PitchesAt, TightAt = -1; public int PitchN; public bool Aside; public Vector2 Moved; public string Open = "", Told;  public bool Same;
        public bool Grid, Again, Back; public MatchSet Set;                          // Grid: MatchGrid's page rather than MatchShapePlan's; Again: something was chosen on it
        public readonly List<Action> Undo = new();                            // what was written on FM's elements, taken back
    }

    private static bool _gridOff;
    private static bool GridOn => MatchNow.GridOn && !_gridOff;
    // Either of the two pages, whole or one part of it
    private static Bx Whole(Page p, State s, float w, float h) => p.Grid ? MatchGrid.ShapePage(s.F, s.M.Stage.F, w, h) : MatchShapePlan.Build(s.F, w, h);
    private static Bx One(Page p, State s, string k, float w, float h) => p.Grid ? MatchGrid.ShapePart(s.F, s.M.Stage.F, k, w, h) : MatchShapePlan.Part(s.F, k, w, h);
    // What the match page and the page before call their parts, in this one's
    private static string[] Here(string raw) => raw switch
    {
        "left" => new[] { "seats", "worth" }, "eleven" => new[] { "own" }, "bench" => new[] { "seats" }, "band" => new[] { "mom", "events" }, "pitch" => new[] { "own", "net", "heat" }, "best" or "squad" => new[] { "own", "seats" }, "advice" => new[] { "dugout" },
        "set" => new[] { "in", "out", "work", "menu" }, "worth" or "work" or "stats" or "shots" => new[] { raw }, _ => Array.Empty<string>()
    };
    private static readonly HashSet<string> Fresh = new();

    private static (float X, float Y, float W, float H)? _stood;               // where ours stood once FM's page had settled
    private static Page _p; private static State _s; private static bool _broken; private static int _faults, _notes, _blinks, _small;
    private static void Note(string s) { if (_notes++ < 160) Out.Line($"{Part}: {s}"); }
    internal static bool Up => _p is { Shown: true, Far: false };
    // FM's page is there and held out of sight till ours stands on it
    internal static bool Veils(VisualElement panel) => _p is { Veiled: true } p && p.Panel.Pointer == panel.Pointer;
    internal static bool Lies => _p is { Shown: true, Far: false, Veiled: false, Host: { panel: not null } h } && h.areAncestorsAndSelfDisplayed;      // on the screen now (MatchNow)
    // The bar's words about what waits are ours, on both of FM's tabs (MatchTable writes them otherwise)
    internal static bool Speaks => _p is { Built: true };
    private static bool Wanted => !_broken && !Settings.PartOff(Part) && Settings.On("TacticsPage");

    public static void Opened(VisualElement panel)
    {
        if (panel?.name != "MatchTactics") return;
        Leave(); if (!Wanted || !MatchMode.Live) return;
        _p = new Page { Panel = panel, From = Time.realtimeSinceStartup, Since = Time.realtimeSinceStartup }; _blinks = 0;
        // FM's page as it was laid out isn't shown first and then changed
        if (panel.hierarchy.childCount > 0) { _p.First = panel.hierarchy[0]; _p.First.style.opacity = 0; _p.Veiled = true; }
    }
    public static void NewSave() { _two = false; Leave(); Emptied(); _s?.End(); _s = null; _wish = null; }

    private static void Leave() { if (_p is not { } p) return; _p = null; Dropping(); _role = null; _check = null; _s?.Up(); Take(p); TabKeep.Release(); }
    // Both pitches, and beside them no room for ours: on 16:9 they leave 642 units of the page, on 21:9 1216. FM has its own page for as long as that is so, and ours comes back
    // with the room (0.47.0 gave the page up for good: "Combined" pressed after "Both" was FM's page until Tactics was opened anew)
    private static bool _two;                                                  // that was how the page was last seen: FM opens it the same way, and ours isn't shown ahead of it
    private static void Aside(Page p)
    {
        Note($"both pitches leave {Left(p):0} beside them, too little for ours: FM's page until there is room");
        Dropping(); _role = null; _check = null; _s?.Up(); Take(p); TabKeep.Release(); p.Aside = _two = true; p.TightAt = -1; p.NextRoom = 0;
        if (_spare?.Host is { } kept) { kept.style.display = DisplayStyle.None; kept.RemoveFromHierarchy(); }
    }
    // True: there is room again, and ours is made as at an opening
    private static bool Returns(Page p, float now)
    {
        p.From = p.Since = now; if (now < p.NextRoom) return false; p.NextRoom = now + 0.05f;
        if (p.Pitch?.panel == null) { p.Pitch = p.Panel.Q("PitchesWidthStyleSetter", (string)null); return false; }
        if (!p.Pitch.areAncestorsAndSelfDisplayed || !(Left(p) >= ShapeRule.Least)) return false;
        Note("room beside FM's pitch again: ours comes back"); p.Aside = _two = false; p.NextRoom = p.NextFind = 0;
        if (p.Table?.panel != null) Put(p, p.Table, q => q.opacity = 0, q => q.opacity = StyleKeyword.Null);          // not FM's table for the moment ours takes
        p.Lift = null;                                                       // ended with ours: the page goes up under the bar again
        p.Table = null; return true;
    }
    // What FM's pitches leave of the page's width once their column is as wide as they are; none on the screen: NaN
    private static float Left(Page p) { float w = Needs(p.Pitch, out _, out _, out _); return w > 0 ? p.Pitch.hierarchy.parent.worldBound.xMax - p.Pitch.worldBound.xMin - w - MatchStage.Gap : float.NaN; }
    private static void Unveil(Page p) { if (!p.Veiled) return; p.Veiled = false; try { p.First.style.opacity = StyleKeyword.Null; } catch { } }
    // ---- opened again ------------------------------------------------------------------------------------------------------------------------------------------------

    // FM builds its page anew each time, and nothing moves on the screen for that long, 0.2 s (owner 25 Dec 2026, 93: "Remove FM's short pause and make it smooth"). So
    // what moves does so before and after: at the press our part of the page, kept from the last time, comes on in place of the match page (MatchNow.Ahead); FM builds under
    // that picture; then the rest of FM's page comes on round it
    internal static bool Ready(MatchNow.Match m, VisualElement root) => _p == null && Wanted && !_two && _spare is { } was && was.M == m && was.At.width > 100 && was.On == root.worldBound.size;
    // on: 0 out of sight, 1 there
    internal static void Early(VisualElement root, float on)
    {
        if (_p != null || _spare is not { } was) return; var s = was.Host.style;
        if (on <= 0) { s.display = DisplayStyle.None; s.opacity = StyleKeyword.Null; was.Host.RemoveFromHierarchy(); return; }
        if (was.Host.hierarchy.parent?.Pointer != root.Pointer) { root.hierarchy.Add(was.Host); var o = root.worldBound; s.translate = StyleKeyword.Null; s.left = was.At.x - o.x; s.top = was.At.y - o.y; s.width = was.At.width; s.height = was.At.height; s.display = DisplayStyle.Flex; }
        s.opacity = on;
    }
    internal static bool Coming => _p != null;

    private static float _rise = -1; private const float Rise = 0.16f;
    internal static bool Rising => _rise >= 0;
    internal static void Rose(float dt)
    {
        if (_rise < 0) return; if (_p is not { Veiled: true, First: { panel: not null } first } p) { _rise = -1; return; }
        _rise = Math.Min(1, _rise + Math.Min(dt, 0.034f) / Rise); float on = _rise * _rise * (3 - 2 * _rise); if (_rise >= 1) { _rise = -1; Unveil(p); if (p.Host != null) p.Host.style.opacity = StyleKeyword.Null; MatchNow.Swapped(); return; }
        first.style.opacity = on; if (!p.Early && p.Host != null) p.Host.style.opacity = on;
    }
    private static void Come(Page p) { if (!p.Veiled || MatchNow.Covered) { Unveil(p); if (p.Host != null) p.Host.style.opacity = StyleKeyword.Null; return; } _rise = 0; if (!p.Early) p.Host.style.opacity = 0; }

    private sealed class Spare { public Rect At; public Vector2 On; public MatchNow.Match M; public VisualElement Host; public ClubView View; public StageCard Card; public void End() { try { View.Dispose(); } catch { } try { Card.End(); } catch { } try { Host.RemoveFromHierarchy(); } catch { } } }
    private static Spare _spare;
    private static void Emptied() { _spare?.End(); _spare = null; }
    private static void Take(Page p, bool fault = false)
    {
        Unveil(p); Dropped(p); p.Lift?.End();
        // drawn once, ours is kept for the next time FM opens its page in this match: then only what is another by then is made again
        if (p.Grid && p.Shown && p.View != null && p.Card != null && _s != null && !fault) { try { var at = p.Host.worldBound; var on = p.Panel.worldBound.size; p.Card.Shut(); p.Host.style.display = DisplayStyle.None; _spare?.End(); _spare = new Spare { At = at, On = on, M = _s.M, Host = p.Host, View = p.View, Card = p.Card }; } catch { _spare = null; } }
        else { try { p.View?.Dispose(); } catch { } p.Card?.End(); }
        foreach (var u in p.Undo) try { u(); } catch { }
        p.Undo.Clear();
        p.PH = p.NavAt = 0; p.Dressed = false; p.Col = 0; p.OverAt = -1; p.Grass = p.Frames = null; p.Tiles.Clear(); p.PitchN = 0; p.SmallAt = -1; p.Nav = p.NavL = p.NavR = null; try { p.Under?.Dispose(); } catch { } try { p.Band?.RemoveFromHierarchy(); } catch { } p.Under = null; p.Band = null; p.Heard = -1; p.BandAt = ""; _band = null; p.Hid = false; p.Moved = Vector2.zero; p.TweaksOut = null;
        if (p.Card != null) try { p.Card.Host.RemoveFromHierarchy(); } catch { }
        foreach (var e in new VisualElement[] { p.Host, p.Who }) try { e?.RemoveFromHierarchy(); } catch { }
        p.View = null; p.Card = null; p.Set = null; p.Grid = p.Again = p.Back = false; p.Host = null; p.Who = null; p.Told = null; p.Shown = p.Built = p.Far = false; p.Still = 0;
    }

    public static void Tick(float now)
    {
        if (_p is not { } p) { Over(now); return; }
        try
        {
            // FM says once that it opened this page: a moment out of the tree isn't its end
            if (p.Panel.panel != null) p.OutAt = -1; else { if (p.OutAt < 0) p.OutAt = now; if (now - p.OutAt > 1f) Leave(); return; }
            if (!MatchMode.Live) { Leave(); return; }
            if (p.Host == null && MatchNow.Elsewhere(p.Panel)) { p.From = p.Since = now; return; }      // only on the way to Set Pieces, Penalties or Opposition Instructions
            if (p.Veiled && now - p.From > Veil) Unveil(p);
            if (!Wanted) { Take(p); return; }
            if (p.Aside && !Returns(p, now)) return;
            (p.Lift ??= new MatchLift(p.Panel, Note)).Tick(now);
            // FM's other tab may be the one that is open: what takes too long is counted from when its table is there to be seen
            if (now >= p.NextFind && (p.Table?.panel == null || p.Pitch?.panel == null)) { p.NextFind = now + (now - p.From < 1f ? 0.02f : 0.25f); Find(p, now); if (_p != p) return; }
            if (p.Table?.panel == null || p.Pitch?.panel == null) return;
            if (!There(p)) p.Since = now;
            if (MatchNow.Serve(p.Panel, now) is not { Sides: true } m) { if (now - p.Since > Patient && p.Host == null) { Note("the match isn't known: FM's page stays"); Leave(); } return; }
            if (_s == null || _s.M != m) { _s?.End(); _s = new State { M = m }; _s.F.Match = m.F; }
            if (!p.Same) { p.Same = true; if (_s.Tactic != null && Behind(p) is { } behind && !behind.Equals(_s.Tactic)) { _s.End(); _s = new State { M = m }; _s.F.Match = m.F; } }
            if (_s.Tactic == null && !Begin(p, _s)) { if (now - p.Since > Patient) { Note("no tactic behind the page: FM's page stays"); Leave(); } return; }
            Read(p, _s, now); Stand(p, _s, now);
            if (_p != p || p.Host == null) return;
            Colours(p, _s); Paint(p, _s, now); Waits(p, _s); Wished(p, _s, now); Swapping(p, _s, now); if (_p == p) Choosing(p, _s, now); if (_p == p) Checking(p, _s, now); if (_p != p) return;
            if (_drop is { } w) { w.A.Pump(Idle.ForPage(2)); if (_drop == w && now - w.From > 1.5f) { Note("the marker's man didn't come"); w.A.End(); _drop = null; } }
        }
        catch (Exception e)
        {
            if (p.Grid && _p == p) { _gridOff = true; Note($"the grid is off for this session: {Hover.FirstLine(e.Message)} {ClubPage.Where(e)}"); Take(p, true); Emptied(); p.Since = now; return; }
            _broken = ++_faults >= ClubStage.MaxFaults;
            Note($"{(_broken ? "off for this session" : "fault")}: {Hover.FirstLine(e.Message)} {ClubPage.Where(e)}"); Leave(); Emptied();
        }
    }

    // The match is over: what was asked of it is given back
    private static void Over(float now)
    {
        if (_s != null && MatchNow.Past(now)) { Emptied(); _s.End(); _s = null; }
    }

    // ---- where it stands ----------------------------------------------------------------------------------------------------------------------------------

    private static VisualElement First(VisualElement e, Func<VisualElement, bool> of, int deep = 0, int most = 30)
    {
        if (e == null || deep > most) return null;
        if (of(e)) return e;
        for (int i = 0; i < e.hierarchy.childCount; i++) if (First(e.hierarchy[i], of, deep + 1, most) is { } hit) return hit;
        return null;
    }

    // Team Shape is the tab that is open. The other one doesn't put it away: it stands beside the screen till it is opened again, and ours with it (TabKeep)
    private static bool There(Page p) => p.Table.areAncestorsAndSelfDisplayed && !TabKeep.Aside;
    private static void Turned()
    {
        if (_p is not { Host: { } host } p || p.Far == TabKeep.Aside || !p.Shown && !p.Far) return;
        p.Far = !p.Far; host.style.translate = p.Far ? TabKeep.Beside : TabKeep.Home; if (p.Far) { p.Card.Shut(); Dropped(p); }
    }

    private static void Find(Page p, float now)
    {
        p.Table = p.Panel.Q("InMatchExpanded", (string)null); p.Pitch = p.Panel.Q("PitchesWidthStyleSetter", (string)null); p.Dressed = false; p.Hid = false;
        // the table of 0.19 is laid out for 21:9 only, and this page with it
        if (p.Table == null) return; if (p.Table.Q("OlrMatchFoot", (string)null) != null) { TabKeep.Hold(p.Table, Turned); return; }
        if (!p.Table.areAncestorsAndSelfDisplayed) p.Since = now; else if (now - p.Since > 2f) { Note("FM's own table is there (not a wide screen?): FM's page stays"); Leave(); return; }
        p.Table = null;                                                      // not filled yet
    }

    // style: what is written on an element of FM's, back: how it is taken back. All of it goes with the page
    private static void Put(Page p, VisualElement e, Action<IStyle> style, Action<IStyle> back) { style(e.style); p.Undo.Add(() => { if (e.panel != null) back(e.style); }); }
    private static StyleScale By(float k) => new(new UnityEngine.UIElements.Scale(new Vector3(k, k, 1f)));
    private static readonly StyleTransformOrigin Corner = new(new TransformOrigin(0, 0, 0)), Middle = new(StyleKeyword.Null);
    private static bool Set(float a, float b) => Math.Abs(a - b) < 0.6f;

    private static void Stand(Page p, State s, float now)
    {
        bool there = p.Table.panel != null && p.Pitch.panel != null && There(p); if (p.Far) { if (!there) return; p.Far = false; if (p.Host != null) p.Host.style.translate = TabKeep.Home; }
        // one pitch or both: ours makes room at once
        if (there && p.Pitch.worldBound.xMax is var edge && !Set(edge, p.Edge)) { p.Edge = edge; p.NextRoom = 0; }
        if (there && now >= p.PitchesAt) { p.PitchesAt = now + 0.06f; if (Pitches(p) is var n && n != p.PitchN) { p.PitchN = n; p.NextRoom = 0; }
            // for a tenth of a second: FM lays its page out in steps
            if (n < 2 || !(Left(p) < ShapeRule.Least)) p.TightAt = -1; else if (p.TightAt < 0) p.TightAt = now; else if (now - p.TightAt > 0.1f) { Aside(p); return; } }
        if (there && p.Host != null && Over(p, now)) return;
        if (there && (now >= p.NextRoom || !p.Dressed)) { p.NextRoom = now + (p.Shown ? 0.25f : 0.02f); Dress(p, now); Room(p, s, now); if (_p != p) return; }
        if (p.Host == null) return;
        if (there && !p.Built && now - p.Since > Patient) { Note("FM hasn't said who plays: FM's page stays"); Leave(); return; }
        // FM's row on top gets its height in steps (100 to 125 units in the first tenths of a second): ours comes on once its place has stopped moving
        if (there && p.Built && (p.Shown || p.OverAt < 0 && ShapeRule.Settled(now - p.RoomAt, now - p.Since)))
        {
            if (p.GoneAt >= 0) { if (p.Shown && _blinks++ < 5) Note($"FM's page was away for {(now - p.GoneAt) * 1000:0} ms: ours stayed"); p.GoneAt = -1; }
            // FM's table goes on under ours, out of sight
            if (!p.Hid) { p.Hid = true; Put(p, p.Table, q => q.opacity = 0, q => { q.opacity = StyleKeyword.Null; q.translate = StyleKeyword.Null; }); }
            if (p.Shown) return;
            p.Shown = true; _two = false; p.Host.style.display = DisplayStyle.Flex; Come(p); if (_blinks < 3) Note($"shown {(now - p.From) * 1000:0} ms after FM opened its page");
        }
        else if (p.Shown && !there)
        {
            if (p.GoneAt < 0) p.GoneAt = now;
            if (now - p.GoneAt > Hold) { p.Shown = false; p.GoneAt = -1; p.Host.style.display = DisplayStyle.None; p.Card.Shut(); Dropped(p); }
        }
    }

    // FM's pitch without its frame and its substitutes, its row on top, its bar
    private static void Dress(Page p, float now)
    {
        var row = p.Pitch.hierarchy.parent; float high = row.worldBound.height; if (!(high > 200)) return;
        if (!p.Dressed)
        {
            // the substitutes are in our list; the pitch in a tile like ours
            if (First(p.Pitch, e => e.ClassListContains("margin-top-8") && e.TryCast<SIVisible>() != null, 0, 5) is { } subs) Put(p, subs, q => { q.maxHeight = 0; q.overflow = Overflow.Hidden; q.marginTop = 0; }, q => { q.maxHeight = StyleKeyword.Null; q.overflow = StyleKeyword.Null; q.marginTop = StyleKeyword.Null; });
            p.Dressed = true;
        }
        p.PH = high; Column(p);
        if (p.Nav?.panel == null) Nav(p); else if (now > p.NavAt) { p.NavAt = now + (p.Shown ? 2f : 0.02f); Fit(p); }
        if (p.Line?.panel == null && p.Host != null) { p.Line = p.Panel.Q("OlrWaitLine", (string)null); p.Words = p.Panel.Q("OlrWaitText", (string)null)?.TryCast<TextElement>(); }
    }
    // The column FM's pitch stands in, as wide as the pitch and no wider. FM lets it grow over the whole page while its table is laid out (always with both
    // pitches, and in 0.21.1 at every opening): its pitch then lay under our lists, and with it the marker of a man who had to come off
    private const float Single = 480, Small = 226, Between = 8;
    private static void Column(Page p)
    {
        // FM makes the second pitch when "Both" is first picked: looked for afresh each time (0.21.5 knew one only, and it lay under our lists)
        float w = Needs(p.Pitch, out var frames, out p.Grass, out int n); foreach (var e in frames) if (!p.Tiles.Contains(e.Pointer)) { p.Tiles.Add(e.Pointer); Put(p, e, Tiled, Framed); }
        p.Frames = frames; if (n == 0) return;
        if (w == p.Col) return;
        static void Wide(IStyle q, float w) { q.width = q.minWidth = q.maxWidth = w; q.flexGrow = q.flexShrink = 0; }
        if (p.Col > 0) { p.Col = w; Wide(p.Pitch.style, w); return; }
        p.Col = w; Put(p, p.Pitch, q => Wide(q, w), q => { q.width = q.minWidth = q.maxWidth = StyleKeyword.Null; q.flexGrow = q.flexShrink = StyleKeyword.Null; });
        // FM's table in what is left, whatever is in it
        var row = p.Pitch.hierarchy.parent.hierarchy; int at = row.IndexOf(p.Pitch) + 1;
        if (at < row.childCount) Put(p, row[at], q => { q.flexBasis = 0; q.minWidth = 0; q.overflow = Overflow.Hidden; }, q => { q.flexBasis = StyleKeyword.Null; q.minWidth = StyleKeyword.Null; q.overflow = StyleKeyword.Null; });
    }
    // How wide the pitches are that can be seen, n of them
    private static float Needs(VisualElement pitch, out List<VisualElement> frames, out List<VisualElement> grass, out int n)
    {
        frames = With(pitch, Framing, 12); grass = frames.SelectMany(e => With(e, "tactics-planner-pitch-grass", 22)).ToList(); n = frames.Count(e => e.areAncestorsAndSelfDisplayed); if (n == 0) return 0;
        bool small = grass.Any(e => e.areAncestorsAndSelfDisplayed) && !grass.Any(e => e.areAncestorsAndSelfDisplayed && e.ClassListContains("tactics-collapsable-pitch-expanded"));
        return n * (small ? Small : Single) + (n - 1) * Between;
    }
    private const string Framing = "tactics-collapsable-pitch-container";
    private static int Pitches(Page p) => With(p.Pitch, Framing, 12).Count(e => e.areAncestorsAndSelfDisplayed);
    // The elements of that class, none of them inside another
    private static List<VisualElement> With(VisualElement e, string cls, int most)
    {
        var l = new List<VisualElement>(); void Go(VisualElement x, int deep) { if (deep > most || l.Count > 11) return; if (x.ClassListContains(cls)) { l.Add(x); return; } for (int i = 0; i < x.hierarchy.childCount; i++) Go(x.hierarchy[i], deep + 1); }
        Go(e, 0); return l;
    }

    // Nothing of ours may lie on FM's pitch: the players on it are the way out when FM won't close the page (a hurt man on the pitch). Where it does for more
    // than a moment, for whatever reason, FM gets its whole page back. True: it has it
    private static bool Over(Page p, float now)
    {
        float left = ShapeRule.Begins(p.Shown, p.Host.worldBound.xMin, p.Panel.worldBound.xMin, p.X), right = p.Pitch.worldBound.xMax; if (float.IsNaN(left + right)) return false;
        if (p.Grass != null) foreach (var g in p.Grass) if (g.panel != null && g.areAncestorsAndSelfDisplayed && g.worldBound.width > 1) right = Math.Max(right, g.worldBound.xMax);
        if (right <= left + 1) { p.OverAt = -1; return false; }
        if (p.OverAt < 0) { p.OverAt = now; return false; }
        if (now - p.OverAt < (p.Shown ? 0.3f : 1.5f)) return false;
        Note($"FM's pitch goes to {right:0}, ours begins at {left:0} (column {p.Pitch.worldBound.width:0} of {p.Col:0}): FM's page is shown"); Leave(); return true;
    }
    private static void Frameless(IStyle q) { q.borderTopWidth = q.borderRightWidth = q.borderBottomWidth = q.borderLeftWidth = 0; q.backgroundColor = new Color(0, 0, 0, 0); q.paddingLeft = q.paddingRight = q.paddingTop = q.paddingBottom = 0; }
    private static void Tiled(IStyle q)
    {
        q.borderTopWidth = q.borderRightWidth = q.borderBottomWidth = q.borderLeftWidth = 1; q.borderTopColor = q.borderRightColor = q.borderBottomColor = q.borderLeftColor = Hex(Sheet.Edge); q.backgroundColor = Hex(Sheet.Tile);
        q.borderTopLeftRadius = q.borderTopRightRadius = q.borderBottomLeftRadius = q.borderBottomRightRadius = 8; q.overflow = Overflow.Hidden;
    }
    private static void Framed(IStyle q) { q.borderTopWidth = q.borderRightWidth = q.borderBottomWidth = q.borderLeftWidth = StyleKeyword.Null; q.backgroundColor = StyleKeyword.Null; q.paddingLeft = q.paddingRight = q.paddingTop = q.paddingBottom = StyleKeyword.Null;
        q.borderTopColor = q.borderRightColor = q.borderBottomColor = q.borderLeftColor = StyleKeyword.Null; q.borderTopLeftRadius = q.borderTopRightRadius = q.borderBottomLeftRadius = q.borderBottomRightRadius = StyleKeyword.Null; q.overflow = StyleKeyword.Null; }

    // The two rows over the page as one: the tactic, its style and mentality, then the page's two tabs, then how the side takes to it
    private static void Nav(Page p)
    {
        p.Nav = p.Panel.Q((string)null, "frame-tactics-nav-menu"); if (p.Nav == null || p.Nav.hierarchy.childCount < 3) return;
        var n = p.Nav.hierarchy; int last = n.childCount - 1; p.NavAt = 0; p.NavL = n[0]; p.NavR = n[last];
        Put(p, p.Nav, q => { Tiled(q); q.paddingLeft = q.paddingRight = q.paddingTop = q.paddingBottom = 0; q.height = NavH; q.flexDirection = FlexDirection.Row; q.alignItems = Align.Center; q.transformOrigin = Corner; q.flexShrink = 0; },
            q => { Framed(q); q.height = StyleKeyword.Null; q.flexDirection = StyleKeyword.Null; q.alignItems = StyleKeyword.Null; q.transformOrigin = Middle; q.flexShrink = StyleKeyword.Null; q.scale = new StyleScale(StyleKeyword.Null); q.width = StyleKeyword.Null; q.marginBottom = StyleKeyword.Null; });
        for (int i = 0; i <= last; i++)
        {
            var e = n[i];
            if (i > 0 && i < last) Put(p, e, q => q.display = DisplayStyle.None, q => q.display = StyleKeyword.Null);                // the line between the two
            else { float grow = i == 0 ? 0 : 1, left = i == 0 ? BadgeW : 0; Put(p, e, q => { q.marginLeft = left; q.width = StyleKeyword.Auto; q.flexGrow = grow; q.flexShrink = 0; }, q => { q.marginLeft = StyleKeyword.Null; q.width = StyleKeyword.Null; q.flexGrow = StyleKeyword.Null; q.flexShrink = StyleKeyword.Null; }); }
        }
        if (p.NavR.hierarchy.childCount > 0) Put(p, p.NavR.hierarchy[0], q => q.alignItems = Align.Center, q => q.alignItems = StyleKeyword.Null);      // the page's two tabs, as high as the rest
        // your club's colours and its badge, behind FM's own fields and tabs
        p.Band = new VisualElement { name = "olr-match-shape-band", pickingMode = PickingMode.Ignore }; var b = p.Band.style; b.position = Position.Absolute; b.left = b.top = b.right = b.bottom = 0; b.overflow = Overflow.Hidden; ClubStage.Dress(p.Band);
        p.Under = new ClubView("olr-match-shape-band-view", Part, _ => { }); p.Band.Add(p.Under.Root); n.Insert(0, p.Band);
    }

    // At its own size where all of it has the room, else as large as it can be
    private static void Fit(Page p)
    {
        var n = p.Nav.hierarchy; if (p.NavL?.panel == null || p.NavR?.panel == null) return;
        float room = n.parent.worldBound.width, need = 30 + BadgeW; if (!(room > 400)) return;
        foreach (var half in new[] { p.NavL, p.NavR }) for (int i = 0; i < half.hierarchy.childCount; i++) need += Wide(half.hierarchy[i]);
        float k = Math.Clamp(room / need, 0.7f, 1f); var s = p.Nav.style; float at = p.Nav.resolvedStyle.scale.value.x;
        if (Math.Abs(at - k) > 0.004f) s.scale = By(k);
        if (!Set(p.Nav.layout.width * k, room)) s.width = room / k;
        float below = p.Nav.layout.height * (k - 1) + MatchStage.Gap; if (!Set(p.Nav.resolvedStyle.marginBottom, below)) s.marginBottom = below;
        // which tweaks are at work stands at the right of our page, where there is room for that part
        if (p.TweaksOut != p.Wide && p.Panel.Q("active-tweaks-visible", (string)null) is { } tw)
        {
            static void Seen(IStyle q) { q.maxWidth = q.maxHeight = StyleKeyword.Null; q.overflow = StyleKeyword.Null; q.marginLeft = StyleKeyword.Null; }
            if (p.TweaksOut == null) p.Undo.Add(() => { if (tw.panel != null) Seen(tw.style); });
            // without any height too: squeezed to no width its words stood on top of each other, 60 units high, and pushed the page's two tabs up
            p.TweaksOut = p.Wide; p.NavAt = Time.realtimeSinceStartup + 0.04f; if (p.Wide) { tw.style.maxWidth = tw.style.maxHeight = 0; tw.style.overflow = Overflow.Hidden; tw.style.marginLeft = 0; } else Seen(tw.style);
        }
    }

    // How wide a part of the row is by what is in it: a part that grows takes the room that is left
    private static float Wide(VisualElement e)
    {
        float from = float.MaxValue, to = float.MinValue;
        for (int i = 0; i < e.hierarchy.childCount; i++) { var c = e.hierarchy[i]; if (c.resolvedStyle.display == DisplayStyle.None || !(c.layout.width > 0)) continue; from = Math.Min(from, c.layout.xMin - c.resolvedStyle.marginLeft); to = Math.Max(to, c.layout.xMax + c.resolvedStyle.marginRight); }
        return to > from ? to - from + 14 : 0;
    }

    // Behind FM's row: drawn when it has got its size, and again once the club's colours are known
    private const float NavH = 64, BadgeW = 74;
    private static void Colours(Page p, State s)
    {
        if (p.Under == null || p.Band?.panel == null) return; float w = p.Band.layout.width, h = p.Band.layout.height; if (!(w > 200) || !(h > 20)) return;
        var f = s.M.Stage.F; string at = $"{w:0} {h:0}"; if (s.M.Stage.Version != p.Heard || at != p.BandAt)
        {
            p.Heard = s.M.Stage.Version; p.BandAt = at; var side = f.Side(s.F.Home); var team = s.M.F.Of(s.F.Home).Team; string key = $"{at} {side.One} {side.Two} {team.Name}"; if (key == _band && p.Under.Made > 0) return; _band = key;
            var t = new Bx { Key = "band", W = w, H = h, Fill = MatchStage.Ground }; HomePlan.Fields(t, w, h, BadgeW - HomePlan.Rim, side, null, 0, true); t.Add(new Bx { X = (BadgeW - HomePlan.Rim - 46) / 2, Y = h / 2 - 23, W = 46, H = 46, Badge = team }); var page = new Bx { W = w, H = h }; page.Add(t); p.Under.Show(page);
        }
        p.Under.Pump(1);
    }
    private static string _band;

    private static void Room(Page p, State s, float now)
    {
        var all = p.Panel.worldBound; var pitch = p.Pitch.worldBound; var table = p.Pitch.hierarchy.parent.worldBound; const float gap = MatchStage.Gap;
        // the column has the width it was given in the next frame only
        if (p.Col > 0 && !Set(pitch.width, p.Col)) { p.NextRoom = 0; if (now - p.Since > Patient && p.Host == null) { Note($"FM's pitch column stays {pitch.width:0} wide, not {p.Col:0}: FM's page stays"); Leave(); } return; }
        float x = pitch.xMax - all.x + gap, y = pitch.y - all.y, w = table.xMax - pitch.xMax - gap, h = p.PH;
        if (!(w > 100) || !(h > 100) || float.IsNaN(x + y)) { if (now - p.Since > Patient && p.Host == null) { Note("no room given"); Leave(); } return; }
        // FM's row on top is two units lower in its last step: ours is drawn at once for the place it had the last time, and not twice (0.23.0: 1704 x 672, then 1704 x 670,
        // at every opening after the first)
        bool known = _stood is { } then && now - p.From < 1.2f && ShapeRule.Nearly(then, (x, y, w, h)); if (known) (x, y, w, h) = _stood.Value;
        if (p.Host != null && Set(w, p.W) && Set(h, p.H) && Set(x, p.X) && Set(y, p.Y)) { if (now - p.From > 2) _stood = (x, y, w, h); return; }
        float k = Math.Min(MatchTool.Grown(all.height), Math.Min(w / MatchGrid.ShapeW, h / MatchGrid.ShapeH)); bool grid = GridOn && k >= 0.8f && MatchGrid.ShapeFits(w / k + 0.5f, h / k + 0.5f);
        if (!grid) k = Math.Min(MatchTool.Grown(all.height), Math.Min(w / MatchShapePlan.MinW, h / MatchShapePlan.NeedH));
        if (!grid && k < 0.8f || !grid && !MatchShapePlan.Fits(w / k + 0.5f, h / k + 0.5f))
        {
            // FM lays its page out in steps: one of them had 429 units for ours, a tenth of a second after 2453, and 0.20 gave the page up for good on it
            if (p.SmallAt < 0) { p.SmallAt = now; if (_small++ < 6) Note($"{w:0} x {h:0} beside a pitch {pitch.width:0} wide is too little room: waiting for FM's page to settle"); }
            else if (now - p.SmallAt > 1.2f) { Note($"{w:0} x {h:0} is too little room, and stays so: FM's page is shown"); Leave(); }
            return;
        }
        if (p.SmallAt >= 0) { if (_small++ < 12) Note($"room again after {(now - p.SmallAt) * 1000:0} ms"); p.SmallAt = -1; }
        // FM's row on top gets its height in steps, and what we write on it is laid out a frame later: ours is drawn once its place has stood for a few frames, not anew
        // at each step (0.22.0 drew it four times at an opening, the last one after it was shown)
        if (p.Host == null)
        {
            if (p.Wide != (grid || MatchShapePlan.Wide(w / k))) { p.Wide = !p.Wide; p.NavAt = 0; }
            bool same = p.Still > 0 && Set(w, p.W) && Set(h, p.H) && Set(x, p.X) && Set(y, p.Y) && p.Lift is not { Rests: false };
            p.X = x; p.Y = y; p.W = w; p.H = h; if (same) p.Still++; else { p.Still = 1; p.RoomAt = now; }
            if (known) p.RoomAt = now - 1;             // it goes where it stood the last time: nothing to wait for
            else if (!ShapeRule.Drawn(p.Still, now - p.Since)) { p.NextRoom = 0; return; }
        }
        else if (!known) p.RoomAt = now;
        p.X = x; p.Y = y; p.W = w; p.H = h; p.K = k; if (p.Wide != (grid || MatchShapePlan.Wide(w / k))) { p.Wide = !p.Wide; p.NavAt = 0; }
        if (p.Host == null) Mount(p);
        var a = p.Host.style; a.left = x; a.top = y; a.width = w; a.height = h; p.Grid = grid; if (grid) p.Card.Beside(x, y, w, h, k, MatchGrid.ShapeCard); else { p.Card.Whole(); p.Card.Place(0, 0, all.width, all.height, Math.Min(k, all.height / (MatchStage.CardH + 8))); }
        p.View.Zoom = k; p.View.Show(Whole(p, s, w / k, h / k).Zoom(k)); s.New.Clear(); if (!p.Shown) p.Built = false; p.Card.Shut();
        if (_blinks < 3) Note($"{w:0} x {h:0} at {x:0},{y:0}: drawn {k:0.000} times as large{(grid ? ", on the grid" : "")}");
    }

    private static void Mount(Page p)
    {
        BlackBox.Made(Part);
        VisualElement Layer(string name)
        {
            var e = new VisualElement { name = name, pickingMode = PickingMode.Position };
            e.style.position = Position.Absolute; e.style.overflow = Overflow.Hidden; e.style.display = DisplayStyle.None; ClubStage.Dress(e); return e;
        }
        if (_spare is { } was && was.M == _s?.M) { _spare = null; p.Host = was.Host; p.View = was.View; p.Card = was.Card; p.Host.style.translate = StyleKeyword.Null; p.Early = p.Host.hierarchy.parent != null; p.Host.style.opacity = StyleKeyword.Null; p.Back = true; }
        else
        {
            // the page that is up answers: what is made here outlives this opening of FM's
            Emptied(); p.Host = Layer("olr-match-shape"); p.Card = new StageCard(Part, what => { if (_p is not { Card: not null } q) return; if (what.StartsWith("pick:") || what.StartsWith("swap:")) q.Card.Shut(); Clicked(q, what); });
            p.Card.Pick = m => _s is not { } s || s.F.Subs == 0 || s.F.Of(m.No) is not { } q || !ReferenceEquals(q.M, m) || q.Went || m.Red || q.Out && !q.On ? null : q.On ? "Substitute" : "Bring on";
            // one of the bench: whom they could come on for, and their season (owner 24 Dec 21:04: "Subs menu needs to be clearer and cleaner")
            p.Card.Own = (f, m, k, w, h) => _s is { } s && _p is { Grid: true } && s.F.Of(m.No) is { On: false, Went: false } q && ReferenceEquals(q.M, m) && !m.Red ? MatchGrid.Substitute(s.F, f, q, k, w, h) : null;
            p.View = new ClubView("olr-match-shape-view", Part, what => { if (_p is { } q) Clicked(q, what); }); p.Host.Add(p.View.Root);
        }
        p.Panel.hierarchy.Add(p.Host); p.Panel.hierarchy.Add(p.Card.Host);     // last: over FM's page, whose containers take the mouse
        Drags(p);
    }

    // ---- what FM is asked ---------------------------------------------------------------------------------------------------------------------------------------

    private static TypedValue Behind(Page p) { try { return Fm.Context(p.Table, "tactic", out _, true) is { } t && t.Get() != null ? t : null; } catch { return null; } }
    private static bool Begin(Page p, State s)
    {
        if (Behind(p) is not { } tactic) return false;
        var m = s.M; var t = s.Tactic = Fm.Rewrap(tactic); if (t == null) return false;
        var f = s.F; var a = s.A; f.Home = m.F.OursHome; s.At = a.At = ClubAsk.PlaceOf(null, m.Ours, null, null, null, ("match", m.V), ("tactic", t));
        var u = s.Now = new Pulse(Part, "the tactic", 2f, s.At);
        void N(string path, Action<int> set, params string[] parts) => u.Num(t, path, n => { set((int)n); s.Mark(parts); });
        N("SubsRemaining", n => f.Subs = n, "left", "worth"); N("TotalSubsAllowed", n => f.SubsOf = n, "left"); N("StoppagesRemaining", n => f.Stops = n, "left"); N("TotalStoppagesAllowed", n => f.StopsOf = n, "left");
        u.Text(t, "MentalityString", x => { f.Mentality = x; s.Mark("work"); }); N("Mentality", n => { s.Mentality = n; Bold(s); }, "work");
        N("ActiveTotalTweakCount", n => { f.TweakN = n; s.Asked = -1; }, "work"); u.Text(t, "RecentTouchlineShout.Title", x => { f.Shout = NowRule.Plain(x); s.Mark("work"); });
        u.Yes(t, "CanRevert", on => { if (on == f.Waits) return; f.Waits = on; s.StillAt = -1; s.Mark("eleven", "bench", "worth"); });
        s.Men = new("your side's places", 3f, () => s.At, One);
        return true;
    }

    private static void Bold(State s) { var f = s.F; int was = s.M.First; f.Compared = was >= 0 && s.Mentality >= 0; f.Bolder = f.Compared ? Math.Sign(s.Mentality - was) : 0; }

    // One of yours: MatchPlayerReference. What the season says of him is asked once
    private static Said One(ClubAsk a, Pulse u, TypedValue row)
    {
        var q = new Said(); var n = q.N; n.Row = row;
        a.Num(row, "SquadNumber", x => n.No = (int)x); u.Num(row, "PlayerTeamSelectionIndex", x => q.Slot = (int)x); u.Yes(row, "IsSub", v => q.Sub = v);
        u.Num(row, "Condition", x => n.Fit = x); u.Num(row, "Sharpness", x => n.Sharp = MatchGrid.SharpOf(x)); u.Text(row, "Performance", x => n.Doing = x.Length is > 1 and < 40 ? NowRule.Plain(x) : "");
        u.Text(row, "BodyLanguage.InteractionBodyLanguageString", x => n.Mood = NowRule.Plain(x)); u.Num(row, "BodyLanguage.InteractionBodyLanguageLevel", x => n.MoodLevel = x);
        u.Yes(row, "RedCardedInMatch", v => n.Red = v); u.Num(row, "TacticsUnavailabilityStatus", x => q.Out = (int)x);
        a.Text(row, "Person.PositionCombinedString", x => q.Plays = x); a.Num(row, "Person.averagerating", x => q.Season = NowRule.Mark(x), false); a.Num(row, "Person.PlayingTimeHappinessLevel", x => q.Step = ShapeRule.Happy(x), false);
        return q;
    }

    private static readonly Dictionary<int, string> Words = new();
    private static string Happy(int step)
    {
        if (step <= 0) return "";
        int id = ShapeRule.HappyWords[step]; if (Words.TryGetValue(id, out string s)) return s;
        try { s = Dump.Plain(Fm.Text(new TranslationID { GameID = id }.GetTranslatedString() ?? "")); } catch { s = ""; }
        return Words[id] = s ?? "";
    }

    // Your side's places and who can come on. True: there is something new
    private static bool Places(State s, float now, long until)
    {
        var m = s.M; var f = s.F; s.A.Pump(until); s.Now.Tick(now, until, m, true); f.Home = m.F.OursHome;
        var squad = m.Of(f.Home).Squad;
        if (squad.Version != s.Squad) { s.Squad = squad.Version; var l = squad.Rows.Select(q => q.Row as TypedValue).Where(v => v != null).ToList(); if (l.Count > 0) s.Men.Come(l); s.MenAt = -1; }
        s.Men.Tick(now, until, m, true); int pitch = m.Of(true).Pitch.Version + m.Of(false).Pitch.Version;
        if (pitch != s.Pitch) { s.Pitch = pitch; s.MenAt = -1; }
        if (s.Men.Version == s.MenAt || now < s.ReadAt) return false;
        s.ReadAt = now + 0.15f; s.MenAt = s.Men.Version; People(s); return true;
    }

    // The same for the report at half-time (MatchBreak), which has no page of FM's tactic behind it: who asks to come off, and who is there for him
    internal sealed class Side
    {
        private readonly State _s; private int _heard = -1;
        internal ShapeFacts F => _s.F;
        internal Side(MatchNow.Match m)
        {
            var s = _s = new State { M = m }; var f = s.F; f.Match = m.F; f.Home = m.F.OursHome; s.At = s.A.At = ClubAsk.PlaceOf(null, m.Ours, null, null, null, ("match", m.V));
            var u = s.Now = new Pulse(Part, "the changes left", 2f, s.At); u.Num(m.V, "Tactic.SubsRemaining", n => f.Subs = (int)n); u.Yes(m.V, "Tactic.CanRevert", on => f.Waits = on);
            s.Men = new("your side's places", 3f, () => s.At, One);
        }
        internal bool Tick(float now, long until)
        {
            bool other = Places(_s, now, until);
            // the places of those who are on, before a change moved them: what a change is told by (ShapeRule.Changes)
            if (_s.F.Known && !_s.F.Waits && !ShapeRule.Moving(_s.F)) foreach (var q in _s.F.Men) if (q.Slot > ShapeMan.Unsaid) q.Held = q.Slot;
            if (_s.Now.Version != _heard) { _heard = _s.Now.Version; other = true; }
            return other;
        }
        internal void End() => _s.End();
    }

    // A change begun on another page of ours: made here once this one is up, the same way as a press on it. FM's Confirm is still to be pressed
    private static (int Off, int On, float At)? _wish;
    internal static void Wish(int off, int on) => _wish = (off, on, Time.realtimeSinceStartup);
    private static void Wished(Page p, State s, float now)
    {
        if (_wish is not { } w) return; if (now - w.At > 10) { _wish = null; Note($"{w.On} on for {w.Off}, asked for on the report: this page came too late"); return; }
        if (!p.Shown || !s.F.Known || _swap != null || s.F.Of(w.Off) == null || s.F.Of(w.On) == null) return;
        _wish = null; Note($"{w.On} on for {w.Off}, asked for on the report"); Swapped(s, w.Off, w.On);
    }

    private static void Read(Page p, State s, float now)
    {
        var m = s.M; var f = s.F; long until = Idle.ForPage(p.Shown ? 1.5 : 4); s.Tweaks?.Pump(until); Standing(p, s, now, until); Hurts(s); Places(s, now, until);
        if (There(p) && MatchNow.Over(m, p.Card?.Open ?? "", now)) { s.Mark(MatchShapePlan.Parts); p.Card?.Mark(); }
        if (p.Grid && There(p))
        {
            Fresh.Clear(); MatchNow.News(m, Fresh); foreach (string k in Fresh) s.New.Add(k); if (Fresh.Count > 0) p.Card?.Mark(); var g = m.Stage.F; string open = p.Card?.Open ?? ""; if (g.Grid.Open != open) { g.Grid.Open = open; Soon(s, "eleven", "bench"); }
            p.Set ??= new MatchSet(p.Panel, Part); if (p.Set.Tick(now, g, s.Now is { Rounds: > 0 } ? f.Waits : null)) { g.Waiting = string.Join(", ", SetRule.Waits(g.Set)); Soon(s, "set"); }
        }
        // the places before the first change: FM says that changes wait a moment before or after it has moved the men
        if (f.Waits || !f.Known || ShapeRule.Moving(f)) s.StillAt = -1; else if (s.StillAt < 0) s.StillAt = now; else if (now - s.StillAt > 0.4f) foreach (var q in f.Men) if (q.Slot > ShapeMan.Unsaid) q.Held = q.Slot;
        if (f.TweakN != s.Asked) { s.Asked = f.TweakN; Tweaks(s); }
        if (now >= p.NextRows && !TabKeep.Aside) { p.NextRows = now + (p.Built ? 0.35f : 0.05f); Roles(p, s); }
    }

    // Who has which place once the changes are made. FM's bar and the rows of its table give each man a place too, but an old one: in 0.21.6 they still had Paul
    // in the eleven when Perez stood there on the pitch beside them, and none for a man who had come on ("Goes off"). The pitch is what FM itself shows of it,
    // so its markers are asked, each from where it stands, as FM's own name on it is
    private static void Standing(Page p, State s, float now, long until)
    {
        if (now >= s.FieldAt && p.Pitch?.panel != null)
        {
            s.FieldAt = now + 0.3f; var was = s.Field; var marks = was?.Marks;
            if (marks == null || p.PitchN != s.Pitches || now > s.MarksAt || marks.Exists(e => e.panel == null || !e.areAncestorsAndSelfDisplayed)) { s.MarksAt = now + 5; s.Pitches = p.PitchN; marks = Markers(p.Pitch); }
            var at = new List<TypedValue>(); foreach (var e in marks) { TypedValue v = null; try { v = Fm.Context(e, "position", out _, true); } catch { } if (v?.Get() != null) at.Add(Fm.Rewrap(v) ?? v); }
            if (marks.Count >= 7 && at.Count == marks.Count && !(was != null && marks.Count == was.Marks.Count && marks.Select((e, i) => e.Pointer == was.Marks[i].Pointer).All(x => x) && MatchNow.Same(at, was.At)))
            {
                was?.P.End(); int n = marks.Count; var f = s.Field = new Field { Marks = marks, At = at, No = Enumerable.Repeat(-1, n).ToArray(), Slot = Enumerable.Repeat(-1, n).ToArray(), P = new Pulse(Part, "FM's pitch", 2f, s.At) };
                for (int i = 0; i < n; i++)
                {
                    int k = i; if (ClubAsk.PlaceIn(marks[k]) is not { } from) continue;
                    f.P.Num(at[k], Whose, x => f.No[k] = (int)x, from); f.P.Num(at[k], "TeamSelectionIndex", x => f.Slot[k] = (int)x, from);
                }
            }
        }
        if (s.Field is not { } g) return; g.P.Tick(now, until, s.M, true); if (g.P.Rounds == 0 || g.P.Version == g.Heard) return; g.Heard = g.P.Version;
        if (ShapeRule.Stand(g.No, g.Slot) is { } stand && !(s.Stand != null && s.Stand.Count == stand.Count && stand.All(x => s.Stand.TryGetValue(x.Key, out int y) && y == x.Value))) { s.Stand = stand; s.MenAt = -1; s.ReadAt = 0; }
    }
    private const string Whose = "MatchPlayer.SquadNumber";
    private static List<VisualElement> Markers(VisualElement of)
    {
        var l = new List<VisualElement>();
        void Go(VisualElement x, int deep) { if (deep > 40 || l.Count >= 22 || x.resolvedStyle.display == DisplayStyle.None) return; if (x.name == "tactics-draggable") { l.Add(x); return; } for (int i = 0; i < x.hierarchy.childCount; i++) Go(x.hierarchy[i], deep + 1); }
        Go(of, 0); return l;
    }

    private static void People(State s)
    {
        var m = s.M; var f = s.F; var side = m.F.Of(f.Home); if (s.Men.Rows.Count == 0 || side.Men.Count == 0) return;
        m.Book.Squad(f.Home, s.Men.Rows.Select(q => q.N).ToList());
        foreach (var q in s.Men.Rows)
        {
            if (q.N.No <= 0) continue;
            bool on = side.Men.Exists(x => x.No == q.N.No); var man = on ? side.Men.Find(x => x.No == q.N.No) : side.Rest.Find(x => x.No == q.N.No); if (man == null) continue;
            var one = f.Of(q.N.No); if (one == null) f.Men.Add(one = new ShapeMan());
            // FM's bar says -1 of a man who came on: until the pitch has been read (again, each time the page opens) his place isn't known
            one.M = man; one.Slot = on && (q.Sub || man.On > 0) && q.Slot < 0 ? ShapeMan.Unsaid : q.Slot; one.Sub = !on || q.Sub || man.On > 0; one.Came = on && one.Sub; one.Went = !on && man.Off > 0; one.Out = ShapeRule.Out(q.Out); if (ShapeRule.Hurt(q.Out)) { man.Hurt = true; if (man.Harm == 0) man.Harm = q.Out + 1; }
            if (q.Plays != "") one.Plays = q.Plays; if (!double.IsNaN(q.Season)) one.Season = q.Season; one.HappyLevel = q.Step; one.Happy = Happy(q.Step);
        }
        // the pitch knows better, and of everybody: FM's bar leaves a man out while a change of him waits
        if (s.Stand is { } stand) foreach (var one in f.Men) one.Slot = ShapeRule.Slot(stand, one.No, one.Slot);
        // FM's bar drops who has gone off: nothing would ever be heard of him again, and he stood among the eleven till the end (Renzo in 0.21.5, a twelfth man)
        if (s.Men.Rows.Count >= 11 && s.Men.Rows.All(q => q.N.No > 0)) ShapeRule.Gone(f, s.Men.Rows.Select(q => q.N.No), side.Men.Select(x => x.No).Concat(s.Stand?.Keys ?? Enumerable.Empty<int>()));
        f.Known = f.Men.Count(x => x.On) >= 7; s.Mark(MatchShapePlan.Parts); s.Mark("pop");
    }

    // The names of the tweaks at work: FM is asked of each it has whether it is, as its own menu does
    private static List<(TypedValue Id, string Name)> _tweaks;
    private static void Tweaks(State s)
    {
        s.Tweaks?.End(); s.Tweaks = null; s.F.Tweaks.Clear(); s.Mark("work"); if (s.F.TweakN <= 0) return;
        void Ask()
        {
            var a = s.Tweaks = new ClubAsk(Part) { Stays = true }; var on = new HashSet<int>();
            for (int i = 0; i < _tweaks.Count; i++)
            {
                int k = i; if (_tweaks[k].Id == null) continue;
                a.Ask(s.Tactic, "TweakIsActive", v => { if (ClubAsk.Yes(v) ? !on.Add(k) : !on.Remove(k)) return; s.F.Tweaks.Clear(); s.F.Tweaks.AddRange(on.OrderBy(x => x).Select(x => _tweaks[x].Name).Where(x => x != "")); s.Mark("work"); }, false,
                    ClubAsk.PlaceOf(null, s.M.Ours, null, null, null, ("match", s.M.V), ("tactic", s.Tactic), ("id", _tweaks[k].Id)));
            }
        }
        if (_tweaks != null) { Ask(); return; }
        Fm.Once("data.TacticalTweakTeamOptions", v =>
        {
            var l = Fm.AsList(v); int n = l == null ? 0 : Math.Min(Fm.N(l), 40); if (n == 0 || _tweaks != null) return;
            var all = new List<(TypedValue Id, string Name)>(); for (int i = 0; i < n; i++) all.Add((null, "")); int left = 2 * n; var a = s.Tweaks = new ClubAsk(Part);
            void In() { if (--left > 0) return; _tweaks = all; if (_s == s) s.Asked = -1; }
            for (int i = 0; i < n; i++)
            {
                int k = i; if (Fm.AsTyped(l[k]) is not { } row) { left -= 2; continue; } bool id = false, name = false;
                a.Ask(row, "UniqueId", x => { all[k] = (Fm.Rewrap(x) ?? x, all[k].Name); if (!id) { id = true; In(); } }, false); a.Text(row, "Name", x => { all[k] = (all[k].Id, NowRule.Plain(x)); if (!name) { name = true; In(); } }, false);
            }
        });
    }

    // ---- FM's table, out of sight ----------------------------------------------------------------------------------------------------------------------------------

    // The page's own table: not the last one FM bound (MatchTable has that), but the one under ours
    private static StreamedTable List(Page p) => p.List?.panel != null ? p.List : p.List = p.Table?.panel == null ? null : First(p.Table, e => e.TryCast<StreamedTable>() != null)?.TryCast<StreamedTable>();

    private static int Number(VisualElement row, int man) => MatchTable.Cell(row, man)?.Q("OlrManNo", (string)null)?.TryCast<TextElement>() is { } t && int.TryParse(NowRule.Plain(t.text), out int no) ? no : -1;

    private static VisualElement RowOf(Page p, int no, out Dictionary<string, int> cols)
    {
        var rows = MatchTable.Seen(List(p), out cols); if (rows == null || !cols.TryGetValue("name", out int man)) return null;
        for (int i = 0; i < rows.hierarchy.childCount && i < 60; i++) { var r = rows.hierarchy[i]; if (r.resolvedStyle.display != DisplayStyle.None && Number(r, man) == no) return r; }
        return null;
    }
    private static VisualElement Cell(VisualElement row, Dictionary<string, int> cols, params string[] ids) { foreach (string id in ids) if (cols.TryGetValue(id, out int i) && MatchTable.Cell(row, i) is { } c) return c; return null; }
    // Where a list wasn't found: what FM's table looks like, for the log
    private static string Looks(Page p)
    {
        var table = List(p); var rows = MatchTable.Seen(table, out var cols); if (rows == null) return table == null ? "no table" : "no rows";
        var r = rows.hierarchy.childCount > 0 ? rows.hierarchy[0] : null; int man = cols.GetValueOrDefault("name", -1); string In(VisualElement e) { var l = new List<string>(); for (int i = 0; i < e.hierarchy.childCount && i < 6; i++) l.Add($"{e.hierarchy[i].name}/{e.hierarchy[i].GetIl2CppType().Name}"); return string.Join(" ", l); }
        return $"{rows.hierarchy.childCount} rows, the first holds {(r == null ? "nothing" : In(r))}; columns {string.Join(",", cols.Keys)}; numbers {string.Join(",", Enumerable.Range(0, Math.Min(rows.hierarchy.childCount, 24)).Select(i => Number(rows.hierarchy[i], man)))}; name cell {(MatchTable.Cell(r, man) is { } c ? In(c) : "none")}";
    }
    private static SIDropdown Menu(VisualElement cell) => First(cell, e => e.TryCast<SIDropdown>() != null)?.TryCast<SIDropdown>();

    // Each man's two roles in letters, as FM's table writes them
    private static void Roles(Page p, State s)
    {
        var rows = MatchTable.Seen(List(p), out var cols); if (rows == null || !cols.TryGetValue("name", out int man)) return;
        // with one phase on FM's pitch its table has one role of each man, with both none
        bool? one = null; if (cols.ContainsKey("picked-role")) try { if (Fm.Context(rows, "inpossession", out _, true) is { } v && v.Get() != null) one = ClubAsk.Yes(v); } catch { }
        bool a = cols.ContainsKey("ip-role") || one == true, b2 = cols.ContainsKey("oop-role") || one == false, other = a != s.F.RolesWith || b2 != s.F.RolesWithout; s.F.RolesWith = a; s.F.RolesWithout = b2;
        for (int i = 0; i < rows.hierarchy.childCount && i < 60; i++)
        {
            var r = rows.hierarchy[i]; if (r.resolvedStyle.display == DisplayStyle.None || s.F.Of(Number(r, man)) is not { } m) continue;
            string Letters(string id) => Cell(r, cols, id) is { } c && First(c, e => e.TryCast<SIButton>() != null) is { } b && b.areAncestorsAndSelfDisplayed && First(b, e => e.TryCast<TextElement>() is { } x && !string.IsNullOrWhiteSpace(x.text))?.TryCast<TextElement>() is { } t ? NowRule.Plain(t.text) : "";
            string with = Letters("ip-role"), without = Letters("oop-role"); if (one is { } phase) { if (phase) with = Letters("picked-role"); else without = Letters("picked-role"); }
            // FM's own letters for that role, as Tactics opens: later it may just have been changed here, and the number is still the old one
            if (with != "" && m.With == "" && m.M.Role != with && !s.F.Waits) { RoleNames.Learn(m.M.RoleId, with); m.M.Role = with; }
            if (with != "" && with != m.With) { m.With = with; other = true; if (m.M.Role == "") m.M.Role = with; } if (without != "" && without != m.Without) { m.Without = without; other = true; }
        }
        if (other) s.Mark("eleven");
    }

    // ---- drawn ------------------------------------------------------------------------------------------------------------------------------------------------------

    private static void Paint(Page p, State s, float now)
    {
        bool done = p.View.Pump(p.Shown ? 2 : 6); if (p.Built && p.Again) { p.Again = false; s.New.Clear(); p.View.Show(Whole(p, s, p.W / p.K, p.H / p.K).Zoom(p.K)); return; }
        if (!p.Built) { if (done && s.F.Known) { p.Built = true; Note($"drawn {(now - p.From) * 1000:0} ms after FM opened its page ({p.View.Made} elements{(p.Back ? ", kept from the last time" : "")})"); } else if (done && s.New.Count > 0) { s.New.Clear(); p.View.Show(Whole(p, s, p.W / p.K, p.H / p.K).Zoom(p.K)); } return; }
        if (done && p.Shown)
            foreach (string k in p.Grid ? Translated(s) : MatchShapePlan.Parts)
            {
                if (!s.New.Contains(k) || now < s.Due.GetValueOrDefault(k)) continue;
                s.New.Remove(k); s.Due[k] = now + (s.F.Waits ? 0.2f : 0.5f);
                if (One(p, s, k, p.W / p.K, p.H / p.K) is { } part && p.View.Renew(part.Zoom(p.K))) break;
            }
        p.Card.Tick(s.M, now, false);
    }

    private static string[] Translated(State s) { foreach (string raw in s.New.Where(k => Array.IndexOf(MatchGrid.ShapeParts, k) < 0).ToList()) { s.New.Remove(raw); foreach (string k in Here(raw)) s.New.Add(k); } return MatchGrid.ShapeParts; }

    // What waits, in the bar beside FM's Cancel, Undo and Confirm
    private static void Waits(Page p, State s)
    {
        if (!p.Built || p.Line?.panel == null || p.Words == null) return;
        var (count, who) = ShapeRule.Waiting(s.F, p.Grid ? SetRule.Waits(s.M.Stage.F.Set) : null); if (count == "") return; string said = count + "\n" + who; if (said == p.Told && p.Words.text == count) return;
        p.Told = said; p.Words.text = count;
        if (p.Who?.panel == null) { p.Who = Lbl(p.Line, "", 14f, Hex(MatchNowPlan.Soft)); p.Who.style.whiteSpace = WhiteSpace.NoWrap; p.Who.style.flexShrink = 0; p.Who.style.marginLeft = 13; }
        p.Who.text = who;
    }

    // ---- what is pressed ---------------------------------------------------------------------------------------------------------------------------------------------

    private static void Clicked(Page p, string what)
    {
        if (_p != p || _s is not { } s) return;
        if (_drag is { On: false } held && what.StartsWith("man:")) { held.Then = what; return; }          // it may be the start of a drag
        if (p.Grid)
        {
            var g = s.M.Stage.F.Grid;
            if (what.StartsWith("tip:")) { MatchNow.Answer(what); return; }
            if (what.StartsWith("choose:") && what.Split(':') is { Length: 3 } c && int.TryParse(c[1], out int i) && int.TryParse(c[2], out int to)) { g.Menu = ""; p.Set?.Choose(i, to); p.Again = true; return; }
            if (MatchNow.Choose(s.M, what)) { p.Again = true; return; }
            if (what.StartsWith("man:") && p.Card.Open == what) { p.Card.Shut(); return; }
        }
        var q = what.Split(':'); int N(int i) => i < q.Length && int.TryParse(q[i], out int n) ? n : -1;
        switch (q[0])
        {
            case "man": s.F.Picked = -1; p.Card.Press(what); break;
            case "pick": s.F.Picked = N(1); Soon(s, "eleven", "bench"); break;
            case "swap": Swapped(s, N(1), N(2)); break;
            case "role": _role = new Choice { No = N(2), With = q[1] == "1", From = Time.realtimeSinceStartup }; break;
            case "opp":
                VisualElement top = p.Panel; while (top.hierarchy.parent is { } up) top = up;
                if (top.Q("OppositionInstructions", (string)null)?.TryCast<SIButton>() is { } b) b.SimulateButtonClick(false); else Note("no Opposition Instructions in the bar on top");
                break;
        }
    }
    private static void Soon(State s, params string[] parts) { foreach (string k in parts) { s.New.Add(k); s.Due.Remove(k); if (_p is { Grid: true }) foreach (string h in Here(k)) s.Due.Remove(h); } }

    // A swap is a drag of FM's own, from the row of the one who comes on to the other's place on the pitch. Its list of who takes a man's place (to 0.21.6) has the few
    // who suit it best and no more, and says nothing of whom a line is about
    private sealed class Going { public int Off, On; public float From, Next; public bool Held, Rolled, Veiled; public DragAndDropSubsystem Hub; }
    private static Going _swap;
    // Pressed: did FM take it? A press that changes nothing ends on FM's own page, where the same can be done by hand
    private sealed class Check { public int Off, On, OffWas, OnWas, Rounds, Round; public bool Waited; public float From; }
    private static Check _check;
    private static void Checking(Page p, State s, float now)
    {
        // seen once it is done with: he may take it back a second later
        if (_check is not { } c) return; if (s.F.Of(c.Off) is not { } off || s.F.Of(c.On) is not { } on || ShapeRule.Took(c.OffWas, off.Slot, c.OnWas, on.Slot, c.Waited, s.F.Waits)) { _check = null; return; }
        // while a match stands still FM is asked again only after a press of the mouse, and the choice in its list may come two seconds after that
        s.M.StirTill = Math.Max(s.M.StirTill, now + 0.6f);
        if (Places(s) is { } u && u.Rounds != c.Round) { c.Round = u.Rounds; if (u.Answered(ReferenceEquals(u, s.Field?.P) ? Whose : "PlayerTeamSelectionIndex")) c.Rounds++; }
        if (ShapeRule.Late(now - c.From, c.Rounds)) Hand($"{c.On} on for {c.Off}: FM changed nothing in {now - c.From:0.0} s, {c.Rounds} rounds");
    }
    private static Pulse Places(State s) => s.Stand != null && s.Field != null ? s.Field.P : s.Men.P;
    private static void Hand(string why) { Note(why + ": FM's page is shown"); Leave(); }
    private static void Swapped(State s, int off, int on)
    {
        s.F.Picked = -1; Soon(s, "eleven", "bench"); if (s.F.Of(off) == null || s.F.Of(on) == null) return;
        Dropping(); _swap = new Going { Off = off, On = on, From = Time.realtimeSinceStartup };
    }
    // FM's row of him, as something to be dragged and dropped on
    private static FMDraggableObject Handle(Page p, int no) => RowOf(p, no, out _) is { } row ? First(row, e => e.TryCast<FMDraggableObject>() != null)?.TryCast<FMDraggableObject>() : null;
    // Where he is dropped: his marker on FM's pitch, which is always made and always knows whose place it is; his row where the pitch doesn't say
    private static FMDraggableObject Place(Page p, State s, int no)
    {
        if (s.Field is { } f) for (int i = 0; i < f.No.Length; i++) if (f.No[i] == no && f.Slot[i] >= 0 && f.Marks[i].panel != null && f.Marks[i].TryCast<FMDraggableObject>() is { } mark) return mark;
        return Handle(p, no);
    }
    // A drag of ours that isn't over: FM's own is never touched
    private static void Dropping()
    {
        if (_swap is not { } t) return; _swap = null; if (t.Hub is not { } hub) return;
        try { if (t.Held && hub.IsDragging) hub.CancelDrag(); if (t.Veiled) hub.m_visualRoot.Root.style.opacity = StyleKeyword.Null; } catch (Exception x) { Note("letting go: " + Hover.FirstLine(x.Message)); }
    }
    private static void Swapping(Page p, State s, float now)
    {
        if (_swap is not { } t) return;
        void Done(string say, bool fms = false)
        {
            Note($"{t.On} on for {t.Off}: {say}"); if (t.Rolled) List(p)?.ListElement?.EnsureRowVisible(0);          // the eleven's roles are read from their rows
            Dropping(); if (fms) Hand("the swap can't be made here");
        }
        // with a long bench FM doesn't make every row: the bench ends its table, the eleven begin it
        void Reach(bool bench) { if (now < t.Next) return; t.Next = now + 0.15f; if (List(p) is { ListElement: { } list } table && table.ListItemCount is > 0 and var n) { t.Rolled = true; list.EnsureRowVisible(bench ? n - 1 : 0); } }
        if (s.F.Of(t.On) is not { } on || s.F.Of(t.Off) is not { } off) { Done("one of them is gone"); return; }
        if (now - t.From > 1.5f) { Done(t.Held ? $"no row for {t.Off} ({Looks(p)})" : $"no row to drag ({Looks(p)})", true); return; }
        t.Hub ??= GameSubsystems.Get<DragAndDropSubsystem>(); if (t.Hub is not { } hub) { Done("FM has no dragging", true); return; }
        if (t.Held && !hub.IsDragging) { t.Held = false; Done("FM let go of him on the way", true); return; }
        var to = Place(p, s, t.Off);
        if (!t.Held)
        {
            if (hub.IsDragging) return;                                       // something else is being dragged
            if (Handle(p, t.On) is not { } from) { Reach(true); return; }
            from.Interact(); if (!hub.IsDragging) { Done("FM doesn't let him be dragged", true); return; }      // what a press of a gamepad's button on the row does: FM takes him up
            t.Held = true; if (to == null) { t.Veiled = true; hub.m_visualRoot.Root.style.opacity = 0; Reach(false); return; }        // his row is on its way, a frame or two; nothing is to be seen of it
        }
        if (to == null) { Reach(false); return; }
        var check = new Check { Off = t.Off, On = t.On, OffWas = off.Slot, OnWas = on.Slot, Waited = s.F.Waits, From = now, Round = Places(s)?.Rounds ?? 0 };
        to.Interact(); if (hub.IsDragging) { Done("FM doesn't let him be dropped there", true); return; }                      // and again on the other: he is dropped there
        _check = check; Done($"dragged from his row to the other's {(to.name == "tactics-draggable" ? "place on the pitch" : "row")} in {(now - t.From) * 1000:0} ms");
    }

    // FM's own list, opened where it is wanted: the table it belongs to is moved there, out of sight as it is, and the list opened once it has moved
    private sealed class Choice { public int No = -1, Moved = -1; public bool With, Open; public float From; public SIDropdown Menu; }
    private static Choice _role;
    private static void Choosing(Page p, State s, float now)
    {
        if (_role is not { } c) return;
        void Done() { _role = null; p.Moved = Vector2.zero; p.Table.style.translate = StyleKeyword.Null; }
        if (c.Open) { if (now - c.From > 0.3f && (c.Menu.panel == null || !c.Menu.IsOpen)) Done(); return; }
        if (c.Moved >= 0)
        {
            if (c.Menu.panel == null) { Done(); return; }
            if (FmMenu.Free(ref c.Moved)) { c.Menu.ShowDropdown(); c.Open = true; c.From = now; }
            return;
        }
        var row = RowOf(p, c.No, out var cols); c.Menu = row == null ? null : Menu(Cell(row, cols, c.With ? "ip-role" : "oop-role", "picked-role"));
        if (c.Menu == null || (p.Grid ? MatchGrid.RoleField(s.F, s.M.Stage.F, c.No, c.With, p.W / p.K, p.H / p.K) : MatchShapePlan.RoleAt(s.F, c.No, c.With, p.W / p.K, p.H / p.K)) is not { } at) { if (now - c.From > 1f) { Note($"no list of roles for {c.No} ({Looks(p)})"); Done(); } return; }
        var o = p.Host.worldBound; Under(p, c, new Vector2(o.x + (at.X + at.W / 2) * p.K, o.y + (at.Y + at.H / 2) * p.K));
    }
    private static void Under(Page p, Choice c, Vector2 to)
    {
        var at = c.Menu.worldBound.center; p.Moved = new Vector2(p.Moved.x + to.x - at.x, p.Moved.y + to.y - at.y);
        p.Table.style.translate = new StyleTranslate(new Translate(p.Moved.x, p.Moved.y)); c.Moved = Beat.Count;
    }

    // ---- dragged from the bench ----------------------------------------------------------------------------------------------------------------------------------

    // FM's own dragging starts at its table, which is under ours: a man of our bench can be dropped on one of our eleven or on FM's pitch, and one of
    // the eleven on the bench. What a press does otherwise is done when it is let go
    private sealed class Drag { public ShapeMan Man; public bool Bench, On; public Vector2 From; public VisualElement Tag; public TextElement Words; public string Then; public bool Fms; public ClubView Aims, Ghost; public VisualElement Beside; public List<MatchGrid.Target> All; public int Over = -2; public float GhostW, GhostH; }
    private sealed class Drop { public int On; public float From; public ClubAsk A = new(Part); }
    private static Drag _drag; private static Drop _drop; private static readonly List<object> Kept = new();
    private const float Far = 9f;

    private static void Dropped(Page p) { Lifted(_drag); _drag = null; _drop?.A.End(); _drop = null; }

    private static void Lifted(Drag d) { if (d == null) return; try { d.Aims?.Dispose(); d.Ghost?.Dispose(); } catch { } d.Aims = d.Ghost = null; try { d.Tag?.RemoveFromHierarchy(); } catch { } }

    private static void Drags(Page p)
    {
        void Listen<T>(Action<T> what) where T : UnityEngine.UIElements.EventBase<T>, new()
        {
            Action<T> safe = e => { if (_p != p) return; try { what(e); } catch (Exception x) { Dropped(p); Note("drag: " + Hover.FirstLine(x.Message)); } };
            var d = DelegateSupport.ConvertDelegate<EventCallback<T>>(safe); Kept.Add(safe); Kept.Add(d);
            p.Panel.RegisterCallback(d, TrickleDown.TrickleDown); p.Undo.Add(() => { p.Panel.UnregisterCallback(d, TrickleDown.TrickleDown); Kept.Remove(safe); Kept.Remove(d); });
        }
        // his page stands beside the others here: a press next to it puts it away
        Listen<PointerDownEvent>(e => { if (p.Grid && e.button == 0 && p.Card.Open != "" && !p.Card.Host.worldBound.Contains(e.position) && !MatchNow.OnTop(p.Host, e.position) && !MatchNow.InWindow(p.Host, e.target)) p.Card.Leave(); });
        Listen<PointerDownEvent>(e => { if (_drag?.Tag != null) Dropped(p); _drag = null; if (e.button != 0 || !p.Shown || p.Card.Stays) return; if (At(p, e.position) is { } r) _drag = new Drag { Man = r.Man, Bench = r.Bench, From = e.position }; else Pressed(p, e.target); });
        Listen<PointerMoveEvent>(e => { if (_drag is { Fms: false }) Dragged(p, e.position, e.pressedButtons); });
        Listen<PointerUpEvent>(e =>
        {
            if (_drag is not { Fms: false } d) return;
            bool on = d.On; string then = d.Then; Lifted(d); _drag = null;
            if (!on) { if (then != null) Clicked(p, then); return; }
            e.StopPropagation(); Let(p, d, e.position);
        });
    }

    private static (ShapeMan Man, bool Bench)? At(Page p, Vector3 at)
    {
        if (_s == null || p.Host == null) return null;
        var o = p.Host.worldBound; if (p.Grid) return _s.M.Stage.F.Grid.Menu != "" ? null : MatchGrid.ShapeMan(_s.F, _s.M.Stage.F, (at.x - o.x) / p.K, (at.y - o.y) / p.K, p.W / p.K, p.H / p.K);
        return MatchShapePlan.RowAt(_s.F, (at.x - o.x) / p.K, (at.y - o.y) / p.K, p.W / p.K, p.H / p.K);
    }

    private static void Dragged(Page p, Vector3 at, int buttons)
    {
        var d = _drag; if ((buttons & 1) == 0) { Dropped(p); return; }                    // let go outside the page
        if (!d.On)
        {
            if (((Vector2)at - d.From).magnitude < Far) return;
            d.On = true; if (p.Grid) { Aiming(p, d); goto shown; } var t = d.Tag = new VisualElement { name = "olr-match-shape-drag", pickingMode = PickingMode.Ignore }; var q = t.style; ClubStage.Dress(t);
            q.position = Position.Absolute; q.paddingLeft = q.paddingRight = 10; q.paddingTop = q.paddingBottom = 5; q.backgroundColor = Hex(Olr.Picked);
            q.borderTopLeftRadius = q.borderTopRightRadius = q.borderBottomLeftRadius = q.borderBottomRightRadius = 6; d.Words = Lbl(t, "", 14f, Color.white, true); d.Words.style.whiteSpace = WhiteSpace.NoWrap; q.translate = new Translate(new Length(-50, LengthUnit.Percent), new Length(-50, LengthUnit.Percent)); p.Panel.hierarchy.Add(t);
        }
        shown: if (d.Aims != null) { Aimed(p, d, at); return; }
        var all = p.Panel.worldBound; d.Tag.style.left = at.x - all.x; d.Tag.style.top = at.y - all.y;
        string say = At(p, at) is { } r && r.Bench != d.Bench ? d.Bench ? $"{d.Man.M.Shirt} for {r.Man.M.Shirt}" : $"{r.Man.M.Shirt} for {d.Man.M.Shirt}" : d.Man.M.Shirt;
        if (d.Words.text != say) d.Words.text = say;
    }

    // On the grid (owner 24 Dec 21:05: "Should be more apparent when dragging subs"): the ones he fits are lit, on FM's pitch and in the lists, the others are darkened, the one
    // under the mouse says that he comes off, and his own card goes along at the mouse. It takes the mouse, so that FM opens nothing under it on the way
    private static void Aiming(Page p, Drag d)
    {
        var s = _s; var o = p.Panel.worldBound; var h = p.Host.worldBound; float k = p.K; d.Tag = new VisualElement { name = "olr-match-shape-drag", pickingMode = PickingMode.Position }; var q = d.Tag.style; ClubStage.Dress(d.Tag); q.position = Position.Absolute; q.left = q.top = q.right = q.bottom = 0; p.Panel.hierarchy.Add(d.Tag);
        d.All = MatchGrid.Aimed(s.F, s.M.Stage.F, d.Man, d.Bench, p.W / k, p.H / k).Select(t => t with { X = t.X + (h.x - o.x) / k, Y = t.Y + (h.y - o.y) / k }).ToList();
        if (s.Field is { } f && !d.Fms) for (int i = 0; i < f.No.Length; i++)
            if (f.Slot[i] >= 0 && f.Marks[i].panel != null && s.F.Of(f.No[i]) is { } m && (d.Bench || m == d.Man)) { var b = f.Marks[i].worldBound; if (b.width > 4 && b.height > 4) d.All.Add(new MatchGrid.Target(m.No, (b.x - o.x) / k, (b.y - o.y) / k, b.width / k, b.height / k, ShapeRule.Fits(d.Man, m), true)); }
        d.Aims = new ClubView("olr-match-shape-aims", Part, _ => { }) { Zoom = k }; d.Tag.Add(d.Aims.Root); d.Beside = new VisualElement { pickingMode = PickingMode.Ignore }; d.Beside.style.position = Position.Absolute; d.Tag.Add(d.Beside); d.Ghost = new ClubView("olr-match-shape-ghost", Part, _ => { }) { Zoom = k }; d.Beside.Add(d.Ghost.Root);
        if (_dragged++ < 4) Note($"dragging {d.Man.No}: {d.All.Count(t => t.Pitch)} places on FM's pitch, {d.All.Count(t => !t.Pitch)} in the lists, {d.All.Count(t => t.Fits)} of them fit");
    }
    private static int _dragged;
    private static ShapeMan Under(Page p, Drag d, Vector3 at)
    {
        if (At(p, at) is { } r) return r.Bench != d.Bench && MatchGrid.Swaps(_s.F, d.Bench ? d.Man : r.Man, d.Bench ? r.Man : d.Man) ? r.Man : null; if (d.All == null || _s is not { } s) return null;
        var o = p.Panel.worldBound; float x = (at.x - o.x) / p.K, y = (at.y - o.y) / p.K; foreach (var t in d.All) if (t.Pitch && t.No != d.Man.No && x >= t.X && x < t.X + t.W && y >= t.Y && y < t.Y + t.H) return s.F.Of(t.No) is { } on && MatchGrid.Swaps(s.F, d.Man, on) ? on : null; return null;
    }
    private static void Aimed(Page p, Drag d, Vector3 at)
    {
        var o = p.Panel.worldBound; float k = p.K, x = at.x - o.x, y = at.y - o.y; var over = Under(p, d, at); int no = over?.No ?? -1;
        if (no != d.Over)
        {
            d.Over = no; var aims = MatchGrid.Aims(d.Man, d.Bench, d.All, over, o.width / k, o.height / k); aims.Key = "aims"; d.Aims.Show(new Bx { Kids = new() { aims } }.Zoom(k)); d.Aims.Pump(20);
            var g = MatchGrid.Ghost(d.Man, d.Bench, over); g.Key = "ghost"; d.Beside.style.width = g.W * k; d.Beside.style.height = g.H * k; d.GhostW = g.W * k; d.GhostH = g.H * k; d.Ghost.Show(new Bx { Kids = new() { g } }.Zoom(k)); d.Ghost.Pump(20);
        }
        else { d.Aims.Pump(4); d.Ghost.Pump(4); }
        // the mouse holds it by its middle (owner 25 Dec 2026, 95: "shows so much higher than the mouse cursor"; 27 Dec, of 0.43: "Can the subs drag window be aligned with the
        // mouse - my cursor is a little off to the left in this"). Whom he is held over stands in the card itself, and what lights him up is higher than the card
        var (left, top) = MatchGrid.GhostAt(x, y, d.GhostW, d.GhostH, o.width, o.height); d.Beside.style.left = left; d.Beside.style.top = top;
    }

    private static void Let(Page p, Drag d, Vector3 at)
    {
        if (d.All != null && Under(p, d, at) is { } to) { Swapped(_s, d.Bench ? to.No : d.Man.No, d.Bench ? d.Man.No : to.No); return; }
        // held over the bench but over nobody there: he is the one who goes off, and a press on the bench says for whom
        if (p.Grid && !d.Bench) { var o = p.Host.worldBound; if (MatchGrid.OnSeats(_s.F, (at.x - o.x) / p.K, (at.y - o.y) / p.K, p.W / p.K, p.H / p.K) && At(p, at) == null && MatchGrid.Leaves(_s.F, d.Man)) Clicked(p, "pick:" + d.Man.No); return; }
        if (p.Grid && At(p, at) != null) return;
        if (At(p, at) is { } r) { if (r.Bench != d.Bench) Swapped(_s, d.Bench ? r.Man.M.No : d.Man.M.No, d.Bench ? d.Man.M.No : r.Man.M.No); return; }
        if (!d.Bench || !p.Pitch.worldBound.Contains((Vector2)at)) return;
        // on FM's pitch: whose marker it is, FM knows
        var e = p.Panel.panel.Pick(at); while (e != null && e.name != "tactics-draggable" && e.Pointer != p.Pitch.Pointer) e = e.hierarchy.parent;
        if (e == null || e.Pointer == p.Pitch.Pointer) return;
        TypedValue place = null; try { place = Fm.Context(e, "position", out _, true); } catch { }
        if (place?.Get() == null || ClubAsk.PlaceIn(e) is not { } from) { Note("a marker that says nothing of its man"); return; }
        _drop?.A.End(); var w = _drop = new Drop { On = d.Man.M.No, From = Time.realtimeSinceStartup };
        w.A.Num(place, "MatchPlayer.SquadNumber", x => { if (_drop != w || _s is not { } s) return; _drop = null; if ((int)x != w.On && s.F.Of((int)x) is { On: true }) Swapped(s, (int)x, w.On); }, true, from);
    }
}
