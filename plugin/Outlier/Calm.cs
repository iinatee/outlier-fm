using System;
using System.Collections.Generic;
using HarmonyLib;
using SI.Bindable;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// 0.7.64 (owner 23:58: "The competitions screen NEEDS to load quicker. It's unusable atm."; Gate 00:02: "pause
// Outlier's background reads while FM is filling a screen. Do that by default, not only on Competitions").
// B61's log (B61-2358) has Outlier's league read running exactly as the Competitions screen opened: 9,450
// requests to FM's binding system in about 40 frames ("league: read 450 players (9312/9450 answers) in 6292 ms",
// frames of "league 5.8" / "7.9" ms), then the squad read's 925. FM answers its own screen's bindings through the same
// system, so they queued behind Outlier's.
// Now, while FM fills a screen, the background reads (league, squad) send FM nothing new (what is already asked is
// still answered): from FM opening a screen or pop-up (FMNavigationManager.OnPanelOpened) or a new tab page (a page
// switch of at least 560x180) until 2.5 s after the last one, and while the Continue card is up. Each new screen
// starts its own 2.5 s; anything else that extends a pause (the Continue card's start and close) does so to at most
// 8 s from the pause's start. So a read waits only while the player opens screens less than 2.5 s apart or a Continue
// runs (B61: 51 screens in the session), and its clocks wait with it, so nothing times out. Not paused: the reads
// Outlier makes for what is on screen (staff, finance, competition colours, hover card).
internal static class Calm
{
    private const float HoldFor = 2.5f, Cap = 8f;
    private static float _until = -1f, _since = -1f, _lastOpen = -1f, _quietFrom = -1f;
    private static bool _quietTold;
    private static string _why = "";
    private static int _notes;

    // FM starts filling a screen. fresh: a new run (the cap counts from here).
    public static void Screen(string why, bool fresh = false)
    {
        float now = Time.realtimeSinceStartup;
        _lastOpen = now;
        if (fresh || now >= _until) { _since = now; _why = why; }
        _until = Math.Min(Math.Max(_until, now + HoldFor), _since + Cap);
    }

    // Each frame while a known fill is under way (the Continue card is up); not capped: FM is working, not the player
    // clicking about, and the card's own tables are what is being filled.
    public static void Hold(string why)
    {
        float now = Time.realtimeSinceStartup;
        if (now >= _until) { _since = now; _why = why; }
        _heldAt = now;
        _until = Math.Max(_until, now + HoldFor);
        _since = Math.Max(_since, now - Cap + HoldFor);   // the run's cap starts again once the card is down
    }

    public static bool Busy => Time.realtimeSinceStartup < _until;

    // For the reads that go by their own pace (ReadPace): seconds since FM opened a screen, and whether the Continue card is up
    public static float SinceOpen => _lastOpen < 0f ? 1000f : Time.realtimeSinceStartup - _lastOpen;
    public static bool Card => Time.realtimeSinceStartup - _heldAt < 0.5f;
    private static float _heldAt = -100f;
    public static string Why => _why;

    // 0.7.65 (Gate on B63 and B64: the first league read after a load began 2.5 s after the Portal opened, which FM was
    // still filling): a read may ask for a longer quiet, in seconds since the last screen opened. It is kept for at most
    // 20 s from the read's first wait, so a player who keeps opening screens still gets the read.
    public static bool MayRead(string who, float quiet)
    {
        if (!MayRead(who)) return false;
        if (quiet <= 0f || _lastOpen < 0f) return true;
        float now = Time.realtimeSinceStartup;
        if (now >= _lastOpen + quiet) { _quietFrom = -1f; return true; }
        if (_quietFrom < 0f) _quietFrom = now;
        if (now - _quietFrom > 20f) return true;
        if (!_quietTold && _notes < 4)
        {
            _quietTold = true;
            _notes++;
            Out.Line($"calm: {who} read waits until no screen has opened for {quiet:0} s (first read after the save loads; last: {_why})");
        }
        return false;
    }

    // A background read about to send FM more: false while FM fills a screen (said once per run in the log, 4 times).
    // 0.7.76: when the reader or the reason changes, else once a minute (Hold moves _since on every frame of a long
    // hold, which would spend all 4 notes in 3 frames)
    private static float _toldClock = -100f;
    private static string _toldWho = "", _toldWhy = "";
    public static bool MayRead(string who)
    {
        float now = Time.realtimeSinceStartup;
        if (!Busy) { Waits.Remove(who); return true; }
        if (Overdue(who, now)) return true;
        if ((_toldWho != who || _toldWhy != _why || now - _toldClock >= 60f) && _notes < 4)
        {
            _toldWho = who;
            _toldWhy = _why;
            _toldClock = now;
            _notes++;
            Out.Line($"calm: {who} read waits while FM fills a screen ({_why}); {Fm.InFlight} asks of the last 10 s still with FM");
        }
        return false;
    }

