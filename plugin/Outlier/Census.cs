using System;
using System.Collections.Generic;
using System.Text;
using FM.UI;
using SI.Bindable;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// Names what is on screen, so the next panels (squad data first) can be mounted on the right element.
// Each time the screen changes it logs one "census:" line: the tile grids shown (by composition set)
// and the large tables and lists. The walk is spread across frames, a few hundred elements a frame.
internal static class Census
{
    private static readonly List<VisualElement> Roots = new();
    private static float _tipAt;
    private static Stack<(VisualElement, int, int)> _walk;   // element, depth, next child to push (-1: not checked yet)
    private static int _wideNotes;
    private static readonly List<string> Found = new();
    private static string _last;
    private static float _next;
    private static int _lines;
    // 0.7.86 (0.7.85 run, L2: a walk of ~5000 elements took 85-95 frames, at 60 a frame and 0.12-0.19 ms a frame, so the
    // staff box came 1.3-2.2 s after a Staff tab opened): up to 200 elements a frame out of a match, still within the
    // 0.8 ms a frame (about a third of a second a walk); 60 in a match, as before (0.25 ms a frame there)
    private const int PerFrame = 200, PerFrameMatch = 60, MaxLines = 5;   // 0.7.64: 5 screen lines (was 8; log budget)
    // 0.7.86 (L2): a look for a changed screen 0.15 s and 0.6 s after each left click (FM builds a tab or a screen in the
    // frames after the click), between the 2 s checks (out of a match)
    private static float _clickAt = -100f;
    private static int _clickLooks = 2;
    private static readonly float[] ClickLooks = { 0.15f, 0.6f };
    // 0.10.15 (owner 22 Dec 18:51: "these screens should all be instant"): what Outlier does to a screen started only once
    // the census had met it, 0.15 s after the click at the earliest and a walk of a quarter of a second later. A screen or tab
    // page FM opens is now walked at once and in a few frames (Soon): in the first moments whatever the hierarchy version says
    // (an element added in the same frame reads as hidden until its first layout), then where FM has changed it since.
    private static float _soonAt = -100f;
    private static int _soonLooks = 99;
    private static readonly float[] SoonLooks = { 0f, 0.04f, 0.1f, 0.2f, 0.35f };
    private const int SoonForced = 3, PerFrameSoon = 1600;
    private const float SoonFor = 0.7f;
    public static void Soon()
    {
        if (MatchMode.Live) return;
        _soonAt = Time.realtimeSinceStartup; _soonLooks = 0;
        _walk = null;   // a walk of the screen before: the new one meets all it had left
    }
    private static uint _hv;
    private static float _hvAt;
    private static int _slowNotes, _matchSlow;
    // 0.7.79: a walk when FM changed the screen's elements (checked every 2 s), one more 2.5 s after such a walk (FM fills
    // text a few frames after it adds an element), and otherwise every 8 s as before (FM shows some panels by changing
    // their display, which doesn't change the element count; a longer wait would delay what Outlier does to them).
    private const float FollowUp = 2.5f, MaxAge = 8f;
    private static float _followAt = -1f;
    private static string _why;
    private static int _walkElems, _walkFrames;
    private static double _walkMs;
    private static int _walkNotes, _walksHier, _walksFollow, _walksAge, _walksSum, _walkElemsSum, _sumNotes;
    private static double _walkMsSum;
    private static float _sumAt = -1f;
    // set by the walk when it meets a match report tile: only then are elements checked for the report row's class
    public static bool InMatchReport;
    // 0.7.80: the last walk's element wrappers are held until the next walk ends. Il2CppInterop keeps one wrapper per element
    // address in a weak cache, so the next walk's child reads find these instead of making a new finalizable wrapper for
    // every element of every walk (0.7.79 run: ~380 B an element a walk, 13-56 MB a minute, the most garbage of any part).
    // Holding them also keeps those elements' addresses from being reused until the next walk has replaced them.
    private static List<VisualElement> _held = new(), _holding = new();
    // 0.7.80: an age walk only when something on screen changed since the last walk began (panel.version counts every
    // style, layout, text and hierarchy change); whatever the version says, a walk once 30 s have passed since the last
    // one began (safety net: with the 8 s age and the 2 s checks it comes 30-40 s after the last walk)
    private const float AgeForce = 30f;
    private static uint _pv;
    private static float _walkAt = -1f;
    private static int _walksAgeSkipped;
    private static int GameGc() { try { return Il2CppSystem.GC.CollectionCount(0); } catch { return -1; } }

