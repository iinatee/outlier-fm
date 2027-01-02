using System;
using System.Collections.Generic;
using FM.UI;
using HarmonyLib;
using Il2CppInterop.Runtime;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// 0.10.17: the plugin's part of the page list down the left (navigation.py, navigation.uss; the owner 22 Dec 20:44).
//  * FM's own title bar carries the list. While it is up, the element that holds every screen has the class olr-railed,
//    which makes the bar one row high and starts every page right of the list. Matches, team selection and full-screen
//    pages have other title bars: there the class goes and FM's pages take the whole width again.
//  * Squad opens on First Team (it opens on FM's overview tiles otherwise). FM has a setting for this (its start pages); a
//    choice made there wins. For FM's old Recruitment tab that setting no longer counts (0.10.22): its page is Scouting, and
//    the pages it could be set to are rows of the list themselves.
//  * A main page with a single page in it: its one tab, which repeats the name beside it, is hidden.
//  * Messages: how many are unread, in a small red pill (0.10.23). The only figure beside a row: the grey ones (players, next match,
//    budgets, contracts ending, targets found) went after 0.30 (owner 25 Dec 14:19: "icons such as '2 days' for fixtures etc can be
//    removed. Message notifications can remain."); they stand in the tooltips.
//  * Two of the tabs have a figure after them: injured and out on loan.
//  * 0.14: every row, bookmark and button of the list has a tooltip (RailCards.cs: what it says; RailRead.cs: the facts; RailTip.cs:
//    how it looks). One look for the whole list, and only while the mouse is on it.
//  * The bookmarks are FM's own list, under the main pages (navigation.py). It takes the height that is left and scrolls; when
//    its rows need less, it gets just that.
//    0.12: in categories, with pages of his own among them (Marks.cs); FM's list then lies hidden under those.
//  * The last pages visited, under FM's own list when there is room for two or more (not under the categories). FM keeps them for its Back button; a
//    click asks FM to go back to one. (Never shown up to 0.10.20: the room was measured under an element that filled the list.)
// Without the list in FM's files (the old bars), nothing here does anything.
internal static class Rail
{
    private const float BarH = 56f, RowH = 20f, TitleH = 35f, MarkTop = 7f, MarkHead = 30f, MarkH = 20f, LookEvery = 0.25f;
    private const float Around = 58f;   // of a row: its edges, the icon and the gap after it
    private const int Most = 5;
    private static VisualElement _bar, _rail, _holder, _recent, _tabs, _pages, _marks, _list;
    private static float _free = -1f, _want = -1f;   // _want: the bookmarks' own height, -1 while they fill what is left
    private static bool _on, _told;
    private static float _lookAt, _height = -1f, _recentAt = -1f;
    private static int _notes, _parts;   // _parts: looks for what stands in the list, -1 once found
    private static PanelHistoryManager _history;
    private static int _historyAt = -1;
    // The number of the page that is open or has begun to open, 0 for none (MarkPages)
    internal static uint OpenPage() => MarkPages.Next(_history, _historyAt).Uid;
    internal static (PanelHistoryManager Of, int At) History => (_history, _historyAt);
    private static readonly List<(string Label, int Index)> Shown = new();

    // FM's numbers for the pages (their PanelID): the main page, and the page it opens on
    private const uint Squad = 1355920640, FirstTeam = 1381513472, Recruitment = 445212160;

    private static void Note(string s) { if (_notes++ < 40) Out.Line("rail: " + s); }

    public static void Install(Harmony h)
    {
        try
        {
            h.Patch(AccessTools.Method(typeof(PrimaryNavigationOverrideStore), nameof(PrimaryNavigationOverrideStore.TryGetOverride)),
                postfix: new HarmonyMethod(typeof(Rail), nameof(OverridePostfix)));
        }
        catch (Exception e) { Note("Squad opens on FM's overview: " + Settings.FirstLine(e.Message)); }
        try
        {
            h.Patch(AccessTools.Method(typeof(PanelHistoryManager), nameof(PanelHistoryManager.OnHistoryIndexChanged)),
                postfix: new HarmonyMethod(typeof(Rail), nameof(HistoryPostfix)));
        }
        catch (Exception e) { Note("no recent pages: " + Settings.FirstLine(e.Message)); }
    }

    private static void OverridePostfix(HumanJobState jobState, uint mainPanelUID, ref uint overridePanelUID, ref bool __result)
    {
        if (_rail == null || (int)jobState != 2) return;   // 2: a club's manager
        if (mainPanelUID == Recruitment) { __result = false; return; }
        if (__result || mainPanelUID != Squad) return;
        overridePanelUID = FirstTeam;
        __result = true;
    }