    // 0.7.76 (owner 18 Dec, "The analysis didn't load yesterday; regardless of how much time the game was loaded
    // for"): on 17 Dec a Continue card that was never seen to close (ProcTime) held every read for the whole session.
    // Whatever holds them, a read is now never kept waiting more than MaxWait in a row: it then goes ahead for Pass
    // (time to send what it has to send; the league read needs ~40 frames), said in the log. A pause shorter than
    // that (screens, a Continue) is unchanged. A wait ends when the read is let through or stops asking (2 s).
    private const float MaxWait = 45f, Pass = 30f;
    private sealed class Wait { public float From, Last, PassUntil = -1f; }
    private static readonly Dictionary<string, Wait> Waits = new();
    private static int _overNotes;

    private static bool Overdue(string who, float now)
    {
        if (!Waits.TryGetValue(who, out var w)) { Waits[who] = new Wait { From = now, Last = now }; return false; }
        if (now < w.PassUntil) { w.Last = now; return true; }
        if (now - w.Last > 2f) { w.From = now; w.PassUntil = -1f; }   // it had stopped asking: a new wait
        w.Last = now;
        if (now - w.From < MaxWait) return false;
        w.PassUntil = now + Pass;
        w.From = now + Pass;   // after the pass, a fresh MaxWait before the next one
        if (_overNotes++ < 4) Out.Line($"calm: {who} read goes ahead after {MaxWait:0} s of waiting (still held by: {_why}); it may send FM its asks for the next {Pass:0} s");
        return true;
    }
}

// 0.7.64 (Gate 00:02): how long FM takes to fill a screen, and what Outlier was doing meanwhile. One "screenfill:" line
// per screen (3 a session, and 3 more for Competitions screens): ms from the screen opening until each of its tables or lists had its first row with text
// and every row with text, Outlier's own frame time meanwhile (most expensive parts), and Outlier's reads in flight
// when it opened. FM's tables are caught as FM binds them (StreamedListView.BindToData), so nothing walks the screen.
internal static class ScreenTime
{
    private sealed class T { public TableFill F; public float First = -1f, Full = -1f; }
    private static VisualElement _root;
    private static string _name = "", _via = "", _atOpen = "";
    private static float _t0, _next, _end, _ours, _oursMax;
    private static bool _attached, _pending;
    private static int _turn;
    private static string _oursMaxPart = "";
    private static readonly List<T> Tables = new();
    private static readonly Queue<(StreamedListView L, float At)> Recent = new();
    // log budget: 3 lines for screens in general, 3 more kept for the Competitions screens (Gate's ask)
    private static int _lines, _compLines;
    private const int MaxLines = 3, MaxComp = 3;

    public static void Install(Harmony h)
    {
        try
        {
            h.Patch(AccessTools.Method(typeof(StreamedListView), nameof(StreamedListView.BindToData)),
                postfix: new HarmonyMethod(typeof(ScreenTime), nameof(BindPostfix)));
        }
        catch (Exception e) { Out.Line("screenfill: FM's table binding not watched: " + e.Message); }
    }

    private static void BindPostfix(StreamedListView __instance)
    {
        try
        {
            try { CompPage.Bound(__instance); } catch { }
            try { Fade.Bound(__instance); } catch { }   // 0.10.17
            try { TableRows.Bound(__instance); } catch { }   // after 0.32
            try { FinanceWages.Bound(__instance); } catch { }   // 0.10.15
            try { SearchGroups.Bound(__instance); } catch { }   // after 0.60: who doesn't fit the attribute groups of a search
            float now = Time.realtimeSinceStartup;
            if (_root != null) { Adopt(__instance, now); return; }
            // bound before the screen's open is announced: kept for a moment
            Recent.Enqueue((__instance, now));
            while (Recent.Count > 64 || Recent.Count > 0 && now - Recent.Peek().At > 1f) Recent.Dequeue();
        }
        catch { }
    }

    // From Fade's panel hook (screens, pop-ups) and its tab switch hook (a new large page).
    public static void Opened(VisualElement root, string via)
    {
        if (root == null || MatchMode.Live) return;
        try { if (ProcTime.IsCard(root) || ProcTime.Contains(root)) return; } catch { }   // the Continue card has its own line
        float now = Time.realtimeSinceStartup;
        Calm.Screen($"{via} #{root.name}", true);
        Census.Soon();   // 0.10.15
        RatingInk.Opened(root);
        if (_root != null) Finish(now, "another screen opened");
        if (_lines >= MaxLines && _compLines >= MaxComp) return;
        _root = root; _name = root.name ?? ""; _via = via; _t0 = now; _next = 0; _end = now + 6f; _attached = false;
        _ours = 0; _oursMax = 0; _oursMaxPart = ""; _pending = false;
        Tables.Clear();
        _atOpen = $"{Fm.InFlight} asks with FM (league {League.State}, squad {Squad.State})";
        foreach (var (l, at) in Recent) Adopt(l, now);
        Recent.Clear();
    }

