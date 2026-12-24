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

// Tactics while a match is on (Nathan 23 Dec 2026 22:34 on 0.19: "Awful and lazy, too."; 23:09 "Build all as drawn", drawing 4). MatchShapePlan says
// what goes where, ShapeRule what is said, MatchNow knows the match; here is what FM is asked beside it, what of FM's is moved, and what is pressed.
//
//  * The pitch stays FM's, with its drag and drop and its roles, drawn 1.434 times as large like everything else at a match's size (matchbars.py);
//    so do the row over it (the two rows of FM's as one) and the bar under it. Only styles written on the elements: all of them can be taken back.
//  * FM's table stays where it is, out of sight under our two lists, and does the work: a swap is a press in FM's own list of who takes a man's
//    place (the arrow beside his name), a role is chosen in FM's own list of roles, which is opened under our button.
//  * It never empties: what FM hasn't said yet, or says no more for a moment, stays as it was (NowBook), and each part is changed in place.
//  * Off, too little room, a fault: FM's table as 0.19 has it (MatchTable.cs).
// [Views] TacticsPage. Log: "matchshape:".
internal static class MatchShape
{
    private const string Part = "matchshape";
    private const float Grow = 1.434f, Hold = 0.12f, Patient = 6f, Veil = 0.6f;

    private sealed class Said { public readonly NowSaid N = new(); public int Slot = -1, Step, Out = -1; public bool Sub; public string Plays = ""; public double Season = double.NaN; }

    // What is known of one match's tactic; it stays while the page comes and goes
    private sealed class State
    {
        public MatchNow.Match M; public readonly ShapeFacts F = new(); public TypedValue Tactic; public ClubAsk A = new(Part) { Stays = true }, Tweaks; public ClubAsk.Place At;
        public MatchNow.Feed<Said> Men; public readonly HashSet<string> New = new(); public readonly Dictionary<string, float> Due = new();
        public int Squad = -1, MenAt = -1, Pitch = -1, Asked = -1, Mentality = -1; public float StillAt = -1, ReadAt;
        public void Mark(params string[] parts) { foreach (string p in parts) New.Add(p); }
        public void End() { A.End(); Tweaks?.End(); Men?.End(); }
    }

    // FM's page and ours on it
    private sealed class Page
    {
        public VisualElement Panel, First, Table, Pitch, Bar, Nav, Host, PopHost, Line; public TextElement Words, Who; public ClubView View, Pop;
        public float X, Y, W, H, K = 1, PW, PH, Edge, OutAt = -1, From, Since, NextFind, NextRoom, NextRows, GoneAt = -1, PopAt, NavAt; public bool Shown, Built, Veiled, Wide, Hid; public bool? TweaksOut; public Vector2 Moved; public string Open = "", Told; public int PopSeen, Tries; public bool Same;
        public readonly List<Action> Undo = new();                            // what was written on FM's elements, taken back
    }

    private static Page _p; private static State _s; private static float _overAt = -1; private static int _more = -100; private static bool _broken; private static int _faults, _notes, _blinks;
    private static void Note(string s) { if (_notes++ < 40) Out.Line($"{Part}: {s}"); }
    internal static bool Up => _p is { Shown: true };
    // It asks for everybody's figures itself (MatchNow.More), which the match page under it must not end meanwhile
    internal static bool Asks => Time.frameCount - _more <= 2;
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
    public static void NewSave() { Leave(); _s?.End(); _s = null; }

    private static void Leave() { if (_p is not { } p) return; _p = null; _swap?.A.End(); _swap = null; _role = null; Take(p); }
    private static void Unveil(Page p) { if (!p.Veiled) return; p.Veiled = false; try { p.First.style.opacity = StyleKeyword.Null; } catch { } }
    private static void Take(Page p)
    {
        Unveil(p); Dropped(p);
        try { p.View?.Dispose(); p.Pop?.Dispose(); } catch { }
        foreach (var u in p.Undo) try { u(); } catch { }
        p.Undo.Clear();
        p.PW = p.PH = p.NavAt = 0; p.Nav = p.Bar = null; p.Hid = false; p.Moved = Vector2.zero; p.TweaksOut = null;
        foreach (var e in new[] { p.Host, p.PopHost, p.Who }) try { e?.RemoveFromHierarchy(); } catch { }
        p.View = p.Pop = null; p.Host = p.PopHost = null; p.Who = null; p.Told = null; p.Shown = p.Built = false; p.Open = "";
    }

