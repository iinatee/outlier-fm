using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Il2CppInterop.Runtime;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// What goes on over the whole of a match, highlights too (Nathan 24 Dec 2026 01:57: "Player click doesn't work here, which is where I wanted the stat and
// pie chart. The same should happen mid highlight", "you cant skip replays properly"). FM's OverviewPrototype stands from kick-off to the end; only what is
// in it changes. So in it, over everything but the squad bar:
//
//  * A press on one of yours in the squad bar opens his card (StageCard.cs); the right button opens FM's own menu of him there. What that menu can do
//    stands at the foot of the card as well: its lines are known by their Type (FM's PlayerMenuOption), and it opens at the one pressed.
//  * While FM shows a replay, a button to skip it, large and beside the squad bar. FM's own is small and in the bar on top; it is that one which is pressed,
//    and pressed again for as long as another replay of the same goal follows.
//  * Opposition Instructions from the card of one of theirs: FM's button for them is on its Tactics page, which is opened first.
internal static partial class MatchNow
{
    private sealed class Foot
    {
        public VisualElement El, Squad; public readonly List<object> Kept = new(); public Action Undo = () => { }; public float NextFind, NextArea; public bool Told;
        public bool Held; public SIDropdown Chosen, Menu; public ClubAsk A; public int No = -1; public float At;      // Held: FM isn't to hear of this press; Chosen: whose cell it was
        public VisualElement Host, Rest; public ClubView Skip; public VisualElement Cog; public float Wide, Left, Top; public string Says; public float High = 40; public int Down;
        public float PressedAt = -1, NextPress; public int Presses;
        public VisualElement Banner; public float NextBanner; public bool Aside;             // Banner: FM's own word of a replay, with its button; Aside: out of sight, ours says it
        public void End() { try { Undo(); if (Aside && Banner?.panel != null) Banner.style.translate = StyleKeyword.Null; } catch { } Kept.Clear(); A?.End(); try { Skip?.Dispose(); Host?.RemoveFromHierarchy(); Rest?.RemoveFromHierarchy(); } catch { } }
    }

    // Every frame of a match, whether our page is there or a highlight
    private static void Bar(Page p, Match m, float now)
    {
        if (p.Root == null || !m.Sides) return;
        var f = p.Foot ??= new Foot();
        if ((f.El?.panel == null || f.Squad?.panel == null) && now >= f.NextFind) { f.NextFind = now + 0.3f; Footed(p, f); }
        if (f.Menu is { } menu && FmMenu.Free(ref f.Down)) { f.Menu = null; if (menu.panel != null && menu.enabledInHierarchy) menu.ShowDropdown(); }
        Picked(p, m, f, now); if (Broad(p)) f.Rest?.RemoveFromHierarchy(); else Beside(p, f);
        if (p.Card is { Open: not "" } && now >= f.NextArea) { f.NextArea = now + 0.25f; Area(p, f); }
        if (GridOn) Strip(p, m, f, now);
        if (GridOn) Coming(p, m, f, now); Offered(p); Replay(p, m, f, now); Opposing(p, now); ShoutBack.Tick(p.Root, now);
    }

    // The card, over all of FM's page. Made at the first press
    private static StageCard Card(Page p)
    {
        if (p.Card == null) { BlackBox.Made(Part); p.Card = new StageCard(Part, what => { if (what.StartsWith("say:", StringComparison.Ordinal)) Say(p, what); else if (what == "undo" && _m is { } q) Chosen(p, q, what); }); }
        if (p.Card.Host.hierarchy.parent?.Pointer != p.Root.Pointer) p.Root.hierarchy.Add(p.Card.Host); else if (p.Root.hierarchy[p.Root.hierarchy.childCount - 1].Pointer != p.Card.Host.Pointer) p.Card.Host.BringToFront();
        Area(p, p.Foot); return p.Card;
    }

    // Everything beside the card, under FM's commentary and its squad bar. While a match is paused there is no commentary and nothing there to press: a press
    // reached nobody, and the card stayed (0.21.5)
    private static void Beside(Page p, Foot f)
    {
        bool open = p.Card is { Open: not "" }; if (!open && f.Rest == null) return;
        if (f.Rest == null) { f.Rest = new VisualElement { name = "olr-match-card-rest", pickingMode = PickingMode.Position }; var s = f.Rest.style; s.position = Position.Absolute; s.left = s.top = s.right = s.bottom = 0; }
        int at = open && f.El?.hierarchy.parent?.Pointer == p.Root.Pointer ? Below(p) : -1; bool there = f.Rest.hierarchy.parent != null;
        if (at < 0) { if (there) f.Rest.RemoveFromHierarchy(); } else if (!there) p.Root.hierarchy.Insert(at, f.Rest);
    }

    // From the top of FM's page down to its commentary: the squad bar stays in reach for the next one
    private static void Area(Page p, Foot f)
    {
        var all = p.Root.worldBound; float w = all.width, k = MatchTool.Grown(High(p)), bar = f?.Squad?.panel != null ? f.Squad.worldBound.y - all.y : float.NaN;
        float h = p.Shown ? p.Y + p.H : bar > 0 ? bar - 44 * k : all.height - 150 * k; if (!(w > 100) || !(h > 100)) return;
        if (Broad(p)) { float top = p.Shown ? p.Y : p.W > 0 ? p.Y : 48 * k, x = p.Shown ? p.X : 0, pw = p.Shown ? p.W : w; k = Math.Min(k, Math.Min(pw / MatchGrid.NeedW(w / k), (h - top) / MatchGrid.LeastH)); if (k >= 0.6f) { p.Card.Beside(x, top, pw, h - top, k); return; } k = MatchTool.Grown(High(p)); } p.Card.Whole(); k = Math.Min(k, Math.Min(w / (MatchStage.CardW + 20), h / (MatchStage.CardH + 8))); p.Card.Place(0, 0, w, h, k);
    }

