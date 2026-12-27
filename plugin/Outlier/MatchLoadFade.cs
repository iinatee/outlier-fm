using System;
using System.Collections.Generic;
using System.Text;
using FM.Match;
using HarmonyLib;
using SI.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// A1214-L23 (Nathan 19:56: "Have the match day loading screen fade out rather than getting smaller and disappearing
// instantly"; 20:59 on 0.7.60's fade: "Nope").
// What 0.7.60 got wrong (B58 log): its fade ran (250 ms by the clock), but the box had already shrunk and the fade fell
// into the match's load hitches (100-350 ms frames), so it showed as a cut. Why it shrinks: FM's match screen runs at
// the match UI scale (B58: the panel is 3237 units wide in the match, 2258 in the game world), and Look's backdrop and
// FM's 672 px card are fixed sizes in panel units, so when FM switches scale under the box it drops to ~70% of the
// screen. 0.7.61:
// - the box holds its size: when its panel's scale changes (PanelSettings.ApplyPanelSettings, the same frame, before
//   layout; checked again each frame) the box is scaled by old/new about its centre, so it covers what it covered;
// - the hide is FM's own animation, always animated (an instant hide is replayed animated), 450 ms, opacity only (any
//   scale or slide FM's targets carry is removed), and paced by frames: each step of FM's animator counts 33 ms at most,
//   so a hitch can't jump it to the end (a slow frame still shows one fade step);
// - when FM's animation has no fading target, the box's own opacity follows FM's progress;
// - a short trace ("mload:") from show to gone: the box's size and scale whenever they change, whether something else
//   is drawn over it, one line of fade frames (time, frame length, FM's progress, opacity), plus a layout dump of the
//   box (mload-box, mload-hide), so a further fix needs no guessing. Every line kind has its own cap, so the
//   loading-screen open/close lines can't use up the match load's lines (0.7.60's play log did), and the whole
//   module stays a few KB of the 50 KB session log.
internal static class MatchLoadFade
{
    private const int FadeMs = 450;
    private const long MaxStepMs = 33;
    private const int NoteCap = 60, OpenCloseCap = 12;   // whole session (a few match loads), inside the log budget
    private const int TraceCap = 48, BoxTraceCap = 16;   // change lines: whole session, and per box
    private const int SampleCap = 60;                    // fade frames on the box's one line

    private static VisualElement _box, _fadeEl;
    private static IntPtr _boxPtr, _panelPtr, _settingsPtr, _animPtr;
    private static PanelSettings _settings;
    private static float _rs0, _applied = 1f;
    private static PanelAnimator _hiding;
    private static float _shownAt, _hideAt, _doneAt, _coverAt;
    private static bool _reenter, _ownOpacity, _hideDone, _dumped, _covered;
    private static int _steps, _clamped, _traceLines, _boxTrace, _notes, _ocNotes, _samples;
    private static readonly StringBuilder Frames = new();
    private static bool _framesLogged;
    private static IntPtr _playPtr;   // the Play call being handled, and whether its panel is the match loading box
    private static bool _playMl;
    private static long _maxDelta;
    private static int _wasMs;
    private static IntPtr _leftAtZero;   // a box root Outlier left at opacity 0 (cleared at its next show)
    private static string _last = "", _coverWhat = "";

