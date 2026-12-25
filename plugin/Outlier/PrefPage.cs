using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// The tab "Outlier" in FM's Preferences (PrefPlan.cs says what is on it). FM's window makes its tabs itself, from a list in its own data, and
// the page under them goes by which of them is picked. Ours is not in that list: it is an element with the look of FM's tabs, put after the
// last one, and its page lies in the room of FM's. While ours is open FM's page is out of sight and its picked tab looks like the others;
// a press on any of FM's tabs, or the window closing, puts both back. Nothing of FM's settings is read or changed.
//
//   #PreferencesFMMenuCard > ... > TabbedGridLayoutElement > ... > the row of tabs > (template) > SIButton #navigation-tab-default-default
//
// Not made as expected: no tab, and a line in the log. [Views] PreferencesTab. Log: "prefs:".
internal static class PrefPage
{
    private const string Panel = "PreferencesFMMenuCard", FmTab = "navigation-tab-default-default", FmWords = "navigation-tab-title-text", IsOn = "--active-true", IsOff = "--active-false", Part = "prefs";
    private const float GiveUp = 4;

    private static VisualElement _panel, _row, _body, _tab, _host;    // FM's window, its row of tabs, what holds the page under them; ours
    private static Label _words;
    private static VisualElement _line;
    private static ClubView _view;
    private static readonly PrefPlan.State S = new();
    private static readonly List<(VisualElement El, StyleEnum<Visibility> Was)> _hidden = new();
    private static readonly List<(VisualElement El, string On)> _muted = new();
    private static readonly List<object> Keep = new();
    private static float _from, _next, _w, _h;
    private static int _notes, _faults, _again, _drawn = -1;
    private static bool _open, _click, _leave, _off;
    private static string _do;

    internal static VisualElement Host => _host;                      // ScaleUi's walk leaves it alone

    private static void Note(string s) { if (_notes++ < 30) Out.Line("prefs: " + s); }

    // Fade's hook for every panel FM opens
    internal static void Opened(VisualElement panel)
    {
        if (panel?.name != Panel || _off || !Settings.On("PreferencesTab")) return;
        if (_panel != null && _panel.Pointer == panel.Pointer && _panel.panel != null) return;
        Close();
        _panel = panel; _from = Time.realtimeSinceStartup; _next = 0; _again = 0;
    }

    internal static void Tick(float now)
    {
        if (_panel == null) return;
        try { Live(now); }
        catch (Exception e)
        {
            _off = ++_faults >= 3;
            Note($"{(_off ? "off for this session" : "fault")}: {Settings.FirstLine(e.Message)}");
            Close();
        }
    }

    private static void Live(float now)
    {
        if (_panel.panel == null) { if (now - _from > 0.6f) Close(); return; }
        if (_leave) { _leave = false; Leave(); }
        if (_click) { _click = false; if (!_open) Open(); }
        if (_do is { } what) { _do = null; Do(what); }
        if (_open) { if (_view.Busy) _view.Pump(Idle.ForPage()); if (_drawn != Drawn || Moved()) Draw(); }
        if (now < _next) return;
        _next = now + (_tab?.panel == null ? 0.05f : 0.25f);
        if (_open && Lit()) Leave();                                       // FM went to a tab of its own without the mouse
        if (_tab?.panel != null) return;
        // FM made its row anew (or has not made it yet)
        if (_open) Leave();
        if (_again > 12) { Note("FM makes its tabs again and again: no tab"); _off = true; Close(); return; }
        if (!Put() && now - _from > GiveUp) { Note("FM's tabs were not found: no tab"); Close(); }
    }

    private static int Drawn => Theme.Version * 1000 + Scale.Version * 10 + (S.Percent ? 1 : 0);

    // ---- the tab -------------------------------------------------------------------------------------------------------------------

