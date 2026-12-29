using System;
using System.Collections.Generic;
using FM.UI;
using Il2CppInterop.Runtime;
using SI.Bindable;
using SI.UI;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// A page of FM's that opens over a match and that Outlier draws itself: Penalties (MatchPens), Opposition Instructions (MatchOppo) and the reports at half-time and
// at full time (MatchBreak). The first two as drawn for
// the owner ("Build all as drawn", 24 Dec 2026 02:15: Fm Skin/screens/matchday-overhaul/v3, drawings 8 and 9). What they have in common is here:
//
//  * FM's page stays where it is, out of sight under ours, and does the work: each press of ours is one of FM's own buttons, boxes or lists there.
//  * Ours goes in last under the panel, over FM's full-page containers, which take the mouse. It never empties: what FM hasn't said yet, or says no
//    more for a moment, stays as it was, and each part is changed in place (ClubView.Renew, Bx.Live). A blink of FM's page isn't seen.
//  * FM's bar at the foot is FM's own, as wide as our tiles over it.
//  * Off, too little room, a fault, a press FM doesn't take: FM's page comes back in its place.
internal abstract class MatchTool
{
    protected const float Hold = 0.12f, Patient = 6f, Veil = 1.4f;
    // How large a page of ours is drawn at the most: as it is, at the menus' size (945 units from top to bottom); larger only where FM's own size for a match is on
    internal static float Grown(float high) => high > 1100 ? high / 945f : 1f;
    protected readonly string Part, Setting, Panel;                           // Panel: FM's name of what it opens
    protected MatchTool(string part, string setting, string panel) { Part = part; Setting = setting; Panel = panel; }

    private static readonly MatchTool[] All = { new MatchPens(), new MatchOppo(), new MatchBreak(false), new MatchBreak(true), new MatchPast() };
    internal static bool AnyUp { get { foreach (var t in All) if (t.P is { Shown: true }) return true; return false; } }
    // On the screen now, not only until its end is noticed
    internal static bool Lies { get { foreach (var t in All) if (!t.Beneath && t.P is { Shown: true, Host: { panel: not null } h } && h.areAncestorsAndSelfDisplayed) return true; return false; } }
    // FM's page is there and held out of sight till ours stands on it, or, Set Pieces, till it is laid out
    internal static bool Veils(VisualElement panel) { foreach (var t in All) if (t.P is { Veiled: true } p && p.Panel.Pointer == panel.Pointer) return true; return _setFirst != null && _setOf.Pointer == panel.Pointer; }
    public static void Opened(VisualElement panel) { foreach (var t in All) t.Open(panel); if (panel?.name == "MatchSetPiecesTool") Set(panel); MatchOut.Opened(panel); }
    public static void Tick(float now)
    {
        foreach (var t in All) t.Every(now);
        try { _set?.Tick(now); } catch (Exception e) { _set = null; Out.Line("matchset: " + Hover.FirstLine(e.Message)); }
        Seen(now); MatchOut.Tick(now); MatchNow.Swapped();
    }
    public static void NewSave() { foreach (var t in All) { t.Leave(); t.Forget(); } _set = null; Seen(float.MaxValue); MatchOut.End(); }
    // Set Pieces stays FM's own page over a match; it begins where the bar ends as the others do (0.22.0: the black strip stood there still)
    private static MatchLift _set; private static VisualElement _setOf, _setFirst; private static float _setAt, _setStill;
    private static void Set(VisualElement panel)
    {
        Seen(float.MaxValue); _set?.End(); _set = null; if (!MatchMode.Live || Settings.PartOff("matchset")) return; _set = new MatchLift(panel, s => Out.Line("matchset: " + s));
        // what was there before it stays till this one has its place and its first rows: it is out of sight for that long, and for no longer than half a second
        if (panel.hierarchy.childCount == 0) return; _setOf = panel; _setFirst = panel.hierarchy[0]; _setFirst.style.opacity = 0; _setAt = Time.realtimeSinceStartup; _setStill = -1;
    }
    private static void Seen(float now)
    {
        if (_setFirst is not { } e) return; if (_setStill < 0 && _set is { Rests: true }) _setStill = now; if (_setOf.panel != null && now - _setAt < 0.5f && !(_setStill >= 0 && now - _setStill > 0.05f)) return;
        _setFirst = null; try { e.style.opacity = StyleKeyword.Null; } catch { }
    }