    public static void Tick(float now)
    {
        if (_p is not { } p) { Over(now); return; }
        try
        {
            // FM says once that it opened this page: a moment out of the tree isn't its end
            if (p.Panel.panel != null) p.OutAt = -1; else { if (p.OutAt < 0) p.OutAt = now; if (now - p.OutAt > 1f) Leave(); return; }
            if (!MatchMode.Live) { Leave(); return; }
            if (p.Veiled && now - p.From > Veil) Unveil(p);
            if (!Wanted) { Take(p); return; }
            // FM's other tab may be the one that is open: what takes too long is counted from when its table is there to be seen
            if (now >= p.NextFind && (p.Table?.panel == null || p.Pitch?.panel == null)) { p.NextFind = now + (now - p.From < 1f ? 0.02f : 0.25f); Find(p, now); if (_p != p) return; }
            if (p.Table?.panel == null || p.Pitch?.panel == null) return;
            if (!p.Table.areAncestorsAndSelfDisplayed) p.Since = now;
            if (MatchNow.Serve(p.Panel, now) is not { Sides: true } m) { if (now - p.Since > Patient && p.Host == null) { Note("the match isn't known: FM's page stays"); Leave(); } return; }
            if (_s == null || _s.M != m) { _s?.End(); _s = new State { M = m }; _s.F.Match = m.F; }
            if (!p.Same) { p.Same = true; if (_s.Tactic != null && Behind(p) is { } behind && !behind.Equals(_s.Tactic)) { _s.End(); _s = new State { M = m }; _s.F.Match = m.F; } }
            if (_s.Tactic == null && !Begin(p, _s)) { if (now - p.Since > Patient) { Note("no tactic behind the page: FM's page stays"); Leave(); } return; }
            Read(p, _s, now); Stand(p, _s, now);
            if (_p != p || p.Host == null) return;
            Paint(p, _s, now); Waits(p, _s); Swapping(p, _s, now); Choosing(p, _s, now);
            if (_drop is { } w) { w.A.Pump(Idle.ForPage(2)); if (_drop == w && now - w.From > 1.5f) { Note("the marker's man didn't come"); w.A.End(); _drop = null; } }
        }
        catch (Exception e)
        {
            _broken = ++_faults >= ClubStage.MaxFaults;
            Note($"{(_broken ? "off for this session" : "fault")}: {Hover.FirstLine(e.Message)} {ClubPage.Where(e)}"); Leave();
        }
    }

    // The match is over: what was asked of it is given back, also where the match page isn't Outlier's
    private static void Over(float now)
    {
        if (_s == null || MatchMode.Live) { _overAt = -1; return; }
        if (_overAt < 0) _overAt = now;
        if (now - _overAt > 30f) { _overAt = -1; _s.End(); _s = null; MatchNow.Over(); }
    }

    // ---- where it stands ----------------------------------------------------------------------------------------------------------------------------------

    private static VisualElement First(VisualElement e, Func<VisualElement, bool> of, int deep = 0, int most = 30)
    {
        if (e == null || deep > most) return null;
        if (of(e)) return e;
        for (int i = 0; i < e.hierarchy.childCount; i++) if (First(e.hierarchy[i], of, deep + 1, most) is { } hit) return hit;
        return null;
    }

    private static void Find(Page p, float now)
    {
        p.Table = p.Panel.Q("InMatchExpanded", (string)null); p.Pitch = p.Panel.Q("PitchesWidthStyleSetter", (string)null); p.PW = 0; p.Hid = false;
        // the table of 0.19 is laid out for 21:9 only, and this page with it
        if (p.Table == null || p.Table.Q("OlrMatchFoot", (string)null) != null) return;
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
        bool there = p.Table.panel != null && p.Pitch.panel != null && p.Table.areAncestorsAndSelfDisplayed;
        // one pitch or both: ours makes room at once
        if (there && p.Pitch.worldBound.xMax is var edge && !Set(edge, p.Edge)) { p.Edge = edge; p.NextRoom = 0; }
        if (there && (now >= p.NextRoom || p.PW == 0)) { p.NextRoom = now + (p.Built ? 0.25f : 0.02f); Dress(p, now); Room(p, s, now); if (_p != p) return; }
        if (p.Host == null) return;
        if (there && !p.Built && now - p.Since > Patient) { Note("FM hasn't said who plays: FM's page stays"); Leave(); return; }
        if (there && p.Built)
        {
            if (p.GoneAt >= 0) { if (p.Shown && _blinks++ < 5) Note($"FM's page was away for {(now - p.GoneAt) * 1000:0} ms: ours stayed"); p.GoneAt = -1; }
            // FM's table goes on under ours, out of sight
            if (!p.Hid) { p.Hid = true; Put(p, p.Table, q => q.opacity = 0, q => { q.opacity = StyleKeyword.Null; q.translate = StyleKeyword.Null; }); }
            if (p.Shown) return;
            p.Shown = true; p.Host.style.display = DisplayStyle.Flex; Unveil(p);
        }
        else if (p.Shown && !there)
        {
            if (p.GoneAt < 0) p.GoneAt = now;
            if (now - p.GoneAt > Hold) { p.Shown = false; p.GoneAt = -1; p.Host.style.display = DisplayStyle.None; Close(p); Dropped(p); }
        }
    }

