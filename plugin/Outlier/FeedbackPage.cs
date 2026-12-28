using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using SI.Bindable;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// 0.12: Club > Club Vision > Performance Feedback (Nathan 23 Dec 03:22 "Feedback needs work throughout", 03:32 "Build as drawn"):
// the five tabs as Outlier's, under FM's own row of tabs. FeedbackRead reads what a tab says, FeedbackPlan says what goes where,
// ClubView draws it. Here: when, and which tab.
//
//  * FM's row of tabs (#TabbedGridLayoutElement's buttons) stays as it is and does the choosing. What stood under it (#TabsContent)
//    is hidden, and Outlier's page takes its place in the same column, so its room is what FM leaves there.
//  * Which tab is open is known by the part FM shows for it (#FeedbackCard<Tab>GridCompositionSet), and once a button has been seen
//    to belong to one, by the button: a tab seen before changes at once (FeedbackTurn).
//  * The tab that was open stays until the other one stands complete behind it, then they change in one frame.
//  * Each tab has a view and a reading of its own. They are read once the career has loaded and again after a Continue, in quiet
//    moments, and made out of sight while the first is looked at: a tab opens with everything on it.
//  * Another team's feedback, a national team's, a page narrower than FeedbackPlan.Fits, supporters' feedback switched off in FM,
//    or a fault: FM's own page.
//
// Read only. [Views] Feedback.
internal static class FeedbackPage
{
    private const string Panel = "FeedbackCard", Part = "feedback";
    private const float Enough = 1.2f, HoldCap = 1.8f, FindCard = 1.5f, OldAfter = 10f;

    private sealed class Tab
    {
        public Fb Of;
        public FeedbackRead Own;           // shown
        public ClubView View;
        public int Built = -1;
        public float DrawnAt, RetryAt;
        public int Voids;
        public bool Want = true;           // to be read (again)
        public bool Shown;
        public float WarmAt = -1f;         // laid out unseen since then, so that its pictures are there when it is opened
        public bool Warmed;
        public int Again;                  // drawn again since it was opened, for the log
    }

    private static readonly Tab[] Tabs = Enum.GetValues(typeof(Fb)).Cast<Fb>().Select(t => new Tab { Of = t }).ToArray();
    private static readonly FeedbackView V = new();
    private static FeedbackRead _next;     // under way
    private static bool _broken;
    private static int _notes, _faults, _pages, _change, _spent;
    private static void Note(string s) { if (_notes++ < 40) Out.Line("feedback: " + s); }
    private static bool Wanted => !_broken && !MatchMode.Live && Settings.On("Feedback");

    // FM's: the page, the element with the tabs, what is under them
    private static VisualElement _root, _menu, _report, _page, _left, _under, _host;
    private static TabGroup _group;
    private static float _at, _pollAt, _look, _w, _h, _k = 1, _seenAt;
    private static bool _held, _shown, _seen, _fms;        // _fms: on a tab Outlier has none for
    private static bool? _supporters;
    private static readonly FeedbackTurn Turns = new();
    private static readonly List<string> Parts = new();
    private static Tab _tab, _to;          // open; to be open, once it is complete
    private static bool _toFm;             // the one to be open is FM's own
    private static float _toAt;
    private static int _toFrames, _turns, _both;

    // ---- FM opens it ---------------------------------------------------------------------------------------------------------------------

    // Fade's hook for every screen FM opens. True: held out of sight until Outlier's page is there.
    internal static bool Opened(VisualElement element)
    {
        if (!Wanted || element == null) return false;
        if (_root?.panel == null)
            for (var e = element; e != null; e = e.hierarchy.parent)
                if (e.name == "MainUIDocument-container") { _root = e; _menu = _report = null; break; }
        return element.name == Panel && Notice(element, "announced");
    }

    private static bool Notice(VisualElement panel, string how)
    {
        if (_left != null && _left.Pointer == panel.Pointer) return false;
        if (_page != null && _page.Pointer == panel.Pointer) return _held && !_shown;
        if (_page != null) Drop();
        _page = panel; _at = Time.realtimeSinceStartup; _shown = false; _left = null; _spent = 0;
        _held = Fade.Hold(panel, () => _broken || _shown || _page == null, HoldCap, 0.14f);
        if (_pages < 8) Note($"FM's page {how}{(_held ? "" : ", in view")}");
        return _held;
    }