    private static void HistoryPostfix(PanelHistoryManager __instance, int __0)
    {
        _history = __instance; _historyAt = __0;
        PrefReturn.Turned(__instance, __0);
        Marks.Turned(__instance, __0);                   // 0.12: the page a new bookmark would be
        _recentAt = Time.realtimeSinceStartup + 0.35f;   // once the page is up
        _quickUntil = Time.realtimeSinceStartup + 0.6f;  // 0.19: the figures of the page's own tabs, as they come up
        Menus.Turned(); Mail.Turned();
        RecruitPages.Moved(); TrainingPages.Moved(); PlannerPages.Moved();
        RailRead.Moved();
        _left = _over; Tip.Again();                       // it would lie over the page just opened
        var (began, whole) = MarkPages.Next(__instance, __0); Glide.Begins(began, whole);
        Watch("the page began");
    }

    // Every screen FM opens comes by here before its first frame (Fade.PanelPostfix).
    public static void Opened(VisualElement screen)
    {
        if (screen == null) return;
        if (_rail == null || _rail.panel == null)
        {
            var bar = screen.name == "OverviewTitleBar" ? screen : null;
            if (bar == null) for (var e = screen; e != null && bar == null; e = e.hierarchy.parent) if (e.name == "MainUIDocument-container") bar = e.Q("OverviewTitleBar", (string)null);
            var rail = bar?.Q(null, "olr-rail");
            if (rail != null) Take(bar, rail);
        }
        Set();
        BarTabs.Frame();
    }

    private static void Take(VisualElement bar, VisualElement rail)
    {
        Tip.Gone(_rail); BarTabs.NewBar(); BarName.NewBar();
        _bar = bar; _rail = rail; _recent = null; _tabs = null; _height = _free = _want = -1f; Shown.Clear();
        _holder = null;
        for (var e = bar.hierarchy.parent; e != null; e = e.hierarchy.parent)
            if (e.name == "MainUIDocument-container") { _holder = e; break; }
        RailFold.Take(bar, rail, _holder); Glide.Take(bar, rail);
        _on = false; _parts = 0; _mail = null; Mains.Clear(); TabTags.Clear(); _over = _left = ""; _watchAt = -1f;
        Parts();
        if (_holder == null) Note("the element that holds FM's screens was not found: pages keep their full width under the list");
    }

    // What stands in the list. After a match FM puts its title bar up again and fills it a moment later (22 Dec: the list lost
    // its figures there), so this is asked again at every look until all of it is there.
    private static void Parts()
    {
        if (_parts < 0 || _rail == null) return;
        _parts++;
        bool last = _parts > 120;
        _pages = _rail.Q("employed-switch", (string)null); _marks = _rail.Q(null, "olr-rail-marks"); _list = _marks?.Q("BookmarksList", (string)null);
        if (!last && (_pages == null || _list == null || _rail.Q("OlrTransfersButton", (string)null)?.Q(null, "portal-text") == null)) return;
        if (_parts > 1) Note($"the list was filled after {_parts} looks");
        _parts = -1;
        Fill();
        if (_pages == null || _list == null) Note("the bookmarks were not found under the pages: no recent pages");
        else Marks.Take(_marks, _list);                  // 0.12: in categories
        Facts();
        if (Settings.On("ListTips"))
        {
            foreach (var (button, key) in RailCards.Pages)
            {
                var frame = _rail.Q(button, (string)null)?.Q(null, "olr-nav-main");
                if (frame?.Q(null, "portal-text")?.TryCast<TextElement>() is { } says) Mains.Add((key, frame, says)); else Note(button + " was not found: no tooltip there");
            }
            Tip.Add(_rail, null, Told, true);
        }
        if (Settings.On("ListPress")) try { Listen(); } catch (Exception e) { Note("a page opens as the mouse comes up: " + Settings.FirstLine(e.Message)); }
    }