    // The first element of this name on any of FM's panels
    public static VisualElement Find(string name)
    {
        foreach (var r in Roots) if (r.Q(name, (string)null) is { } e) return e;
        return null;
    }

    public static void Seen(VisualElement e)
    {
        if (e == null) return;
        try
        {
            var p = e.panel;
            var r = p?.visualTree;
            if (r == null) return;
            foreach (var x in Roots) if (x.Pointer == r.Pointer) return;
            if (Roots.Count < 4) { Roots.Add(r); Ui.Hold(p); Expand.WatchClicks(r); Hand.Watch(r); }
        }
        catch { }
    }

    // 0.7.88 (P1, 16:9 check 2: "perf: Outlier frame 26.2 ms: census 26.0; no .NET collection" in the frame the census first
    // saw Youth Setup, with no element check over 2 ms logged and the census's allocation that minute in line with its
    // time): a census frame over SlowFrameMs names where its time went: before the walk's elements (a new walk's start),
    // the checks (Note), the element reads and child pushes around them (the slowest, on which element), and after them
    // (a walk's end), with the collections that ran in the frame (.NET and the game's). Each element's time comes from the
    // timestamps the walk takes anyway (no new ones in the loop). 4 lines a session out of a match, 2 in one.
    private const double SlowFrameMs = 3.0;
    private const double LongFrameMs = 20.0;
    private static int _longNotes, _matchLongNotes;
    private static int _frameNotes, _matchFrameNotes, _fElems, _fRestKids;
    private static long _fLoopAt, _fLoopEnd, _fChecks, _fRest, _fRestMax;
    private static VisualElement _fRestE;

    private static bool Opening(float now) => now - _soonAt < SoonFor;

    public static void Tick(float now)
    {
        long a = System.Diagnostics.Stopwatch.GetTimestamp();
        _fLoopAt = _fLoopEnd = _fChecks = _fRest = _fRestMax = 0; _fRestE = null; _fRestKids = -1; _fElems = 0;
        TickBody(now);
        long b = System.Diagnostics.Stopwatch.GetTimestamp();
        if ((b - a) * 1000.0 / System.Diagnostics.Stopwatch.Frequency > SlowFrameMs) SlowFrame(a, b);
    }

