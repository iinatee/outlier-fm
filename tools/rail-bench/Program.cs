// See rail-bench.csproj. Exit code 1 and the failed lines when something isn't as it should be.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FM.UI;
using Outlier;
using SI.Bindable;
using UnityEngine;
using UnityEngine.UIElements;

internal static class Program
{
    private static int _bad, _n;
    private static VisualElement _root, _holder, _bar, _rail, _marks, _fmRows; private static GameWorldTabsAndBookmarksModule _module; private static readonly PanelHistoryManager History = new();

    // FM's bookmarks in the new Crystal Palace save, as far as Nathan's picture shows them, and two whose pages have a row above
    private static readonly (string, uint)[] Chosen = { ("Around The World", 3720559107), ("Shortlists", 811968000), ("First Team", 1381513472), ("Transfer Activity", 1361953024) };
    private static readonly string[] Buttons = { "PortalButton", "OlrMessagesButton", "OlrFixturesButton", "OlrCompetitionsButton", "OlrNewsButton", "SquadButton", "ClubTacticsButton", "TrainingButton", "OlrDataHubButton", "OlrYouthButton", "RecruitmentButton", "OlrPlayersButton", "OlrScoutingButton", "OlrPlannerButton", "OlrTransfersButton", "ClubButton", "OlrFinancesButton", "OlrStaffButton", "OlrCareerButton" };

    private static void Is(bool ok, string what) { _n++; if (ok) return; _bad++; Console.WriteLine("FAILED: " + what); }
    private static VisualElement E(VisualElement into, string name, string cls = null) { var e = new VisualElement { name = name }; if (cls != null) e.Classes.Add(cls); into?.Add(e); return e; }

    private static void Run(float secs)
    {
        for (int i = 0; i < Math.Max(1, (int)(secs * 60)); i++) { Time.realtimeSinceStartup += 1 / 60f; Rail.Tick(Time.realtimeSinceStartup); Marks.Tick(Time.realtimeSinceStartup); foreach (var a in Sched.Later.ToList()) a(); Sched.Later.Clear(); Lay(); }
    }
    private static void Lay() => _root.Lay(new Rect(0, 0, 2257.5f, 945));

    // FM's bar as navigation.py has it, with what navigation.uss gives its parts
    private static void Bar(int fmRows)
    {
        if (_bar != null) { _bar.RemoveFromHierarchy(); Run(1f); }      // the save before is closed
        _root = new VisualElement { OwnPanel = new IPanel(), name = "root" }; _root.OwnPanel.visualTree = _root;
        _holder = E(_root, "MainUIDocument-container"); _holder.style.height = 945;
        _bar = E(_holder, "OverviewTitleBar"); _bar.style.height = 945;
        _rail = E(_bar, "", "olr-rail"); _rail.style.position = Position.Absolute; _rail.style.top = 56; _rail.style.width = 196; _rail.style.height = 889; _rail.style.paddingTop = 8;
        var pages = E(_rail, "employed-switch"); pages.style.height = 20 + 3 * 35 + 19 * 24;
        foreach (string b in Buttons) { var f = E(E(pages, b), "", "olr-nav-main"); f.style.height = 24; f.style.flexDirection = FlexDirection.Row; }
        _marks = E(_rail, "", "olr-rail-marks"); _marks.style.flexGrow = 1; _marks.style.marginTop = 7;
        var head = E(_marks, "head", "olr-rail-marks-head"); head.style.height = 30; E(head, "BookmarksPopupWidget");
        var keys = E(_marks, "keys", "olr-rail-marks-list"); keys.style.flexGrow = 1; var list = E(keys, "BookmarksList"); list.style.flexGrow = 1; _fmRows = E(list, "unity-content-container");
        for (int i = 0; i < fmRows; i++) E(_fmRows, "BookmarkButton").style.height = 20;
        Lay();
    }
    // FM puts the pages' names to their rows
    private static void Fill()
    {
        foreach (string b in Buttons) { var t = new TextElement { text = b }; t.Classes.Add("portal-text"); t.style.height = 24; t.style.width = 90; _rail.Q(b, null).Q(null, "olr-nav-main").Add(t); }
    }
    // a page has begun: FM's history says so (what the plugin hangs on it)
    private static void Page() => typeof(Rail).GetMethod("HistoryPostfix", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).Invoke(null, new object[] { History, 3 });
    private static VisualElement Box => _root.Q("olr-marks", null);
    private static ScrollView Sv => Box.All().OfType<ScrollView>().First();
    private static List<string> Rows() => Sv.contentContainer.Kids.Select(k => string.Join(" ", k.Kids.OfType<Label>().Select(l => l.text))).ToList();