    private static (string What, int Frame) _shut;                              // the card a press beside it has just closed: the same press on the same man doesn't open it again
    private static void Open(Page p, string what)
    {
        var card = Card(p); if (card.Open == what || Broad(p) && _shut == (what, Beat.Count)) { card.Shut(); return; }      // the same one again: put away
        card.Press(what);
    }
    // What FM's menu of the man on the card says and offers: read once for each he turns to, and again after something was chosen
    private static string _offered = "";
    private static void Offered(Page p)
    {
        string open = p.Card?.Open ?? ""; if (!open.StartsWith("man:", StringComparison.Ordinal)) { _offered = ""; return; } if (open == _offered || _tell != null) return; _offered = open;
        if (_m.Stage.F.Coming.Any(c => open == "man:" + c.Off.Id)) return;                                      // not in FM's bar any more
        if (_m.F.Man(open[4..]) is { } man && man.Home == _m.F.OursHome && _m.F.Of(man.Home).Men.Contains(man)) Tell(p, man.No, 0, "his roles");
    }

    // ---- what waits for the next break in play -----------------------------------------------------------------------------------------------------------------------------

    // FM takes a change at once and makes it at the next break in play ("Tactical Changes Pending. Will take place at the next break of play", with a pencil and an undo in its bar
    // on top). Meanwhile its squad bar has the one who comes on in the other's place already, and offers him to nobody else. So: whom FM's bar has against who is on the pitch
    // (Nathan 26 Dec 2026, of 0.36: "I don't think any actually make any change": his substitution waited, his card said nothing and five more presses on it found nobody)
    private static VisualElement _pend; private static float _pendAt, _barAt; private static ClubAsk _barAsk; private static Match _barOf; private static readonly List<int> _barNow = new(), _barWas = new(); private static bool _pended; private static int _comings;
    private static bool Pends(Page p, float now)
    {
        if (_pend?.panel == null) { if (now < _pendAt) return false; _pendAt = now + 0.5f; _pend = p.Root.panel?.visualTree.Q("PendingChanges", (string)null); }
        return _pend is { panel: not null } e && e.areAncestorsAndSelfDisplayed;
    }
    private static void Coming(Page p, Match m, Foot f, float now)
    {
        if (_barOf != m) { _barOf = m; _barAsk?.End(); _barAsk = null; _barNow.Clear(); _barWas.Clear(); _barAt = 0; _pended = false; }
        var s = m.Stage.F; var us = m.F.Of(m.F.OursHome); bool wait = Pends(p, now) || (Covered || s.Waits) && s.Coming.Count > 0;
        if (wait != _pended) { _pended = wait; _barAt = 0; _barAsk?.End(); _barAsk = null; if (!wait && s.Coming.Count > 0) { Note("nothing waits any more: made or taken back"); _due.Clear(); _due.AddRange(s.Coming); _dueAt = now; if (now - _undoAt < 3) { _due.Clear(); Comes(p, m, new()); } } }
        if (_due.Count > 0 && now - _dueAt > 1.2f) Came(p, m, null);
        if (f.Squad?.panel == null || Covered || us.Men.Count == 0) return;
        if (_barAsk == null)
        {
            if (now < _barAt) return; _barAt = now + (wait ? 0.5f : 5f); _barAsk = new ClubAsk(Part) { At = m.At }; _barNow.Clear(); int seen = 0;
            void Look(VisualElement e, int deep)
            {
                if (deep > 60 || seen > 80 || e.resolvedStyle.display == DisplayStyle.None) return;
                if (e.TryCast<SIDropdown>() is { } menu) { seen++; if (menu.areAncestorsAndSelfDisplayed && Whose(menu) is { } who) { int at = _barNow.Count; _barNow.Add(0); _barAsk.Num(Fm.Rewrap(who), "SquadNumber", n => { if (at < _barNow.Count) _barNow[at] = (int)n; }); } return; }
                for (int i = 0; i < e.hierarchy.childCount; i++) Look(e.hierarchy[i], deep + 1);
            }
            Look(f.Squad, 0); _barFrom = now; return;
        }
        _barAsk.Pump(Stopwatch.GetTimestamp() + Stopwatch.Frequency / 2000);
        // the eleven stand first. A place on the bench that a change has left empty has no number, and never will (0.39.1: not one waiting change was read)
        bool part = _barNow.Take(us.Men.Count).Contains(0); if (part && now - _barFrom < 1) return; bool whole = _barNow.Count >= us.Men.Count && !part; _barAsk.End(); _barAsk = null; if (!whole) { if (_parts++ < 4) Note($"FM's squad bar: {_barNow.Count(n => n > 0)} of {_barNow.Count} numbers, not all of the eleven"); return; }
        if (!wait && _due.Count > 0) { Came(p, m, _barNow.Take(us.Men.Count).ToHashSet()); return; }
        var eleven = us.Men.Select(q => q.No).ToList(); if (!wait) { if (eleven.All(_barNow.Contains)) { _barWas.Clear(); _barWas.AddRange(_barNow); } return; }
        NowMan Of(int no) => us.Men.Concat(us.Rest).FirstOrDefault(q => q.No == no); Comes(p, m, MatchTellRule.Coming(eleven, _barWas, _barNow).Select(c => (Of(c.Off), Of(c.On))).Where(c => c.Item1 != null && c.Item2 != null).ToList());
    }
    private static float _barFrom; private static int _parts;
    // A change that waited and waits no more: FM's bar still has him who comes on, so it was made. He stands in the other's place in the same moment. FM's list of those on the pitch
    // follows some seconds later (Nathan 26 Dec 2026, of 0.39: "Subs needs to be updated along the bottom as soon as they enter the pitch. Took a few seconds"; 3 and 5 s in his log).
    // bar: the eleven in it now, null: it couldn't be read
    private static readonly List<(NowMan Off, NowMan On)> _due = new(); private static float _dueAt, _undoAt = -100;
    private static void Came(Page p, Match m, HashSet<int> bar)
    {
        var made = _due.Where(c => bar == null || bar.Contains(c.On.No) && !bar.Contains(c.Off.No)).ToList(); float took = Time.realtimeSinceStartup - _dueAt; _due.Clear();
        foreach (var c in made) if (m.Book.Made(m.F.OursHome, c.Off.No, c.On.No)) Note($"{c.On.Says} is on for {c.Off.Says}, {took * 1000:0} ms after FM's bar said so{(bar == null ? " (the bar wasn't read)" : "")}");
        if (made.Count > 0) { m.FreshTill = Math.Max(m.FreshTill, Time.realtimeSinceStartup + 12); m.FreshAt = 0; m.Mark("band", "pitch", "best", "watch", "squad"); if (p.Grid is { } g) { g.Strip.New = true; g.Strip.At = 0; } }
        Comes(p, m, new());
    }
    private static void Comes(Page p, Match m, List<(NowMan Off, NowMan On)> l)
    {
        var was = m.Stage.F.Coming; if (l.SequenceEqual(was)) return; was.Clear(); was.AddRange(l); _offered = ""; m.Mark("squad"); m.Stage.Version++; p.Card?.Mark(); if (p.Grid is { } g) { g.Strip.New = true; g.Strip.At = 0; }
        if (l.Count > 0 && _comings++ < 12) Note("waits for the next break in play: " + string.Join(", ", l.Select(c => $"{c.On.Says} on for {c.Off.Says}")));
    }

    // Whether FM took what was chosen: its bar says so within a moment. Not for a shout, which waits for nothing
    private static (int No, string What, string Pick, float At, (NowMan Off, NowMan On)? Pair)? _took;
    private static void Took(Page p, float now)
    {
        if (_took is not { } t) return; if (Pends(p, now)) { _took = null; if (t.Pair is { } two && _m is { } m && m.Stage.F.Coming.All(c => c.Off != two.Off && c.On != two.On)) Comes(p, m, m.Stage.F.Coming.Append(two).ToList()); Out.Line($"{Part}: number {t.No}, {t.What}: FM took it after {(now - t.At) * 1000:0} ms: {t.Pick} waits for the next break in play"); return; }
        if (now - t.At < 1.5f) return; _took = null; Out.Line($"{Part}: number {t.No}, {t.What}: {t.Pick} was chosen, and FM's bar says nothing of it 1.5 s later"); _offered = "";
    }

    // A shout or a tweak told from the card: what FM says of them before and after. Nathan's first ones on 0.37 (Make Something Happen, Well Done) left no trace in its bar, and
    // nothing here could say whether they had been taken. FM is asked from the press on; what is another answer than before is the proof, and the card says it too
    private sealed class Proof { public int No; public string What, Pick; public float At = -1, From; public ClubAsk A; public readonly SortedDictionary<string, string> Now = new(StringComparer.Ordinal); public Dictionary<string, string> Was; }
    private static Proof _proof;
    private static readonly Dictionary<string, string[]> Proves = new() { ["tweak"] = new[] { "ActiveIndividualTweakCount", "ActiveTotalTweakCount" }, ["shout"] = new[] { "HavePendingTouchlineShout", "TouchlineShoutsEnabled", "RecentTouchlineShout.Title", "PendingTeamTouchlineShout.Title" } };
    private static void Prove(Match m, int no, string what, string pick)
    {
        _proof?.A.End(); _proof = null; if (!Proves.TryGetValue(what, out var asks)) return; var q = _proof = new Proof { No = no, What = what, Pick = pick, From = Time.realtimeSinceStartup, A = new ClubAsk(Part) { At = m.At } };
        foreach (string s in asks) q.A.Ask(m.V, "Tactic." + s, v => { double n = ClubAsk.Number(v); q.Now[s] = double.IsNaN(n) ? ClubAsk.Str(v) : n.ToString(Sheet.Inv); }, false);
    }
    // it is chosen now: what FM has said up to here was before it
    private static void Proven() { if (_proof is not { } q) return; q.At = Time.realtimeSinceStartup; q.Was = new(q.Now); }
    private static void Proving(Page p, float now)
    {
        if (_proof is not { } q) return; q.A.Pump(Stopwatch.GetTimestamp() + Stopwatch.Frequency / 2000); if (q.At < 0) { if (now - q.From > 5) { q.A.End(); _proof = null; } return; }
        string changed = MatchTellRule.Proof(q.What, q.Pick, q.Was, q.Now); bool late = now - q.At > (q.What == "tweak" ? 120 : 6); if (changed == null && !late) return;
        Out.Line($"{Part}: number {q.No}, {q.What}: {(changed != null ? $"FM took {q.Pick} after {(now - q.At) * 1000:0} ms: {changed}" : $"nothing of {q.Pick} in what FM says {now - q.At:0} s later ({string.Join(", ", q.Now.Select(x => $"{x.Key} {x.Value}"))})")}");
        if (changed != null && p.Card is { Open: not "" } card && card.Open.EndsWith(":" + q.No.ToString(Sheet.Inv), StringComparison.Ordinal)) card.Did(q.What == "tweak" ? $"{q.Pick}: tweak set" : $"{q.Pick}: shouted"); q.A.End(); _proof = null;
    }

    // ---- a press in the squad bar ---------------------------------------------------------------------------------------------------------------------------------------

    private static void Footed(Page p, Foot f)
    {
        var el = p.Root.Q("FooterContainer", (string)null); f.Squad = el?.Q("BindingExpect_SquadOverview", (string)null); if (el == null || f.El?.Pointer == el.Pointer && f.El.panel != null) return;
        f.Undo(); f.Kept.Clear(); f.El = el; f.Undo = () => { };
        // FM's foot begins over the squad bar, where our page goes on: a press there is the page's. Nothing of FM's down to the squad bar can be pressed
        void Through(VisualElement e, int deep) { if (deep > 12 || e.name is "SIVisible_StartedAndManaging" or "SIVisible_IsPastMatch") return; e.pickingMode = PickingMode.Ignore; for (int i = 0; i < e.hierarchy.childCount; i++) Through(e.hierarchy[i], deep + 1); }
        Through(el, 0);
        void Listen<T>(Action<T> what, VisualElement on = null) where T : UnityEngine.UIElements.EventBase<T>, new()
        {
            Action<T> safe = e => { if (_p != p || p.Foot != f) return; try { what(e); } catch (Exception x) { f.Held = false; Note("the squad bar: " + Hover.FirstLine(x.Message)); } };
            var d = DelegateSupport.ConvertDelegate<EventCallback<T>>(safe); f.Kept.Add(safe); f.Kept.Add(d); on ??= el; on.RegisterCallback(d, TrickleDown.TrickleDown);
            var was = f.Undo; f.Undo = () => { was(); on.UnregisterCallback(d, TrickleDown.TrickleDown); };
        }
        // beside the card, where FM's commentary and its squad bar are, a press closes it as one on the dark page does. On a player in the bar it opens his
        Listen<PointerDownEvent>(e =>
        {
            if (e.button == 0) _tabAt = On(p, "SetPieces")?.hierarchy.parent is { } four && four.worldBound.Contains(e.position) ? Time.realtimeSinceStartup : -100;
            if (e.button == 0 && p.Shown && !Covered && There(p, "tactic") is { } way && way.worldBound.Contains(e.position)) Ahead(p);      // FM opens it as the button comes up again
            if (e.button == 0 && ShoutBack.Press(p.Root, e.position) && !InWindow(p.Root, e.target)) { ShoutBack.Cancel(); e.StopPropagation(); return; }
            if (p.Card is not { Open: not "" } card || e.button != 0 || card.Host.worldBound.Contains(e.position) || f.Host is { } skip && skip.resolvedStyle.display != DisplayStyle.None && skip.worldBound.Contains(e.position) || !Broad(p) && CellAt(f, e.position) != null || OnTop(p.Root, e.position) || InWindow(p.Root, e.target)) return;
            _shut = (card.Open, Beat.Count); card.Shut();
        }, p.Root.panel?.visualTree ?? p.Root);
        // on its way down to FM's cell, which would open its menu
        Listen<PointerDownEvent>(e =>
        {
            f.Held = false; if (e.button > 1 || p.Grid is { Away: 2 } && Covered || _m is not { Sides: true } || CellAt(f, e.position) is not { } cell) return;
            f.Held = true; e.StopImmediatePropagation();
            if (e.button == 1) { f.Menu = cell; f.Down = Beat.Count; return; }
            f.A?.End(); f.A = null; f.Chosen = cell; f.No = -1; f.At = Time.realtimeSinceStartup;
        });
        Listen<PointerUpEvent>(e => { if (f.Held) e.StopImmediatePropagation(); });
        Listen<ClickEvent>(e => { if (!f.Held) return; f.Held = false; e.StopImmediatePropagation(); });
        Note($"the squad bar is there{(f.Squad == null ? ", without its list" : "")}");
    }

    // On FM's bar over a match: play and pause, the speed, its menus. That is about the match, not about the card, which stays (Nathan 26 Dec 2026, of 0.39: "Playing/pausing the
    // match closes the window, shouldn't"). What Tactics does with it is said elsewhere
    internal static bool OnTop(VisualElement root, Vector3 at)
    {
        if (root?.panel == null) return false; if (_topBar is not { panel: not null } b || !b.areAncestorsAndSelfDisplayed) _topBar = MatchLift.Seen(root.panel.visualTree);
        return _topBar is { } bar && at.y <= bar.worldBound.yMax;
    }
    private static VisualElement _topBar;
    // In a window or a menu of FM's over the match (a player's instructions, Preferences), not on the page beside the card
    internal static bool InWindow(VisualElement root, IEventHandler target)
    {
        for (var e = target?.TryCast<VisualElement>(); e != null; e = e.hierarchy.parent)
            if (e.ClassListContains("floating-element") || Array.IndexOf(PagePicture.Over, e.name) >= 0) return root == null || !e.Contains(root);
        return false;
    }

    // By where it is: during a replay FM lays a cover over the bar, and the press never reaches the cell itself
    private static SIDropdown CellAt(Foot f, Vector3 at)
    {
        SIDropdown hit = null; int seen = 0;
        void Look(VisualElement e, int deep)
        {
            if (hit != null || deep > 60 || seen > 80 || e.resolvedStyle.display == DisplayStyle.None) return;
            if (e.TryCast<SIDropdown>() is { } menu) { seen++; if (menu.worldBound.Contains(at) && Whose(menu) != null && menu.areAncestorsAndSelfDisplayed) hit = menu; return; }
            for (int i = 0; i < e.hierarchy.childCount; i++) Look(e.hierarchy[i], deep + 1);
        }
        if (f.Squad?.panel != null) Look(f.Squad, 0);
        return hit;
    }
    private static TypedValue Whose(SIDropdown menu) { try { return Fm.Context(menu, "playerinfo", out _, true) is { } v && v.Get() != null ? v : null; } catch { return null; } }

    // His number is FM's to say: a frame or two later the card is there
    private static void Picked(Page p, Match m, Foot f, float now)
    {
        if (f.Chosen is not { } cell) return;
        if (f.A == null) { f.A = new ClubAsk(Part) { At = m.At }; if (Whose(cell) is { } who) f.A.Num(Fm.Rewrap(who), "SquadNumber", n => f.No = (int)n); }
        f.A.Pump(Stopwatch.GetTimestamp() + Stopwatch.Frequency / 500);
        string id = (m.F.OursHome ? "man:0:" : "man:1:") + f.No.ToString(Sheet.Inv);
        if (f.No > 0 && m.F.Man(id[4..]) != null) { f.Chosen = null; if (!f.Told) { f.Told = true; Note($"a card from the squad bar {(now - f.At) * 1000:0} ms after the press{(p.Shown ? "" : ", during play")}"); } Open(p, id); return; }
        if (now - f.At < 0.6f) return;
        // not known to us: FM's own menu, as before
        Note(f.No > 0 ? $"number {f.No} isn't among yours" : "FM doesn't say whose cell was pressed"); f.Chosen = null; if (cell.panel != null && cell.enabledInHierarchy) f.Menu = cell;
    }

    // ---- replays -----------------------------------------------------------------------------------------------------------------------------------------------------------

    // Whether one runs is read off FM's own banner: its word for it (ShowReplayBanner) isn't said anew as one begins (0.23.0: no button of ours, and FM's under our panel)
    private static void Banner(Page p, Match m, Foot f, float now)
    {
        if (f.Banner?.panel == null) { if (now < f.NextBanner) return; f.NextBanner = now + 0.5f; f.Aside = false; f.Banner = p.Shown ? null : p.Root.panel?.visualTree.Q("buttons-ME-event-banner-default", (string)null); if (f.Banner == null) return; }
        m.Replay = f.Banner.areAncestorsAndSelfDisplayed; if (!m.Replay) return;
        var words = new List<string>(); void Read(VisualElement e, int deep) { if (deep > 6) return; if (e.TryCast<TextElement>() is { } t && NowRule.Plain(t.text) is { Length: > 0 } s) words.Add(s); for (int i = 0; i < e.hierarchy.childCount; i++) if (e.hierarchy[i].TryCast<SIButton>() == null) Read(e.hierarchy[i], deep + 1); }
        if (f.Banner.Q("Panel", (string)null) is { } panel) { Read(panel, 0); if (words.Count > 1) m.ReplayOf = words[^1]; }
        if (!f.Aside && f.Host != null) { f.Aside = true; f.Banner.style.translate = new StyleTranslate(new Translate(0, -4000)); }
    }

    private static void Replay(Page p, Match m, Foot f, float now)
    {
        Banner(p, m, f, now);
        if (!m.Replay) { if (f.Says != null) { f.Says = null; f.Host.style.display = DisplayStyle.None; } }
        else
        {
            if (f.Host == null)
            {
                f.Host = new VisualElement { name = "olr-match-skip", pickingMode = PickingMode.Ignore }; f.Host.style.position = Position.Absolute; ClubStage.Dress(f.Host);
                f.Skip = new ClubView("olr-match-skip-view", Part, _ => { f.PressedAt = Time.realtimeSinceStartup; f.NextPress = f.Presses = 0; }); f.Host.Add(f.Skip.Root);
            }
            // beside FM's own cog, in its bar (Nathan 24 Dec 22:22: "skip replay shouldn't be in the middle, have it top right next to the settings cog"): it stands in what holds the bar, over it, so that the press is its own
            var cog = Broad(p) ? f.Cog?.panel != null ? f.Cog : f.Cog = p.Root.panel?.visualTree.Q("OlrMatchRight", (string)null) : null; if (cog != null && !(cog.worldBound.height > 10)) cog = null;
            var room = cog?.hierarchy.parent?.hierarchy.parent ?? p.Root; if (room.Pointer == p.Root.Pointer) cog = null; if (f.Host.hierarchy.parent?.Pointer != room.Pointer) { room.hierarchy.Add(f.Host); f.Says = null; }
            var all = p.Root.worldBound; float k = MatchTool.Grown(High(p)), bar = f.Squad?.panel != null ? f.Squad.worldBound.y - all.y : all.height - 100 * k;
            if (f.Says != m.ReplayOf) { f.Says = m.ReplayOf; float tall = cog != null ? cog.layout.height : 0; var b = cog != null ? MatchStage.Skip(f.Says, tall / k) : MatchStage.Skip(f.Says); f.Skip.Zoom = k; f.Skip.Show(b.Zoom(k)); var s = f.Host.style; s.width = b.W * k; s.height = b.H * k; f.Wide = b.W * k; f.Left = float.NaN; if (cog != null) { } else if (Broad(p)) { s.left = all.width - (b.W + MatchGrid.Side + MatchGrid.RailW + 6) * k; s.top = 58 * k; } else { s.left = all.width - (b.W + 24) * k; s.top = bar - (b.H + 12) * k; } s.display = DisplayStyle.Flex; }
            if (cog != null)
            {
                // the group is wider while it has a button more
                var at = cog.worldBound; var of = room.worldBound; float left = at.x - of.x - f.Wide - 6 * k, top = at.y - of.y; if (!(Math.Abs(left - f.Left) < 0.5f && Math.Abs(top - f.Top) < 0.5f) && !float.IsNaN(left + top)) { f.Left = left; f.Top = top; f.Host.style.left = left; f.Host.style.top = top; }
            }
            f.Skip.Pump(3);
        }
        if (f.PressedAt < 0) return;
        // the next one of the same goal may come a moment later: it goes too
        if (m.Replay && now >= f.NextPress && f.Presses < 6)
        {
            f.Presses++; f.NextPress = now + 0.5f;
            var b = p.Root.panel?.visualTree.Q("buttons-ME-event-banner-default", (string)null) is { } banner ? First(banner, e => e.TryCast<SIButton>() != null)?.TryCast<SIButton>() : null;
            if (b != null) b.SimulateButtonClick(false); else Note("no button of FM's to skip a replay");
        }
        if (now - f.PressedAt < 2.5f) return;
        Note($"skip: {(m.Replay ? "the replay goes on" : "no replay any more")} 2.5 s after the press, FM's button pressed {f.Presses} times"); f.PressedAt = -1;
    }

    // ---- what one of yours can be told: FM's own menu of him, in the squad bar -------------------------------------------------------------------------------------

    // FM's PlayerMenuOption
    private const int RoleWith = MatchTellRule.RoleWith, RoleWithout = MatchTellRule.RoleWithout, Instructions = MatchTellRule.Instructions, Off = MatchTellRule.Off, Shout = MatchTellRule.Shout, Tweak = MatchTellRule.Tweak;
    private sealed class Telling { public int No, Type, Down; public string What; public SIDropdown Menu; public float From, Open = -1; public ClubAsk A = new(Part); public int[] Types; public string[] Names; public bool Asked; public int Kid = -1; public string Pick; public bool Quiet => Pick != null; public NowMan On; }
    private static Telling _tell;

    // "say:shout:12": the menu of number 12 opens at its Touchline Shouts
    private static void Say(Page p, string what)
    {
        var q = what.Split(':'); if (q.Length < 3 || !int.TryParse(q[2], out int no)) return;
        // one of a list on his card: chosen in FM's menu without it being seen, and the card stays
        if (q.Length > 3 && int.TryParse(q[3], out int kid) && _m is { } m)
        {
            string side = m.F.OursHome ? "0:" : "1:"; NowMan on = null; string pick = null;
            if (q[1] == "sub") { on = m.F.Man(side + kid.ToString(Sheet.Inv)); pick = on?.Says; } else if (m.F.Man(side + no.ToString(Sheet.Inv)) is { } man && m.Stage.Of(man).Lists.TryGetValue(q[1], out var l)) pick = l.Find(x => x.Do == what).Name;
            if (string.IsNullOrEmpty(pick)) { Note($"{q[1]}: what was pressed isn't in FM's menu any more"); return; }
            Tell(p, no, Kind(q[1]), q[1]); _tell.Kid = kid; _tell.Pick = pick; _tell.On = on; Prove(m, no, q[1], pick); return;
        }
        // his instructions lie over the card, which is there again when they close (Nathan 26 Dec 2026, of 0.40: "brings up the instructions page as intended, but closes the player card")
        if (q[1] != "inst") p.Card?.Shut();
        if (q[1] == "oppo") { Beyond("OppositionInstructions"); return; }
        Tell(p, no, Kind(q[1]), q[1]);
    }
    private static int Kind(string what) => what switch { "sub" => Off, "role" => RoleWith, "oop" => RoleWithout, "inst" => Instructions, "shout" => Shout, "tweak" => Tweak, _ => -1 };

    // type: the line it opens at; -1 the menu as it is; 0 nothing opens, his roles are read off it for the card
    private static void Tell(Page p, int no, int type, string what)
    {
        _tell?.A.End(); if (_tell is { Quiet: true, Menu: { } before }) Unseen(before, false); var t = _tell = new Telling { From = Time.realtimeSinceStartup, No = no, Type = type, What = what, Down = Beat.Count };
        if (p.Foot?.Squad?.panel == null) return;
        int seen = 0;
        void Look(VisualElement e, int deep)
        {
            if (deep > 60 || seen > 80 || e.resolvedStyle.display == DisplayStyle.None) return;
            if (e.TryCast<SIDropdown>() is { } menu) { seen++; if (Whose(menu) is { } who && menu.areAncestorsAndSelfDisplayed) t.A.Num(Fm.Rewrap(who), "SquadNumber", n => { if ((int)n == no) t.Menu ??= menu; }); return; }
            for (int i = 0; i < e.hierarchy.childCount; i++) Look(e.hierarchy[i], deep + 1);
        }
        Look(p.Foot.Squad, 0);
    }

    // A press is answered with something to be seen, whatever FM says: the line asked for, else all of his menu, else FM's Tactics, where he can be changed too
    private static void Saying(Page p, float now)
    {
        if (_tell is not { } t) return;
        void Done(string s) { if (t.Quiet && t.Menu != null) Unseen(t.Menu, false); if (s != "") Out.Line($"{Part}: number {t.No}, {t.What}: {s}"); t.A.End(); _tell = null; }
        t.A.Pump(Stopwatch.GetTimestamp() + Stopwatch.Frequency / 500);
        if (t.Open >= 0) { if (now - t.Open > 0.4f) Done(t.Menu.panel != null && t.Menu.IsOpen ? "FM's menu is open" : "FM's menu was opened, and is shut again"); return; }
        if (t.Type != 0 && !FmMenu.Free(ref t.Down)) { t.From = now; return; }
        bool late = now - t.From > 1.5f;
        if (t.Menu == null || t.Menu.panel == null)
        {
            if (!late) return;
            if (t.Type == 0) { Done(_reads++ < 4 ? "no menu of his in the squad bar" : ""); return; }
            var way = Way(p); Done("no menu of his in the squad bar" + (way != null ? ": Tactics opened instead" : ", and no button for Tactics")); way?.SimulateButtonClick(false); return;
        }
        if (t.Type == -1) { t.Menu.ShowDropdown(); t.Open = now; return; }
        if (!t.Asked) { t.Asked = true; FmMenu.Afresh(t.Menu); if (t.Type is not (0 or Instructions)) { t.Menu.ShowDropdown(); if (t.Quiet) Unseen(t.Menu, true); } return; }
        if (t.Types == null && !t.Menu.ChoicesPending && t.Menu.ChoicesCount is > 0 and var n)
        {
            t.Types = new int[n]; t.Names = new string[n]; for (int i = 0; i < n; i++) (t.Types[i], t.Names[i]) = Line(t.Menu.m_choices[i]);
            Kinds(t.Types, i => Under(t.Menu.m_choices[i]).Select(x => x.Name), _m == null ? new() : _m.F.Of(_m.F.OursHome).Rest.Select(q => q.Says).Where(q => q != "").ToList());
            if (_reads++ < 4) Out.Line($"{Part}: FM's menu of number {t.No}: {string.Join(" | ", t.Names.Select((x, i) => $"{t.Types[i]} {x}"))}");
        }
        if (t.Type == 0)
        {
            if (t.Types == null) { if (late) { Done(_reads++ < 4 ? "FM's menu came without lines" : ""); t.Menu.ReleaseLazyChoices(); } return; }
            string Role(int type) => Array.IndexOf(t.Types, type) is >= 0 and var i ? t.Names[i] : "";
            if (_m?.F.Man((_m.F.OursHome ? "0:" : "1:") + t.No.ToString(Sheet.Inv)) is { } man) { _m.Stage.Plays(man, Role(RoleWith), Role(RoleWithout)); _m.Stage.Offers(man, Lists(t)); }
            if (!t.Menu.IsOpen) t.Menu.ReleaseLazyChoices();
            Done(""); return;
        }
        int at = t.Types == null ? -1 : Array.IndexOf(t.Types, t.Type);
        if (at >= 0 && t.Type == Instructions) { t.Menu.TriggerSelectionEvent(at); Done("pressed in FM's menu"); return; }
        if (t.Quiet && at >= 0 && t.Menu.m_childrenDropdowns is { } rows)
        {
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i] is not { } kid || kid.m_childIndex != at || !(kid.ChoicesCount > 0)) continue;
                int found = Found(Under(t.Menu.m_choices[at]).Select(x => x.Name).ToList(), t.Kid, t.Pick, t.On); if (found < 0 || found >= kid.ChoicesCount) break;
                Proven(); kid.TriggerSelectionEvent(found); Done($"{t.Pick} chosen in FM's menu, unseen, {(now - t.From) * 1000:0} ms"); if (t.Menu.panel != null && t.Menu.IsOpen) t.Menu.HideDropdown();
                p.Card?.Did(t.Type switch { Off => $"{t.On?.Says} on at the next stoppage", RoleWith or RoleWithout => $"{t.Pick} from the next stoppage", _ => t.Pick }); _offered = ""; _barAt = 0; if (t.Type is not (Shout or Tweak) && !Pends(p, now)) _took = (t.No, t.What, t.Pick, now, t.Type == Off && t.On != null && _m?.F.Man((_m.F.OursHome ? "0:" : "1:") + t.No.ToString(Sheet.Inv)) is { } goes ? (goes, t.On) : null); return;
            }
            if (!late) return; Out.Line($"{Part}: number {t.No}, {t.What}: {t.Pick} isn't found in FM's list ({string.Join(" | ", Under(t.Menu.m_choices[at]).Select(x => x.Name))}): FM's own is opened");
            Unseen(t.Menu, false); t.Pick = null; p.Card?.Shut();
        }
        if (at >= 0 && t.Menu.m_childrenDropdowns is { } kids)
            for (int i = 0; i < kids.Count; i++)
                if (kids[i] is { } kid && kid.m_childIndex == at && (late || kid.hierarchy.parent is { } row && row.worldBound.height > 1)) { kid.ShowDropdown(); t.Open = now; return; }
        if (!late) return; if (t.Quiet) { Unseen(t.Menu, false); t.Pick = null; p.Card?.Shut(); }
        Out.Line($"{Part}: number {t.No}, {t.What}: {(t.Types == null ? "FM's menu came without lines" : at < 0 ? "no such line" : "that line has no list of its own")}; all of his menu instead");
        if (!t.Menu.IsOpen) t.Menu.ShowDropdown(); t.Open = now;
    }
    private static int _reads;

