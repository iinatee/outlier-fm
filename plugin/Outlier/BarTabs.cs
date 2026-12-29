using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// 0.17: the tabs of a page that holds all its parts itself, in the top bar beside the page's name, like other pages' tabs there
// (owner 23 Dec 2026 17:20, of the Data Hub: "I think we make key findings, last match etc be in the header alongside data hub").
// FM's own tabs in the bar each open a page: a press on one would build the whole Data Hub again. These only say which was pressed;
// the page turns to that part as it did from its own row.
//
// They are there while their page is the open one: the page is up, and the bar shows the name its row has in the list. They have
// the classes of FM's tabs, so all of their look is in the sheets.
// Without the list (FM's own bars) Can is false, and the page keeps its own row.
internal static class BarTabs
{
    private const string Lit = "navigation-secondary-text-portal-default-active-true", Unlit = "navigation-secondary-text-portal-default-active-false";

    private sealed class Tab { public VisualElement Whole, Frame, Line; public TextElement Name; public string Full, Short; public float FullW, ShortW; }
    private static readonly List<Tab> Tabs = new();
    private static VisualElement _page, _row, _place;
    private static TextElement _title;                   // the open page's name, in the bar
    private static string _button = "", _name = "";      // the page's row in the list, and what it is called there
    private static string[] _names = Array.Empty<string>();
    private static Action<int> _press;
    private static int _open = -1, _notes;
    private static float _side = BarTabsRule.Side, _since;
    private static bool _told, _fitted, _brief;          // _brief: the names that have a short form show it

    private static void Note(string s) { if (_notes++ < 20) Out.Line("bartabs: " + s); }

    // There is a place for them now: a page may leave its own row out from the start
    internal static bool Can => Settings.On("BarTabs") && Rail.Beside && Place();
    // They are in the bar at this moment
    internal static bool On { get; private set; }

    // The one that is open (Glide)
    internal static VisualElement LitFrame => On && _open >= 0 && _open < Tabs.Count ? Tabs[_open].Frame : null;

    // page: gone from the screen, the tabs go. button: its main page's button in the list ("OlrDataHubButton"). press: the tab's place.
    // names: "Competition Analytics|Competition" is the second where a long club name leaves too little room for the first
    internal static void Show(VisualElement page, string button, string[] names, int open, Action<int> press)
    {
        if (page == null || names == null || names.Length == 0 || !Settings.On("BarTabs")) return;
        bool same = _button == button && names.AsSpan().SequenceEqual(_names);
        _page = page; _button = button; _press = press; _since = Time.realtimeSinceStartup;
        if (!same) { _names = (string[])names.Clone(); _name = ""; Clear(); }
        Open(open);
        Frame();
    }

    // The part that shows, however it was chosen
    internal static void Open(int i)
    {
        _open = i;
        for (int k = 0; k < Tabs.Count; k++)
        {
            Tabs[k].Whole.EnableInClassList(Lit, k == i);
            Tabs[k].Whole.EnableInClassList(Unlit, k != i);
        }
    }

    // FM has made another title bar (after a match)
    internal static void NewBar() { Clear(); _place = null; _title = null; _name = ""; }

    private static void Clear()
    {
        _row?.RemoveFromHierarchy();
        _row = null; Tabs.Clear(); On = false; _side = BarTabsRule.Side; _fitted = _brief = false;
    }

    private static bool Place()
    {
        if (_place != null) return true;
        var bar = Rail.Bar;
        _place = bar?.Q("SecondaryNavigationTabs", (string)null)?.hierarchy.parent;      // as wide as the room for tabs, and starts where they do
        _title = bar?.Q("MainTabText", (string)null)?.TryCast<TextElement>();
        if (_place != null && _title == null) { Note("the page's name was not found in the bar: its tabs stay on the page"); _place = null; }
        return _place != null;
    }

    // Every frame, and when FM opens a page: nothing to do unless a page has tabs of its own
    internal static void Frame()
    {
        if (_page == null) return;
        bool on = _page.panel != null && Rail.Beside && Place() && Ours() && Rail.Up(_title) && Rail.Up(_page);
        if (on == On) { if (on && !_fitted) Fit(); return; }
        if (on && _row == null) Build();
        On = on;
        _row.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
        Rail.LoneTab();                                  // FM's one tab for this page, under them
        if (on) Fit();
    }

    private static bool Ours()
    {
        if (_name == "") _name = Rail.RowName(_button).Trim();
        if (_name != "" && _title.text?.Trim() == _name) return true;
        if (!_told && Time.realtimeSinceStartup - _since > 3f) { _told = true; Note($"not shown: the bar says \"{_title.text}\", the list \"{_name}\""); }
        return false;
    }