    public static void Install(Harmony h)
    {
        try
        {
            h.Patch(AccessTools.Method(typeof(PanelAnimator), nameof(PanelAnimator.Play)),
                prefix: new HarmonyMethod(typeof(MatchLoadFade), nameof(PlayPrefix)),
                postfix: new HarmonyMethod(typeof(MatchLoadFade), nameof(PlayPostfix)));
            h.Patch(AccessTools.Method(typeof(PanelAnimator), nameof(PanelAnimator.Advance)),
                prefix: new HarmonyMethod(typeof(MatchLoadFade), nameof(AdvancePrefix)));
            Out.Line($"mload: watching FM's panel animations (the match loading box fades out over {FadeMs} ms, paced by frames)");
        }
        catch (Exception e) { Out.Line("mload: could not hook FM's panel animator, FM's own close stays: " + e.Message); }
        try
        {
            h.Patch(AccessTools.Method(typeof(PanelSettings), nameof(PanelSettings.ApplyPanelSettings)),
                postfix: new HarmonyMethod(typeof(MatchLoadFade), nameof(SettingsPostfix)));
            Out.Line("mload: watching the UI scale (the box keeps its size when FM switches to the match's UI scale)");
        }
        catch (Exception e) { Out.Line("mload: could not watch the panel scale, checked each frame instead: " + e.Message); }
        // log only: when FM opens and closes its loading screens
        try
        {
            h.Patch(AccessTools.Method(typeof(FM.UI.LoadingScreen), nameof(FM.UI.LoadingScreen.OpenScreen)),
                prefix: new HarmonyMethod(typeof(MatchLoadFade), nameof(OpenPrefix)));
            h.Patch(AccessTools.Method(typeof(FM.UI.LoadingScreen), nameof(FM.UI.LoadingScreen.CloseScreen)),
                prefix: new HarmonyMethod(typeof(MatchLoadFade), nameof(ClosePrefix)));
            h.Patch(AccessTools.Method(typeof(MatchPlaybackController), nameof(MatchPlaybackController.CloseLoadingScreen)),
                prefix: new HarmonyMethod(typeof(MatchLoadFade), nameof(MatchClosePrefix)));
        }
        catch (Exception e) { Out.Line("mload: loading screen open/close not logged: " + e.Message); }
    }

    private static void Note(string s) { if (_notes++ < NoteCap) Out.Line(s); }
    private static float Now => Time.realtimeSinceStartup;
    private static string Since() => _box == null ? "no box yet" : $"+{(Now - _shownAt) * 1000f:0} ms";