    // ---- a press on a main page (after 0.38.1) ---------------------------------------------------------------------------
    // The owner 26 Dec 2026, on 0.38: "going back to messages is a tiny pause - all of FM's screens seem to have this." FM's buttons act as the mouse comes
    // up, 35 to 50 ms after it went down in his log. A row of the list acts as it goes down: the same as its click (SIButton.Submit), and FM's own handler
    // doesn't hear of that press, so nothing opens twice. The list hears it first, as a card does (CardCancel). Rows that can't be pressed now, other
    // buttons of the mouse, the bookmarks and whatever fails: FM's way.
    private static readonly Dictionary<IntPtr, (SIButton Of, string Button)> Rows = new();
    private static EventCallback<PointerDownEvent> _down;
    private static object _downKept;
    private static void Listen()
    {
        Rows.Clear();
        foreach (var (button, _) in RailCards.Pages)
            if (ButtonOf(_rail.Q(button, (string)null)?.Q(null, "olr-nav-main") ?? _rail.Q(button, (string)null)) is { } b) Rows[b.Pointer] = (b, button);
        if (Rows.Count == 0) return;
        if (_down == null)
        {
            Action<PointerDownEvent> down = e => { try { Down(e); } catch (Exception x) { Rows.Clear(); Note("a page opens as the mouse comes up: " + Settings.FirstLine(x.Message)); } };
            _down = DelegateSupport.ConvertDelegate<EventCallback<PointerDownEvent>>(down); _downKept = down;
        }
        _rail.RegisterCallback(_down, TrickleDown.TrickleDown);
    }

    private static void Down(PointerDownEvent e)
    {
        if (!_on || Rows.Count == 0 || e.button != 0 || e.pointerId != PointerId.mousePointerId || e.target?.TryCast<VisualElement>() is not { } at) return;
        int up = 0;
        for (var a = at; a != null && up < 12 && a.Pointer != _rail.Pointer; a = a.hierarchy.parent, up++)
        {
            if (!Rows.TryGetValue(a.Pointer, out var row)) continue;
            if (Marks.Busy || !row.Of.CanSubmit || !row.Of.enabledInHierarchy) return;
            _left = _over; Tip.Drop(); Watch("the press");  // after 0.41.0: what it says is over with the press, and isn't to be in the picture of the page that is left
            // after 0.51.0: FM begins on the page once the mark is there, or both would stop half-way (Glide). One that stands open is there at once
            bool stands = HomeTurn.Stands(row.Button);
            PrefReturn.Pressed(); PageStay.Pressed(); HomeTurn.Pressed(row.Button); PageKeep.Pressed(row.Button); Glide.Pressed(row.Button, !stands); PagePicture.Press(row.Button);
            if (stands) { Glide.Stop(); row.Of.Submit(); } else { bool card = ContinueCard.On; Glide.Then(() => Submit(row.Of, row.Button, card)); }
            e.StopImmediatePropagation();
            return;
        }
    }

    // card: the game was going on as the row was pressed, and FM lets it be pressed then
    private static void Submit(SIButton of, string button, bool card)
    {
        if (!_on || of.panel == null || Marks.Busy || !of.CanSubmit || !of.enabledInHierarchy || ContinueCard.On && !card) { Glide.Not(); return; }
        PagePicture.Goes(button); of.Submit();
    }

    private static void Set()
    {
        if (_holder == null) return;
        bool on = _rail != null && _rail.panel != null && Up(_bar);
        if (on == _on) return;
        _on = on;
        _holder.EnableInClassList("olr-railed", on);
        RailFold.Beside(on);
        if (!_told) { _told = true; Out.Line("rail: the page list is up; pages start beside it"); }
    }

    // PagePicture, while the whole screen is covered: at once, not at the next look
    internal static void Turned() => Set();

    // Pages stand beside the list (olr-railed): not in matches, team selection and full-screen pages.
    public static bool Beside => _on;
    // Where the pages stand, right of the list and under the bar
    internal static Rect Pages
    {
        get
        {
            if (_rail?.panel == null || _holder?.panel == null) return default;
            var all = _holder.worldBound; float left = RailFold.Slim ? all.x + RailFoldRule.Strip : Math.Max(all.x, _rail.worldBound.xMax), top = all.y + BarH;
            return new Rect(left, top, all.xMax - left, all.yMax - top);
        }
    }
    // The bar's part that belongs to the page: from its name to Search, down to the foot of the club's strip
    internal static Rect Strip
    {
        get
        {
            if (_bar?.panel == null || _holder?.panel == null) return default;
            var name = _bar.Q(null, "main-nav-secondary-bar"); var end = _bar.Q("RightAlignedContainer", (string)null);
            if (name == null || name.hierarchy.childCount == 0 || end == null) return default;
            float top = _holder.worldBound.y, left = name.hierarchy[0].worldBound.x, right = end.worldBound.x;
            return right - left > 100f ? new Rect(left, top, right - left, BarH) : default;
        }
    }
    internal static bool MouseOnStrip { get { var at = PointerDeviceState.GetPointerPosition(0, ContextType.Player); return Strip.Contains(new Vector2(at.x, at.y)); } }
    internal static bool MouseIn
    {
        get { if (!_on || _rail?.panel == null) return false; var at = PointerDeviceState.GetPointerPosition(0, ContextType.Player); return _rail.worldBound.Contains(new Vector2(at.x, at.y)); }
    }
    // The open main page, as the bar has it
    internal static string PageName
    {
        get { try { var b = _bar?.Q(null, "main-nav-secondary-bar"); return b == null || b.hierarchy.childCount == 0 ? "" : First(b.hierarchy[0], 0)?.text ?? ""; } catch { return ""; } }
    }
    private static TextElement First(VisualElement e, int d)
    {
        if (e == null || d > 6 || e.style.display == DisplayStyle.None) return null;
        if (e.TryCast<TextElement>() is { } t && !string.IsNullOrWhiteSpace(t.text)) return t;
        for (int i = 0; i < e.hierarchy.childCount; i++) if (First(e.hierarchy[i], d + 1) is { } x) return x;
        return null;
    }

