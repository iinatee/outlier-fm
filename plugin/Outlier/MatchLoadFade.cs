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
// - a short trace ("mload:") from show to gone: the box's size, scale, opacity, FM's progress, whether something else
//   is drawn over it, plus a layout dump of the box (mload-box, mload-hide), so a further fix needs no guessing.
internal static class MatchLoadFade
{
    private const int FadeMs = 450;
    private const long MaxStepMs = 33;
    private const int TraceCap = 120, NoteCap = 80;   // whole session (a few match loads), inside the log budget

    private static VisualElement _box, _fadeEl;
    private static IntPtr _boxPtr, _panelPtr, _settingsPtr, _animPtr;
    private static PanelSettings _settings;
    private static float _rs0, _applied = 1f;
    private static PanelAnimator _hiding;
    private static float _shownAt, _hideAt, _doneAt, _coverAt;
    private static bool _reenter, _ownOpacity, _hideDone, _dumped, _covered;
    private static int _steps, _clamped, _traceLines, _notes;
    private static long _maxDelta;
    private static int _wasMs;
    private static IntPtr _leftAtZero;   // a box root Outlier left at opacity 0 (cleared at its next show)
    private static string _last = "", _coverWhat = "";
    private static readonly Dictionary<IntPtr, (IntPtr Root, bool Ml)> Known = new();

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

    private static void OpenPrefix() { try { Note($"mload: FM opens a loading screen ({Since()})"); } catch { } }
    private static void ClosePrefix() { try { Note($"mload: FM closes a loading screen ({Since()})"); } catch { } }
    private static void MatchClosePrefix() { try { Note($"mload: the match asks to close its loading screen ({Since()})"); } catch { } }

    // The match loading box: FM's LoadMatchProgressPanel (Look's backdrop .olr-mload-bg inside). Known per animator and
    // its root (a reused address with another root is looked at afresh), so the subtree search runs once per panel,
    // not on every show and hide.
    private static bool IsMatchLoading(PanelAnimator a, VisualElement root)
    {
        if (root == null) return false;
        if (Known.TryGetValue(a.Pointer, out var k) && k.Root == root.Pointer) return k.Ml;
        bool ml = false;
        for (var e = root; e != null && !ml; e = e.hierarchy.parent)
            if ((e.name ?? "").Contains("LoadMatchProgress")) ml = true;
        if (!ml) { try { ml = root.Q("LoadMatchProgressPanel", (string)null) != null; } catch { } }
        if (!ml) { try { ml = root.Q(null, "olr-mload-bg") != null; } catch { } }
        if (Known.Count > 300) Known.Clear();
        Known[a.Pointer] = (root.Pointer, ml);
        return ml;
    }

    private static bool PlayPrefix(PanelAnimator __instance, PanelAnimationDirection direction, bool animate)
    {
        if (_reenter) return true;
        try
        {
            var root = __instance.m_root;
            if (!IsMatchLoading(__instance, root)) return true;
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
            if (!IsMatchLoading(__instance, root)) return;
            if (direction == PanelAnimationDirection.Show) BeginBox(root);
            else StartHide(__instance);
        }
        catch (Exception e) { Note("mload: " + e.Message); }
    }

    // FM's animator steps by the time since its last tick; on the box's hide, a step counts MaxStepMs at most.
    private static bool AdvancePrefix(PanelAnimator __instance, long deltaMs)
    {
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
        _ownOpacity = _hideDone = _dumped = _covered = false;
        _last = ""; _coverWhat = "";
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
        _box.style.scale = f == 1f ? new StyleScale(StyleKeyword.Null) : new StyleScale(new Scale(new Vector3(f, f, 1f)));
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
                int dur = _hiding.m_durationMs;
                float t = dur > 0 ? Math.Clamp(_hiding.m_elapsedMs / (float)dur, 0f, 1f) : 1f;
                if (_ownOpacity) _box.style.opacity = 1f - t * t * (3f - 2f * t);
                if (!_hideDone && !_hiding.IsActive)
                {
                    _hideDone = true; _doneAt = now;
                    Note($"mload: FM's fade done after {(now - _hideAt) * 1000f:0} ms: {_steps} steps, {_clamped} slow frames held to {MaxStepMs} ms (slowest {_maxDelta} ms)");
                }
            }
            Trace(now);
            if (_hideDone && now - _doneAt > 2f) EndBox("hidden by FM, still attached 2 s on");
            else if (_hiding != null && now - _hideAt > 10f) EndBox("10 s after FM's hide");
            else if (_hiding == null && now - _shownAt > 600f) EndBox("shown 10 minutes");
        }
        catch (Exception e) { Note("mload: " + e.Message); EndBox("error"); }
    }

    // Change-only trace from show to gone (capped): what Nathan sees, frame by frame.
    private static void Trace(float now)
    {
        if (_traceLines >= TraceCap) return;
        var rs = _box.resolvedStyle;
        var wb = _box.worldBound;
        float fo = _fadeEl != null && _fadeEl.panel != null ? _fadeEl.resolvedStyle.opacity : rs.opacity;
        string anim = _hiding == null ? "shown" : _hideDone ? "hide done" : $"hide {Math.Min(100, (int)(_hiding.m_elapsedMs * 10 / Math.Max(1, _hiding.m_durationMs)) * 10)}%";
        string key = $"disp {rs.display} vis {rs.visibility} op {rs.opacity:0.0} fade {fo:0.0} scale {_applied:0.###} at {(_settings != null ? 1f / _settings.m_ResolvedScale : 0f):0.###} px/unit box {wb.x:0},{wb.y:0} {wb.width:0}x{wb.height:0} {anim}{(_covered ? " COVERED by " + _coverWhat : "")}";
        if (key == _last) return;
        _last = key;
        _traceLines++;
        Out.Line($"mload: {Since()} frame {Time.unscaledDeltaTime * 1000f:0} ms: {key}");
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