    private static bool Put()
    {
        var tabs = _panel.Query<VisualElement>(FmTab, (string)null).ToList();
        if (tabs.Count < 2) return false;
        VisualElement first = tabs[0], last = tabs[tabs.Count - 1], row = first.hierarchy.parent, end = last;
        while (row != null && !row.Contains(last)) row = row.hierarchy.parent;
        if (row == null || !(row.worldBound.height is > 8 and < 140)) return false;
        while (end.hierarchy.parent.Pointer != row.Pointer) end = end.hierarchy.parent;
        var body = row; int up = 0;
        while (body != null && body.GetIl2CppType().Name != "TabbedGridLayoutElement" && up++ < 8) body = body.hierarchy.parent;
        if (body == null || up >= 8) return false;
        _row = row; _body = body; _again++;

        Keep.Clear();
        _tab = new VisualElement { name = "olr-pref-tab" };
        // as FM's, not picked: its sheets give it its room, its colours and what the mouse does to it
        foreach (string c in Classes(last)) _tab.AddToClassList(c.EndsWith(IsOn, StringComparison.Ordinal) ? c.Substring(0, c.Length - IsOn.Length) + IsOff : c);
        var fm = last.Q(FmWords, (string)null)?.TryCast<TextElement>();
        _words = new Label(PrefPlan.Tab) { pickingMode = PickingMode.Ignore };
        if (fm != null) { foreach (string c in Classes(fm)) _words.AddToClassList(c); Tip.Font(fm, _words); _words.style.fontSize = fm.resolvedStyle.fontSize; }
        _tab.Add(_words);
        _line = new VisualElement { pickingMode = PickingMode.Ignore };
        var s = _line.style; s.position = Position.Absolute; s.left = 0; s.right = 0; s.bottom = 0; s.height = 2; s.display = DisplayStyle.None;
        _tab.Add(_line);
        var like = last.resolvedStyle;
        _tab.style.flexDirection = FlexDirection.Row; _tab.style.alignItems = Align.Center; _tab.style.flexShrink = 0;
        _tab.style.marginLeft = Math.Max(like.marginLeft, tabs.Count > 1 ? Math.Clamp(last.worldBound.xMin - tabs[tabs.Count - 2].worldBound.xMax, 0, 60) : 0);
        Slots.Click(_tab, () => _click = true, Keep);
        int at = row.hierarchy.IndexOf(end);
        row.hierarchy.Insert(at + 1, _tab);

        // on its way down: before FM's own tab hears of it, and also where its tab is picked already
        Action<PointerDownEvent> down = e =>
        {
            try { if (!_open || e.button != 0) return; var p = (Vector2)e.position; if (!_tab.worldBound.Contains(p)) _leave = true; } catch { }
        };
        var d = DelegateSupport.ConvertDelegate<EventCallback<PointerDownEvent>>(down);
        Keep.Add(down); Keep.Add(d);
        row.RegisterCallback(d, TrickleDown.TrickleDown);
        Note($"tab put after FM's {tabs.Count} in #{row.name}, {(Time.realtimeSinceStartup - _from) * 1000:0} ms after the window opened");
        return true;
    }

    private static List<string> Classes(VisualElement e)
    {
        var o = new List<string>();
        var l = new Il2CppSystem.Collections.Generic.List<string>(e.GetClasses());
        for (int i = 0; i < l.Count; i++) o.Add(l[i]);
        return o;
    }

    private static void Look(VisualElement tab, bool on)
    {
        foreach (string c in Classes(tab))
        {
            if (!c.EndsWith(on ? IsOff : IsOn, StringComparison.Ordinal)) continue;
            tab.RemoveFromClassList(c); tab.AddToClassList(c.Substring(0, c.Length - (on ? IsOff : IsOn).Length) + (on ? IsOn : IsOff));
        }
    }

    // ---- open and shut -------------------------------------------------------------------------------------------------------------

    private static void Open()
    {
        if (!Room(out var r)) { Note($"no room for the page: {r.width:0} x {r.height:0}"); return; }
        BlackBox.Made(Part);
        _open = true; S.Step = -1;
        // everything of FM's under the row of tabs, wherever it hangs between the row and the window's body
        float under = _row.worldBound.yMax - 6;
        for (var a = _row; a.Pointer != _body.Pointer; a = a.hierarchy.parent)
        {
            var p = a.hierarchy.parent;
            for (int i = 0; i < p.hierarchy.childCount; i++)
            {
                var e = p.hierarchy[i];
                if (e.Pointer == a.Pointer || e.worldBound.yMin < under) continue;
                _hidden.Add((e, e.style.visibility)); e.style.visibility = Visibility.Hidden;
            }
        }
        var tabs = _row.Query<VisualElement>(FmTab, (string)null).ToList();
        for (int i = 0; i < tabs.Count; i++) if (Classes(tabs[i]).Find(c => c.EndsWith(IsOn, StringComparison.Ordinal)) is { } on) { Look(tabs[i], false); _muted.Add((tabs[i], on)); }
        Look(_tab, true); _line.style.display = DisplayStyle.Flex;
        _host = new VisualElement { name = "olr-prefs" };
        _host.style.position = Position.Absolute; _host.pickingMode = PickingMode.Ignore;
        _view = new ClubView("olr-prefs-view", Part, w => _do = w);
        _host.Add(_view.Root); ClubStage.Dress(_host); Tip.Font(_words, _host);
        _panel.hierarchy.Add(_host);                                       // last: over FM's own containers, which take the mouse
        _w = 0; Moved(); Draw();
        while (_view.Busy) _view.Pump(4);
        Fade.Reveal(_host, 0.12f);
    }