    // FM's pitch, its row on top and its bar at a match's size
    private static void Dress(Page p, float now)
    {
        var row = p.Pitch.hierarchy.parent; float high = row.worldBound.height; if (!(high > 200)) return;
        if (p.PW == 0)
        {
            Put(p, p.Pitch, q => { q.transformOrigin = Corner; q.scale = By(Grow); q.alignSelf = Align.FlexStart; q.flexGrow = 0; q.flexShrink = 0; },
                q => { q.transformOrigin = Middle; q.scale = new StyleScale(StyleKeyword.Null); q.alignSelf = StyleKeyword.Null; q.flexGrow = StyleKeyword.Null; q.flexShrink = StyleKeyword.Null; q.height = StyleKeyword.Null; q.marginRight = StyleKeyword.Null; });
            // the substitutes are in our list; no frame round the pitch
            if (First(p.Pitch, e => e.ClassListContains("margin-top-8") && e.TryCast<SIVisible>() != null, 0, 5) is { } subs) Put(p, subs, q => { q.maxHeight = 0; q.overflow = Overflow.Hidden; q.marginTop = 0; }, q => { q.maxHeight = StyleKeyword.Null; q.overflow = StyleKeyword.Null; q.marginTop = StyleKeyword.Null; });
            void Bare(VisualElement e, int deep)
            {
                if (deep > 9) return;
                if (e.ClassListContains("tactics-collapsable-pitch-container")) { Put(p, e, Frameless, Framed); return; }
                for (int i = 0; i < e.hierarchy.childCount; i++) Bare(e.hierarchy[i], deep + 1);
            }
            Bare(p.Pitch, 0); p.PW = 1;
        }
        // (should FM's row be as high as what is in it, this would make it lower and lower)
        if (!Set(p.PH, high) && (high > p.PH || p.Tries++ < 12)) { p.PH = high; p.Pitch.style.height = high / Grow; }
        // drawn larger it lies over what stands beside it, which would take the mouse: FM's table begins where it ends
        float more = p.Pitch.layout.width * (Grow - 1); if (more > 0 && !Set(p.PW, more)) { p.PW = more; p.Pitch.style.marginRight = more; }
        if (p.Nav?.panel == null) Nav(p); else if (now > p.NavAt) { p.NavAt = now + (p.Built ? 2f : 0.02f); Fit(p); }
        if (p.Bar?.panel == null && p.Host != null) Bar(p);
    }
    private static void Frameless(IStyle q) { q.borderTopWidth = q.borderRightWidth = q.borderBottomWidth = q.borderLeftWidth = 0; q.backgroundColor = new Color(0, 0, 0, 0); q.paddingLeft = q.paddingRight = q.paddingTop = q.paddingBottom = 0; }
    private static void Framed(IStyle q) { q.borderTopWidth = q.borderRightWidth = q.borderBottomWidth = q.borderLeftWidth = StyleKeyword.Null; q.backgroundColor = StyleKeyword.Null; q.paddingLeft = q.paddingRight = q.paddingTop = q.paddingBottom = StyleKeyword.Null; }

    // The two rows over the page as one: the tactic, its style and mentality, then the page's two tabs, then how the side takes to it
    private static void Nav(Page p)
    {
        p.Nav = p.Panel.Q((string)null, "frame-tactics-nav-menu"); if (p.Nav == null || p.Nav.hierarchy.childCount < 3) return;
        var n = p.Nav.hierarchy; int last = n.childCount - 1; p.NavAt = 0;
        Put(p, p.Nav, q => { Frameless(q); q.flexDirection = FlexDirection.Row; q.alignItems = Align.Center; q.transformOrigin = Corner; q.flexShrink = 0; },
            q => { Framed(q); q.flexDirection = StyleKeyword.Null; q.alignItems = StyleKeyword.Null; q.transformOrigin = Middle; q.flexShrink = StyleKeyword.Null; q.scale = new StyleScale(StyleKeyword.Null); q.width = StyleKeyword.Null; q.marginBottom = StyleKeyword.Null; });
        for (int i = 0; i <= last; i++)
        {
            var e = n[i];
            if (i > 0 && i < last) Put(p, e, q => q.display = DisplayStyle.None, q => q.display = StyleKeyword.Null);                // the line between the two
            else { float grow = i == 0 ? 0 : 1; Put(p, e, q => { q.width = StyleKeyword.Auto; q.flexGrow = grow; q.flexShrink = 0; }, q => { q.width = StyleKeyword.Null; q.flexGrow = StyleKeyword.Null; q.flexShrink = StyleKeyword.Null; }); }
        }
    }

    // As large as the rest where all of it has the room, else as large as it can be
    private static void Fit(Page p)
    {
        var n = p.Nav.hierarchy; if (n.childCount < 3) return;
        float room = n.parent.worldBound.width, need = 30; if (!(room > 400)) return;
        foreach (var half in new[] { n[0], n[n.childCount - 1] }) for (int i = 0; i < half.hierarchy.childCount; i++) need += Wide(half.hierarchy[i]);
        float k = Math.Clamp(room / need, 1f, Grow); var s = p.Nav.style; float at = p.Nav.resolvedStyle.scale.value.x;
        if (Math.Abs(at - k) > 0.004f) s.scale = By(k);
        if (!Set(p.Nav.layout.width * k, room)) s.width = room / k;
        float below = p.Nav.layout.height * (k - 1); if (!Set(p.Nav.resolvedStyle.marginBottom, below)) s.marginBottom = below;
        // which tweaks are at work stands at the right of our page, where there is room for that part
        if (p.TweaksOut != p.Wide && p.Panel.Q("active-tweaks-visible", (string)null) is { } tw)
        {
            static void Seen(IStyle q) { q.maxWidth = StyleKeyword.Null; q.overflow = StyleKeyword.Null; q.marginLeft = StyleKeyword.Null; }
            if (p.TweaksOut == null) p.Undo.Add(() => { if (tw.panel != null) Seen(tw.style); });
            p.TweaksOut = p.Wide; if (p.Wide) { tw.style.maxWidth = 0; tw.style.overflow = Overflow.Hidden; tw.style.marginLeft = 0; } else Seen(tw.style);
        }
    }