    private static void OcNote(string s) { if (_ocNotes++ < OpenCloseCap) Out.Line(s); }
    private static float _loadOpenAt = -1f;   // 0.7.78: when the loading screen now up opened outside a match
    internal static bool Loading => _loadOpenAt >= 0f && Now - _loadOpenAt < 180f;   // 0.10.14: the league read waits for it
    private static void OpenPrefix()
    {
        try { OcNote($"mload: FM opens a loading screen ({Since()})"); } catch { }
        // only while FM's match start is watched: without it a match's loading screen would pass for a save loading
        try { if (MatchMode.Hooked && !MatchMode.Live && _loadOpenAt < 0f) _loadOpenAt = Now; } catch { }
    }
    private static void ClosePrefix()
    {
        try { OcNote($"mload: FM closes a loading screen ({Since()})"); } catch { }
        try { Launch.LoadingClosed(); } catch { }   // 0.10.9: the first one is the start menu coming up
        // 0.7.78 (code sweep 18 Dec): a loading screen that closes outside a match, and not just after one, ends a save
        // loading (or the way back to the start screen): what Outlier read from the last save goes, and is read again.
        // (FM's loading screen also opens round a match: it closes once the match is on, and again as it ends.)
        float opened = _loadOpenAt;
        _loadOpenAt = -1f;
        try
        {
            // 0.7.84 (review): the clubs' figures go with any loading screen outside a match (a save loaded within a minute
            // of a match's end skips the rest, and the test saves share the Roda save's league and team names)
            if (opened >= 0f && !MatchMode.Live)
            {
                KeyFindings.DropLeague("FM closed a loading screen");
                Youth.Stale("FM closed a loading screen");   // 0.7.85 (second review): never the last save's youth players
            }
            if (opened >= 0f && !MatchMode.Live) Calm.Screen("the loading screen's close");   // 0.10.14: the page under it is filled now
            if (opened < 0f || MatchMode.Live || Now - MatchMode.EndedAt < 60f) return;
            League.NewSave(opened);
            Squad.NewSave(opened);
            PrefReturn.NewSave(); HomeTurn.NewSave(); PageStay.NewSave(); PagePicture.NewSave(); PageMove.NewSave(); OpenWait.End(); Beneath.NewSave();   // 0.14
            Loans.NewSave();
            Staff.NewSave();
            Youth.NewSave();
            Contracts.NewSave();
            TransferHistory.NewSave();
            ClubOurs.NewSave(); TeamHeat.NewSave(); LastMatchOpen.NewSave(); ClubPage.NewSave(); ClubHistory.NewSave(); SaveCheck.NewSave(); RecruitPages.NewSave(); FeedbackPage.NewSave();   // 0.10.15
            ManagerPage.NewSave();   // 0.10.15
            RecruitData.NewSave();   // 0.10.15
            FinanceWages.NewSave();   // 0.10.15
            Negotiation.NewSave();
            Menus.NewSave();
            CompPage.NewSave();
            TacticCheck.NewSave(); TacticStars.NewSave();   // 0.10.21, after 0.30
            OppReport.NewSave(); CompSite.NewSave(); CompTable.NewSave(); CompStats.NewSave(); ContinueCard.NewSave(); HomeSite.NewSave(); FixtureOpen.NewSave(); StartKeep.NewSave(); MatchDay.NewSave(); PressPage.NewSave(); MatchNow.NewSave(); MatchShape.NewSave(); MatchTool.NewSave();
            OppShape.NewSave();   // 0.10.23
            Marks.NewSave();   // 0.12
            RailRead.NewSave();   // 0.14
            PitchNames.NewSave();   // 0.10.23
            InstructionData.NewSave(); TeamFigures.NewSave(); TacticSetup.NewSave(); StaffDuties.NewSave(); CardCancel.NewSave(); RoleMap.NewSave(); PickPlayer.NewSave(); EditSearch.NewSave();
            SetPieceNames.NewSave();
            PitchPlaces.NewSave();   // 0.32
            PitchStill.NewSave();   // 0.15
            Faces.NewSave(opened);
        }
        catch (Exception e) { OcNote("mload: after the loading screen: " + Hover.FirstLine(e.Message)); }
    }
    private static void MatchClosePrefix() { try { Note($"mload: the match asks to close its loading screen ({Since()})"); } catch { } }

    // The match loading box: FM's LoadMatchProgressPanel (Look's backdrop .olr-mload-bg inside). Looked at afresh on
    // every show and hide (FM may reuse a panel for other content, so an answer is never kept); the postfix reuses the
    // prefix's answer for the same call. Panels show and hide on screen changes only, so this is not per-frame work.
    private static bool IsMatchLoading(PanelAnimator a, VisualElement root)
    {
        if (root == null) return false;
        if (a.Pointer == _playPtr) return _playMl;
        bool ml = false;
        for (var e = root; e != null && !ml; e = e.hierarchy.parent)
            if ((e.name ?? "").Contains("LoadMatchProgress")) ml = true;
        if (!ml) { try { ml = root.Q("LoadMatchProgressPanel", (string)null) != null; } catch { } }
        if (!ml) { try { ml = root.Q(null, "olr-mload-bg") != null; } catch { } }
        _playPtr = a.Pointer; _playMl = ml;
        return ml;
    }

    private static bool PlayPrefix(PanelAnimator __instance, PanelAnimationDirection direction, bool animate)
    {
        if (_reenter) return true;
        try
        {
            var root = __instance.m_root;
            _playPtr = IntPtr.Zero;   // a new call: look afresh
            if (!IsMatchLoading(__instance, root)) return ProcTime.PlayPrefix(__instance, direction, animate);   // A1214-L22: the Continue card
            Note($"mload: FM plays {direction} on the match loading box #{root.name} [{Fm.Cls(root)}] (animate {animate}, {__instance.m_durationMs} ms, {Since()})");
            if (direction == PanelAnimationDirection.Hide && !animate)
            {
                // FM's instant hide, replayed animated (the fade below)
                _reenter = true;
                try { __instance.Play(direction, true); }
                finally { _reenter = false; }
                Note("mload: FM's instant hide replayed as an animated one");
                return false;
            }
        }
        catch (Exception e) { Note("mload: " + e.Message); _reenter = false; }
        return true;
    }