    internal static VisualElement Bar => _rail?.panel == null ? null : _bar;
    // What a main page is called in the list, by its button's name
    internal static string RowName(string button) => _rail?.Q(button, (string)null)?.Q(null, "portal-text")?.TryCast<TextElement>()?.text ?? "";

    internal static bool Up(VisualElement e)
    {
        for (; e != null; e = e.hierarchy.parent) if (e.style.display == DisplayStyle.None) return false;
        return true;
    }

    public static void Tick(float now)
    {
        if (_rail == null) return;
        if (now >= _lookAt)
        {
            _lookAt = now + LookEvery;
            Set();
            if (_rail.panel == null) { Glide.Drop(); Tip.Gone(_rail); BarTabs.NewBar(); BarName.NewBar(); Mains.Clear(); _rail = _bar = _recent = _tabs = _pages = _marks = _list = null; return; }
            if (!_on) return;
            float h = _holder == null ? 0f : _holder.layout.height - BarH;
            if (h > 200f && Math.Abs(h - _height) > 0.5f) { _height = h; _rail.style.height = h; }
            Parts(); RailFold.Look(now);
            TabLists.Look(Marks.Module, now);
            LoneTab(); BarTabs.Fit(); BarName.Look(_bar);
            if (RailFold.On) RailFold.Bar(PageName);
            if (Room() && _recentAt < 0f) _recentAt = now;
            Figures();
        }
        else if (_on && now >= _figuresAt && (_fresh || now < _quickUntil)) Figures();
        if (_on && now < _quickUntil) { BarName.Look(_bar); if (RailFold.On) RailFold.Bar(PageName); }  // 0.33: a long name, as its page comes up
        if (_on && _recentAt >= 0f && now >= _recentAt) { _recentAt = -1f; Recent(); }
        BarTabs.Frame();
        if (_on) TabLists.Named(Marks.Module, now);
        if (_on && RailFold.Slim) { var at = PointerDeviceState.GetPointerPosition(0, ContextType.Player); RailFold.Tick(now, new Vector2(at.x, at.y)); }
        if (_watchAt >= 0f) Watched(now);
        if (_on && Mains.Count > 0) { Mouse(); RailRead.Tick(now); }
        Glide.Tick(now);
    }

    // A page with tabs of its own in the bar (BarTabs) has one tab of FM's too.
    internal static void LoneTab()
    {
        _tabs ??= _bar?.Q("SecondaryTabsList", (string)null);
        var one = _tabs?.Q(null, "olr-nav-sub");
        if (one == null && !(BarTabs.On && _tabs != null)) return;
        int n = 0;
        _tabs.Query(null, "streamed-list-view-item").ForEach((Il2CppSystem.Action<VisualElement>)(Action<VisualElement>)(e => { if (e.style.display != DisplayStyle.None) n++; }));
        var v = n == 1 || BarTabs.On || TabLists.Stale ? Visibility.Hidden : Visibility.Visible;
        if (_tabs.style.visibility != v) _tabs.style.visibility = v;
    }

    // The bookmarks take all that is left, with nothing under them, until Room() says otherwise
    private static void Fill()
    {
        _want = _free = -1f;
        if (_marks == null) return;
        _marks.style.flexGrow = 1f; _marks.style.flexBasis = new StyleLength(0f); _marks.style.height = new StyleLength(StyleKeyword.Auto);
        _marks.hierarchy.parent?.Q("olr-rail-recent", (string)null)?.RemoveFromHierarchy();
        _recent = null; Shown.Clear();
    }