    // How wide a part of the row is by what is in it: a part that grows takes the room that is left
    private static float Wide(VisualElement e)
    {
        float from = float.MaxValue, to = float.MinValue;
        for (int i = 0; i < e.hierarchy.childCount; i++) { var c = e.hierarchy[i]; if (c.resolvedStyle.display == DisplayStyle.None || !(c.layout.width > 0)) continue; from = Math.Min(from, c.layout.xMin - c.resolvedStyle.marginLeft); to = Math.Max(to, c.layout.xMax + c.resolvedStyle.marginRight); }
        return to > from ? to - from + 14 : 0;
    }

    // FM's bar from side to side and down to the edge of the screen
    private static void Bar(Page p)
    {
        p.Line = p.Panel.Q("OlrWaitLine", (string)null); p.Words = p.Panel.Q("OlrWaitText", (string)null)?.TryCast<TextElement>(); if (p.Line == null || p.Words == null) return;
        var e = p.Line.hierarchy.parent; while (e != null && !(e.resolvedStyle.borderTopWidth > 0) && e.Pointer != p.Panel.Pointer) e = e.hierarchy.parent;
        if (e == null || e.Pointer == p.Panel.Pointer) { p.Bar = p.Line; return; }
        var at = e.worldBound; var all = p.Panel.worldBound; float left = at.x - all.x, right = all.xMax - at.xMax, below = Math.Clamp(all.yMax - at.yMax, 0, 60);
        if (!(at.width > 100) || left < 0 || right < 0) return;
        p.Bar = e;
        float l = e.resolvedStyle.paddingLeft + left, r = e.resolvedStyle.paddingRight + right, high = at.height + below;
        Put(p, e, q => { q.marginLeft = -left; q.marginRight = -right; q.marginBottom = -below; q.minHeight = high; q.paddingLeft = l; q.paddingRight = r; q.borderLeftWidth = q.borderRightWidth = q.borderBottomWidth = 0; q.borderTopLeftRadius = q.borderTopRightRadius = q.borderBottomLeftRadius = q.borderBottomRightRadius = 0; },
            q => { q.marginLeft = q.marginRight = q.marginBottom = q.minHeight = q.paddingLeft = q.paddingRight = StyleKeyword.Null; q.borderLeftWidth = q.borderRightWidth = q.borderBottomWidth = StyleKeyword.Null; q.borderTopLeftRadius = q.borderTopRightRadius = q.borderBottomLeftRadius = q.borderBottomRightRadius = StyleKeyword.Null; });
    }

    private static void Room(Page p, State s, float now)
    {
        var all = p.Panel.worldBound; var pitch = p.Pitch.worldBound; var table = p.Table.hierarchy.parent.worldBound; const float gap = 40;
        float x = pitch.xMax - all.x + gap, y = pitch.y - all.y, w = table.xMax - pitch.xMax - gap, h = p.PH;
        if (!(w > 100) || !(h > 100) || float.IsNaN(x + y)) { if (now - p.Since > Patient && p.Host == null) { Note("no room given"); Leave(); } return; }
        if (p.Host != null && Set(w, p.W) && Set(h, p.H) && Set(x, p.X) && Set(y, p.Y)) return;
        float k = Math.Min(Grow, Math.Min(w / MatchShapePlan.MinW, h / MatchShapePlan.NeedH));
        if (k < 0.8f || !MatchShapePlan.Fits(w / k + 0.5f, h / k + 0.5f)) { Note($"{w:0} x {h:0} is too little room"); Leave(); return; }
        p.X = x; p.Y = y; p.W = w; p.H = h; p.K = k; p.Wide = MatchShapePlan.Wide(w / k);
        if (p.Host == null) Mount(p);
        var a = p.Host.style; a.left = x; a.top = y; a.width = w; a.height = h; var b = p.PopHost.style; b.left = b.top = 0; b.width = all.width; b.height = all.height;
        p.View.Zoom = p.Pop.Zoom = k; p.View.Show(MatchShapePlan.Build(s.F, w / k, h / k).Zoom(k)); s.New.Clear(); if (!p.Shown) p.Built = false; Close(p);
        if (_blinks < 3) Note($"{w:0} x {h:0} at {x:0},{y:0}: drawn {k:0.000} times as large");
    }

    private static void Mount(Page p)
    {
        BlackBox.Made(Part);
        VisualElement Layer(string name)
        {
            var e = new VisualElement { name = name, pickingMode = PickingMode.Position };
            e.style.position = Position.Absolute; e.style.overflow = Overflow.Hidden; e.style.display = DisplayStyle.None; ClubStage.Dress(e); return e;
        }
        p.Host = Layer("olr-match-shape"); p.PopHost = Layer("olr-match-shape-pop");
        p.View = new ClubView("olr-match-shape-view", Part, what => Clicked(p, what)); p.Host.Add(p.View.Root);
        p.Pop = new ClubView("olr-match-shape-pop-view", Part, what => Clicked(p, what)); p.PopHost.Add(p.Pop.Root);
        p.Panel.hierarchy.Add(p.Host); p.Panel.hierarchy.Add(p.PopHost);     // last: over FM's page, whose containers take the mouse
        Drags(p);
    }