    protected sealed class Page
    {
        public VisualElement Panel, First, Cover, Bar, Line, Waits, Host; public TextElement Words, Who; public string Told = ""; public ClubView View; public StageCard Card; public MatchLift Lift;
        public float X, Y, W, H, K = 1, Less = 1, From, Since, NextFind, NextRoom, OutAt = -1, GoneAt = -1, SmallAt = -1, Up = -1; public int Heard; public bool Shown, Built, Veiled, Hid, Given; public string Why;
        public readonly List<Action> Undo = new();                            // what was written on FM's elements, taken back
        public float Wide => W / K; public float High => H / K;
    }
    protected Page P; private bool _broken; private int _faults, _notes, _blinks;
    private readonly HashSet<string> _new = new(); private readonly Dictionary<string, float> _due = new();

    // ---- what each of them is ------------------------------------------------------------------------------------------------------------------------------

    protected abstract VisualElement Content(VisualElement panel);           // FM's page itself, which ours stands for; null: it isn't there yet
    protected abstract bool Begin(MatchNow.Match m, float now);              // false: what it is about can't be told yet
    protected abstract void Read(MatchNow.Match m, float now, long until);
    protected abstract bool Known { get; }                                   // enough to be shown
    protected abstract string[] Parts { get; }
    protected abstract Bx Draw(string part, float w, float h);
    protected abstract (float W, float H) Least { get; }
    // On a 16:9 screen, 1,680 units across: a page that is one arrangement at every size is made smaller, its letters less than the rest (PageScale); one with an arrangement
    // of its own for it says what that needs
    protected virtual (float W, float H, float K, bool Smaller) Narrow => (Least.W, Least.H, PageScale.Least, true);
    protected virtual bool InMatch => true;                                  // false: it opens where no match is being played, and only there
    protected virtual MatchNow.Match Asked(Page p, float now) => MatchNow.Serve(p.Panel, now);      // the match it is about
    protected virtual bool Fresh(MatchNow.Match m, string open, float now) => MatchNow.Over(m, open, now);      // true: more is known of the players
    // where it stands, for one that doesn't have the panel's whole width: in the panel's units; null: FM hasn't laid it out yet
    protected virtual bool Framed => false; protected virtual Rect? Frame(Page p) => null;
    protected virtual void Dressed(VisualElement host) { }                   // no ground of FM's is to be seen through it
    protected virtual VisualElement Veiled(VisualElement panel) => panel.hierarchy.childCount > 0 ? panel.hierarchy[0] : null;      // what isn't shown until ours stands on it
    protected virtual bool Beneath => false;                                 // what FM opens from here lies over it, and not the other way round
    protected virtual float Above(VisualElement panel) => 0;                 // how far over FM's panel ours can begin (MatchLift.Above)
    // on the grid a man's page lies over his own side's columns, and a press anywhere beside it puts it away; null: it has the whole panel
    protected virtual Func<float, float, bool, (float X, float Y, float W, float H)> CardSide => null;
    protected abstract void Pressed(string what, string[] q);
    protected virtual void Forget() { }
    protected virtual void Away() { }                                        // FM's panel has gone from the screen; it may be back in a moment
    protected virtual void Left() { }                                        // the page is gone: what was being pressed is dropped
    protected virtual object Taken(float x, float y) => null;                // who is at this place, to be dragged; in the plan's units
    protected virtual string Over(object who, float x, float y) => null;     // what letting go here would do, in words
    protected virtual void Let(object who, float x, float y) { }