    // How high the bookmarks are and what that leaves for the last pages. True when the room for those changed.
    // Not before the list is filled. In a new game FM has its bar up with a row or two of its bookmarks 6 s before the pages' names: up to
    // 0.30 they were made as high as those rows then, and stayed so once the categories stood there (owner 25 Dec 14:13).
    private static bool Room()
    {
        if (_pages == null || _list == null || _height < 0f || _parts >= 0) return false;
        if (Marks.On) return false;                      // 0.12: the categories fill what is left, and scroll
        float room = _height - 8f - _pages.layout.height - MarkTop, list = _list.layout.height;
        if (float.IsNaN(room) || float.IsNaN(list)) return false;
        float want = 0f;
        if (_marks.resolvedStyle.display != DisplayStyle.None)
        {
            int n = 0;
            _list.Query("BookmarkButton", (string)null).ForEach((Il2CppSystem.Action<VisualElement>)(Action<VisualElement>)(e => { if (Up(e) && e.layout.height > 1f) n++; }));
            float all = _list.Q("unity-content-container", (string)null)?.layout.height ?? 0f;
            if (n == 0) want = room;   // not there yet: a list made too low to show a row might never make one
            else want = MarkHead + RailRoom.Rows(n, float.IsNaN(all) ? 0f : all, list, MarkH);
        }
        var (own, free) = RailRoom.Share(room, want, TitleH, RowH);
        if (own ? Math.Abs(_want - want) > 0.5f : _want >= 0f)
        {
            _want = own ? want : -1f;
            _marks.style.flexGrow = own ? 0f : 1f;
            _marks.style.flexBasis = own ? new StyleLength(StyleKeyword.Auto) : new StyleLength(0f);
            _marks.style.height = own ? new StyleLength(want) : new StyleLength(StyleKeyword.Auto);
        }
        if (Math.Abs(free - _free) < 0.5f) return false;
        _free = free;
        return true;
    }

    // ---- the unread messages, and the figures of two tabs ------------------------------------------------------------

    private sealed class Row { public VisualElement Frame; public TextElement Name; public Label Tag; }
    private static Row _mail;
    private static readonly Dictionary<IntPtr, (TextElement Name, Label Tag)> TabTags = new();
    private static readonly Color Muted = new(0.56f, 0.61f, 0.67f);

    private static void Facts()
    {
        _mail = null; TabTags.Clear();
        var frame = _rail.Q("OlrMessagesButton", (string)null)?.Q(null, "olr-nav-main");
        var name = frame?.Q(null, "portal-text")?.TryCast<TextElement>();
        if (name == null) { Note("OlrMessagesButton was not found: no count there"); return; }
        var tag = Tag(frame, 11f);
        tag.style.right = 16;
        Pill(tag);
        _mail = new Row { Frame = frame, Name = name, Tag = tag };
    }

    // ---- the tooltips (0.14) -----------------------------------------------------------------------------------------

    private static readonly List<(string Key, VisualElement Frame, TextElement Name)> Mains = new();
    private static string _over = "", _left = "";        // the row the mouse is on; the one its tooltip was taken away from, until the mouse has been elsewhere
    private static Rect _where;
    private static readonly RailRest Rest = new();       // a tooltip only for a mouse that stays on a row
    private static RailCard _said; private static string _saidOf = ""; private static float _saidAt;

    // What a main page is called in the list, by its key
    private static string NameOf(string key) { foreach (var m in Mains) if (m.Key == key) return m.Name.text; return ""; }

    // local: the mouse in the list
    private static Tip.Info Told(Vector2 local, Rect _)
    {
        var at = _rail.LocalToWorld(local);
        string row = ""; Rect where = default; Func<RailCard> card = null;
        if (_on && !Marks.Busy)
        {
            foreach (var (key, frame, name) in Mains)
            {
                var b = frame.worldBound;
                if (!b.Contains(at)) continue;
                row = key; where = b; card = () => RailCards.Page(key, name.text, RailRead.Now());
                break;
            }
            if (card == null && Marks.On) (row, where, card) = Marks.Told(at, NameOf);
        }
        if (row != _left) _left = "";
        _over = row; _where = where;
        float now = Time.realtimeSinceStartup;
        if (!Rest.On(row, now) || card == null || _left != "") { _saidOf = ""; return null; }
        if (_saidOf != row || now - _saidAt > 0.25f) { _said = card(); _saidOf = row; _saidAt = now; }      // not for each step of the mouse
        return _said == null ? null : new Tip.Info { Card = _said, Beside = new Vector2(_rail.worldBound.xMax, where.center.y) };
    }