    // ---- what FM is asked ---------------------------------------------------------------------------------------------------------------------------------------

    private static TypedValue Behind(Page p) { try { return Fm.Context(p.Table, "tactic", out _, true) is { } t && t.Get() != null ? t : null; } catch { return null; } }
    private static bool Begin(Page p, State s)
    {
        if (Behind(p) is not { } tactic) return false;
        var m = s.M; var t = s.Tactic = Fm.Rewrap(tactic); if (t == null) return false;
        var f = s.F; var a = s.A; f.Home = m.F.OursHome; s.At = a.At = ClubAsk.PlaceOf(null, m.Ours, null, null, null, ("match", m.V), ("tactic", t));
        void N(string path, Action<int> set, params string[] parts) => a.Num(t, path, n => { set((int)n); s.Mark(parts); }, false);
        N("SubsRemaining", n => f.Subs = n, "left", "worth"); N("TotalSubsAllowed", n => f.SubsOf = n, "left"); N("StoppagesRemaining", n => f.Stops = n, "left"); N("TotalStoppagesAllowed", n => f.StopsOf = n, "left");
        a.Text(t, "MentalityString", x => { f.Mentality = x; s.Mark("work"); }, false); N("Mentality", n => { s.Mentality = n; Bold(s); }, "work");
        N("ActiveTotalTweakCount", n => { f.TweakN = n; s.Asked = -1; }, "work"); a.Text(t, "RecentTouchlineShout.Title", x => { f.Shout = NowRule.Plain(x); s.Mark("work"); }, false);
        a.Ask(t, "CanRevert", v => { bool on = ClubAsk.Yes(v); if (on == f.Waits) return; f.Waits = on; s.StillAt = -1; s.Mark("eleven", "bench", "worth"); }, false);
        s.Men = new(() => s.At, One);
        return true;
    }

    private static void Bold(State s) { var f = s.F; int was = s.M.First; f.Compared = was >= 0 && s.Mentality >= 0; f.Bolder = f.Compared ? Math.Sign(s.Mentality - was) : 0; }