    private static void Build()
    {
        _row = new VisualElement { name = "olr-bar-tabs", pickingMode = PickingMode.Ignore };
        var s = _row.style;
        s.position = Position.Absolute; s.left = 0; s.top = 0; s.height = 55;
        s.flexDirection = FlexDirection.Row; s.alignItems = Align.Center;
        for (int i = 0; i < _names.Length; i++)
        {
            int at = i;
            var (full, brief) = BarTabsRule.Forms(_names[i]);
            var t = new Tab { Whole = new VisualElement { pickingMode = PickingMode.Ignore }, Frame = new VisualElement(), Name = new Label(full) { pickingMode = PickingMode.Ignore }, Full = full, Short = brief };
            t.Whole.style.flexShrink = 0;
            foreach (var c in new[] { "navigation-_navigation-dropdown-menu_item_base-default", "align-items-center", "flex-no-shrink-class", "olr-nav-sub", "sitext-hover-cursor", "HasSIClickable" }) t.Frame.AddToClassList(c);
            t.Frame.RegisterCallback<ClickEvent>((EventCallback<ClickEvent>)(Action<ClickEvent>)(_ => Pressed(at)));
            var box = new VisualElement { pickingMode = PickingMode.Ignore };
            foreach (var c in new[] { "row-direction-normal", "align-items-center", "align-self-stretch", "flex-grow-class" }) box.AddToClassList(c);
            foreach (var c in new[] { "body-md", "secondary-navigation-tab-text", "align-self-stretch", "flex-grow-class", "padding-top-global-padding-extra-small" }) t.Name.AddToClassList(c);
            var n = t.Name.style;
            n.whiteSpace = WhiteSpace.NoWrap; n.marginLeft = n.marginRight = n.marginTop = n.marginBottom = 0;
            n.paddingLeft = n.paddingRight = n.paddingBottom = 0;
            t.Line = new VisualElement { pickingMode = PickingMode.Ignore }; t.Line.AddToClassList("olr-tab-line");
            box.Add(t.Name); box.Add(t.Line); t.Frame.Add(box); t.Whole.Add(t.Frame); _row.Add(t.Whole); Tabs.Add(t);
        }
        _place.Add(_row);
        Open(_open);
        Note($"{_names.Length} tabs of \"{_name}\" beside its name");
    }

    private static void Pressed(int i)
    {
        Open(i);                                         // at once; the page says so again when it has turned
        try { _press?.Invoke(i); } catch (Exception e) { Note("a press on a tab: " + Settings.FirstLine(e.Message)); }
    }

    // The tab at this point of the screen, or -1 (Expand: a press that FM's layer over an open tile took)
    internal static int At(Vector2 pos)
    {
        if (On) for (int i = 0; i < Tabs.Count; i++) if (Tabs[i].Frame.worldBound.Contains(pos)) return i;
        return -1;
    }

    private static float Wide(TextElement t, string s) => (float)Math.Ceiling(t.MeasureTextSize(s, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x);

    // Four times a second while they are there, and every frame until the first time they have a width: the club's name and the
    // words have theirs only once they are laid out
    internal static void Fit()
    {
        if (!On) return;
        float words = 0f, less = 0f, room = _place.layout.width;
        foreach (var t in Tabs)
        {
            float w = t.Name.layout.width;
            if (!(w > 0f)) return;
            if (t.Short == null) { words += w; continue; }
            if (t.FullW == 0f) { t.FullW = Wide(t.Name, t.Full); t.ShortW = Wide(t.Name, t.Short); }      // once
            words += t.FullW; less += t.FullW - t.ShortW;
        }
        _fitted = room > 0f;
        bool brief = less > 0f && BarTabsRule.Brief(words, Tabs.Count, room);
        if (brief) words -= less;
        if (brief != _brief)
        {
            _brief = brief;
            foreach (var t in Tabs) if (t.Short != null) { t.Name.text = brief ? t.Short : t.Full; Note($"\"{t.Name.text}\" in {room:0}"); }
        }
        float side = BarTabsRule.SideFor(words, Tabs.Count, room);
        if (Math.Abs(side - _side) < 0.5f) return;
        _side = side;
        bool own = side != BarTabsRule.Side;
        foreach (var t in Tabs)
        {
            t.Frame.style.paddingLeft = t.Frame.style.paddingRight = own ? new StyleLength(side) : new StyleLength(StyleKeyword.Null);
            t.Line.style.left = t.Line.style.right = own ? new StyleLength(-side) : new StyleLength(StyleKeyword.Null);     // as wide as the tab
        }
    }
}