    private static void Poll(float now)
    {
        if (now < _pollAt) return;
        _pollAt = now + 0.1f;
        if (_root?.panel == null) return;
        _menu ??= _root.Q("MenuBody", (string)null); _report ??= _root.Q("ReportBody", (string)null);
        foreach (var body in new[] { _report, _menu })
            for (int i = (body?.hierarchy.childCount ?? 0) - 1; i >= 0; i--)
            {
                var e = body.hierarchy[i];
                if (e.name == Panel && _page == null && ClubStage.Showing(e)) Notice(e, "seen");
            }
    }

    // FM's page as it was
    private static void Drop()
    {
        foreach (var t in Tabs) { try { t.View?.Dispose(); } catch { } t.View = null; t.Built = -1; t.Shown = t.Warmed = false; t.WarmAt = -1f; }
        try { _host?.RemoveFromHierarchy(); } catch { }
        try { if (_under != null) _under.style.display = StyleKeyword.Null; } catch { }
        _page = _under = _host = null; _group = null; _tab = _to = null; _toFm = false; Turns.Leave(); _seen = _shown = _fms = false;
    }

    private static void ToFm(string why)
    {
        var p = _page;
        Drop();
        _left = p;
        Note(why);
    }

    private static void EndReads()
    {
        _next?.End(); _next = null;
        foreach (var t in Tabs) { t.Own?.End(); t.Own = null; t.Want = true; t.RetryAt = 0f; t.Voids = 0; }
    }

    internal static void NewSave()
    {
        try { Drop(); EndReads(); } catch { }
        _root = _menu = _report = _left = null; _supporters = null; Turns.Forget();
        V.Out = false; V.Kind = 0; V.Match = "";
    }
    internal static void Stale() { foreach (var t in Tabs) { t.Want = true; t.Voids = 0; } V.Match = ""; }

    // ---- each frame ------------------------------------------------------------------------------------------------------------------------

    internal static void Tick(float now)
    {
        if (_broken) return;
        try
        {
            if (!Settings.On("Feedback")) { if (_page != null || _next != null || Tabs.Any(t => t.Own != null)) { Drop(); EndReads(); } return; }
            Poll(now);
            Reads(now);
            if (_page == null) return;
            if (_host == null) Place(now); else Live(now);
        }
        catch (Exception e)
        {
            _broken = ++_faults > ClubStage.MaxFaults;
            try { ToFm("left to FM"); EndReads(); foreach (var t in Tabs) t.RetryAt = now + 30f; } catch { }
            Out.Line($"feedback: {(_broken ? "off for this session" : "a fault")}: {Hover.FirstLine(e.Message)} {ClubPage.Where(e)}");
        }
    }

    // FM's page is there: is it ours to fill, and does it fit
    private static void Place(float now)
    {
        float since = now - _at;
        if (_page.panel == null) { if (since > 2f) Drop(); return; }
        var under = _page.Q("TabsContent", (string)null);
        var group = under?.hierarchy.parent?.TryCast<TabGroup>();
        if (group == null) { if (since > FindCard) ToFm("FM's page is not made as expected: left as it is"); return; }
        if (!ClubStage.Room(under, FeedbackPlan.MinW, FeedbackPlan.MinH, out float w, out float h, out float k)) { if (since > 3f) ToFm("FM's page has no room: left as it is"); return; }
        if (!FeedbackPlan.Fits(w, h)) { ToFm($"the page is {w:0} x {h:0}, Outlier's needs {FeedbackPlan.MinW:0} x {FeedbackPlan.MinH:0}: FM's shown"); return; }
        if (_supporters == false) { ToFm("the supporters' feedback is off in FM: FM's shown"); return; }
        if (!ClubOurs.Now(now) && ClubOurs.Club == null) { if (since > Enough) ToFm("you manage no club: FM's shown"); return; }
        if (ClubOurs.Team == null) { if (since > Enough) ToFm("your team is not known: FM's shown"); return; }
        var team = Fm.Rewrap(Fm.Context(under, "team", out _));
        if (team?.Get() != null && !ClubOurs.IsTeam(team)) { ToFm("another team's: FM's shown"); return; }
        _group = group; _under = under;
        Which();
        if (Turns.On == "") { _group = null; _under = null; if (since > FindCard) ToFm("which tab is open could not be told: FM's shown"); return; }

        BlackBox.Made("feedback");
        _w = w; _h = h; _k = k;
        _host = new VisualElement { name = "olr-feedback" };
        var s = _host.style;
        s.flexGrow = 1; s.flexShrink = 1; s.flexBasis = 0; s.minHeight = 0; s.alignSelf = Align.Stretch;
        s.backgroundColor = KeyFindings.Hex(Olr.Deep);
        ClubStage.Dress(_host); ThemeUi.Page(_host);
        group.hierarchy.Insert(group.hierarchy.IndexOf(under) + 1, _host);
        _seen = true; _seenAt = now; _look = 0f;
        _under.style.display = DisplayStyle.None;
        Aim(now);
    }