    // Every frame while the mouse is on a row: its tooltip comes once the mouse has stayed there (RailRest). A press takes it away
    // (a page opens, a category folds, FM's cog opens its panel there), and it may come back once the mouse has been elsewhere
    private static void Mouse()
    {
        if (_over == "") return;
        var at = PointerDeviceState.GetPointerPosition(0, ContextType.Player);
        float now = Time.realtimeSinceStartup;
        if (!_where.Contains(new Vector2(at.x, at.y))) { _over = _left = ""; Rest.On("", now); return; }
        if (Rest.Due(now)) Tip.Again();
        if (_left == "" && UnityEngine.InputSystem.Mouse.current?.leftButton.isPressed == true) { _left = _over; Tip.Again(); Watch("the press"); PrefReturn.Pressed(); PageStay.Pressed(); }
    }

    // 0.19, for the log ("Sidebar is slow to update."): how long after a press, or after a page has begun, FM lights another main page
    private static string _watchWas = "", _watchOf = "", _begun = "";
    private static float _watchAt = -1f;
    private static int _watched, _rowsTold;
    private static string LitRow()
    {
        foreach (var (key, frame, _) in Mains)
        {
            int up = 0;
            for (var e = frame; e != null && up < 5; e = e.hierarchy.parent, up++) if (e.ClassListContains("navigation-tab-portal-default-active-true")) return key;
        }
        return "";
    }
    private static void Watch(string of)
    {
        float now = Time.realtimeSinceStartup;
        if (_watchAt >= 0f && of != "the press") { if (_begun == "") _begun = $", {(now - _watchAt) * 1000:0} ms to the page's beginning"; return; }      // the page that press opens
        if (_watched >= 30 || !_on || Mains.Count == 0) return;
        _watchWas = LitRow(); _watchOf = of; _watchAt = now; _begun = ""; _watched++;
    }
    private static void Watched(float now)
    {
        string lit = LitRow();
        if (lit != _watchWas) { if (_rowsTold++ < 10) Note($"the lit row is {(lit == "" ? "none" : lit)} {(now - _watchAt) * 1000:0} ms after {_watchOf}{_begun}"); _watchAt = -1f; }
        else if (now - _watchAt > 1.5f) _watchAt = -1f;
    }

    private static Label Tag(VisualElement at, float size)
    {
        var l = KeyFindings.Lbl(at, "", size, Muted);
        l.pickingMode = PickingMode.Ignore;
        l.style.position = Position.Absolute; l.AddToClassList("olr-rail-fact");
        l.style.unityTextAlign = TextAnchor.MiddleRight; l.style.whiteSpace = WhiteSpace.NoWrap;
        return l;
    }

    // A tab's figure on a blue ground, or as it is otherwise
    private static void Blue(Label l, bool on)
    {
        if (!on && !l.ClassListContains("olr-tab-blue")) return; var s = l.style; l.EnableInClassList("olr-tab-blue", on);
        if (!on) { s.backgroundColor = StyleKeyword.Null; s.color = Muted; s.height = StyleKeyword.Null; s.marginTop = 0; s.bottom = 0; s.top = 3; s.right = 1; s.paddingLeft = s.paddingRight = 0; s.unityFontStyleAndWeight = StyleKeyword.Null; s.unityTextAlign = TextAnchor.MiddleRight; return; }
        s.top = new Length(50, LengthUnit.Percent); s.marginTop = -9; s.height = 18; s.bottom = StyleKeyword.Auto; s.right = 5; s.paddingLeft = s.paddingRight = MenuFacts.PillSide; s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = 9;
        s.backgroundColor = new Color(0.247f, 0.4f, 0.565f); s.color = Color.white; s.unityFontStyleAndWeight = FontStyle.Bold; s.unityTextAlign = TextAnchor.MiddleCenter;
    }

    private static void Pill(Label l)
    {
        var s = l.style;
        s.top = 4; s.bottom = StyleKeyword.Auto; s.height = 16; s.minWidth = 16; s.paddingLeft = s.paddingRight = 5; s.paddingTop = s.paddingBottom = 0;
        s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = 8;
        s.backgroundColor = new Color(0.71f, 0.25f, 0.29f); s.color = Color.white;
        s.unityFontStyleAndWeight = FontStyle.Bold; s.unityTextAlign = TextAnchor.MiddleCenter;
        s.display = DisplayStyle.None;
    }

    private static void Say(Label l, string s) { if (l.text != s) l.text = s; }

    // 0.19: a figure is new: it is written within a few frames, not at the next look
    internal static void Fresh() => _fresh = true;
    private static bool _fresh;
    private static float _figuresAt, _quickUntil = -1f;