    // One of yours: MatchPlayerReference. What the season says of him is asked once
    private static Said One(ClubAsk a, TypedValue row)
    {
        var q = new Said(); var n = q.N; n.Row = row;
        a.Num(row, "SquadNumber", x => n.No = (int)x); a.Num(row, "PlayerTeamSelectionIndex", x => q.Slot = (int)x); a.Ask(row, "IsSub", v => q.Sub = ClubAsk.Yes(v));
        a.Num(row, "Condition", x => n.Fit = x, false); a.Text(row, "Performance", x => n.Doing = x.Length is > 1 and < 40 ? NowRule.Plain(x) : "", false);
        a.Text(row, "BodyLanguage.InteractionBodyLanguageString", x => n.Mood = NowRule.Plain(x), false); a.Num(row, "BodyLanguage.InteractionBodyLanguageLevel", x => n.MoodLevel = x, false);
        a.Ask(row, "RedCardedInMatch", v => n.Red = ClubAsk.Yes(v), false); a.Num(row, "TacticsUnavailabilityStatus", x => q.Out = (int)x, false);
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

    private static void Read(Page p, State s, float now)
    {
        var m = s.M; var f = s.F; long until = Idle.ForPage(p.Shown ? 1.5 : 4); s.A.Pump(until); s.Tweaks?.Pump(until); f.Home = m.F.OursHome;
        var squad = m.Of(f.Home).Squad;
        if (squad.Version != s.Squad) { s.Squad = squad.Version; var l = squad.Rows.Select(q => q.Row as TypedValue).Where(v => v != null).ToList(); if (l.Count > 0) s.Men.Come(l); s.MenAt = -1; }
        s.Men.Tick(now, until, m.F.Minute, m.Playing);
        if (p.Table.areAncestorsAndSelfDisplayed) _more = Time.frameCount;   // not under FM's other tab
        if (Asks && MatchNow.More(m, p.Open, true, now)) { s.Mark(MatchShapePlan.Parts); s.Mark("pop"); }
        int pitch = m.Of(true).Pitch.Version + m.Of(false).Pitch.Version;
        if (pitch != s.Pitch) { s.Pitch = pitch; s.MenAt = -1; }
        if (s.Men.Version != s.MenAt && now >= s.ReadAt) { s.ReadAt = now + 0.15f; s.MenAt = s.Men.Version; People(s); }
        // the places before the first change: FM says that changes wait a moment before or after it has moved the men
        if (f.Waits || !f.Known) s.StillAt = -1; else if (s.StillAt < 0) s.StillAt = now; else if (now - s.StillAt > 0.4f) foreach (var q in f.Men) q.Held = q.Slot;
        if (f.TweakN != s.Asked) { s.Asked = f.TweakN; Tweaks(s); }
        if (now >= p.NextRows) { p.NextRows = now + (p.Built ? 0.35f : 0.05f); Roles(p, s); }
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
            one.M = man; one.Slot = q.Slot; one.Sub = !on || q.Sub || man.On > 0; one.Came = on && one.Sub; one.Went = !on && man.Off > 0; one.Out = q.Out is 1 or 2 or 3; if (q.Out == 0) man.Hurt = true;
            if (q.Plays != "") one.Plays = q.Plays; if (!double.IsNaN(q.Season)) one.Season = q.Season; one.HappyLevel = q.Step; one.Happy = Happy(q.Step);
        }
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

    private static int Number(VisualElement row, int man) => man >= 0 && man < row.hierarchy.childCount && row.hierarchy[man].Q("OlrManNo", (string)null)?.TryCast<TextElement>() is { } t && int.TryParse(NowRule.Plain(t.text), out int no) ? no : -1;

    private static VisualElement RowOf(int no, out Dictionary<string, int> cols)
    {
        var rows = MatchTable.Seen(out cols); if (rows == null || !cols.TryGetValue("name", out int man)) return null;
        for (int i = 0; i < rows.hierarchy.childCount && i < 60; i++) { var r = rows.hierarchy[i]; if (r.resolvedStyle.display != DisplayStyle.None && Number(r, man) == no) return r; }
        return null;
    }
    private static VisualElement Cell(VisualElement row, Dictionary<string, int> cols, params string[] ids) { foreach (string id in ids) if (cols.TryGetValue(id, out int i) && i < row.hierarchy.childCount) return row.hierarchy[i]; return null; }
    private static SIDropdown Menu(VisualElement cell) => First(cell, e => e.TryCast<SIDropdown>() != null)?.TryCast<SIDropdown>();

    // Each man's two roles in letters, as FM's table writes them
    private static void Roles(Page p, State s)
    {
        var rows = MatchTable.Seen(out var cols); if (rows == null || !cols.TryGetValue("name", out int man)) return;
        // with one phase on FM's pitch its table has one role of each man, with both none
        bool? one = null; if (cols.ContainsKey("picked-role")) try { if (Fm.Context(rows, "inpossession", out _, true) is { } v && v.Get() != null) one = ClubAsk.Yes(v); } catch { }
        bool a = cols.ContainsKey("ip-role") || one == true, b2 = cols.ContainsKey("oop-role") || one == false, other = a != s.F.RolesWith || b2 != s.F.RolesWithout; s.F.RolesWith = a; s.F.RolesWithout = b2;
        for (int i = 0; i < rows.hierarchy.childCount && i < 60; i++)
        {
            var r = rows.hierarchy[i]; if (r.resolvedStyle.display == DisplayStyle.None || s.F.Of(Number(r, man)) is not { } m) continue;
            string Letters(string id) => Cell(r, cols, id) is { } c && First(c, e => e.TryCast<SIButton>() != null) is { } b && b.areAncestorsAndSelfDisplayed && First(b, e => e.TryCast<TextElement>() is { } x && !string.IsNullOrWhiteSpace(x.text))?.TryCast<TextElement>() is { } t ? NowRule.Plain(t.text) : "";
            string with = Letters("ip-role"), without = Letters("oop-role"); if (one is { } phase) { if (phase) with = Letters("picked-role"); else without = Letters("picked-role"); }
            if (with != "" && with != m.With) { m.With = with; other = true; } if (without != "" && without != m.Without) { m.Without = without; other = true; }
        }
        if (other) s.Mark("eleven");
    }

    // ---- drawn ------------------------------------------------------------------------------------------------------------------------------------------------------

    private static void Paint(Page p, State s, float now)
    {
        bool done = p.View.Pump(p.Shown ? 2 : 6);
        if (!p.Built) { if (done && s.F.Known) { p.Built = true; Note($"drawn {(now - p.From) * 1000:0} ms after FM opened its page ({p.View.Made} elements)"); } else if (done && s.New.Count > 0) { s.New.Clear(); p.View.Show(MatchShapePlan.Build(s.F, p.W / p.K, p.H / p.K).Zoom(p.K)); } return; }
        if (done && p.Shown)
            foreach (string k in MatchShapePlan.Parts)
            {
                if (!s.New.Contains(k) || now < s.Due.GetValueOrDefault(k)) continue;
                s.New.Remove(k); s.Due[k] = now + (s.F.Waits ? 0.2f : 0.5f);
                if (MatchShapePlan.Part(s.F, k, p.W / p.K, p.H / p.K) is { } part && p.View.Renew(part.Zoom(p.K))) break;
            }
        if (p.Open == "") return;
        if (p.PopSeen >= 0 && s.New.Contains("pop") && now > p.PopAt + 1) p.PopSeen = -1;
        if (p.PopSeen < 0)
        {
            s.New.Remove("pop"); p.PopAt = now; var all = p.Panel.worldBound;
            if (MatchNowCard.Build(s.M.F, p.Open, all.width / p.K, all.height / p.K, false) is not { } page) { Close(p); return; }
            p.PopSeen = 0; p.Pop.Show(page.Zoom(p.K));
        }
        if (p.Pop.Pump(6) && p.PopHost.style.display != DisplayStyle.Flex) p.PopHost.style.display = DisplayStyle.Flex;
    }
    private static void Close(Page p) { if (p.Open == "") return; p.Open = ""; p.PopHost.style.display = DisplayStyle.None; p.Pop.Show(new Bx { Kids = new() }); p.Pop.Pump(5); }

    // What waits, in the bar beside FM's Cancel, Undo and Confirm
    private static void Waits(Page p, State s)
    {
        if (!p.Built || p.Line?.panel == null || p.Words == null) return;
        var (count, who) = ShapeRule.Waiting(s.F); if (count == "") return; string said = count + "\n" + who; if (said == p.Told && p.Words.text == count) return;
        p.Told = said; p.Words.text = count;
        if (p.Who?.panel == null) { p.Who = Lbl(p.Line, "", 20f, Hex(MatchNowPlan.Soft)); p.Who.style.whiteSpace = WhiteSpace.NoWrap; p.Who.style.flexShrink = 0; p.Who.style.marginLeft = 18; }
        p.Who.text = who;
    }

    // ---- what is pressed ---------------------------------------------------------------------------------------------------------------------------------------------

    private static void Clicked(Page p, string what)
    {
        if (_p != p || _s is not { } s) return;
        if (_drag is { On: false } held && (what.StartsWith("man:") || what.StartsWith("pick:"))) { held.Then = what; return; }          // it may be the start of a drag
        var q = what.Split(':'); int N(int i) => i < q.Length && int.TryParse(q[i], out int n) ? n : -1;
        switch (q[0])
        {
            case "close": Close(p); break;
            case "man": s.F.Picked = -1; p.Open = what; p.PopSeen = -1; break;
            case "pick": s.F.Picked = N(1); Soon(s, "eleven", "bench"); break;
            case "swap": Swapped(s, N(1), N(2)); break;
            case "role": _role = new Choice { No = N(2), With = q[1] == "1", From = Time.realtimeSinceStartup }; break;
            case "opp":
                VisualElement top = p.Panel; while (top.hierarchy.parent is { } up) top = up;
                if (top.Q("OppositionInstructions", (string)null)?.TryCast<SIButton>() is { } b) b.SimulateButtonClick(false); else Note("no Opposition Instructions in the bar on top");
                break;
        }
    }
    private static void Soon(State s, params string[] parts) { foreach (string k in parts) { s.New.Add(k); s.Due.Remove(k); } }

    // A swap is chosen in FM's own list of who takes his place
    private sealed class Going { public int Off, On; public float From; public SIDropdown Menu; public ClubAsk A = new(Part); public int[] Slots, Recs; public bool Asked; }
    private static Going _swap;
    private static void Swapped(State s, int off, int on)
    {
        s.F.Picked = -1; Soon(s, "eleven", "bench"); if (s.F.Of(off) == null || s.F.Of(on) == null) return;
        _swap?.A.End(); _swap = new Going { Off = off, On = on, From = Time.realtimeSinceStartup };
    }
    private static void Swapping(Page p, State s, float now)
    {
        if (_swap is not { } t) return;
        void Done(string say) { Note($"{t.On} on for {t.Off}: {say}"); t.A.End(); _swap = null; }
        ShapeMan on = s.F.Of(t.On), off = s.F.Of(t.Off); if (on == null || off == null) { Done("one of them is gone"); return; }
        t.A.Pump(Idle.ForPage(3));
        if (t.Menu == null)
        {
            // his own row; with a long bench FM may not have made the other's
            var row = RowOf(t.Off, out var cols) ?? RowOf(t.On, out cols); t.Menu = row == null ? null : Menu(Cell(row, cols, "name"));
            if (t.Menu == null) { if (now - t.From > 1f) Done("FM's table has no list for them"); return; }
            if (row != null && Number(row, cols["name"]) == t.On) (t.Off, t.On) = (t.On, t.Off);          // his list then says the same the other way round
            return;
        }
        if (now - t.From > 2f || t.Menu.panel == null) { bool lost = t.Menu.panel == null; if (!lost) { _role = new Choice { Menu = t.Menu, From = now }; Under(p, _role, p.Host.worldBound.center); } Done(lost ? "the list is gone" : t.Slots == null ? "FM's list came without names; it is opened" : $"not in FM's list ({string.Join(",", t.Slots)}); it is opened"); return; }
        if (!t.Asked) { t.Asked = true; if (t.Menu.ChoicesCount == 0) t.Menu.LazyBindChoices(); return; }
        if (t.Menu.ChoicesPending || t.Menu.ChoicesCount == 0) return;
        if (t.Slots == null)
        {
            int n = t.Menu.ChoicesCount; t.Slots = Enumerable.Repeat(-9, n).ToArray(); t.Recs = Enumerable.Repeat(-9, n).ToArray(); var at = ClubAsk.PlaceIn(t.Menu);
            for (int i = 0; i < n; i++)
            {
                int k = i; t.A.Num(t.Menu.m_choices[i], "DisplayValue.PlayerTeamSelectionIndex", x => t.Slots[k] = (int)x, true, at);
                t.A.Ask(t.Menu.m_choices[i], "DisplayValue.Player", v => t.Recs[k] = ClubAsk.Record(v).No, true, at);
            }
            return;
        }
        var want = s.F.Of(t.On); int hit = ShapeRule.Pick(t.Recs.Select(r => s.F.Men.Exists(x => x.M.Rec == r) ? r : -1).ToArray(), t.Slots, want.M.Rec, want.Slot, now - t.From > 0.6f); if (hit < 0) return;
        t.Menu.TriggerSelectionEvent(hit); Done($"chosen in FM's list, {hit + 1} of {t.Slots.Length}");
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
            if (Time.frameCount > c.Moved + 1) { c.Menu.ShowDropdown(); c.Open = true; c.From = now; }
            return;
        }
        var row = RowOf(c.No, out var cols); c.Menu = row == null ? null : Menu(Cell(row, cols, c.With ? "ip-role" : "oop-role", "picked-role"));
        if (c.Menu == null || MatchShapePlan.RoleAt(s.F, c.No, c.With, p.W / p.K, p.H / p.K) is not { } at) { if (now - c.From > 1f) { Note($"no list of roles for {c.No}"); Done(); } return; }
        var o = p.Host.worldBound; Under(p, c, new Vector2(o.x + (at.X + at.W / 2) * p.K, o.y + (at.Y + at.H / 2) * p.K));
    }
    private static void Under(Page p, Choice c, Vector2 to)
    {
        var at = c.Menu.worldBound.center; p.Moved = new Vector2(p.Moved.x + to.x - at.x, p.Moved.y + to.y - at.y);
        p.Table.style.translate = new StyleTranslate(new Translate(p.Moved.x, p.Moved.y)); c.Moved = Time.frameCount;
    }