    protected void Note(string s) { if (_notes++ < 120) Out.Line($"{Part}: {s}"); }
    protected void Mark(params string[] parts) { foreach (string p in parts) _new.Add(p); }
    // at once, and not when it is its turn
    protected void Soon(params string[] parts) { foreach (string p in parts) { _new.Add(p); _due.Remove(p); } }
    private bool Wanted => !_broken && !Settings.PartOff(Part) && Settings.On(Setting);

    // ---- it comes and goes ---------------------------------------------------------------------------------------------------------------------------------

    private void Open(VisualElement panel)
    {
        if (panel?.name != Panel) return;
        Leave(); if (!Wanted || MatchMode.Live != InMatch) return;
        P = new Page { Panel = panel, From = Time.realtimeSinceStartup, Since = Time.realtimeSinceStartup }; _blinks = 0;
        // FM's page as it was laid out isn't shown first and then changed
        if (Veiled(panel) is { } first) { P.First = first; P.First.style.opacity = 0; P.Veiled = true; }
    }

    private void Leave() { if (P is not { } p) return; P = null; Left(); Take(p); Closed(p.Panel); }
    protected virtual void Closed(VisualElement panel) { }
    private static void Unveil(Page p) { if (!p.Veiled) return; p.Veiled = false; try { p.First.style.opacity = StyleKeyword.Null; } catch { } }
    private void Take(Page p)
    {
        Unveil(p); Dropped(); p.Lift?.End();
        try { p.View?.Dispose(); } catch { }
        p.Card?.End();
        foreach (var u in p.Undo) try { u(); } catch { }
        p.Undo.Clear(); p.Bar = null; p.Hid = false;
        foreach (var e in new VisualElement[] { p.Host, p.Who }) try { e?.RemoveFromHierarchy(); } catch { }
        p.View = null; p.Card = null; p.Host = null; p.Who = p.Words = null; p.Told = ""; p.Shown = p.Built = false;
    }
    // FM's own page for as long as this one is open: what was pressed can be done there
    // (not at once: it may be a press on ours that asks for it)
    protected void Give(string why) { if (P is not { Given: false } p) return; p.Given = true; p.Why = why; }

    private void Every(float now)
    {
        if (P is not { } p) { if (MatchNow.Past(now)) Forget(); return; }
        try
        {
            // FM says once that it opened this page: a moment out of the tree isn't its end
            if (p.Panel.panel != null) p.OutAt = -1; else { if (p.OutAt < 0) { p.OutAt = now; Away(); } if (now - p.OutAt > 1f) Leave(); return; }
            if (MatchMode.Live != InMatch) { Leave(); return; }
            if (p.Veiled && now - p.From > Veil) Unveil(p);
            if (p.Given) { if (p.Why != null) { Note(p.Why + ": FM's page is shown"); p.Why = null; Left(); Take(p); } return; }
            if (!Wanted) { Take(p); return; }
            if (!Beneath) (p.Lift ??= new MatchLift(p.Panel, Note)).Tick(now);
            if (now >= p.NextFind && p.Cover?.panel == null) { p.NextFind = now + (now - p.From < 1f ? 0.02f : 0.25f); p.Cover = Content(p.Panel); p.Hid = false; }
            if (p.Cover?.panel == null) { if (p.Host == null && now - p.Since > Patient) Give("nothing found to stand for"); else if (p.Host != null) Stand(p, now); return; }
            if (Asked(p, now) is not { Sides: true } m || !Begin(m, now)) { if (p.Host == null && now - p.Since > Patient) Give("the match isn't known"); return; }
            Read(m, now, Idle.ForPage(p.Shown ? 1.5 : 4)); if (P != p || p.Given) return;
            if (m.Stage.Version != p.Heard) { p.Heard = m.Stage.Version; Mark(CardSide != null ? Parts : new[] { "band" }); }
            if (p.Cover.areAncestorsAndSelfDisplayed && Fresh(m, p.Card?.Open ?? "", now)) { Mark(Parts); p.Card?.Mark(); }
            Stand(p, now); if (P != p || p.Host == null) return;
            Paint(p, m, now);
        }
        catch (Exception e)
        {
            _broken = ++_faults >= ClubStage.MaxFaults;
            Note($"{(_broken ? "off for this session" : "fault")}: {Hover.FirstLine(e.Message)} {ClubPage.Where(e)}"); Leave();
        }
    }