    // 0.19.1: there is one unread message more or fewer: written in the frame FM says so (Mail.cs)
    internal static void Mailed()
    {
        if (_on && _rail?.panel != null && _mail != null) Unread(); else _fresh = true;
    }

    // Whether the rows of a club's manager stand in the list (without a job, FM has others there); true until they are known not to
    internal static bool RowsUp => _mail == null || _mail.Frame.panel == null || Up(_mail.Frame);

    private static void Unread()
    {
        string s = Menus.Beside(MenuFacts.Fact.Unread);
        // a name in another language may need the room
        if (RailFold.Unread(_mail.Tag, s)) return;
        float free = _mail.Frame.layout.width - Around - _mail.Name.layout.width - 8f;
        Say(_mail.Tag, float.IsNaN(free) || s.Length * 6.6f + 10f > free ? "" : s);
        var d = _mail.Tag.text == "" ? DisplayStyle.None : DisplayStyle.Flex;
        if (_mail.Tag.style.display != d) _mail.Tag.style.display = d;
    }

    private static void Figures()
    {
        _fresh = false; _figuresAt = Time.realtimeSinceStartup + 0.06f;
        if (_mail != null) Unread();
        if (_tabs == null) return;
        _tabs.Query(null, "secondary-navigation-tab-text").ForEach((Il2CppSystem.Action<VisualElement>)(Action<VisualElement>)(e =>
        {
            if (!TabTags.TryGetValue(e.Pointer, out var t))
            {
                var name = e.TryCast<TextElement>();
                VisualElement tab = e;
                while (tab != null && !tab.ClassListContains("olr-nav-sub")) tab = tab.hierarchy.parent;
                if (name == null || tab == null) return;
                if (TabTags.Count > 120) TabTags.Clear();
                var old = tab.Q("olr-tab-figure", (string)null)?.TryCast<Label>();
                var tag = old ?? Tag(tab, 11f);
                tag.name = "olr-tab-figure";
                tag.style.right = 1; tag.style.top = 3; tag.style.bottom = 0;
                TabTags[e.Pointer] = t = (name, tag);
            }
            var f = t.Name.text switch { "Medical Centre" => MenuFacts.Fact.Injured, "Loans" => MenuFacts.Fact.OnLoan, _ => MenuFacts.Fact.None };
            bool waits = t.Name.text == "Scout Reports"; string s = waits ? RecruitPages.Waiting : f == MenuFacts.Fact.None ? "" : Menus.Beside(f);      // how many reports are still to be decided on, in a pill
            if (t.Tag.text == s) return;
            t.Tag.text = s; Blue(t.Tag, waits && s != "");
            // 0.19: "Loans55" in 0.18: two numerals filled the tab's edge. The room is made beside the name: the line under both grows with it
            t.Name.style.marginRight = (waits && s != "" ? MenuFacts.PillGap(s) : MenuFacts.TabGap(s)) is > 0f and var gap ? new StyleLength(gap) : new StyleLength(StyleKeyword.Null);
        }));
    }

    // ---- pages opened from Outlier's own (0.10.22) -------------------------------------------------------------------

    // Presses a row of the list, by its button's name; false when there is no list or no such row.
    // What holds every screen of FM's (its sheets reach there, not up to the panel's root), and a part with FM's font
    internal static VisualElement Holder => _rail?.panel == null ? null : _holder;
    internal static VisualElement Words => _rail?.panel == null ? null : _rail;
    internal static bool Press(string button) => Submit(_rail?.Q(button, (string)null)?.Q(null, "olr-nav-main") ?? _rail?.Q(button, (string)null));

    // Presses a tab of the open main page: the one of this name, else (the game in another language) the one at this place (-1: none).
    internal static bool PressTab(string name, int at) => Submit(TabOf(name, at));
    internal static bool HasTab(string name, int at) => TabOf(name, at) != null;
    private static VisualElement TabOf(string name, int at)
    {
        _tabs ??= _bar?.Q("SecondaryTabsList", (string)null);
        if (_tabs == null) return null;
        var all = new List<VisualElement>(); VisualElement hit = null;
        _tabs.Query(null, "olr-nav-sub").ForEach((Il2CppSystem.Action<VisualElement>)(Action<VisualElement>)(e =>
        {
            if (!Up(e)) return;
            all.Add(e);
            if (e.Q(null, "secondary-navigation-tab-text")?.TryCast<TextElement>()?.text?.StartsWith(name, StringComparison.Ordinal) == true) hit ??= e;
        }));
        return hit ?? (at >= 0 && at < all.Count ? all[at] : null);
    }