    private static void PlayPostfix(PanelAnimator __instance, PanelAnimationDirection direction)
    {
        if (_reenter) return;   // the replayed hide: handled once, by the outer call
        try
        {
            var root = __instance.m_root;
            bool ml = IsMatchLoading(__instance, root);
            _playPtr = IntPtr.Zero;
            if (!ml) { ProcTime.PlayPostfix(__instance, direction); return; }
            if (direction == PanelAnimationDirection.Show) BeginBox(root);
            else StartHide(__instance);
        }
        catch (Exception e) { Note("mload: " + e.Message); }
    }

    // FM's animator steps by the time since its last tick; on the box's hide, a step counts MaxStepMs at most.
    private static bool AdvancePrefix(PanelAnimator __instance, long deltaMs)
    {
        if (ProcTime.OwnsAnim(__instance)) return ProcTime.AdvancePrefix(__instance, deltaMs);   // A1214-L22: the Continue card's hide
        if (_reenter || _animPtr == IntPtr.Zero) return true;
        try
        {
            if (__instance.Pointer != _animPtr) return true;
            _steps++;
            if (deltaMs > _maxDelta) _maxDelta = deltaMs;
            if (deltaMs <= MaxStepMs) return true;
            _clamped++;
            _reenter = true;
            try { __instance.Advance(MaxStepMs); }
            finally { _reenter = false; }
            return false;
        }
        catch { _reenter = false; return true; }
    }

    // Unity re-resolves each panel's scale here, before its layout: the box is held at its size in the same frame.
    private static void SettingsPostfix(PanelSettings __instance)
    {
        if (_box == null || _settingsPtr == IntPtr.Zero) return;
        try
        {
            if (__instance.Pointer != _settingsPtr) return;
            Hold(__instance.m_ResolvedScale, "scale update");
        }
        catch { }
    }

