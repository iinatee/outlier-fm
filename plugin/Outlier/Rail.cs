using System;
using System.Collections.Generic;
using FM.UI;
using HarmonyLib;
using SI.Bindable;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// 0.10.17: the plugin's part of the page list down the left (navigation.py, navigation.uss; Nathan 22 Dec 20:44).
//  * FM's own title bar carries the list. While it is up, the element that holds every screen has the class olr-railed,
//    which makes the bar one row high and starts every page right of the list. Matches, team selection and full-screen
//    pages have other title bars: there the class goes and FM's pages take the whole width again.
//  * Squad opens on First Team (it opens on FM's overview tiles otherwise). FM has a setting for this (its start pages); a
//    choice made there wins. For FM's old Recruitment tab that setting no longer counts (0.10.22): its page is Targets, and
//    the pages it could be set to are rows of the list themselves.
//  * A main page with a single page in it: its one tab, which repeats the name beside it, is hidden.
//  * Our club's figures, muted at the right of their rows and after two of the tabs (they were beside the rows of FM's
//    drop-down menus): players, next match, budgets, contracts ending; injured and out on loan. Placed over free room, so
//    nothing moves when one arrives; the whole of it is in the row's tooltip.
//  * Messages: how many are unread, in a small red pill (0.10.23).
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
    private static VisualElement _bar, _rail, _holder, _recent, _tabs, _pages, _marks, _list, _nameEnd;
    private static float _free = -1f, _want = -1f;   // _want: the bookmarks' own height, -1 while they fill what is left
    private static bool _on, _told;
    private static float _lookAt, _height = -1f, _recentAt = -1f;
    private static int _notes, _parts;   // _parts: looks for what stands in the list, -1 once found
    private static PanelHistoryManager _history;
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
        _history = __instance;
        Marks.Turned(__instance, __0);                   // 0.12: the page a new bookmark would be
        _recentAt = Time.realtimeSinceStartup + 0.35f;   // once the page is up
        Menus.Turned();
        RecruitPages.Moved();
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
    }

    private static void Take(VisualElement bar, VisualElement rail)
    {
        _bar = bar; _rail = rail; _recent = null; _tabs = null; _height = _free = _want = -1f; Shown.Clear();
        _holder = null;
        for (var e = bar.hierarchy.parent; e != null; e = e.hierarchy.parent)
            if (e.name == "MainUIDocument-container") { _holder = e; break; }
        _on = false; _parts = 0; Rows.Clear(); TabTags.Clear();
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
        var name = _bar.Q(null, "main-nav-secondary-bar"); _nameEnd = name == null || name.hierarchy.childCount < 2 ? null : name.hierarchy[name.hierarchy.childCount - 1];
        if (_pages == null || _list == null) Note("the bookmarks were not found under the pages: no recent pages");
        else Marks.Take(_marks, _list);                  // 0.12: in categories
        Facts();
    }

    private static void Set()
    {
        if (_holder == null) return;
        bool on = _rail != null && _rail.panel != null && Up(_bar);
        if (on == _on) return;
        _on = on;
        _holder.EnableInClassList("olr-railed", on);
        if (!_told) { _told = true; Out.Line("rail: the page list is up; pages start beside it"); }
    }

    // Pages stand beside the list (olr-railed): not in matches, team selection and full-screen pages.
    public static bool Beside => _on;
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

    private static bool Up(VisualElement e)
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
            if (_rail.panel == null) { _rail = _bar = _recent = _tabs = _pages = _marks = _list = _nameEnd = null; return; }
            if (!_on) return;
            float h = _holder == null ? 0f : _holder.layout.height - BarH;
            if (h > 200f && Math.Abs(h - _height) > 0.5f) { _height = h; _rail.style.height = h; }
            Parts();
            LoneTab();
            if (Room() && _recentAt < 0f) _recentAt = now;
            Figures();
        }
        if (_on && _recentAt >= 0f && now >= _recentAt) { _recentAt = -1f; Recent(); }
    }

    private static void LoneTab()
    {
        _tabs ??= _bar.Q("SecondaryTabsList", (string)null);
        var one = _tabs?.Q(null, "olr-nav-sub");
        if (one == null) return;
        int n = 0;
        _tabs.Query(null, "streamed-list-view-item").ForEach((Il2CppSystem.Action<VisualElement>)(Action<VisualElement>)(e => { if (e.style.display != DisplayStyle.None) n++; }));
        var v = n == 1 ? Visibility.Hidden : Visibility.Visible;
        if (_tabs.style.visibility != v) _tabs.style.visibility = v;
        if (_nameEnd != null && _nameEnd.style.visibility != v) _nameEnd.style.visibility = v;   // the line between the name and its tabs
    }

    // How high the bookmarks are and what that leaves for the last pages. True when the room for those changed.
    private static bool Room()
    {
        if (_pages == null || _list == null || _height < 0f) return false;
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

    // ---- our club's figures ------------------------------------------------------------------------------------------

    private sealed class Row { public MenuFacts.Fact[] Facts; public string[] What; public VisualElement Frame; public TextElement Name; public Label Tag; public Func<(string Short, string What, string Whole)?> Ours; public bool Pill; }   // Ours: Outlier's own figure, before FM's
    private static readonly List<Row> Rows = new();
    private static readonly Dictionary<IntPtr, (TextElement Name, Label Tag)> TabTags = new();
    private static readonly Color Muted = new(0.56f, 0.61f, 0.67f);

    private static void Facts()
    {
        Rows.Clear(); TabTags.Clear();
        void Put(string button, MenuFacts.Fact[] facts, params string[] what) => One(button, null, facts, what);
        void One(string button, Func<(string, string, string)?> ours, MenuFacts.Fact[] facts, string[] what)
        {
            var frame = _rail.Q(button, (string)null)?.Q(null, "olr-nav-main");
            var name = frame?.Q(null, "portal-text")?.TryCast<TextElement>();
            if (name == null) { Note(button + " was not found: no figure there"); return; }
            var tag = Tag(frame, 12f);
            tag.style.right = 16; tag.style.top = 0; tag.style.bottom = 0;
            var r = new Row { Facts = facts, What = what, Frame = frame, Name = name, Tag = tag, Ours = ours };
            Rows.Add(r);
            Tip.Add(frame, _rail, (_, __) => Info(r));
        }
        Put("OlrMessagesButton", new[] { MenuFacts.Fact.Unread }, "Messages");
        if (Rows.Count > 0) Pill(Rows[0]);
        Put("SquadButton", new[] { MenuFacts.Fact.Players, MenuFacts.Fact.Injured, MenuFacts.Fact.OnLoan }, "Squad", "Injuries", "On loan");
        Put("OlrFixturesButton", new[] { MenuFacts.Fact.NextMatch }, "Next match");
        Put("OlrScoutingButton", new[] { MenuFacts.Fact.ScoutingBudget }, "Scouting budget");
        Put("OlrPlannerButton", new[] { MenuFacts.Fact.Ending }, "Contracts");
        One("RecruitmentButton", RecruitPages.TargetsBeside, Array.Empty<MenuFacts.Fact>(), Array.Empty<string>());
        One("OlrTransfersButton", RecruitPages.DealsBeside, new[] { MenuFacts.Fact.TransferBudget }, new[] { "Transfer budget" });
    }

    private static Label Tag(VisualElement at, float size)
    {
        var l = KeyFindings.Lbl(at, "", size, Muted);
        l.pickingMode = PickingMode.Ignore;
        l.style.position = Position.Absolute; l.AddToClassList("olr-rail-fact");
        l.style.unityTextAlign = TextAnchor.MiddleRight; l.style.whiteSpace = WhiteSpace.NoWrap;
        return l;
    }

    private static void Pill(Row r)
    {
        r.Pill = true;
        var s = r.Tag.style;
        s.top = 4; s.bottom = StyleKeyword.Auto; s.height = 16; s.minWidth = 16; s.paddingLeft = s.paddingRight = 5; s.paddingTop = s.paddingBottom = 0;
        s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = 8;
        s.backgroundColor = new Color(0.71f, 0.25f, 0.29f); s.color = Color.white; s.fontSize = 11f;
        s.unityFontStyleAndWeight = FontStyle.Bold; s.unityTextAlign = TextAnchor.MiddleCenter;
        s.display = DisplayStyle.None;
    }

    private static Tip.Info Info(Row r)
    {
        var i = new Tip.Info { Title = r.Name.text };
        if (r.Ours?.Invoke() is { } o) i.Row(o.What, o.Whole);
        for (int k = 0; k < r.Facts.Length; k++) { string s = Menus.Beside(r.Facts[k], true); if (s != "") i.Row(r.What[k], s); }
        return i.Rows.Count > 0 ? i : null;
    }

    private static void Say(Label l, string s) { if (l.text != s) l.text = s; }

    private static void Figures()
    {
        foreach (var r in Rows)
        {
            string s = r.Ours?.Invoke()?.Short ?? (r.Facts.Length > 0 ? Menus.Beside(r.Facts[0], false) : "");
            // a name in another language may need the room
            float free = r.Frame.layout.width - Around - r.Name.layout.width - 8f;
            Say(r.Tag, float.IsNaN(free) || s.Length * 6.6f + (r.Pill ? 10f : 0f) > free ? "" : s);
            if (!r.Pill) continue;
            var d = r.Tag.text == "" ? DisplayStyle.None : DisplayStyle.Flex;
            if (r.Tag.style.display != d) r.Tag.style.display = d;
        }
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
            Say(t.Tag, f == MenuFacts.Fact.None ? "" : Menus.Beside(f, false));
        }));
    }

    // ---- pages opened from Outlier's own (0.10.22) -------------------------------------------------------------------

    // Presses a row of the list, by its button's name; false when there is no list or no such row.
    internal static bool Press(string button) => Submit(_rail?.Q(button, (string)null)?.Q(null, "olr-nav-main") ?? _rail?.Q(button, (string)null));

    // Presses a tab of the open main page: the one of this name, else (the game in another language) the one at this place (-1: none).
    internal static bool PressTab(string name, int at)
    {
        _tabs ??= _bar?.Q("SecondaryTabsList", (string)null);
        if (_tabs == null) return false;
        var all = new List<VisualElement>(); VisualElement hit = null;
        _tabs.Query(null, "olr-nav-sub").ForEach((Il2CppSystem.Action<VisualElement>)(Action<VisualElement>)(e =>
        {
            if (!Up(e)) return;
            all.Add(e);
            if (e.Q(null, "secondary-navigation-tab-text")?.TryCast<TextElement>()?.text?.StartsWith(name, StringComparison.Ordinal) == true) hit ??= e;
        }));
        return Submit(hit ?? (at >= 0 && at < all.Count ? all[at] : null));
    }

    private static bool Submit(VisualElement part)
    {
        SIButton b = null;
        int up = 0;
        for (var e = part; e != null && b == null && up < 8; e = e.hierarchy.parent, up++) b = e.TryCast<SIButton>();
        b ??= Under(part, 0);
        if (b == null) return false;
        b.Submit();
        return true;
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
