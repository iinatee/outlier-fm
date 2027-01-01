using System;
using System.Collections.Generic;
using System.Linq;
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
//   #PreferencesFMMenuCard (from the start menu #PreferencesFullscreenMenuCard) > ... > TabbedGridLayoutElement > ... > the row of tabs > (template) > SIButton #navigation-tab-default-default
//
// Saved with FM's Confirm button, and put back when the window closes without it (PrefHold.cs).
//
// Not made as expected: no tab, and a line in the log. [Views] PreferencesTab. Log: "prefs:".
internal static class PrefPage
{
    private const string FmTab = "navigation-tab-default-default", FmWords = "navigation-tab-title-text", IsOn = "--active-true", IsOff = "--active-false", Part = "prefs";
    private const string Button = "buttongroup__button", Chosen = "buttongroup__button--active";      // FM's row is a group of buttons too: the line under the picked one is this class's
    private const float GiveUp = 4;

    private static VisualElement _panel, _row, _body, _tab, _host;    // FM's window, its row of tabs, what holds the page under them; ours
    private static TextElement _words;
    private static VisualElement _line;
    private static ClubView _view;
    private static readonly PrefPlan.State S = new();
    private static readonly List<(VisualElement El, StyleEnum<Visibility> Was)> _hidden = new();
    private static readonly List<(VisualElement El, string On)> _muted = new();
    private static readonly List<object> Keep = new();
    private static float _from, _next, _w, _h;
    private static int _notes, _faults, _again, _drawn = -1;
    private static bool _open, _click, _leave, _off, _grouped;       // _grouped: ours is one of the group's buttons too, and takes its line from it
    private static readonly List<VisualElement> _chosen = new();
    internal static Action Store;                                    // Settings: writes [Display] to outlier.cfg
    private static string _do;
    private static VisualElement _heard, _confirm; private static readonly List<object> Ears = new();      // the window whose Confirm is listened to
    private static bool _pressed;
    private static float _goes = -10;                                  // when FM began to close the window
    private static int _mouse;                                         // the last move of the mouse that was answered (PrefHelp)

    internal static bool Up => _panel?.panel != null;                 // FM's window is open
    internal static VisualElement Host => _host;                      // ScaleUi's walk leaves it alone

    private static void Note(string s) { if (_notes++ < 30) Out.Line("prefs: " + s); }

    // FM's settings that the tab has too are out of sight while the tab is there (preferences.py `replaced`, tactics.uss)
    private static void Own(VisualElement panel)
    {
        bool tab = !_off && Settings.On("PreferencesTab");
        try { panel.EnableInClassList("olr-own-colours", tab); panel.EnableInClassList("olr-own-rate", tab && Settings.On("FrameRate")); } catch { }
    }

    // Fade's hook for every panel FM opens
    internal static void Opened(VisualElement panel)
    {
        if (!PrefPlan.IsWindow(panel?.name)) return;
        Own(panel); PrefHelp.Opened(panel);
        if (_off || !Settings.On("PreferencesTab")) return;
        if (_panel != null && _panel.Pointer == panel.Pointer && _panel.panel != null) return;
        Close();
        _panel = panel; _from = Time.realtimeSinceStartup; _next = 0; _again = 0; _goes = -10;
        try { Listen(); } catch (Exception e) { Note("Confirm can't be heard, so what is picked is saved at once: " + Settings.FirstLine(e.Message)); _heard = null; }
    }

    // ---- saved with Confirm ----------------------------------------------------------------------------------------------------------

    private const string ConfirmButton = "ConfirmButton";

    // FM's button acts as the mouse comes up on it, and the window may be gone by then: heard on the way down to the button, before FM does. While the
    // button holds the mouse only the button itself may be told, so it is asked too; and a window that goes with the button down goes by the button
    private static void Listen()
    {
        if (_heard != null && _heard.Pointer == _panel.Pointer) return;
        _heard = _confirm = null; Ears.Clear(); _pressed = false;
        Action<PointerUpEvent> up = e => { bool both = _pressed && e.button == 0 && Confirms((Vector2)e.position); _pressed = false; if (both) Confirmed(); };
        Hear<PointerDownEvent>(_panel, e =>
        {
            _pressed = e.button == 0 && Confirms((Vector2)e.position);
            if (!_pressed || _heard.Q(ConfirmButton, (string)null) is not { } b || _confirm != null && _confirm.Pointer == b.Pointer) return;
            _confirm = b; Hear(b, up);
        });
        Hear(_panel, up);
        Hear<NavigationSubmitEvent>(_panel, e => { for (var a = e.target?.TryCast<VisualElement>(); a != null; a = a.hierarchy.parent) if (a.name == ConfirmButton) { if (a.enabledInHierarchy) Confirmed(); return; } });
        _heard = _panel;
    }