    // The room of FM's page: from under the tabs to the foot of the window's body, as far in from the right as the tabs are from the left
    private static bool Room(out Rect r)
    {
        Rect b = _body.worldBound, t = _row.worldBound, first = _row.Q(FmTab, (string)null)?.worldBound ?? t;
        float left = Math.Max(first.xMin, b.xMin + 8), top = t.yMax + 18, side = Math.Clamp(left - b.xMin, 8, 60);
        r = new Rect(left, top, b.xMax - side - left, b.yMax - 8 - top);
        return r.width > 200 && r.height > 200 && PrefPlan.Zoom(r.width, r.height) >= PrefPlan.Least;
    }

    // True: it has another size, and is laid out again
    private static bool Moved()
    {
        if (!Room(out var r)) return false;
        var at = _panel.WorldToLocal(r.position); var s = _host.style;
        s.left = at.x; s.top = at.y;
        if (Math.Abs(r.width - _w) <= 0.5f && Math.Abs(r.height - _h) <= 0.5f) return false;
        _w = r.width; _h = r.height; s.width = _w; s.height = _h;
        return true;
    }

    private static void Draw()
    {
        _drawn = Drawn;
        S.BarClub = ThemeUi.BarClub; S.Tint = ThemeUi.Tint; S.Screen = ThemeUi.Screen;
        _line.style.backgroundColor = Hex(PrefPlan.Mark);
        _view.Zoom = PrefPlan.Zoom(_w, _h);
        _view.Show(PrefPlan.Make(_w, _h, S));
    }

    // One of FM's tabs looks picked
    private static bool Lit()
    {
        var tabs = _row.Query<VisualElement>(FmTab, (string)null).ToList();
        for (int i = 0; i < tabs.Count; i++) if (Classes(tabs[i]).Exists(c => c.EndsWith(IsOn, StringComparison.Ordinal))) return true;
        return false;
    }

    private static void Leave()
    {
        if (!_open) return;
        _open = false;
        foreach (var (e, was) in _hidden) try { e.style.visibility = was; } catch { }
        _hidden.Clear();
        // FM's own tab is told apart again, unless FM has picked another meanwhile
        try
        {
            if (!Lit()) foreach (var (el, _) in _muted) Look(el, true);
        }
        catch { }
        _muted.Clear();
        try { Look(_tab, false); _line.style.display = DisplayStyle.None; } catch { }
        try { _view?.Dispose(); _host?.RemoveFromHierarchy(); } catch { }
        _view = null; _host = null;
    }

    private static void Close()
    {
        Leave();
        try { _tab?.RemoveFromHierarchy(); } catch { }
        _panel = _row = _body = _tab = _line = null; _words = null; _click = _leave = false; _do = null; Keep.Clear();
    }

    // ---- what is clicked -----------------------------------------------------------------------------------------------------------

    private static void Do(string what)
    {
        if (!_open) return;
        var p = what.Split(':'); var r = S.Ramp;
        int N(int i) => int.Parse(p[i], Sheet.Inv);
        switch (p[0])
        {
            case "theme": ThemeUi.Set(() => Theme.Choose(p[1])); break;
            case "bar": ThemeUi.Set(() => ThemeUi.BarClub = p[1] == "club"); break;
            case "tint": ThemeUi.Set(() => ThemeUi.Tint = p[1] == "on"); break;
            case "from": ThemeUi.Set(() => ThemeUi.Screen = p[1] == "screen"); break;
            case "scale": S.Percent = p[1] == "pct"; S.Step = -1; break;
            case "look": r.Choose(p[1]); ScaleUi.Save(r); break;
            case "step": S.Step = S.Step == N(1) ? -1 : N(1); break;
            case "swatch": if (S.Step >= 0) { if (N(1) >= 0 || r.Own(S.Step) >= 0) { r.Set(S.Step, N(1)); ScaleUi.Save(r); } if (N(1) < 0) S.Step = -1; } break;
            case "limit": if (r.Limit(N(1), N(2))) ScaleUi.Save(r); break;
            case "reset": r.Choose(r.Default.Key); if (r.Moved) r.Limits(); S.Step = -1; ScaleUi.Save(r); break;
        }
        Draw();
    }
}
