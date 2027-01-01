using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// The Data Hub's tab Over Time (OverRule has the why, OverPlan the drawing): the season's matches on one line with two times to hold against each other, and past seasons. It is made of what
// SeasonKeep has kept and nothing else: FM is asked nothing, so a Continue has nothing of this page to wait for. What is chosen stays as long as FM runs, for each save anew.
// The ends of a time are dragged along the line; everything under it follows. It stands over FM's part as CompStats' page does (HubOwn). Read only. [Views] OverTime. Log: "overtime:".
internal static class OverTime
{
    private const string Part = "overtime"; private const float Turn = 0.35f, Every = 0.3f; internal const int HubTab = 8;
    private static OverPick _pick = new(); private static OverFacts _f; private static ClubView _view; private static VisualElement _over, _under, _host;
    private static bool _want, _lying, _shown, _due, _pressed, _broken; private static float _w, _h, _k = 1, _openedAt, _leaveAt = -1f, _look; private static int _version = -1, _left = -1, _tint = -1, _squad = -1, _faults, _notes, _pages; private static double _slow;
    private static readonly Dictionary<string, Squad.Player> Who = new(StringComparer.OrdinalIgnoreCase); private static readonly List<object> Ears = new();
    private static int _end = -1, _gap = -1; private static Rect _line;      // the end that is being dragged, where it was last, and the line on the screen

    private static void Note(string s) { if (_notes++ < 40) Out.Line($"{Part}: {s}"); }
    internal static bool HubCan => !_broken && Settings.On("OverTime") && !Settings.PartOff(Part) && !MatchMode.Live;
    internal static bool HubOn => _want;
    internal static bool HubLies => _lying;

    public static void NewSave() { HubGone(); _pick = new(); _f = null; _version = _squad = -1; Who.Clear(); }

    internal static void HubShow()
    {
        if (!HubCan) { HubHeader.Again(); return; } _leaveAt = -1f; if (!_want) { _want = true; _openedAt = Time.realtimeSinceStartup; _shown = false; _due = true; _pick.Menu = ""; } HubHeader.Mine();
    }
    internal static void HubLeave(bool turns) { if (!_want) return; if (turns) _leaveAt = Time.realtimeSinceStartup; else Hide(); }
    internal static void HubTurned() { if (_want && _leaveAt >= 0f) Hide(); }
    private static void Hide() { _want = false; _leaveAt = -1f; _end = -1; Lie(false); HubHeader.Again(); }

    private static void Lie(bool on)
    {
        if (_lying == on) return; _lying = on;
        try { if (on || _under?.panel != null && !CompStats.HubLies) _under.style.display = on ? DisplayStyle.None : StyleKeyword.Null; } catch { }
        if (on) CompStats.HubTurned();      // it stood until this one was there
        try { _over.style.display = on ? DisplayStyle.Flex : DisplayStyle.None; if (on) Fade.In(_over, 0.12f); } catch { }
    }

    internal static void HubGone()
    {
        bool was = _want, keep = _want && _over == null && Time.realtimeSinceStartup - _openedAt < 0.5f; if (_over != null) Lie(false); _want = keep; _leaveAt = -1f; _end = -1;
        try { _view?.Dispose(); } catch { } try { _over?.RemoveFromHierarchy(); } catch { } _over = _under = _host = null; _view = null; _shown = false; _due = true; Ears.Clear(); if (was && !keep) HubHeader.Again();
    }

    public static void Tick(float now)
    {
        if (_broken) return; try { Step(now); }
        catch (Exception e) { _broken = ++_faults >= ClubStage.MaxFaults; Note($"{(_broken ? "off for this session" : "the tab is left")}: {Hover.FirstLine(e.Message)} {ClubPage.Where(e)}"); try { HubGone(); } catch { } if (_want) { _want = false; HubHeader.Again(); } }
    }