    // Out of sight and out of the mouse's way, by what Fade.cs doesn't touch; FM uses the same element the next time
    private static void Unseen(SIDropdown menu, bool on) { try { if (menu.m_floatingElement?.Root is not { } e) return; if (on) e.style.visibility = Visibility.Hidden; else e.style.visibility = StyleKeyword.Null; } catch (Exception x) { Note("FM's menu out of sight: " + Hover.FirstLine(x.Message)); } }

    // FM gives a line that opens a list no Type. Which is which is known by where it stands: his two roles before Player Instructions, then shouts, tweaks, and the change,
    // whose list has the men of the bench in it (0.35.0: none was known, and every button opened all of the menu)
    private static void Kinds(int[] types, Func<int, IEnumerable<string>> under, List<string> bench)
    {
        var said = MatchTellRule.Kinds(types, i => under(i).ToList(), bench); for (int i = 0; i < types.Length; i++) types[i] = said[i];
    }
    private static int Found(List<string> names, int at, string pick, NowMan on) => MatchTellRule.Found(names, at, pick, on?.P.Name);

    // The list a line opens: the same kind of records. Sub: that one opens a list again
    private static List<(string Name, bool Sub)> Under(TypedValue line)
    {
        var l = new List<(string, bool)>();
        try
        {
            if (line?.Get()?.TryCast<Record>() is not { } r) return l;
            foreach (var kv in r) if (Fm.PropName(kv.Key) == "ChildList" && Fm.AsList(kv.Value) is { } kids)
                for (int i = 0; i < Fm.N(kids); i++) { var k = Fm.AsTyped(kids[i]); var (_, name) = Line(k); if (name == "" && _lines++ < 4) Note($"a line of a list in FM's menu without a name: {(k?.Get()?.TryCast<Record>() is { } q ? Within(q) : Fm.Cls(k?.Get()))}"); l.Add((name, Opens(k))); }
        }
        catch (Exception e) { Note("a list in FM's menu: " + Hover.FirstLine(e.Message)); }
        return l;
    }
    private static bool Opens(TypedValue line) { if (line?.Get()?.TryCast<Record>() is not { } r) return false; foreach (var kv in r) if (Fm.PropName(kv.Key) == "ChildList" && Fm.AsList(kv.Value) is { } kids && Fm.N(kids) > 0) return true; return false; }