    // ---- dragged from the bench ----------------------------------------------------------------------------------------------------------------------------------

    // FM's own dragging starts at its table, which is under ours: a man of our bench can be dropped on one of our eleven or on FM's pitch, and one of
    // the eleven on the bench. What a press does otherwise is done when it is let go
    private sealed class Drag { public ShapeMan Man; public bool Bench, On; public Vector2 From; public VisualElement Tag; public TextElement Words; public string Then; }
    private sealed class Drop { public int On; public float From; public ClubAsk A = new(Part); }
    private static Drag _drag; private static Drop _drop; private static readonly List<object> Kept = new();
    private const float Far = 9f;

    private static void Dropped(Page p) { try { _drag?.Tag?.RemoveFromHierarchy(); } catch { } _drag = null; _drop?.A.End(); _drop = null; }

    private static void Drags(Page p)
    {
        void Listen<T>(Action<T> what) where T : UnityEngine.UIElements.EventBase<T>, new()
        {
            Action<T> safe = e => { if (_p != p) return; try { what(e); } catch (Exception x) { Dropped(p); Note("drag: " + Hover.FirstLine(x.Message)); } };
            var d = DelegateSupport.ConvertDelegate<EventCallback<T>>(safe); Kept.Add(safe); Kept.Add(d);
            p.Panel.RegisterCallback(d, TrickleDown.TrickleDown); p.Undo.Add(() => { p.Panel.UnregisterCallback(d, TrickleDown.TrickleDown); Kept.Remove(safe); Kept.Remove(d); });
        }
        Listen<PointerDownEvent>(e => { if (_drag?.Tag != null) Dropped(p); _drag = null; if (e.button == 0 && p.Shown && p.Open == "" && At(p, e.position) is { } r) _drag = new Drag { Man = r.Man, Bench = r.Bench, From = e.position }; });
        Listen<PointerMoveEvent>(e => { if (_drag != null) Dragged(p, e.position, e.pressedButtons); });
        Listen<PointerUpEvent>(e =>
        {
            if (_drag is not { } d) return;
            bool on = d.On; string then = d.Then; try { d.Tag?.RemoveFromHierarchy(); } catch { } _drag = null;
            if (!on) { if (then != null) Clicked(p, then); return; }
            e.StopPropagation(); Let(p, d, e.position);
        });
    }