    private static void Step(float now)
    {
        if (_want && _leaveAt >= 0f && now - _leaveAt > Turn) Hide(); if (!_want) return; if (!HubCan) { Hide(); return; }
        if (!HubHeader.Place(HubTab, out var host, out var under)) { if (_over == null && now - _openedAt > 3f) Hide(); return; }
        if (!Mount(host, under)) { if (now - _openedAt > 1.5f) { Note("the Data Hub has no room for the page"); Hide(); } return; }
        if (now >= _look)
        {
            _look = now + Every; SeasonKeep.Late(); if (Room(host, out float w, out float h, out float k) && (Math.Abs(w - _w) > 0.5f || Math.Abs(h - _h) > 0.5f || Math.Abs(k - _k) > 0.002f)) { if (!OverPlan.Fits(w, h)) { Hide(); return; } (_w, _h, _k) = (w, h, k); _view.Small = k; _due = true; _over.style.width = w * k; _over.style.height = h * k; }
            if (host.hierarchy.childCount > 0 && host.hierarchy[host.hierarchy.childCount - 1].Pointer != _over.Pointer) _over.BringToFront();
        }
        int version = SeasonKeep.Version, tint = ClubTint.Version, squad = Squad.Version, left = SeasonKeep.Mine == null ? -1 : SeasonKeep.Left;
        // matches that are being read come in one by one: drawn again twice a second at the most, and not while an end is being dragged
        if (version != _version && _end < 0 && (_f == null || !_shown || now - _drawn > 0.5f) || tint != _tint || squad != _squad || Math.Sign(left) != Math.Sign(_left)) { _due = true; if (squad != _squad) { Who.Clear(); foreach (var p in Squad.Players) { Who[p.Name] = p; if (p.Raw != "") Who.TryAdd(p.Raw, p); } } (_version, _tint, _squad, _left) = (version, tint, squad, left); }
        if (_due && !_view.Busy)
        {
            _due = false; _drawn = now; var t = System.Diagnostics.Stopwatch.StartNew(); _f = OverRule.Work(SeasonKeep.Mine, _pick, SeasonKeep.Team, SeasonKeep.Today); double work = t.Elapsed.TotalMilliseconds; _view.Show(OverPlan.Build(_f, _pick, _w, _h, Man, SeasonKeep.On, left)); double all = t.Elapsed.TotalMilliseconds;
            if (all > _slow + 2) { _slow = all; Note($"worked out in {work:0.0} ms, drawn in {all - work:0.0} ms: {_f.Matches.Count} matches, {_f.Changes.Count} changes of tactic, {_f.Men.Count} players, {_f.Peers} of the league to rank them"); }
        }
        if (!_view.Pump(!_shown ? 6 : _pressed || _end >= 0 ? 5 : 2)) return; if (!_due) _pressed = false; if (_shown) { Lie(true); return; } _shown = true; _faults = 0; Lie(true);
        if (_pages++ < 6) Note($"shown {(now - _openedAt) * 1000:0} ms after the press on its tab, {_w:0} x {_h:0} at {_k:0.00}, {_view.Made} elements; {_f.Seasons.Count} seasons, {_f.Matches.Count} matches, {SeasonKeep.Left} still to be read; measured against the league: {string.Join(", ", _f.Lines.Where(l => !float.IsNaN(l.At)).Select(l => l.Key))}; not: {string.Join(", ", _f.Lines.Where(l => float.IsNaN(l.At)).Select(l => l.Key))}");
    }
    private static float _drawn;

    private static Named Man(string name) => Who.TryGetValue(name, out var p) ? new Named { Name = p.Name, Raw = p.Raw, Ref = p.Obj } : new Named(name);

    private static bool Room(VisualElement of, out float w, out float h, out float k)
    {
        k = 1; w = of.layout.width; h = of.layout.height; if (!(w > 100 && h > 100)) return false; PageScale.Fit(w, h, OverPlan.MinW, OverPlan.MinH, out w, out h, out k); return true;
    }

    private static bool Mount(VisualElement host, VisualElement under)
    {
        if (_over != null && _host.Pointer == host.Pointer && _over.panel != null) return true; if (!Room(host, out float w, out float h, out float k) || !OverPlan.Fits(w, h)) return false; BlackBox.Made(Part);
        _host = host; _under = under; (_w, _h, _k) = (w, h, k); _due = true; _over = new VisualElement { name = "olr-over-time" }; var s = _over.style; s.position = Position.Absolute; s.left = 0; s.top = 0; s.width = w * k; s.height = h * k; s.backgroundColor = KeyFindings.Ground; s.display = DisplayStyle.None;
        _view = new ClubView("olr-over-time-view", Part, Clicked) { Small = k }; _over.Add(_view.Root); ClubStage.Into(host, _over); Tip.Font(under, _over); Listen(_over); return true;
    }

    private static void Clicked(string what) { try { if (_f == null || !OverRule.Press(_pick, _f, what)) return; _due = _pressed = true; } catch (Exception e) { Note($"{what}: {Hover.FirstLine(e.Message)}"); } }

    // ---- the ends of a time, dragged ------------------------------------------------------------------------------------------------------------------------------------

    private static void Listen(VisualElement on)
    {
        Ears.Clear(); void Ear<T>(Action<T> what) where T : UnityEngine.UIElements.EventBase<T>, new()
        {
            Action<T> safe = e => { try { what(e); } catch (Exception x) { _end = -1; Note("drag: " + Hover.FirstLine(x.Message)); } }; var d = DelegateSupport.ConvertDelegate<EventCallback<T>>(safe); Ears.Add(safe); Ears.Add(d); on.RegisterCallback(d, TrickleDown.TrickleDown);
        }
        Ear<PointerDownEvent>(e =>
        {
            _end = -1; if (e.button != 0 || _f == null || _pick.Past || _pick.Menu != "" || _f.Matches.Count < 2 || _view.Where("line") is not { } r) return; var at = (Vector2)e.position; float k = r.width / (_w - 2 * OverPlan.Left); int end = OverPlan.End(_f, _w, (at.x - r.x) / k, (at.y - r.y) / k); if (end < 0) return;
            _line = r; _end = end; _gap = OverPlan.Gap(_f, _w, (at.x - r.x) / k); e.StopPropagation(); Tip.Again();
        });
        Ear<PointerMoveEvent>(e =>
        {
            if (_end < 0) return; if ((e.pressedButtons & 1) == 0) { _end = -1; return; } e.StopPropagation(); int gap = OverPlan.Gap(_f, _w, (((Vector2)e.position).x - _line.x) / (_line.width / (_w - 2 * OverPlan.Left))); if (gap == _gap) return;
            _gap = gap; if (OverRule.Drag(_pick, _f, _end, gap)) { _due = _pressed = true; (_f.A0, _f.A1, _f.B0, _f.B1, _f.Apart) = (_pick.A0, _pick.A1, _pick.B0, _pick.B1, false); }
        });
        Ear<PointerUpEvent>(e => { if (_end < 0 || e.button != 0) return; _end = -1; e.StopPropagation(); });
    }
}