    private static Dictionary<string, List<(string Name, string Do)>> Lists(Telling t)
    {
        var d = new Dictionary<string, List<(string, string)>>();
        foreach (string key in new[] { "role", "oop", "shout", "tweak" })
        {
            int at = Array.IndexOf(t.Types, Kind(key)); if (at < 0) continue; var l = Under(t.Menu.m_choices[at]); if (l.Count == 0 || l.Any(x => x.Name == "" || x.Sub)) continue;      // not to be read: FM's own then
            d[key] = l.Select((x, i) => (x.Name, $"say:{key}:{t.No}:{i}")).ToList();
        }
        if (_offers++ < 3) Out.Line($"{Part}: FM's menu of number {t.No} offers {(d.Count == 0 ? "no list that can be read" : string.Join(", ", d.Select(q => $"{q.Key} {q.Value.Count}")))}"); return d;
    }
    private static int _offers;

    // A line of FM's menu is a record of its own making: what it says stands in one more record in it (RowData), and nobody can be asked for it by name (to
    // 0.21.6 it was; to 0.22.0 the inner one was not looked into, and no line was ever known)
    private static (int Type, string Name) Line(TypedValue v)
    {
        int type = 0; string name = "";
        void In(Record r, int deep)
        {
            if (r == null || deep > 2) return;
            foreach (var kv in r) switch (Fm.PropName(kv.Key))
            {
                case "RowData": In(kv.Value?.Get()?.TryCast<Record>(), deep + 1); break;
                case "Type": if (ClubAsk.Number(kv.Value) is var n && !double.IsNaN(n)) type = (int)n; break;
                case "DisplayValue": name = NowRule.Plain(ClubAsk.Str(kv.Value) ?? ""); break;
            }
        }
        try { In(v?.Get()?.TryCast<Record>(), 0); } catch (Exception e) { Note("a line of FM's menu: " + Hover.FirstLine(e.Message)); }
        if (type == 0 && name == "" && _lines++ < 2) Note($"a line of FM's menu without a type: {(v?.Get()?.TryCast<Record>() is { } k ? Within(k) : Fm.Cls(v?.Get()))}");
        return (type, name);
    }
    private static int _lines;