    // ---- where it stands -----------------------------------------------------------------------------------------------------------------------------------------

    // style: what is written on an element of FM's, back: how it is taken back. All of it goes with the page
    private static void Put(List<Action> undo, VisualElement e, Action<IStyle> style, Action<IStyle> back) { style(e.style); undo.Add(() => { if (e.panel != null) back(e.style); }); }
    private static bool Set(float a, float b) => Math.Abs(a - b) < 0.6f;

    private void Stand(Page p, float now)
    {
        bool there = p.Cover?.panel != null && p.Cover.areAncestorsAndSelfDisplayed;
        if (there && now >= p.NextRoom) { p.NextRoom = now + (p.Built ? 0.25f : 0.02f); Room(p, now); if (P != p || p.Given) return; }
        if (p.Host == null) return;
        if (there && !p.Built && now - p.Since > Patient) { Give("FM hasn't said what is on it"); return; }
        if (there && p.Built)
        {
            if (p.GoneAt >= 0) { if (p.Shown && _blinks++ < 5) Note($"FM's page was away for {(now - p.GoneAt) * 1000:0} ms: ours stayed"); p.GoneAt = -1; }
            // FM's page goes on under ours, out of sight
            if (!p.Hid) { p.Hid = true; Put(p.Undo, p.Cover, q => q.opacity = 0, q => q.opacity = StyleKeyword.Null); }
            if (p.Shown) return;
            p.Shown = true; p.Host.style.display = DisplayStyle.Flex; Unveil(p);
        }
        else if (p.Shown && !there)
        {
            if (p.GoneAt < 0) p.GoneAt = now;
            if (now - p.GoneAt > Hold) { p.Shown = false; p.GoneAt = -1; p.Host.style.display = DisplayStyle.None; Shut(); Dropped(); }
        }
    }

    // FM's bar with Cancel, Undo and Confirm, as wide as the tiles over it (its words: matchtactics.py bar). null: it can't be told yet where it stands
    internal static VisualElement TheBar(VisualElement panel, VisualElement line, List<Action> undo)
    {
        var e = line.hierarchy.parent; while (e != null && !(e.resolvedStyle.borderTopWidth > 0) && e.Pointer != panel.Pointer) e = e.hierarchy.parent;
        if (e == null || e.Pointer == panel.Pointer) return line;
        var at = e.worldBound; var all = panel.worldBound; float left = at.x - all.x, right = all.xMax - at.xMax; if (!(at.width > 100) || left < 0 || right < 0 || left > 100 || right > 100) return left > 100 || right > 100 ? e : null;
        float l = e.resolvedStyle.marginLeft + MatchStage.Side - left, r = e.resolvedStyle.marginRight + MatchStage.Side - right;
        Put(undo, e, q => { q.marginLeft = l; q.marginRight = r; }, q => q.marginLeft = q.marginRight = StyleKeyword.Null); return e;
    }