    private static void Whole(string when)
    {
        Is(Box != null, when + ": the categories stand there"); if (Box == null) return;
        Is(Rows().Count >= 3, when + ": rows: " + string.Join(" | ", Rows()));
        Is(Math.Abs(_marks.Box.yMax - _rail.Box.yMax) < 0.5f, $"{when}: the bookmarks end at {_marks.Box.yMax}, the list at {_rail.Box.yMax}");
        Is(Sv.contentContainer.Box.height <= Sv.Box.height + 0.5f && !Sv.verticalScroller.Shown, $"{when}: {Sv.contentContainer.Box.height} of rows in {Sv.Box.height}, a scroll bar {(Sv.verticalScroller.Shown ? "shows" : "doesn't show")}");
        Is(_root.Q("olr-rail-recent", null)?.Kids.Count is null or 0, when + ": no last pages under the categories");
        Told("2 bookmarks and 2 categories show, 87 high, with room for 263", true);
    }
    // what shows beside the pages' names
    private static string Beside() => string.Join(", ", Buttons.SelectMany(b => _rail.Q(b, null).All().OfType<Label>().Where(l => l.Shown && l.text != "").Select(l => b + " " + l.text)));
    private static void Told(string what, bool there) => Is(Out.Lines.Any(l => l.Contains(what)) == there, $"the log {(there ? "has" : "hasn't")} \"{what}\": " + string.Join(" / ", Out.Lines.TakeLast(4)));

    private static int Main()
    {
        BepInEx.Paths.ConfigPath = Directory.CreateTempSubdirectory("rail-bench").FullName;
        _module = new(); foreach (var (n, u) in Chosen) _module.m_currentSelectedBookmarksList.m_value.m_bookmarks.Add(new BookmarkInfo { PanelUID = u, BookmarkText = n });
        Resources.Has = new object[] { _module };
        foreach (string s in new[] { "Home", "Fixtures", "Squad", "Tactics" }) History.m_history.L.Add(new PanelHistoryManager.Node { Label = s });

        // a save is loaded: FM's bar comes filled
        Bar(4); Fill(); Lay(); Rail.Opened(_bar); Run(3f);
        Whole("a loaded save"); Told("was filled after", false);
        Is(Beside() == "OlrMessagesButton 3", "only the unread messages stand beside a page's name: " + Beside());
        Menus.Mail = 0; Rail.Mailed(); Is(Beside() == "", "none unread, no pill: " + Beside());
        Menus.Mail = 4; Rail.Mailed(); Is(Beside() == "OlrMessagesButton 4", "a new message shows at once: " + Beside());

        // a new game: FM puts its bar up with its bookmarks in it and its pages' names not (0.30.0's log: "the list was filled after 23 looks")
        foreach (int rows in new[] { 0, 1, 2, 4, 9, 13 })
        {
            Out.Lines.Clear(); Bar(rows); Rail.Opened(_bar); Page(); Run(5.6f);
            Fill(); Lay(); Run(3f);
            Whole($"a new game, {rows} of FM's rows there first"); Told("was filled after", true);
        }

        // the same bar put up again after a match, whatever height it was left with
        _marks.style.flexGrow = 0; _marks.style.height = 70; var held = _bar; held.RemoveFromHierarchy(); Run(1f); Out.Lines.Clear(); _holder.Add(held); Lay(); Rail.Opened(_bar); Run(3f);
        Whole("the same bar again");

        // without the categories FM's own list has its own height, with the last pages under it
        Settings.Off.Add("BookmarkCategories");
        Bar(2); Rail.Opened(_bar); Run(1f); Fill(); Lay(); Page(); Run(2f);
        Is(Box == null && Math.Abs(_marks.Box.height - 70) < 0.5f, $"FM's own list: {_marks.Box.height} high for two rows");
        Is(_root.Q("olr-rail-recent", null)?.Kids.Count == 4, "the last pages stand under FM's own list: " + _root.Q("olr-rail-recent", null)?.Kids.Count);

        Console.WriteLine($"{_n - _bad} of {_n} as they should be");
        return _bad == 0 ? 0 : 1;
    }
}