    private static SIButton There(Page p, string name) => p.Root.panel?.visualTree.Q(name, (string)null)?.TryCast<SIButton>() is { } b && b.areAncestorsAndSelfDisplayed && b.enabledInHierarchy ? b : null;

    // One of the pages FM has beside Tactics: its button is there only once Tactics is open (MatchPassRule.cs). Tactics itself is on nobody's screen meanwhile: the match
    // page stays till the page he wants is there (Covered), and MatchShape draws nothing (Elsewhere)
    private static readonly MatchPass _pass = new(); private static string _passTo = "OppositionInstructions", _passSaid = ""; private static VisualElement _tabs;
    private static void Beyond(string to) { _passTo = to; _passSaid = ""; _pass.Start(Time.realtimeSinceStartup); }
    private static void Opposing(Page p, float now)
    {
        if (!_pass.On) return; var page = On(p, _passTo); var way = page == null ? Way(p) : null;
        void Said(string s) => _passSaid += $", {s} {(now - _pass.From) * 1000:0}";
        switch (_pass.Look(now, way != null, page != null, Covered))
        {
            case MatchPass.Do.Tactics: Said("Tactics pressed"); way.SimulateButtonClick(false); return;
            case MatchPass.Do.Page: Said("the page pressed"); page.SimulateButtonClick(false); return;
            case MatchPass.Do.There: Said(Covered ? "there" : "NOT there yet"); if (_passes++ < 60) Out.Line($"{Part}: the way to {_passTo}, ms after the press: {_passSaid[2..]}"); return;
            case MatchPass.Do.Lost: Out.Line($"{Part}: the way to {_passTo} was lost after {_pass.Presses} presses{_passSaid}: {(page != null ? "FM didn't open it" : way != null ? "FM didn't open Tactics" : "FM has no button for it")}"); return;
        }
    }
    private static int _passes;
    // FM's bar has two faces, that of the match and, with Tactics open, its four pages: the element round both, so that a button is looked for in every frame there and not in all
    // of the screen
    private static VisualElement Tabs(Page p)
    {
        if (_tabs?.panel != null) return _tabs; _tabs = null;
        for (VisualElement e = There(p, "tactic") ?? There(p, "SetPieces"); e != null && _tabs == null; e = e.hierarchy.parent) if (e.name == "TacticsOpenedSwitch") _tabs = e; return _tabs;
    }
    private static SIButton On(Page p, string name) => (Tabs(p) ?? p.Root.panel?.visualTree)?.Q(name, (string)null)?.TryCast<SIButton>() is { } b && b.areAncestorsAndSelfDisplayed && b.enabledInHierarchy ? b : null;
    // He pressed one of the four in FM's bar: from one of those pages to the next the match page isn't shown
    private static float _tabAt = -100;
    private static bool Tabbed(float now) => now - _tabAt < 2f && _p is { } p && On(p, "SetPieces") != null;
    // The way to Tactics: FM's button, or, while changes wait and FM has their bar in its place, the pencil on that
    private static SIButton Way(Page p) => There(p, "tactic") ?? Waiting(p, "ui-concepts-edit_small");
    private static SIButton Waiting(Page p, string icon)
    {
        var bar = p.Root.panel?.visualTree.Q("PendingChanges", (string)null); if (bar == null || !bar.areAncestorsAndSelfDisplayed) return null; SIButton b = null;
        for (var e = bar.Q((string)null, icon); e != null && b == null && e.Pointer != bar.Pointer; e = e.hierarchy.parent) b = e.TryCast<SIButton>(); return b != null && b.areAncestorsAndSelfDisplayed ? b : null;
    }
}