    private static void Adopt(StreamedListView l, float now)
    {
        if (l == null || Tables.Count >= 16) return;
        foreach (var t in Tables) if (t.F.T.Pointer == l.Pointer) return;
        // under the screen being timed (or in it before FM put it on the panel)
        bool under = false;
        int up = 0;
        for (var a = l.hierarchy.parent; a != null && up < 80; a = a.hierarchy.parent, up++)
            if (a.Pointer == _root.Pointer) { under = true; break; }
        if (!under) return;
        Tables.Add(new T { F = new TableFill(l) });
    }

    public static void Tick(float now)
    {
        if (_root == null) return;
        float ms = Perf.LastFrameMs;
        _ours += ms;
        if (ms > _oursMax) { _oursMax = ms; _oursMaxPart = Perf.LastFramePart; }
        // every 50 ms, or every frame while a count ran out of its time (rows not yet looked at)
        if (now < _next && !_pending) return;
        _next = now + 0.05f;
        // (FM may announce a screen a moment before it is on the panel)
        if (_root.panel == null) { if (_attached || now - _t0 > 1f) Finish(now, "the screen closed"); return; }
        _attached = true;
        bool all = Tables.Count > 0;
        _pending = false;
        // all tables' counts share 0.3 ms a frame, starting with a different table each time
        long until = TableFill.Budget(0.3);
        int n = Tables.Count;
        _turn = (_turn + 1) % Math.Max(1, n);
        for (int k = 0; k < n; k++)
        {
            var t = Tables[(_turn + k) % n];
            if (t.Full >= 0) continue;
            if (!t.F.Count(until)) { all = false; continue; }
            if (t.First < 0 && t.F.WithText > 0) t.First = now;
            if (t.F.Whole && t.F.Rows > 0 && t.F.WithText >= t.F.Rows) t.Full = now;
            else all = false;
            if (!t.F.Whole) _pending = true;
        }
        if (all && now - _t0 > 1f || now >= _end) Finish(now, null);
    }

    private static void Finish(float now, string why)
    {
        var root = _root;
        _root = null;
        if (root == null) return;
        bool comp = _name.IndexOf("ompetition", StringComparison.Ordinal) >= 0;
        if (!comp) foreach (var t in Tables) if (Under(t.F.T, "ompetition")) { comp = true; break; }
        if (comp ? _compLines++ >= MaxComp : _lines++ >= MaxLines) return;
        int ms(float t) => t < 0 ? -1 : (int)((t - _t0) * 1000);
        var parts = new List<string>();
        foreach (var t in Tables)
        {
            string name = Title(t.F.T);
            parts.Add($"{name} {t.F.Rows} rows: first {(t.First < 0 ? "never" : ms(t.First).ToString())}, all {(t.Full < 0 ? "not by the end" : ms(t.Full).ToString())}");
        }
        string tables = Tables.Count == 0 ? "no FM tables bound" : $"{Tables.Count} tables: " + string.Join(" | ", parts);
        if (tables.Length > 240) tables = tables.Substring(0, 240) + " …";   // log budget: a line stays under ~500 bytes
        Out.Line($"screenfill: #{_name} ({_via}): {tables}; Outlier {_ours:0} ms in {ms(now)} ms (worst frame {_oursMax:0.0}{(_oursMaxPart.Length > 0 ? ": " + _oursMaxPart : "")}); at open {_atOpen}; reads {(Calm.Busy ? "paused" : "running")}{(why != null ? "; ended: " + why : "")}");
    }

    private static bool Under(VisualElement e, string part)
    {
        try
        {
            int up = 0;
            for (var a = e; a != null && up < 40; a = a.hierarchy.parent, up++)
                if (a.name != null && a.name.IndexOf(part, StringComparison.Ordinal) >= 0) return true;
        }
        catch { }
        return false;
    }

    // The table's tile title (FM's #title-text in the nearest tile), else the nearest named ancestor.
    private static string Title(VisualElement e)
    {
        try
        {
            int up = 0;
            for (var a = e; a != null && up < 14; a = a.hierarchy.parent, up++)
            {
                if (a.name == "layout-tile-base-container")
                {
                    var t = a.Q("title-text", (string)null)?.TryCast<TextElement>();
                    var s = t != null ? Fm.Text(t.text ?? "").Trim() : "";
                    if (s.Length > 0) return "'" + (s.Length > 30 ? s.Substring(0, 30) : s) + "'";
                    break;
                }
            }
            up = 0;
            for (var a = e; a != null && up < 8; a = a.hierarchy.parent, up++)
                if (!string.IsNullOrEmpty(a.name) && !a.name.StartsWith("unity-", StringComparison.Ordinal)) return "#" + a.name;
        }
        catch { }
        return "#?";
    }
}