    // What waits, in FM's bar beside Confirm Changes: how much, and a word on it. "": as FM's page has it
    protected void Say(string count, string who)
    {
        if (P is not { Built: true } p || count == "" || p.Line?.panel == null) return; if (p.Words?.panel == null) p.Words = p.Line.Q("OlrWaitText", (string)null)?.TryCast<TextElement>(); if (p.Words == null) return;
        string said = count + "\n" + who; if (said == p.Told && p.Words.text == count) return; p.Told = said; p.Words.text = count;
        if (p.Who?.panel == null) { p.Who = Lbl(p.Line, "", 14f, Hex(MatchNowPlan.Soft)); p.Who.style.whiteSpace = WhiteSpace.NoWrap; p.Who.style.flexShrink = 0; p.Who.style.marginLeft = 13; }
        p.Who.text = who;
    }

    // From the top of the panel, or from under a heading FM has there, down to the bar
    private void Room(Page p, float now)
    {
        if (p.Line?.panel == null) p.Line = p.Panel.Q("OlrWaitLine", (string)null);
        // the line is there only once changes wait; what it will stand in is there from the start, so the page isn't laid out again at the first change (0.23.0)
        if (p.Waits?.panel == null) p.Waits = p.Panel.Q("OlrWaits", (string)null); var within = p.Waits ?? p.Line;
        if (p.Bar?.panel == null) p.Bar = within == null ? null : TheBar(p.Panel, within, p.Undo);
        var all = p.Panel.worldBound; var at = p.Cover.worldBound; float top = at.y - all.y, y = top < 100 ? 0 : top - 14, foot = p.Bar is { } bar && bar.Pointer != within?.Pointer && bar.worldBound.y > at.y ? bar.worldBound.y : at.yMax, w = all.width;
        if (Beneath) { if (p.Up < 0) { float up = Above(p.Panel); if (float.IsNaN(up) && now - p.From < 0.3f) return; p.Up = float.IsNaN(up) ? 0 : up; } y = -p.Up; foot = all.yMax; }      // it has the panel to itself: how high FM's own page is says nothing
        float h = foot - all.y - y, x = 0; if (Framed) { if (Frame(p) is { } its) (x, y, w, h) = (its.x, its.y, its.width, its.height); else w = 0; }
        if (!(w > 100) || !(h > 100) || float.IsNaN(y)) { if (now - p.Since > Patient && p.Host == null) Give("no room given"); return; }
        if (p.Host != null && Set(w, p.W) && Set(h, p.H) && Set(y, p.Y) && Set(x, p.X)) return;
        // a line more or less at the foot while FM's page comes to rest: ours needn't be drawn again for it (Penalties was drawn twice, 795 and 794 high)
        if (p.Host != null && Set(w, p.W) && Set(y, p.Y) && Set(x, p.X) && Math.Abs(h - p.H) < 3f) { p.H = h; p.Host.style.height = h; return; }
        var (lw, lh) = Least; float full = Grown(all.height), wide = w / full, floor = 0.8f; bool less = false; if (wide < MatchGrid.LeastScreen && MatchGrid.Broad(wide, all.height / full)) (lw, lh, floor, less) = Narrow;
        float k = Math.Min(full, Math.Min(w / lw, h / lh)); if (less) floor *= full;
        if (k < floor)
        {
            // one measure of it while FM lays its page out says nothing (MatchShape.Room)
            if (p.SmallAt < 0) { p.SmallAt = now; Note($"{w:0} x {h:0} is too little room: waiting for FM's page to settle"); } else if (now - p.SmallAt > 1.2f) Give($"{w:0} x {h:0} is too little room, and stays so");
            return;
        }
        p.SmallAt = -1;
        // FM's page is about to go up to the bar: drawn once it is there, not before it and again after it
        if (p.Host == null && !Beneath && (p.Lift is { Rests: false } || p.Bar == null && within != null) && now - p.From < 0.4f) return;
        p.X = x; p.Y = y; p.W = w; p.H = h; p.K = k; p.Less = less ? k / full : 1; if (p.Host == null) Mount(p);
        var a = p.Host.style; a.left = x; a.top = y; a.width = w; a.height = h; if (CardSide is { } side) p.Card.Beside(x, y, w, h, k, side); else p.Card.Place(0, 0, w, all.height, Math.Min(k, all.height / (MatchStage.CardH + 8)));
        p.View.Zoom = k; Whole(p); if (!p.Shown) p.Built = false; Shut();
        if (_blinks < 3) Note($"{w:0} x {h:0} from {y:0} down: drawn {k:0.000} times as large, FM's bar {(p.Bar == null ? "not found" : "as wide as the tiles")}");
    }
    private void Whole(Page p) { var page = new Bx { W = p.Wide, H = p.High, Kids = new() }; foreach (string k in Parts) if (Draw(k, p.Wide, p.High) is { } t) page.Add(t); _new.Clear(); p.View.Show(Sized(p, page)); }
    // as large as it is shown
    private static Bx Sized(Page p, Bx b) => p.Less >= 1 ? b.Zoom(p.K) : PageScale.Shrink(b, p.Less).Zoom(p.K / p.Less);
    private static Bx SizedPart(Page p, Bx b) => p.Less >= 1 ? b.Zoom(p.K) : Sized(p, new Bx { Kids = new() { b } }).Kids[0];