    // What FM shows now. True: another tab than before.
    private static bool Which()
    {
        Parts.Clear();
        for (int i = 0; i < _under.hierarchy.childCount; i++)
        {
            var e = _under.hierarchy[i];
            if (string.IsNullOrEmpty(e.name) || e.style.display.keyword == StyleKeyword.Undefined && e.style.display.value == DisplayStyle.None) continue;
            Parts.Add(e.name);
        }
        int button = -1;
        try { button = _group.m_buttons?.m_selected ?? -1; } catch { }
        if (Parts.Count > 1) _both++;
        return Turns.Look(Parts, button);
    }

    // The tab FM has open is the one to be shown
    private static void Aim(float now)
    {
        if (_to != null && _to != _tab && _to.View != null) Hide(_to);        // passed over before it came
        var of = FeedbackRule.TabOf(Turns.On);
        _to = of is { } f ? Tabs[(int)f] : null; _toFm = of == null;
        _toAt = now; _toFrames = _both = 0;
    }

    private static void Hide(Tab t) { t.View.Root.style.display = DisplayStyle.None; t.View.Root.style.opacity = StyleKeyword.Null; t.WarmAt = -1f; }
    // laid out, not seen, under the one that is
    private static void Behind(Tab t) { var r = t.View.Root; if (r.style.display.value == DisplayStyle.Flex && r.style.display.keyword == StyleKeyword.Undefined) return; r.style.opacity = 0f; r.style.display = DisplayStyle.Flex; r.SendToBack(); }

    private static void Whose(bool fms)
    {
        if (fms == _fms) return;
        _fms = fms;
        _under.style.display = fms ? StyleKeyword.Null : DisplayStyle.None;
        _host.style.display = fms ? DisplayStyle.None : DisplayStyle.Flex;
    }