    private static void Hear<T>(VisualElement at, Action<T> what) where T : EventBase<T>, new()
    {
        Action<T> safe = e => { try { what(e); } catch (Exception x) { Note("fault at Confirm: " + Settings.FirstLine(x.Message)); } };
        var d = DelegateSupport.ConvertDelegate<EventCallback<T>>(safe); Ears.Add(safe); Ears.Add(d);
        at.RegisterCallback(d, TrickleDown.TrickleDown);
    }

    private static bool Confirms(Vector2 at) => _heard?.Q(ConfirmButton, (string)null) is { } b && b.enabledInHierarchy && b.worldBound.Contains(at);

    private static void Confirmed()
    {
        PagePicture.Saved();                                               // FM's own settings are saved by this button too
        if (_do is { } what) { _do = null; Do(what); }                     // picked in this very frame
        if (!PrefHold.On) return;
        try { PrefHold.Keep(Settings.Once); Note("saved with Confirm"); } catch (Exception e) { Note("not saved to outlier.cfg: " + Settings.FirstLine(e.Message)); }
        _drawn = -1;
    }

    // FM takes the window off (PageStay's hooks): what was not confirmed goes back in this frame, so that the page beneath is seen once, as it was
    internal static void Goes(IntPtr panel)
    {
        if (_panel == null || panel != _panel.Pointer || !PrefHold.On) return;
        _goes = Time.realtimeSinceStartup; Undo();
    }

    private static void Undo()
    {
        if (!PrefHold.On) return;
        if (_pressed) { _pressed = false; Confirmed(); return; }
        try { int n = PrefHold.Back(Now, Use); if (n > 0) { Note($"closed without Confirm: {n} put back"); Beat.Wake(); } }
        catch (Exception e) { Note("not all of it was put back: " + Settings.FirstLine(e.Message)); }
    }

    internal static void Tick(float now)
    {
        if (_panel == null) return;
        try { Live(now); }
        catch (Exception e)
        {
            _off = ++_faults >= 3;
            Note($"{(_off ? "off for this session" : "fault")}: {Settings.FirstLine(e.Message)}");
            var panel = _panel; Close(); if (_off && panel != null) Own(panel);
        }
    }

    private static void Live(float now)
    {
        if (_panel.panel == null) { Undo(); if (now - _from > 0.6f) Close(); return; }
        if (_leave) { _leave = false; Leave(); }
        if (_click) { _click = false; if (!_open) Open(); }
        if (_open && PrefHelp.Moved(ref _mouse, out var at)) Point(at);
        if (_do is { } what) { _do = null; Do(what); }
        if (_open) { if (_view.Busy) _view.Pump(Idle.ForPage()); if (now - _goes > 1 && (_drawn != Drawn || Moved())) Draw(); }
        if (now < _next) return;
        _next = now + (_tab?.panel == null ? 0.05f : 0.25f);
        if (_open && Lit()) Leave();                                       // FM went to a tab of its own without the mouse
        if (_tab?.panel != null) return;
        // FM made its row anew (or has not made it yet)
        if (_open) Leave();
        if (_again > 12) { Note("FM makes its tabs again and again: no tab"); _off = true; Own(_panel); Close(); return; }
        if (!Put() && now - _from > GiveUp) { Note("FM's tabs were not found: no tab"); Close(); }
    }

    private static int Drawn => (Theme.Version * 1000 + Scale.Version) * 1000 + Display.Version;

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
        foreach (string c in Classes(last)) if (c != Chosen) _tab.AddToClassList(c.EndsWith(IsOn, StringComparison.Ordinal) ? c.Substring(0, c.Length - IsOn.Length) + IsOff : c);
        var fm = last.Q(FmWords, (string)null)?.TryCast<TextElement>();
        _grouped = last.ClassListContains(Button);
        _words = Words(fm, PrefPlan.Tab);
        _tab.Add(_words);
        _line = new VisualElement { pickingMode = PickingMode.Ignore };
        var s = _line.style; s.position = Position.Absolute; s.left = 0; s.right = 0; s.bottom = 0; s.height = 1.5f; s.display = DisplayStyle.None;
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