    private void Mount(Page p)
    {
        BlackBox.Made(Part);
        VisualElement Layer(string name)
        {
            var e = new VisualElement { name = name, pickingMode = PickingMode.Position };
            e.style.position = Position.Absolute; e.style.overflow = Overflow.Hidden; e.style.display = DisplayStyle.None; ClubStage.Dress(e); return e;
        }
        p.Host = Layer("olr-" + Part); Dressed(p.Host); p.Card = new StageCard(Part, _ => { });
        p.View = new ClubView("olr-" + Part + "-view", Part, what => Clicked(p, what)); p.Host.Add(p.View.Root);
        p.Panel.hierarchy.Add(p.Host); p.Panel.hierarchy.Add(p.Card.Host);     // last: over FM's page, whose containers take the mouse
        Drags(p);
    }

    // ---- drawn ------------------------------------------------------------------------------------------------------------------------------------------------------

    private void Paint(Page p, MatchNow.Match m, float now)
    {
        bool done = p.View.Pump(p.Shown ? 2 : 6);
        if (!p.Built) { if (done && Known) { if (_new.Count > 0 && now - p.From < 1f) { Whole(p); return; } p.Built = true; Note($"drawn {(now - p.From) * 1000:0} ms after FM opened its page ({p.View.Made} elements)"); } return; }
        if (done && p.Shown)
            foreach (string k in Parts)
            {
                if (!_new.Contains(k) || now < _due.GetValueOrDefault(k)) continue;
                _new.Remove(k); _due[k] = now + 0.4f; if (Draw(k, p.Wide, p.High) is { } part && p.View.Renew(SizedPart(p, part))) break;
            }
        p.Card.Tick(m, now, false);
    }
    private void Shut() => P?.Card?.Shut();

    private void Clicked(Page p, string what)
    {
        if (P != p) return;
        if (_drag is { On: false } held && what.StartsWith("man:")) { held.Then = what; return; }          // it may be the start of a drag
        if (CardSide != null && what.StartsWith("man:") && (p.Card.Open == what || _shut == (what, Beat.Count))) { p.Card.Shut(); return; }      // the same man again: put away
        if (!p.Card.Press(what)) Pressed(what, what.Split(':'));
    }
    private (string What, int Frame) _shut;                                  // the card a press beside it has just closed: the same press on the same man doesn't open it again

    // ---- dragged ------------------------------------------------------------------------------------------------------------------------------------------------------

    // What a press does otherwise is done when it is let go
    private sealed class Drag { public object Who; public bool On; public Vector2 From; public VisualElement Tag; public TextElement Words; public string Then; }
    private Drag _drag; private readonly List<object> _kept = new();
    private const float Far = 9f;