    // From the tab that is open to the one to be: in one frame, once that one is complete and FM has laid it out unseen
    private static void Turn(float now)
    {
        if (_toFm)
        {
            if (_tab?.View != null) Hide(_tab);
            _tab = null; _shown = true;
            Whose(true);
            return;
        }
        if (_to == null || _to == _tab) return;
        View(_to);
        bool late = now - _toAt > Enough;
        Draw(_to, now, true);
        if (!_to.Shown || !late && (_to.View.Busy || _to.Own == null || _to.Built != Stamp(_to, _to.Own))) return;
        // the first one is out of sight with FM's page
        if (_tab != null && !_fms) { Behind(_to); if (_toFrames++ < 2) return; }
        var was = _tab;
        if (was?.View != null) Hide(was);
        _tab = _to; _tab.Warmed = true; _tab.WarmAt = -1f; _tab.Again = 0;
        _tab.View.Root.style.opacity = StyleKeyword.Null; _tab.View.Root.style.display = DisplayStyle.Flex;
        Whose(false);
        if (was == null) { Told(_tab, now); return; }
        if (_turns++ < 24) Note($"{was.Of} to {_tab.Of}, told by {(Turns.ByButton ? "the button" : "FM's part")}, {(now - _toAt) * 1000:0} ms{(_to.Own == null ? ", not read yet" : "")}{(late ? ", waited for in vain" : "")}; FM had two parts on show for {_both} frames; {was.Of} was drawn again {was.Again} times while open");
    }

    private static ClubView View(Tab t)
    {
        if (t.View != null) return t.View;
        t.View = new ClubView("olr-feedback-" + t.Of.ToString().ToLowerInvariant(), Part, Clicked) { Small = _k };
        t.View.Root.style.display = DisplayStyle.None;
        _host.Add(t.View.Root);
        t.Built = -1; t.Shown = t.Warmed = false; t.WarmAt = -1f;
        return t.View;
    }

    private static void Live(float now)
    {
        if (now >= _look)
        {
            _look = now + 0.1f;
            if (_page.panel == null || _host.panel == null) { Drop(); return; }
            bool seen = ClubStage.Showing(_page);
            if (seen && !_seen)
            {
                _seenAt = now;
                foreach (var t in Tabs) if (t.Own != null && now - t.Own.From > OldAfter) t.Want = true;
            }
            _seen = seen;
            if (!seen) { if (now - _seenAt > 20f) Drop(); return; }
            _seenAt = now;
            if (!_fms && _host.resolvedStyle is { } r && !float.IsNaN(r.width) && r.width > 100)
            {
                PageScale.Fit(r.width, r.height, FeedbackPlan.MinW, FeedbackPlan.MinH, out float w, out float h, out float k);
                if (Math.Abs(w - _w) > 2 || Math.Abs(h - _h) > 2 || Math.Abs(k - _k) > 0.002f)
                {
                    if (!FeedbackPlan.Fits(w, h)) { ToFm($"the page became {w:0} x {h:0}: FM's shown"); return; }
                    _w = w; _h = h; _k = k;
                    foreach (var t in Tabs) { t.Built = -1; if (t.View != null) t.View.Small = k; }
                }
            }
        }
        if (!_seen) return;
        if (_supporters == false) { ToFm("the supporters' feedback is off in FM: FM's shown"); return; }
        if (Which()) Aim(now);
        var on = _to ?? _tab;
        if (on != null && on.Own == null && on.Voids >= 3) { ToFm("FM said nothing about your team: its page shown"); return; }
        Turn(now);
        if (_tab == null) return;
        Draw(_tab, now, true);
        if (_to != _tab || !_tab.Shown || _tab.View.Busy) return;
        // the others, out of sight, while nothing else is asked of the frame
        foreach (var t in Tabs)
        {
            if (t == _tab || t.Own == null) continue;
            if (t.Shown && t.Built == Stamp(t, t.Own) && !t.View.Busy)
            {
                // once complete it is laid out for a moment, one at a time: its pictures come now, not when it is opened
                if (t.Warmed) continue;
                if (t.WarmAt < 0) { if (!Idle.Take(now, out _)) break; t.WarmAt = now; Behind(t); }
                else if (now - t.WarmAt > 0.6f) { t.Warmed = true; Hide(t); }
                break;
            }
            if (Idle.Take(now, out _)) { View(t); Draw(t, now, false); }
            break;
        }
    }

    private static int Stamp(Tab t, FeedbackRead r) { int s = HashCode.Combine(r?.From ?? 0f, r?.Version ?? 0, _change); return s == -1 ? 0 : s; }

    private static void Draw(Tab t, float now, bool open)
    {
        var r = t.Own ?? (_next?.F.Tab == t.Of ? _next : null);
        // while nothing is read yet: a moment's wait, then what there is
        if (t.Own == null && !t.Shown && now - _toAt < Enough) return;
        int stamp = Stamp(t, r);
        if (t.Built != stamp && (!t.Shown || !t.View.Busy) && (t.Built == -1 || t.DrawnAt == 0f || now - t.DrawnAt > (t.Shown ? 1f : 0.25f)))
        {
            long t0 = Stopwatch.GetTimestamp();
            if (r != null) FeedbackRule.Arrange(r.F);
            t.View.Show(FeedbackPlan.Build(r?.F ?? Nobody(t.Of), V, _w, _h));
            t.Built = stamp; t.DrawnAt = now; if (t == _tab) t.Again++;
            _spent += Us(t0);
        }
        long t1 = Stopwatch.GetTimestamp();
        bool done = t.View.Pump(!open ? 0.8 : now < _rushUntil || !t.Shown && _tab == null ? 12 : t.Shown ? 2.5 : 6);
        if (!t.Shown) _spent += Us(t1);
        if (!done || t.Shown) return;
        t.Shown = true;
    }

    private static void Told(Tab t, float now)
    {
        if (_shown) return;
        _shown = true; _faults = 0;
        var r = _next?.F.Tab == t.Of ? _next : null;
        if (_pages++ < 10)
            Note($"{t.Of} shown {(now - _at) * 1000:0} ms after FM's page ({(t.Own != null ? "read ahead" : r != null ? "while it is read" : "nothing read yet")}, {t.View.Made} elements in {_spent / 1000f:0.0} ms, {_w:0} x {_h:0}{(_held ? "" : ", in view")})");
    }
    private static int Us(long from) => (int)((Stopwatch.GetTimestamp() - from) * 1_000_000 / Stopwatch.Frequency);

    private static float _rushUntil;
    private static readonly Dictionary<Fb, FeedbackFacts> None = new();
    private static FeedbackFacts Nobody(Fb t)
    {
        if (!None.TryGetValue(t, out var f)) None[t] = f = FeedbackRule.Unsaid(t);
        return f;
    }

    // ---- the readings ------------------------------------------------------------------------------------------------------------------------

    private static void Reads(float now)
    {
        bool open = _page != null && (_host == null || _seen && !_fms);
        // what comes late to a reading that is shown
        foreach (var t in Tabs)
        {
            if (t.Own is not { } own || own.Over) continue;
            own.Step(now, Idle.ForPage(0.5));
            // whether FM grades single matches, and has the team's figures, had not been seen in game
            if (own.Over && _ends++ < 12) Note($"{t.Of}, {now - own.From:0} s after it was asked: {FeedbackRule.Counts(own.F)}; not answered: {own.Missing}");
        }
        var on = _to ?? _tab;
        if (_next != null && open && on != null && on.Own == null && _next.F.Tab != on.Of && now >= on.RetryAt)
        {
            Tabs[(int)_next.F.Tab].Want = true;
            _next.End(); _next = null;               // the tab that is waited for comes first
        }
        if (_next == null)
        {
            var t = open && on != null && on.Want && now >= on.RetryAt ? on : Tabs.FirstOrDefault(x => x.Want && now >= x.RetryAt);
            if (t == null) return;
            bool waited = open && t.Own == null;
            if (!waited && !Calm.MayRead(Part)) return;
            if (!(open ? ClubOurs.Now(now) : ClubOurs.Ready(now, Part)) || ClubOurs.Team == null || ClubOurs.Human == null) return;
            if (_supporters == null) { _supporters = true; Fm.Once("config.ShowSupporterFeedback", v => { if (v?.Get() != null) _supporters = ClubAsk.Yes(v); }); }
            t.Want = false;
            _next = new FeedbackRead(t.Of, now);
        }
        bool soon = open && Tabs[(int)_next.F.Tab].Own == null;
        long until = 0;
        if (soon) until = Idle.ForPage(4.0);
        else if (!Idle.Take(now, out until)) return;
        _next.Step(now, until);
        if (_next.Complete) Take(now);
    }

    private static void Take(float now)
    {
        var r = _next; _next = null;
        var t = Tabs[(int)r.F.Tab];
        if (r.F.Void)
        {
            // FM says nothing for a few seconds after a save is loaded over another: the reading is thrown away, and made again
            r.End();
            t.Want = true; t.Voids++;
            t.RetryAt = now + Math.Min(60f, 2f * t.Voids);
            if (t.Voids == 3) { Note($"{t.Of}: FM said nothing (not answered: {r.Missing})"); if (_page == null) ClubOurs.Void(now); }
            return;
        }
        t.Voids = 0;
        t.Own?.End();
        t.Own = r;
        FeedbackRule.Arrange(r.F);
        if (_reads++ < 12)
            Note($"{t.Of} read in {(now - r.From) * 1000:0} ms, {r.Asks} asks: board {r.F.Board.Grade}: \"{r.F.Board.Text}\"; {r.Scale_}; {FeedbackRule.Counts(r.F)}{(r.Missing == "" ? "" : "; not answered: " + r.Missing)}");
    }
    private static int _reads, _ends;

    // ---- clicks ------------------------------------------------------------------------------------------------------------------------------

    private static void Clicked(string what)
    {
        try
        {
            int c = what.IndexOf(':');
            string verb = c < 0 ? what : what.Substring(0, c), of = c < 0 ? "" : what.Substring(c + 1);
            switch (verb)
            {
                case "way": V.Out = of == "out"; break;
                case "kind": V.Kind = of.Length == 1 ? of[0] - '0' : 0; break;
                case "match": V.Match = of; break;
                default: return;
            }
            _change++; _rushUntil = Time.realtimeSinceStartup + 0.5f;
            if (_tab != null) _tab.DrawnAt = 0f;
        }
        catch (Exception e) { Note($"click: {Hover.FirstLine(e.Message)}"); }
    }
}