    // FM's kind of text, with everything FM's own tab has written on its words: a plain label took its weight and spacing from elsewhere, and
    // stood lower and wider than FM's (0.32)
    internal static TextElement Words(TextElement fm, string text)
    {
        TextElement t = null;
        if (fm != null) try { t = new SI.Bindable.SIText(); } catch { t = null; }
        t ??= new Label();
        t.text = text; t.pickingMode = PickingMode.Ignore;
        if (fm == null) return t;
        foreach (string c in Classes(fm)) t.AddToClassList(c);
        Tip.Font(fm, t);
        var like = fm.resolvedStyle; var s = t.style;
        s.fontSize = like.fontSize; s.letterSpacing = like.letterSpacing; s.wordSpacing = like.wordSpacing; s.unityTextAlign = like.unityTextAlign;
        s.marginTop = like.marginTop; s.marginBottom = like.marginBottom; s.marginLeft = like.marginLeft; s.marginRight = like.marginRight;
        s.paddingTop = like.paddingTop; s.paddingBottom = like.paddingBottom; s.paddingLeft = like.paddingLeft; s.paddingRight = like.paddingRight;
        s.whiteSpace = WhiteSpace.NoWrap; s.overflow = Overflow.Visible; s.flexShrink = 0; s.maxWidth = StyleKeyword.None;
        return t;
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
        _open = true; S.Step = -1; S.Page = PrefPlan.Colours; S.Sure = false; S.Emptied = -1; S.X = S.Y = -1;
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
        var picked = _row.Query<VisualElement>((string)null, Chosen).ToList();
        for (int i = 0; i < picked.Count; i++) { picked[i].RemoveFromClassList(Chosen); _chosen.Add(picked[i]); }
        Look(_tab, true);
        if (_grouped) _tab.AddToClassList(Chosen); else _line.style.display = DisplayStyle.Flex;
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
        S.Narrow = RailFold.On; S.BarClub = ThemeUi.BarClub; S.Tint = ThemeUi.Tint; S.Screen = ThemeUi.Screen; S.Club = ThemeUi.Own; S.Shows = Settings.Reads; S.Home = Layouts.Home; S.Continue = Layouts.Continue; S.Waiting = Settings.Waiting(); S.Unsaved = PrefHold.Changed(Now, Settings.Saved);
        _line.style.backgroundColor = Hex(Olr.White);
        _view.Zoom = PrefPlan.Zoom(_w, _h);
        _view.Show(PrefPlan.Make(_w, _h, S));
    }

    // Another setting under the mouse: the line at the foot says something else, and its row is lit
    private static void Point(Vector2 at)
    {
        var (was, row, p) = (S.Said, S.Row, _host.WorldToLocal(at)); S.X = p.x; S.Y = p.y;
        if (S.Said != was) _view.Renew(PrefPlan.FootOf(S));
        if (S.Row != row) _view.Renew(PrefPlan.LightOf(S));
    }