    private void Dropped() { try { _drag?.Tag?.RemoveFromHierarchy(); } catch { } _drag = null; }
    private static Vector2 At(Page p, Vector3 at) { var o = p.Host.worldBound; return new Vector2((at.x - o.x) / p.K, (at.y - o.y) / p.K); }

    private void Drags(Page p)
    {
        void Listen<T>(Action<T> what) where T : UnityEngine.UIElements.EventBase<T>, new()
        {
            Action<T> safe = e => { if (P != p || p.Host == null) return; try { what(e); } catch (Exception x) { Dropped(); Note("drag: " + Hover.FirstLine(x.Message)); } };
            var d = DelegateSupport.ConvertDelegate<EventCallback<T>>(safe); _kept.Add(safe); _kept.Add(d);
            p.Panel.RegisterCallback(d, TrickleDown.TrickleDown); p.Undo.Add(() => { p.Panel.UnregisterCallback(d, TrickleDown.TrickleDown); _kept.Remove(safe); _kept.Remove(d); });
        }
        Listen<PointerDownEvent>(e => { Dropped(); if (CardSide != null && e.button == 0 && p.Card.Open != "" && !p.Card.Host.worldBound.Contains(e.position) && !MatchNow.OnTop(p.Host, e.position) && !MatchNow.InWindow(p.Host, e.target)) { _shut = (p.Card.Open, Beat.Count); p.Card.Shut(); } if (e.button != 0 || !p.Shown || p.Card.Open != "") return; var at = At(p, e.position); if (Taken(at.x, at.y) is { } who) _drag = new Drag { Who = who, From = e.position }; });
        Listen<PointerMoveEvent>(e => { if (_drag != null) Dragged(p, e.position, e.pressedButtons); });
        Listen<PointerUpEvent>(e =>
        {
            if (_drag is not { } d) return;
            bool on = d.On; string then = d.Then; Dropped(); if (!on) { if (then != null) Clicked(p, then); return; }
            e.StopPropagation(); var at = At(p, e.position); Let(d.Who, at.x, at.y);
        });
    }

    private void Dragged(Page p, Vector3 at, int buttons)
    {
        var d = _drag; if ((buttons & 1) == 0) { Dropped(); return; }                    // let go outside the page
        if (!d.On)
        {
            if (((Vector2)at - d.From).magnitude < Far) return;
            d.On = true; var t = d.Tag = new VisualElement { name = "olr-" + Part + "-drag", pickingMode = PickingMode.Ignore }; var q = t.style; ClubStage.Dress(t);
            q.position = Position.Absolute; q.paddingLeft = q.paddingRight = 10; q.paddingTop = q.paddingBottom = 5; q.backgroundColor = Hex(Olr.Picked);
            q.borderTopLeftRadius = q.borderTopRightRadius = q.borderBottomLeftRadius = q.borderBottomRightRadius = 6; d.Words = Lbl(t, "", 14f, Color.white, true); d.Words.style.whiteSpace = WhiteSpace.NoWrap; p.Panel.hierarchy.Add(t);
        }
        var all = p.Panel.worldBound; d.Tag.style.left = at.x - all.x + 14; d.Tag.style.top = at.y - all.y + 14; var o = At(p, at); string say = Over(d.Who, o.x, o.y) ?? "";
        if (d.Words.text != say) d.Words.text = say;
    }

    // ---- FM's elements --------------------------------------------------------------------------------------------------------------------------------------------------

    protected static VisualElement First(VisualElement e, Func<VisualElement, bool> of, int deep = 0, int most = 30)
    {
        if (e == null || deep > most) return null;
        if (of(e)) return e;
        for (int i = 0; i < e.hierarchy.childCount; i++) if (First(e.hierarchy[i], of, deep + 1, most) is { } hit) return hit;
        return null;
    }
    // A button of FM's under this element that can be pressed now
    protected static SIButton Button(VisualElement e) => First(e, x => x.TryCast<SIButton>() != null && x.enabledInHierarchy)?.TryCast<SIButton>();
}