    private static (ShapeMan Man, bool Bench)? At(Page p, Vector3 at)
    {
        if (_s == null || p.Host == null) return null;
        var o = p.Host.worldBound; return MatchShapePlan.RowAt(_s.F, (at.x - o.x) / p.K, (at.y - o.y) / p.K, p.W / p.K, p.H / p.K);
    }

    private static void Dragged(Page p, Vector3 at, int buttons)
    {
        var d = _drag; if ((buttons & 1) == 0) { Dropped(p); return; }                    // let go outside the page
        if (!d.On)
        {
            if (((Vector2)at - d.From).magnitude < Far) return;
            d.On = true; var t = d.Tag = new VisualElement { name = "olr-match-shape-drag", pickingMode = PickingMode.Ignore }; var q = t.style; ClubStage.Dress(t);
            q.position = Position.Absolute; q.paddingLeft = q.paddingRight = 14; q.paddingTop = q.paddingBottom = 7; q.backgroundColor = Hex(0x2C3D54);
            q.borderTopLeftRadius = q.borderTopRightRadius = q.borderBottomLeftRadius = q.borderBottomRightRadius = 6; d.Words = Lbl(t, "", 20f, Color.white, true); d.Words.style.whiteSpace = WhiteSpace.NoWrap; p.Panel.hierarchy.Add(t);
        }
        var all = p.Panel.worldBound; d.Tag.style.left = at.x - all.x + 14; d.Tag.style.top = at.y - all.y + 14;
        string say = At(p, at) is { } r && r.Bench != d.Bench ? d.Bench ? $"{d.Man.M.Shirt} for {r.Man.M.Shirt}" : $"{r.Man.M.Shirt} for {d.Man.M.Shirt}" : d.Man.M.Shirt;
        if (d.Words.text != say) d.Words.text = say;
    }

    private static void Let(Page p, Drag d, Vector3 at)
    {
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