    private static void SlowFrame(long a, long b)
    {
        bool match = MatchMode.Live;
        // 0.13: a long one is named even when the short ones have used up their lines (0.12.0's 110 ms frame had no line)
        bool wide = (b - a) * 1000.0 / System.Diagnostics.Stopwatch.Frequency > LongFrameMs && (match ? _matchLongNotes++ < 6 : _longNotes++ < 12);
        if (!wide && (match ? _matchFrameNotes++ >= 2 : _frameNotes++ >= 4)) return;
        static double F(long ticks) => ticks * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        string on = "";
        if (_fRestE != null)
        {
            string nm = "?", cls = "?";
            try { nm = _fRestE.name ?? ""; cls = Fm.Cls(_fRestE); } catch { }
            on = $" (the slowest {F(_fRestMax):0.0} ms, on #{nm} [{cls}]{(_fRestKids >= 0 ? $" with {_fRestKids} children" : "")})";
        }
        int game = GameGc(), game0 = Probe.FrameGameGc0, net0 = Probe.FrameNetGc0;
        Out.Line($"census: {(match ? "match " : "")}slow frame {F(b - a):0.0} ms: before the elements {F((_fLoopAt > 0 ? _fLoopAt : b) - a):0.0}, " +
                 $"checks {F(_fChecks):0.0}, element reads and child pushes {F(_fRest):0.0}{on}, after them {(_fLoopEnd > 0 ? F(b - _fLoopEnd) : 0):0.0}; " +
                 $"{_fElems} elements{(_fLoopAt > 0 && _walk == null ? " (the walk's last frame)" : "")}; in the frame .NET GC " +
                 $"{(net0 >= 0 ? "+" + (GC.CollectionCount(0) - net0) : "?")}, game GC {(game >= 0 && game0 >= 0 ? "+" + (game - game0) : "?")}");
    }

    private static void TickBody(float now)
    {
        if (Roots.Count == 0 && now >= _tipAt)
        {
            _tipAt = now + 3f;
            try { Seen(SI.Bindable.Tooltip.s_visuals?.m_contentContainer); } catch { }
        }
        if (Roots.Count == 0) return;
        try
        {
            bool match = MatchMode.Live;
            if (_walk == null)
            {
                // 0.7.79: a follow-up falls due 2.5 s after a change walk, between the 2 s checks (never in a match)
                bool followDue = !match && _followAt > 0 && now >= _followAt;
                float click = Expand.LastClickAt;
                if (click > _clickAt) { _clickAt = click; _clickLooks = 0; }
                bool clickDue = !match && _clickLooks < ClickLooks.Length && now >= _clickAt + ClickLooks[_clickLooks];
                bool check = now >= _next;
                bool soonDue = !match && _soonLooks < SoonLooks.Length && now >= _soonAt + SoonLooks[_soonLooks], forced = soonDue && _soonLooks < SoonForced;
                if (!check && !followDue && !clickDue && !soonDue) return;
                if (clickDue) _clickLooks++;
                if (soonDue) _soonLooks++;
                // 0.7.62: in a match, a walk at most every 10 s, looking only for the match's Key Statistics tables
                if (check) _next = now + (match ? 10f : 2f);
                // 0.7.59: walk again only when FM changed the screen's elements (or every 8 s); 0.7.79: and one follow-up walk
                uint hv = 0, pv = 0;
                foreach (var r in Roots) { hv = unchecked(hv * 31 + Ui.HierVer(r)); pv = unchecked(pv * 31 + Ui.Ver(r)); }
                bool changed = hv == 0 || hv != _hv;
                bool follow = !changed && followDue;
                bool aged = !changed && !follow && now - _hvAt >= MaxAge;
                // 0.7.80: nothing at all changed on screen since the last walk began: the age walk would find what that one did
                if (aged && pv != 0 && pv == _pv && _walkAt >= 0 && now - _walkAt < AgeForce) { _hvAt = now; _walksAgeSkipped++; return; }
                if (!changed && !follow && !aged && !forced) return;
                _hv = hv; _pv = pv; _walkAt = now;
                // the 8 s fallback counts from the last walk that wasn't a follow-up, and a follow-up leaves the 2 s check
                // times as they were, so every walk 0.7.78 made is still made (code review)
                if (!follow) _hvAt = now;
                _followAt = (changed || forced) && !match ? now + FollowUp : -1f;
                _why = changed ? (soonDue ? "a screen opened" : clickDue && !check ? "change after a click" : "change") : forced ? "a screen opened" : follow ? "follow-up" : "age";
                if (changed || forced) _walksHier++; else if (follow) _walksFollow++; else _walksAge++;
                _walk = new Stack<(VisualElement, int, int)>();
                _holding.Clear();
                foreach (var r in Roots) _walk.Push((r, 0, -1));
                Found.Clear();
                InMatchReport = false;
                _walkElems = 0; _walkFrames = 0; _walkMs = 0;
            }
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp(), cap = System.Diagnostics.Stopwatch.Frequency / (match ? 4000 : Opening(now) ? 330 : 1250);   // 0.25 ms a frame in a match, 3 while a screen opens, else 0.8
            // 0.7.65 (B63 match minute 3: "worst 14.37 ms (census 14.4)"; slow checks of 3 to 28 ms on elements of every
            // kind): in a match the census only hands tables to TableHeads, which looks at one a frame; the slowest check
            // of a frame is logged with the garbage collections that ran meanwhile (3 lines kept for matches).
            int gc0 = GC.CollectionCount(0), ig0 = GameGc();
            double worst = 0;
            VisualElement worstE = null;
            int perFrame = match ? PerFrameMatch : Opening(now) ? PerFrameSoon : PerFrame;
            _fLoopAt = t0;
            long prev = 0, prevNote = 0;   // 0.7.88: the element before's start and its check's time (SlowFrame)
            VisualElement prevE = null;
            int prevKids = -1;
            for (int n = 0; n < perFrame && _walk.Count > 0; n++)
            {
                long ts = System.Diagnostics.Stopwatch.GetTimestamp();
                if (prev != 0) Rest(ts - prev - prevNote, prevE, prevKids);
                prev = 0;
                if (ts - t0 > cap) break;
                prev = ts; prevNote = 0; prevKids = -1;
                var (e, d, k) = _walk.Pop();
                prevE = e;
                if (e == null || d > 60) continue;
                if (k >= 0) { PushKids(e, e.hierarchy, d, k, -1, t0, cap); continue; }   // a wide element's children, resumed
                _holding.Add(e);
                // 0.7.80: two flags read in the game instead of the resolved style (a new finalizable wrapper per element);
                // the walk never enters a hidden element, so "it and its ancestors are displayed" is its own display. An
                // element FM added in this very frame reads as hidden until its first layout: FM adding it changed the
                // hierarchy version, so the next check walks again (a change walk out of a match also has a follow-up).
                if (!e.areAncestorsAndSelfDisplayed || !e.visible || HubKeep.Away(e)) continue;
                string nm = e.name ?? "";
                if (nm.StartsWith("olr-", StringComparison.Ordinal)) continue;
                _walkElems++;
                long n0 = System.Diagnostics.Stopwatch.GetTimestamp();
                if (match) { if (e.TryCast<StreamedTable>() != null) TableHeads.Hand(e); }
                else Note(e, nm);
                long n1 = System.Diagnostics.Stopwatch.GetTimestamp();
                prevNote = n1 - n0; _fChecks += prevNote; _fElems++;
                double nms = prevNote * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                if (nms > worst) { worst = nms; worstE = e; }
                var h = e.hierarchy;   // 0.7.80: read once (each read is a new boxed struct in the game and a wrapper here)
                int kids = h.childCount;
                prevKids = kids;
                if (kids > 400 && _wideNotes++ < 2) Out.Line($"census: #{nm} [{Fm.Cls(e)}] has {kids} children: pushed a few at a time");
                if (d < 60) PushKids(e, h, d, kids - 1, kids, t0, cap);   // 0.7.80: deeper children are never looked at: not even wrapped
            }
            if (prev != 0) Rest(System.Diagnostics.Stopwatch.GetTimestamp() - prev - prevNote, prevE, prevKids);
            _fLoopEnd = System.Diagnostics.Stopwatch.GetTimestamp();
            _walkFrames++;
            _walkMs += (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            if (worst > 2 && (match ? _matchSlow++ < 3 : _slowNotes++ < 6))
            {
                int ig = GameGc();
                Out.Line($"census: {(match ? "match " : "")}slow check {worst:0.0} ms on #{worstE?.name} [{Fm.Cls(worstE)}]; .NET GC +{GC.CollectionCount(0) - gc0}, game GC {(ig >= 0 && ig0 >= 0 ? "+" + (ig - ig0) : "?")}");
            }
            if (_walk.Count > 0) return;
            _walk = null;
            // 0.7.80: this walk's wrappers are the held ones now; the walk before's are let go
            (_held, _holding) = (_holding, _held);
            _holding.Clear();
            WalkDone(now);
            if (match) return;   // no screen line for the match's table-only walk
            Found.Sort(StringComparer.Ordinal);
            string sig = string.Join(" | ", Found);
            if (sig == _last || _lines >= MaxLines) return;
            _last = sig;
            _lines++;
            Out.Line("census: " + (sig.Length > 360 ? sig.Substring(0, 360) + " …" : sig));
        }
        catch (Exception ex)
        {
            _walk = null;
            // 0.7.80 (code review): the cut walk's wrappers (the screen as it is now) are held in place of the last walk's,
            // and the next age check walks again instead of taking the screen as already seen
            if (_holding.Count > 0) { (_held, _holding) = (_holding, _held); _holding.Clear(); }
            _pv = 0;
            if (_lines++ < MaxLines) Out.Line("census: " + ex.Message);
        }
    }

    // 0.7.88: an element's time outside its check (its reads, and its children pushed or resumed), for SlowFrame
    private static void Rest(long ticks, VisualElement e, int kids)
    {
        _fRest += ticks;
        if (ticks > _fRestMax) { _fRestMax = ticks; _fRestE = e; _fRestKids = kids; }
    }

    // 0.7.79: what a walk cost (the first few walks, then a summary every 10 minutes, 3 at most)
    private static void WalkDone(float now)
    {
        _walksSum++; _walkElemsSum += _walkElems; _walkMsSum += _walkMs;
        if (_walkNotes < 3) { _walkNotes++; Out.Line($"census: walk ({_why}) of {_walkElems} elements in {_walkMs:0.0} ms over {_walkFrames} frames ({_held.Count} wrappers held for the next walk)"); }
        if (_sumAt < 0) _sumAt = now;
        if (now - _sumAt < 600f) return;
        if (_sumNotes++ < 3)
            Out.Line($"census: last {(now - _sumAt) / 60f:0} min: {_walksSum} walks ({_walksHier} on a change, {_walksFollow} follow-ups, {_walksAge} by age; {_walksAgeSkipped} age walks skipped, nothing had changed), {(_walksSum > 0 ? _walkElemsSum / _walksSum : 0)} elements and {(_walksSum > 0 ? _walkMsSum / _walksSum : 0):0.0} ms a walk, {_held.Count} element wrappers held");
        _sumAt = now; _walksSum = _walkElemsSum = _walksHier = _walksFollow = _walksAge = _walksAgeSkipped = 0; _walkMsSum = 0;
    }

    // 0.7.75 (the owner's B75 run: "Outlier's previous frame 115.0 ms (census 110.7)" in the game world, "census 19.3" in a
    // match, with no element check over 2 ms): every child of an element was pushed at once, an interop call each
    // (~4 us), outside the frame's time check, so an element with thousands of children cost a whole frame. Children are
    // now pushed within the frame's time (checked every 32), the rest resumed on a later frame.
    private static void PushKids(VisualElement e, VisualElement.Hierarchy h, int d, int k, int count, long t0, long cap)
    {
        int n = 0, c = count >= 0 ? count : h.childCount;   // 0.7.80: the caller's count (-1: resuming, read it again)
        if (k >= c) k = c - 1;   // FM took children away since the last frame
        for (; k >= 0; k--)
        {
            if ((++n & 31) == 0 && System.Diagnostics.Stopwatch.GetTimestamp() - t0 > cap) { _walk.Push((e, d, k)); return; }
            _walk.Push((h[k], d + 1, -1));
        }
    }

    // Skin thread 00:15: a one-shot dump of an open nav dropdown (Tactics menu, settings menu) so the
    // dropdown boxes can be fixed from facts. Found when the census meets one of the menu's item texts.
    private static readonly HashSet<string> MenuDumped = new();
    private static void MenuDiag(VisualElement e)
    {
        if (MenuDumped.Count >= 4) return;
        var t = e.TryCast<TextElement>();
        if (t == null) return;
        string txt = Fm.Text(t.text ?? "").Trim();
        string which = txt == "Tactics Feedback" ? "tactics" : txt == "Save Game As" ? "settings" : null;
        if (which == null || MenuDumped.Contains(which)) return;
        // The menu: the first ancestor holding 4+ rows (children of similar height), else 5 levels up.
        VisualElement menu = null;
        var a = e.hierarchy.parent;
        for (int up = 0; up < 8 && a != null; up++, a = a.hierarchy.parent)
            if (a.hierarchy.childCount >= 4 && a.worldBound.height > 80 && Column(a)) { menu = a; break; }
        if (menu == null) return;
        var top = menu.hierarchy.parent ?? menu;
        MenuDumped.Add(which);
        Out.Line($"menudiag: {which} menu, rows under #{menu.name}, dump from its parent #{top.name}");
        Dump(top, 0, 5);
    }

    // A dropdown's rows: 4+ children stacked in one column (same x, rising y), not a tab strip.
    private static bool Column(VisualElement a)
    {
        var rows = new List<Rect>();
        for (int i = 0; i < a.hierarchy.childCount; i++) { var r = a.hierarchy[i].worldBound; if (!float.IsNaN(r.width) && r.width > 50 && r.height > 8) rows.Add(r); }
        if (rows.Count < 4) return false;
        for (int i = 1; i < rows.Count; i++) if (Mathf.Abs(rows[i].x - rows[0].x) > 6 || rows[i].y <= rows[i - 1].y) return false;
        return true;
    }

    private static int _dumpLines;
    private static void Dump(VisualElement e, int d, int max)
    {
        if (e == null || d > max || _dumpLines > 400) return;
        _dumpLines++;
        string cls = "";
        try { var l = new Il2CppSystem.Collections.Generic.List<string>(e.GetClasses()); var parts = new List<string>(); for (int k = 0; k < l.Count; k++) parts.Add(l[k]); cls = string.Join(".", parts); } catch { }
        var rs = e.resolvedStyle;
        var wb = e.worldBound;
        string txt = null;
        try { var t = e.TryCast<TextElement>(); if (t != null) txt = Fm.Text(t.text ?? ""); } catch { }
        Out.Line($"menudiag: {new string(' ', d * 2)}#{e.name} {e.GetIl2CppType().Name} [{cls}] ({wb.x:0.#},{wb.y:0.#} {wb.width:0.#}x{wb.height:0.#}) bg {rs.backgroundColor.a:0.00} border {rs.borderTopWidth:0.#}/{rs.borderLeftWidth:0.#} margin {rs.marginLeft:0.#},{rs.marginRight:0.#} pad {rs.paddingLeft:0.#},{rs.paddingRight:0.#}{(txt != null ? " '" + txt + "'" : "")}{(rs.display == DisplayStyle.None ? " HIDDEN" : "")}");
        for (int i = 0; i < e.hierarchy.childCount; i++) Dump(e.hierarchy[i], d + 1, max);
    }

    private static void Note(VisualElement e, string nm)
    {
        // 0.7.78 (code sweep 18 Dec): the element's name read once (each read is a call into the game and a new string;
        // the checks below read it about ten times an element); 0.7.79: read by the walk, which needs it too
        if (!InMatchReport && (nm == "OlrKits" || nm.IndexOf("MatchReport", StringComparison.Ordinal) >= 0)) InMatchReport = true;
        // 0.7.80: a text element's wrapper and text are read once here and handed to the checks that want them (ProfileFill
        // read the text twice and TextFixes a third time, each read a new string and each cast a new wrapper)
        var te = e.TryCast<TextElement>();
        string txt = te?.text;
        if (HubBlocks.Wants(nm)) HubBlocks.Notice(e);   // 0.9.9
        if (SearchGroups.Wants(nm)) SearchGroups.Found(e);   // after 0.60; RecruitData wants the players' table too
        if (HiddenView.Wants(nm) && Settings.On("HiddenAttributes")) HiddenView.Notice(e);   // 0.49; the others want the same elements
        if (nm is "FirstTeam" or "ClubScreenOverviewBlock") { if (Settings.On("ClubOverview")) ClubPage.Notice(e); }   // 0.8.0: outlier.cfg; 0.10.15 Outlier's page
        else if (nm == "ClubHistoryCard") { if (Settings.On("ClubHistory")) ClubHistory.Notice(e); }   // 0.10.15
        else if (nm == "FixtureTeamBody") { if (Settings.On("MatchUp")) MatchUp.Notice(e); }   // 0.7.82
        else if (nm == "SelectedRightPlayerSwitch") { if (Settings.On("Comparison")) Compare.Notice(e); }
        else if (ProfileFill.Wants(nm, txt)) ProfileFill.Notice(e);
        else if (CellColour.Wants(nm)) { if (Settings.On("RatingColours")) CellColour.Notice(e); }   // 0.10.7
        else if (Finance.Wants(nm)) { if (Settings.On("Finances")) Finance.Notice(e); }
        else if (Contracts.Wants(nm)) { if (Settings.On("ContractsTimeline")) Contracts.Notice(e); }   // 0.10.1
        else if (FinanceWages.Wants(nm)) { if (Settings.On("Finances")) FinanceWages.Notice(e); }   // 0.10.2
        else if (TransferHistory.Wants(nm)) { if (Settings.On("TransferHistory")) TransferHistory.Notice(e); }   // 0.10.14
        else if (ManagerPage.Wants(nm)) { if (Settings.On("ManagerProfile")) ManagerPage.Notice(e); }   // 0.10.15
        else if (RecruitData.Wants(nm)) { if (Settings.On("RecruitmentData")) RecruitData.Notice(e); }   // 0.10.15
        else if (OppShape.Wants(nm)) { if (Settings.On("NextOpposition") && !OppReport.Notice(e)) { OppShape.Notice(e); OppPage.Notice(e); } }   // 0.10.5; 0.10.14 the page tidied
        else if (Negotiation.Wants(nm)) Negotiation.Notice(e);   // 0.10.12 (switched off, it takes its empty place away)
        else if (RatingStrip.Wants(nm)) { if (Settings.On("RatingStrip")) RatingStrip.Notice(e); }   // 0.10.9
        else if (FlagRows.Wants(nm)) { if (Settings.On("ProsCons")) FlagRows.Notice(e); }      // after 0.32
        else if (ProCon.Wants(nm)) { if (Settings.On("ProsCons")) ProCon.Notice(e); }   // after 0.16
        else if (CompLeaders.Wants(nm)) { if (!CompSite.Notice(e) && Settings.On("LeagueLeaders")) CompLeaders.Notice(e); }   // 0.10.9; after 0.13 the whole page (CompSite)
        else if (CompTable.Wants(nm)) CompTable.Notice(e);   // after 0.14
        else if (CompStats.Wants(nm)) CompStats.Notice(e);   // after 0.16
        else if (HomeSite.Wants(nm)) HomeSite.Notice(e);   // for 0.18
        else if (Staff.Wants(nm)) { if (Settings.On("Staff")) Staff.Notice(e); }
        else if (FixtureStats.Wants(e)) { if (Settings.On("FixtureStats")) FixtureStats.Notice(e); }
        else if (Kits.Wants(e, nm)) Kits.Notice(e);
        else if (ChipWrap.Wants(e, nm)) ChipWrap.Notice(e);
        else if (SignColour.Wants(nm)) SignColour.Notice(e);
        else if (te != null) TextFixes.Notice(te, txt);
        // 0.7.79: the class is looked for only while the one-shot diagnostic still wants a list (a call into the game and a
        // new game string for every element of every walk, for good, after its one block was written)
        if (LtDiag.Wanted && e.ClassListContains("olr-lt-list")) LtDiag.Notice(e);
        // 0.7.29: menudiag's automatic dumps (29 KB a session) retired; any role asks Dump.cs instead.
        // 0.7.59: a type check, not a reflection name lookup per element
        var st = e.TryCast<StreamedTable>();
        bool streamed = st != null;
        if (streamed) { TableHeads.Notice(e); CellColour.Track(st); }
        if (Found.Count >= 40 || _lines >= MaxLines) return;
        var g = e.TryCast<ScalableBindableGridLayoutElement>();
        if (g != null)
        {
            string set = null;
            try { set = g.m_gridCompositionSet?.name; } catch { }
            Found.Add($"grid {set ?? "?"} #{e.name} {Size(e)}");
            return;
        }
        string type = streamed ? "StreamedTable" : "?";
        bool table = streamed || nm.IndexOf("table", StringComparison.OrdinalIgnoreCase) >= 0;
        if (!table) return;
        var r = e.layout;
        if (float.IsNaN(r.width) || r.width < 400 || r.height < 150) return;
        Found.Add($"{type} #{nm} {Size(e)}");
    }

    private static string Size(VisualElement e)
    {
        var r = e.worldBound;
        return float.IsNaN(r.width) ? "?" : $"{r.x:0},{r.y:0} {r.width:0}x{r.height:0}";
    }
}