    private static void BeginBox(VisualElement root)
    {
        if (_box != null && _box.Pointer == root.Pointer && _hiding == null) { Note("mload: the box is shown again"); return; }
        if (_box != null) EndBox("a new match loading box");
        _box = root; _boxPtr = root.Pointer;
        _shownAt = Now; _hideAt = 0; _doneAt = 0; _coverAt = 0;
        _settings = null; _settingsPtr = _panelPtr = _animPtr = IntPtr.Zero;
        _rs0 = 0; _applied = 1f; _hiding = null; _fadeEl = null;
        _ownOpacity = _hideDone = _dumped = _covered = _framesLogged = false;
        _last = ""; _coverWhat = ""; _boxTrace = 0; _samples = 0; Frames.Clear();
        try
        {
            root.style.scale = new StyleScale(StyleKeyword.Null);
            if (_leftAtZero == root.Pointer) { root.style.opacity = StyleKeyword.Null; _leftAtZero = IntPtr.Zero; }
        }
        catch { }
        ReadSettings();
        Note($"mload: match loading box shown: #{root.name}, its panel at {(_rs0 > 0 ? (1f / _rs0).ToString("0.###") : "?")} screen px per unit ({(_settings != null ? _settings.name : "panel not known yet")})");
        Layers("at show");
    }

    // The box's panel settings; the scale it showed at is the one it keeps.
    private static bool ReadSettings()
    {
        try
        {
            var p = _box?.panel;
            if (p == null) return false;
            var ps = p.TryCast<RuntimePanel>()?.panelSettings;
            if (ps == null) return false;
            _panelPtr = p.Pointer;
            _settings = ps; _settingsPtr = ps.Pointer;
            if (_rs0 <= 0f) _rs0 = ps.m_ResolvedScale;
            return true;
        }
        catch { return false; }
    }

    // FM's UI scale changed under the box: scale it by old/new about its centre so it covers what it covered.
    private static void Hold(float rs, string via)
    {
        if (_box == null || _rs0 <= 0f || !(rs > 0f)) return;
        float f = rs / _rs0;
        if (Math.Abs(f - 1f) < 0.005f) f = 1f;
        if (Math.Abs(f - _applied) < 0.001f) return;
        _box.style.scale = f == 1f ? new StyleScale(StyleKeyword.Null) : new StyleScale(new UnityEngine.UIElements.Scale(new Vector3(f, f, 1f)));
        Note($"mload: FM's UI scale changed under the box ({1f / _rs0:0.###} -> {1f / rs:0.###} screen px per unit, seen at the {via}, {Since()}); the box is held at its size: scale {f:0.###}");
        _applied = f;
    }

    private static void StartHide(PanelAnimator a)
    {
        if (_hiding != null && _hiding.Pointer == a.Pointer) return;
        var root = a.m_root;
        if (_box == null || _box.Pointer != root.Pointer) BeginBox(root);
        _hiding = a; _animPtr = a.Pointer; _hideAt = Now;
        _steps = _clamped = 0; _maxDelta = 0;
        int was = a.m_durationMs;
        _wasMs = was;
        if (a.m_durationMs < FadeMs) a.m_durationMs = FadeMs;
        int targets = 0, fading = 0;
        var names = new StringBuilder();
        try
        {
            var ts = a.m_targets;
            if (ts != null)
                for (int i = 0; i < ts.Count; i++)
                {
                    var t = ts[i];
                    if (t == null) continue;
                    targets++;
                    bool op = false;
                    try { op = t.Track != null && t.Track.Opacity.HasValue; } catch { }
                    if (op) { fading++; _fadeEl ??= t.Element; }
                    try { if (t.Element != null && t.Element.Pointer == _boxPtr && t.Track != null && t.Track.Scale.HasValue) names.Append(" (FM scales the box itself)"); } catch { }
                    // opacity only: whatever scale or slide FM's hide carries stays at its start
                    try { t.ToScale = t.FromScale; t.ToTranslate = t.FromTranslate; } catch { }
                    if (names.Length < 160) names.Append(names.Length > 0 ? ", " : "").Append('#').Append(t.Element?.name ?? "").Append(op ? $" {t.FromOpacity:0.##}->{t.ToOpacity:0.##}" : " no fade");
                }
        }
        catch (Exception e) { names.Append("(targets unreadable: " + e.Message + ")"); }
        _ownOpacity = fading == 0;
        if (_ownOpacity) _fadeEl = _box;
        Note($"mload: FM hides the box ({Since()}): fade {a.m_durationMs} ms (FM's {was}), {targets} targets [{names}]{(_ownOpacity ? "; none fades, so the box's own opacity follows FM's progress" : "")}; animating {a.IsActive}; each step at most {MaxStepMs} ms");
        Layers("at hide");
        Dump.Now("mload-hide", root);
    }

    // Where nothing of FM's fades the box, it follows FM's progress: in every frame
    internal static bool Moving => _ownOpacity && _box != null && _hiding != null && !_hideDone;
    internal static void Between() { try { if (_box.panel != null) Follows(); } catch (Exception e) { Note("mload: " + e.Message); EndBox("error"); } }
    private static void Follows()
    {
        if (!_ownOpacity) return;
        int dur = _hiding.m_durationMs;
        float t = dur > 0 ? Math.Clamp(_hiding.m_elapsedMs / (float)dur, 0f, 1f) : 1f;
        _box.style.opacity = 1f - t * t * (3f - 2f * t);
    }

    public static void Tick(float now)
    {
        if (_box == null) return;
        try
        {
            var p = _box.panel;
            if (p == null) { EndBox("FM took it off the screen"); return; }
            if (p.Pointer != _panelPtr)
            {
                bool first = _panelPtr == IntPtr.Zero;
                if (ReadSettings() && !first) Note($"mload: the box moved to another panel ({_settings.name}, {Since()})");
            }
            if (_settings != null) Hold(_settings.m_ResolvedScale, "frame check");
            if (!_dumped && _box.layout.width > 0f) { _dumped = true; Dump.Now("mload-box", _box); }
            Cover(now);
            if (_hiding != null)
            {
                Follows();
                if (!_hideDone && !_hiding.IsActive)
                {
                    _hideDone = true; _doneAt = now;
                    Note($"mload: FM's fade done after {(now - _hideAt) * 1000f:0} ms: {_steps} steps, {_clamped} slow frames held to {MaxStepMs} ms (slowest {_maxDelta} ms)");
                    LogFrames();
                }
            }
            Trace(now);
            if (_hideDone && now - _doneAt > 2f) EndBox("hidden by FM, still attached 2 s on");
            else if (_hiding != null && now - _hideAt > 10f) EndBox("10 s after FM's hide");
            else if (_hiding == null && now - _shownAt > 600f) EndBox("shown 10 minutes");
        }
        catch (Exception e) { Note("mload: " + e.Message); EndBox("error"); }
    }

    // From show to gone: a line whenever the box's size, scale, display or cover changes (capped per box and per session;
    // opacity only as "not opaque", so FM's fade-in can't use the lines up), and from FM's hide one sample per frame:
    // ms since the hide / frame ms : FM's elapsed ms : opacity (C = something drawn over the box), logged as one line.
    private static void Trace(float now)
    {
        var rs = _box.resolvedStyle;
        if (_hiding != null && !_framesLogged && _samples < SampleCap)
        {
            float fo = _fadeEl != null && _fadeEl.panel != null ? _fadeEl.resolvedStyle.opacity : rs.opacity;
            _samples++;
            Frames.Append(' ').Append(((now - _hideAt) * 1000f).ToString("0")).Append('/')
                .Append((Time.unscaledDeltaTime * 1000f).ToString("0")).Append(':')
                .Append(_hiding.m_elapsedMs).Append(':').Append(fo.ToString("0.00"));
            if (_covered) Frames.Append('C');
        }
        if (_traceLines >= TraceCap || _boxTrace >= BoxTraceCap) return;
        var wb = _box.worldBound;
        float px = _settings != null && _settings.m_ResolvedScale > 0f ? 1f / _settings.m_ResolvedScale : 0f;
        string key = $"{(rs.display == DisplayStyle.None ? "display none, " : "")}{(rs.visibility == Visibility.Hidden ? "hidden, " : "")}{(rs.opacity < 0.995f ? "not opaque, " : "")}scale {_applied:0.###} at {px:0.###} px/unit, box {wb.x:0},{wb.y:0} {wb.width:0}x{wb.height:0}, {(_hiding == null ? "shown" : _hideDone ? "hide done" : "hiding")}{(_covered ? ", COVERED by " + _coverWhat : "")}";
        if (key == _last) return;
        _last = key;
        _traceLines++; _boxTrace++;
        Out.Line($"mload: {Since()}, frame {Time.unscaledDeltaTime * 1000f:0} ms: {key}");
    }

    private static void LogFrames()
    {
        if (_framesLogged || _samples == 0) return;
        _framesLogged = true;
        Note($"mload: fade frames (ms since FM's hide/frame ms:FM's elapsed ms:opacity):{Frames}{(_samples >= SampleCap ? " (first " + SampleCap + ")" : "")}");
    }

    // Ten times a second: is something else drawn over the box's centre (later in the same panel)? Logged, not changed.
    private static void Cover(float now)
    {
        if (now < _coverAt) return;
        _coverAt = now + 0.1f;
        bool was = _covered;
        _covered = false;
        var wb = _box.worldBound;
        if (!(wb.width > 1f)) return;
        var top = _box.panel.Pick(new Vector2(wb.x + wb.width * 0.5f, wb.y + wb.height * 0.5f));
        if (top == null) return;
        var mine = new HashSet<IntPtr>();
        for (var a = _box; a != null; a = a.hierarchy.parent) mine.Add(a.Pointer);
        if (mine.Contains(top.Pointer)) return;
        for (var b = top; b != null; b = b.hierarchy.parent)
        {
            var par = b.hierarchy.parent;
            if (par == null || !mine.Contains(par.Pointer)) continue;
            if (par.Pointer == _boxPtr) return;   // inside the box
            // par holds both: is b's branch after (drawn over) the box's?
            VisualElement boxBranch = _box;
            while (boxBranch.hierarchy.parent != null && boxBranch.hierarchy.parent.Pointer != par.Pointer) boxBranch = boxBranch.hierarchy.parent;
            int ib = par.hierarchy.IndexOf(boxBranch), it = par.hierarchy.IndexOf(b);
            if (it > ib)
            {
                _covered = true;
                _coverWhat = $"#{top.name} [{Fm.Cls(top)}] under #{b.name}";
                if (!was) Note($"mload: something is drawn over the box ({Since()}): #{top.name} [{Fm.Cls(top)}], branch #{b.name} [{Fm.Cls(b)}] after the box's #{boxBranch.name} in #{par.name}");
            }
            return;
        }
    }

    // Every UI panel, in draw order: its settings, scale, size and what sits on top at its centre.
    private static void Layers(string when)
    {
        try
        {
            var list = UIElementsRuntimeUtility.s_SortedPlayerPanels;
            if (list == null) return;
            var sb = new StringBuilder($"mload: panels {when} (draw order):");
            for (int i = 0; i < list.Count && i < 8; i++)
            {
                var bp = list[i];
                if (bp == null) continue;
                var ps = bp.TryCast<RuntimePanel>()?.panelSettings;
                var vt = bp.visualTree;
                var l = vt.layout;
                var top = bp.Pick(new Vector2(l.width * 0.5f, l.height * 0.5f));
                bool box = _box != null && _box.panel != null && _box.panel.Pointer == bp.Pointer;
                sb.Append($" [{(ps != null ? ps.name : "?")} order {(ps != null ? ps.sortingOrder : 0f):0} {(ps != null && ps.m_ResolvedScale > 0 ? 1f / ps.m_ResolvedScale : 0f):0.###} px/unit {l.width:0}x{l.height:0}{(box ? " BOX" : "")} centre #{top?.name ?? "-"}]");
            }
            Note(sb.ToString());
        }
        catch (Exception e) { Note("mload: panels unreadable: " + e.Message); }
    }

    private static void EndBox(string why)
    {
        if (_box == null) return;
        try
        {
            bool attached = _box.panel != null;
            LogFrames();
            Note($"mload: box done ({why}) {Since()}{(_hideAt > 0 ? $", {(Now - _hideAt) * 1000f:0} ms after FM's hide" : ", never hidden by FM")}");
            _box.style.scale = new StyleScale(StyleKeyword.Null);
            // the box's own opacity (set only when FM's hide had nothing fading) stays at 0 while it is still attached
            // (no flash back); cleared at its next show
            if (_ownOpacity && _hiding != null)
            {
                if (attached) _leftAtZero = _box.Pointer;
                else _box.style.opacity = StyleKeyword.Null;
            }
        }
        catch { }
        // FM's animator back to its own length for the next show
        try { if (_hiding != null && _wasMs > 0 && _hiding.m_durationMs != _wasMs && !_hiding.IsActive) _hiding.m_durationMs = _wasMs; } catch { }
        _box = null; _fadeEl = null; _hiding = null; _settings = null;
        _boxPtr = _panelPtr = _settingsPtr = _animPtr = IntPtr.Zero;
    }
}