    // The tab FM shows as the open one, by its name; "" for none
    internal static string LitTab()
    {
        string s = "";
        try
        {
            _tabs?.Query(null, "navigation-secondary-text-portal-default-active-true").ForEach((Il2CppSystem.Action<VisualElement>)(Action<VisualElement>)(e =>
            {
                if (s == "" && Up(e) && (e.Q(null, "secondary-navigation-tab-text") ?? e).TryCast<TextElement>()?.text is { } t) s = t;
            }));
        }
        catch { }
        return s;
    }

    private static SIButton ButtonOf(VisualElement part)
    {
        SIButton b = null;
        int up = 0;
        for (var e = part; e != null && b == null && up < 8; e = e.hierarchy.parent, up++) b = e.TryCast<SIButton>();
        return b ?? Under(part, 0);
    }
    private static bool Submit(VisualElement part)
    {
        if (ButtonOf(part) is { } b) { b.Submit(); return true; }
        // A tab with pages of its own under it (Stats, Stages, About) is a drop-down of FM's, not a button. A click on it sends its own events, which
        // open the tab's first page, and only the mouse over it opens its list (SIDropdown.HandleClick; "All stats" did nothing in 0.15)
        for (var e = part; e != null; e = e.hierarchy.parent)
        {
            if (e.TryCast<SIDropdown>() is { } d)
            {
                if (d.LeftClickEvents == null) return false;
                GameSubsystems.Get<UIEventQueue>().QueueEvents(d.LeftClickEvents);
                return true;
            }
            if (e.Pointer == _tabs?.Pointer) break;
        }
        return false;
    }
    private static SIButton Under(VisualElement e, int d)
    {
        if (e == null || d > 8) return null;
        if (e.TryCast<SIButton>() is { } b) return b;
        for (int i = 0; i < e.hierarchy.childCount; i++) if (Under(e.hierarchy[i], d + 1) is { } x) return x;
        return null;
    }

    // FM's own words for each page it can go back to (PanelHistoryManager.ComposeRowLabel), the newest first, each once.
    private static void Recent()
    {
        var m = _history;
        if (m == null || _rail?.panel == null || _pages == null || Marks.On) return;
        var rows = new List<(string, int)>();
        int most = RailRoom.Recent(_free, TitleH, RowH, Most);   // no more than fit under the bookmarks
        try
        {
            var list = m.m_history;
            int n = list.Count;
            string here = null;
            for (int i = n - 1; i >= 0 && i > n - 16 && rows.Count < most; i--)
            {
                var node = list[i];
                string s = m.ComposeRowLabel(ref node);
                if (string.IsNullOrWhiteSpace(s)) continue;
                here ??= s;
                if (s == here || rows.Exists(r => r.Item1 == s)) continue;
                rows.Add((s, i));
            }
        }
        catch (Exception e) { Note("the last pages could not be read: " + Settings.FirstLine(e.Message)); _history = null; return; }
        bool same = rows.Count == Shown.Count;
        for (int i = 0; same && i < rows.Count; i++) same = rows[i].Item1 == Shown[i].Label && rows[i].Item2 == Shown[i].Index;
        if (same) return;
        Shown.Clear();
        foreach (var r in rows) Shown.Add((r.Item1, r.Item2));
        if (_recent == null)
        {
            _recent = new VisualElement { name = "olr-rail-recent" };
            _recent.style.alignSelf = Align.Stretch; _recent.style.flexShrink = 0f;
            _marks.hierarchy.parent.hierarchy.Add(_recent);
        }
        _recent.Clear();
        if (Shown.Count == 0) return;
        var title = new Label("RECENT") { pickingMode = PickingMode.Ignore };
        title.AddToClassList("olr-rail-title");
        _recent.Add(title);
        for (int i = 0; i < Shown.Count; i++)
        {
            int at = i;
            var row = new Label(Shown[i].Label);
            row.AddToClassList("olr-rail-recent"); row.AddToClassList("HasSIClickable");
            row.style.height = RowH;
            row.RegisterCallback<ClickEvent>((EventCallback<ClickEvent>)(Action<ClickEvent>)(_ => Go(at)));
            _recent.Add(row);
        }
    }

    private static void Go(int at)
    {
        try
        {
            if (at >= Shown.Count || _history == null) return;
            var (label, index) = Shown[at];
            var list = _history.m_history;
            if (index >= list.Count) return;
            var node = list[index];
            if (_history.ComposeRowLabel(ref node) != label) { _recentAt = Time.realtimeSinceStartup; return; }   // the list has moved on
            _history.ReturnToPanel(index);
        }
        catch (Exception e) { Note("the page could not be opened: " + Settings.FirstLine(e.Message)); }
    }
}