    // One of FM's tabs looks picked
    private static bool Lit()
    {
        var tabs = _row.Query<VisualElement>(FmTab, (string)null).ToList();
        for (int i = 0; i < tabs.Count; i++) if (Classes(tabs[i]).Exists(c => c.EndsWith(IsOn, StringComparison.Ordinal))) return true;
        var picked = _row.Query<VisualElement>((string)null, Chosen).ToList();
        for (int i = 0; i < picked.Count; i++) if (picked[i].Pointer != _tab.Pointer) return true;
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
            if (!Lit()) { foreach (var (el, _) in _muted) Look(el, true); foreach (var el in _chosen) el.AddToClassList(Chosen); }
        }
        catch { }
        _muted.Clear(); _chosen.Clear();
        try { _tab.RemoveFromClassList(Chosen); Look(_tab, false); _line.style.display = DisplayStyle.None; } catch { }
        try { _view?.Dispose(); _host?.RemoveFromHierarchy(); } catch { }
        _view = null; _host = null;
    }

    private static void Close()
    {
        Leave(); Undo();
        try { _tab?.RemoveFromHierarchy(); } catch { }
        _panel = _row = _body = _tab = _line = null; _words = null; _click = _leave = false; _do = null; Keep.Clear();
    }

    // ---- what is clicked -----------------------------------------------------------------------------------------------------------

    private static void Do(string what)
    {
        if (!_open) return;
        if (_heard != null) PrefHold.Begin(Kept, Now);
        _goes = -10;
        var p = what.Split(':'); var r = S.Ramp;
        int N(int i) => int.Parse(p[i], Sheet.Inv);
        void Show(Action a) { a(); Keep_(); }
        bool sure = S.Sure; int emptied = S.Emptied; S.Sure = false; S.Emptied = -1;
        switch (p[0])
        {
            case "page": S.Page = N(1); S.Step = -1; break;
            case "theme": ThemeUi.Set(() => Theme.Choose(p[1])); break;
            case "bar": ThemeUi.Set(() => ThemeUi.BarClub = p[1] == "club"); break;
            case "tint": ThemeUi.Set(() => { ThemeUi.Tint = p[1] != "off"; if (ThemeUi.Tint) ThemeUi.Screen = p[1] == "screen"; }); break;
            case "scale": S.Percent = p[1] == "pct"; S.Training = p[1] == "training"; S.Step = -1; break;
            case "look": S.Step = -1; Scale.ChooseSet(p[1]); SaveScales(); Note("colour set: " + p[1]); break;
            case "mine": if (r.Mine != "") { r.Load(r.Mine); ScaleUi.Save(r); } break;
            case "step": S.Step = S.Step == N(1) ? -1 : N(1); break;
            case "swatch": if (S.Step >= 0 && (N(1) >= 0 || r.Own(S.Step) >= 0)) { r.Set(S.Step, N(1)); ScaleUi.Save(r); } break;
            case "limit": if (r.Limit(N(1), N(2))) ScaleUi.Save(r, false); break;
            case "list": S.Step = -1; if (r.Moved) r.Limits(); if (r.Edited) r.Drop(); ScaleUi.Save(r, false); Note("one list of colours put back to standard"); break;
            case "numbers": Show(() => Display.Numbers.Choose(p[1])); Note("attributes shown as " + Display.Numbers.Now); break;
            case "rows": Show(() => Display.Rows.Choose(p[1])); Note("table rows " + Display.Rows.Now); break;
            case "behind": Show(() => Display.Behind.Choose(p[1])); break;
            case "motion": Show(() => Display.Motion.Choose(p[1])); Note("movement " + Display.Motion.Now); break;
            case "menurate": Show(() => Display.MenuRate.Choose(p[1])); Note("menu frame rate " + Display.MenuRate.Now); break;
            case "matchrate": Show(() => Display.MatchRate.Choose(p[1])); Note("match frame rate " + Display.MatchRate.Now); break;
            case "graphics": Show(() => Display.Graphics.Choose(p[1])); Note("match graphics " + Display.Graphics.Now); break;
            case "dugout": Show(() => Display.Dugout.Choose(p[1])); Note("dugout pop-ups " + Display.Dugout.Now); break;
            case "frame": Show(() => Display.Frame.Choose(p[1])); Note("player pictures on the pitch: " + Display.Frame.Now); break;
            case "side": Show(() => Display.Side.Choose(p[1])); Note("side list " + Display.Side.Now); break;
            case "pitch": ThemeUi.Set(() => Theme.Ground(p[1])); break;
            case "accent": ThemeUi.Set(() => Theme.Highlight(p[1] == "custom" ? Theme.Custom(S.Hue).Key : p[1])); if (Theme.CustomOf(Theme.Accent) is >= 0 and var hue) S.Hue = hue; break;
            case "view": S.View = N(1); break;
            case "slot": Slot(N(1), p[2], emptied); break;
            case "layout": Layouts.Pick(p[1] == "home" ? LayoutRule.Home : LayoutRule.Continue, N(2)); break;
            case "screens": S.Page = PrefPlan.List; break;
            case "screen": Settings.Writes(p[1], !Settings.Reads(p[1])); break;
            case "group": foreach (var (key, _) in Display.Screens[N(1)].Of) Settings.Writes(key, p[2] == "on"); break;
            case "reset": if (sure) Reset(); else S.Sure = true; break;
        }
        Draw();
    }

    private static void Keep_() { try { Store?.Invoke(); } catch (Exception e) { Note("not saved to outlier.cfg: " + Settings.FirstLine(e.Message)); } }
    private static void SaveScales() { foreach (var r in Scale.All) ScaleUi.Save(r, false); }

    // What the page on show can set, back to how Outlier comes. Saved looks stay.
    private static void Reset()
    {
        Note("page put back to how Outlier comes: " + S.Page switch { PrefPlan.List => "screens", PrefPlan.Shown => "display", PrefPlan.Layout => "layouts", PrefPlan.Rating => "rating colours and limits", _ => "colours" });
        switch (S.Page)
        {
            case PrefPlan.List: foreach (var (_, of) in Display.Screens) foreach (var (key, _) in of) Settings.Writes(key, true); break;
            case PrefPlan.Shown: foreach (var s in new[] { Display.Numbers, Display.Rows, Display.Motion, Display.MenuRate, Display.MatchRate, Display.Graphics, Display.Side, Display.Dugout, Display.Frame }) s.Choose(s.First); Keep_(); break;
            case PrefPlan.Layout: Layouts.Pick(LayoutRule.Home, 0); Layouts.Pick(LayoutRule.Continue, 0); break;
            case PrefPlan.Rating:
                S.Step = -1; Scale.ChooseSet(Scale.Attributes.Default.Key); foreach (var r in Scale.All) if (r.Moved) r.Limits();
                SaveScales(); break;
            default:
                Display.Behind.Choose(Display.Behind.First); Keep_();
                ThemeUi.Set(() => { Theme.Choose(Theme.Own.Key); Theme.Ground("green"); Theme.Highlight(null); ThemeUi.BarClub = ThemeUi.Tint = ThemeUi.Screen = false; });
                break;
        }
    }

    // A saved look: used, saved to an empty place, or cleared at the second press
    private static void Slot(int i, string how, int emptied)
    {
        if (how == "load") { Use(Display.Look(Display.Looks[i])); return; }
        if (how == "clear" && emptied != i) { S.Emptied = i; return; }
        Display.Looks[i] = how == "clear" ? "" : Display.Line(Now);
        Keep_();
    }

    private static string Now(string field) => field switch
    {
        "theme" => Theme.Choice, "accent" => Theme.Accent?.Key ?? "theme", "bar" => ThemeUi.BarClub ? "club" : "theme", "tint" => ThemeUi.Tint ? "on" : "off",
        "from" => ThemeUi.Screen ? "screen" : "yours", "pitch" => Theme.Pitch, "behind" => Display.Behind.Now,
        "attributes" => Scale.Attributes.Save(), "percentiles" => Scale.Percentiles.Save(), "training" => Scale.Training.Save(),
        "attributes, own" => Scale.Attributes.Mine, "percentiles, own" => Scale.Percentiles.Mine, "training, own" => Scale.Training.Mine, "limits" => Scale.Attributes.SaveLimits(), "training limits" => Scale.Training.SaveLimits(),
        "layout, home" => LayoutRule.Home.Words[Layouts.Home], "layout, continue" => LayoutRule.Continue.Words[Layouts.Continue],
        _ => field.StartsWith(Look_, StringComparison.Ordinal) ? Display.Looks[field[^1] - '0'] : Array.Find(Display.All, s => s.Key == field)?.Now ?? "",
    };

    // What the tab can change: a look, and what isn't part of one
    private const string Look_ = "look ";
    private static readonly string[] Kept = Display.Fields.Concat(new[] { "attributes, own", "percentiles, own", "training, own", "limits", "training limits", "layout, home", "layout, continue" }).Concat(Display.All.Where(s => s != Display.Behind).Select(s => s.Key)).Concat(Enumerable.Range(0, Display.Slots).Select(i => Look_ + i)).ToArray();

    private static void Use(Dictionary<string, string> look)
    {
        bool Has(string f, out string v) => look.TryGetValue(f, out v) && v != "";
        // (Undo's: a place for a look, and a set of one's own, may have been empty)
        for (int i = 0; i < Display.Slots; i++) if (look.TryGetValue(Look_ + i, out var was)) Display.Looks[i] = was;
        if (look.TryGetValue("attributes, own", out var own)) Scale.Attributes.KeepAs(own);
        if (look.TryGetValue("percentiles, own", out own)) Scale.Percentiles.KeepAs(own);
        if (look.TryGetValue("training, own", out own)) Scale.Training.KeepAs(own);
        if (Has("limits", out var from)) Scale.Attributes.LoadLimits(from);
        if (Has("training limits", out from)) Scale.Training.LoadLimits(from);
        if (Has("layout, home", out var lay)) Layouts.Pick(LayoutRule.Home, LayoutRule.Home.Read(lay));
        if (Has("layout, continue", out lay)) Layouts.Pick(LayoutRule.Continue, LayoutRule.Continue.Read(lay));
        foreach (var s in Display.All) if (Has(s.Key, out var to)) s.Choose(to);
        if (new[] { "theme", "accent", "bar", "tint", "from", "pitch" }.Any(look.ContainsKey)) ThemeUi.Set(() =>
        {
            if (Has("theme", out var v)) Theme.Choose(v);
            if (Has("accent", out v)) Theme.Highlight(v);
            if (Has("bar", out v)) ThemeUi.BarClub = v == "club";
            if (Has("tint", out v)) ThemeUi.Tint = v == "on";
            if (Has("from", out v)) ThemeUi.Screen = v == "screen";
            if (Has("pitch", out v)) Theme.Ground(v);
        });
        if (Has("behind", out var b)) Display.Behind.Choose(b);
        if (Has("attributes", out b)) Scale.Attributes.Load(b);
        if (Has("percentiles", out b)) Scale.Percentiles.Load(b);
        if (Has("training", out b)) Scale.Training.Load(b);
        SaveScales(); Keep_();
    }
}
