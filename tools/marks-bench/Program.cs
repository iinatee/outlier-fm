// See marks-bench.csproj. Exit code 1 and the failed lines when something isn't as it should be.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using FM.UI;
using Outlier;
using SI.Bindable;
using SI.Input;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

internal static class Program
{
    private const float W = 195f, Y = 638f, H = 300f;        // the bookmarks' part of the page list at 21:9 (HANDOFF)
    private static VisualElement _root, _marks, _head, _keys; private static int _bad, _n; private static string _out;
    private static BookmarksList _list; private static GameWorldTabsAndBookmarksModule _module;

    private static readonly (string, uint, string)[] His =
    {
        ("Fixture Schedule", 837367296, "2d1049f4571df444eb050b39a5b8aaec"), ("Finances", 5585921, ""), ("Messages", 3199626752, "2d1049f4571df444eb050b39a5b8aaec"), ("First Team", 1381513472, ""), ("Squad Planner", 3689735168, ""),
        ("Player Database", 3173313024, ""), ("Shortlists", 811968000, ""), ("Youth Setup", 4045698048, ""), ("Data Hub", 2384599296, ""), ("Competitions", 3574631936, ""), ("Staff", 1204137728, ""), ("Transfer Activity", 1361953024, ""), ("Around The World", 3720559107, ""),
    };

    private static void Is(bool ok, string what) { _n++; if (ok) return; _bad++; Console.WriteLine("FAILED: " + what); }
    private static void Run(float secs) { for (int i = 0; i < Math.Max(1, (int)(secs * 60)); i++) { Time.realtimeSinceStartup += 1 / 60f; Marks.Tick(Time.realtimeSinceStartup); foreach (var a in Sched.Later.ToList()) a(); Sched.Later.Clear(); Lay(); } }
    private static void Lay()
    {
        _root.Lay(new Rect(0, 0, 2257.5f, 945));
        if (_keys.style.Has("display", DisplayStyle.None)) return;
        _keys.Box = new Rect(0, Y + 37, W, H - 37);
    }

    private static VisualElement Pick(VisualElement e, Vector2 p, Rect clip)
    {
        if (!e.Shown) return null;
        if (e is ScrollView) clip = e.Box;
        for (int i = e.Kids.Count - 1; i >= 0; i--) if (Pick(e.Kids[i], p, clip) is { } k) return k;
        return e.pickingMode == PickingMode.Position && e.Box.Contains(p) && clip.Contains(p) ? e : null;
    }
    private static void Send<T>(VisualElement to, T e) where T : EventBase { for (var x = to; x != null && !e.Stopped; x = x.Up) foreach (var c in x.Calls.OfType<EventCallback<T>>().ToList()) c(e); }
    private static VisualElement At(Vector2 p) => Pick(_root, p, _root.Box);
    private static void Down(Vector2 p, int b = 0) { PointerDeviceState.At = p; Mouse.current.leftButton.isPressed = b == 0; Send(At(p), new PointerDownEvent { button = b, position = new Vector3 { x = p.x, y = p.y } }); Run(0.02f); }
    private static void Move(Vector2 p) { PointerDeviceState.At = p; Run(0.02f); }
    private static void Up() { Mouse.current.leftButton.isPressed = false; Run(0.02f); }
    private static void Click(Vector2 p, int b = 0) { Down(p, b); Up(); Run(0.3f); }

    private static IEnumerable<Label> Labels(VisualElement e) => e.All().OfType<Label>().Where(l => l.Shown && l.text != "" && !l.style.Has("color", new Color(0, 0, 0, 0)));
    private static VisualElement Box => _root.Q("olr-marks", null); private static VisualElement Menu => _root.Q("olr-marks-menu", null);
    private static List<string> Rows() => Box.Q("unity-content-container", null).Kids.Where(k => k.Classes.Contains("olr-mark")).Select(k => string.Join(" ", k.Kids.OfType<Label>().Select(l => l.text))).ToList();
    private static VisualElement RowOf(string t) => Labels(Box).First(l => l.text == t || l.text.Split('…') is { Length: 2 } cut && t.StartsWith(cut[0]) && t.EndsWith(cut[1])).Up;      // "Borussia Mön…: Overview"
    private static RailCard CardAt(Vector2 p) => Marks.Busy ? null : Marks.Told(p, Named).Card?.Invoke();
    private static ScrollView Sv => Box.All().OfType<ScrollView>().First();
    // where a row is, once it is scrolled into view as he would
    private static Vector2 Mid(string t) { var r = RowOf(t); if (r.Box.yMin < Sv.Box.yMin) Sv.scrollOffset = new Vector2(0, Sv.scrollOffset.y - (Sv.Box.yMin - r.Box.yMin)); else if (r.Box.yMax > Sv.Box.yMax) Sv.scrollOffset = new Vector2(0, Sv.scrollOffset.y + r.Box.yMax - Sv.Box.yMax); return RowOf(t).Box.center; }
    private static List<string> Choices() => Menu == null ? new() : Labels(Menu).Select(l => l.text).ToList();
    private static void Choose(string t) { var l = Labels(Menu).FirstOrDefault(x => x.text == t); Is(l != null, $"menu has '{t}': " + string.Join(" | ", Choices())); if (l != null) Click(l.Up.Box.center); }
    private static TextField Field => _root.All().OfType<TextField>().FirstOrDefault();
    private static void Type(string s, KeyCode k = KeyCode.Return) { Run(0.1f); Is(Field != null && _root.panel.focusController.focusedElement == Field, "the text box has the keys"); if (Field == null) return; Field.text = s; Send(Field, new KeyDownEvent { keyCode = k }); Run(0.3f); }
    private static string File_ => Path.Combine(BepInEx.Paths.ConfigPath, "outlier-bookmarks.txt");

    private static void Fresh(int most = 99, bool keepFile = false)
    {
        if (!keepFile) File.Delete(File_);
        typeof(Marks).GetField("_book", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).SetValue(null, null);
        _root = new VisualElement { OwnPanel = new IPanel(), name = "root" }; _root.OwnPanel.visualTree = _root;
        _marks = new VisualElement(); _marks.Classes.Add("olr-rail-marks"); _marks.style.position = Position.Absolute; _marks.style.top = Y; _marks.style.width = W; _marks.style.height = H; _head = new VisualElement { name = "head" }; _head.Classes.Add("olr-rail-marks-head"); _head.style.height = 30; _head.style.marginTop = 7; _head.style.flexDirection = FlexDirection.Row;
        _head.Add(new Label("BOOKMARKS")); _head.Add(new VisualElement { name = "BookmarksPopupWidget" });
        _keys = new VisualElement { name = "keys" }; var inner = new VisualElement(); _keys.Add(inner); inner.Add(new VisualElement { name = "BookmarksList" });
        _marks.Add(_head); _marks.Add(_keys); _root.Add(_marks);
        _list = new BookmarksList(); foreach (var (n, u, g) in His.Take(most)) _list.m_bookmarks.Add(new BookmarkInfo { PanelUID = u, BookmarkText = n, MainPanelIDRef = new Ref { AssetGUID = g } });
        if (_module == null) Resources.Has = new object[] { new GameWorldTabsAndBookmarksModule { m_currentSelectedBookmarksList = new() }, _module = new() };
        _module.m_currentSelectedBookmarksList.m_value = _list;
        MarkPages.Open_ = null; MarkPages.Did.Clear(); MarkPages.Answer = "";
        Marks.Take(_marks, _keys.Q("BookmarksList", null)); Lay(); Marks.Turned(new PanelHistoryManager(), 0);
        Run(0.6f);
    }
    private static MarkBook.Page Page(string title, uint uid = 4924928, string club = null) { var p = new MarkBook.Page { Uid = uid, Guid = "g" + uid, Title = title, Career = MarkPages.Career }; if (club != null) p.Args.Add(new("club", 'r', club)); return p; }

    private static int Main(string[] a)
    {
        _out = a.Length > 0 ? a[0] : Path.Combine(Path.GetTempPath(), "marks-bench"); Directory.CreateDirectory(_out); BepInEx.Paths.ConfigPath = _out;

        // sorted to begin with; FM's list hidden; the + before the cog
        Fresh();
        Is(string.Join("|", Rows()) == "Season 4|Fixture Schedule|Messages|Competitions|Around The World|Team 3|First Team|Youth Setup|Data Hub|Transfers 4|Squad Planner|Player Database|Shortlists|Transfer Activity|Club 2|Finances|Staff", "his thirteen sorted: " + string.Join("|", Rows()));
        Is(!_keys.Shown && _keys.Q("BookmarksList", null) != null, "FM's list hidden, not taken out"); Is(_head.Kids[1].name == "olr-marks-add" && _head.Kids[2].name == "BookmarksPopupWidget", "+ before the cog");
        Is(Box.Box.height == H - 37, "the list fills what is left: " + Box.Box.height); Save_("full");
        // its own scroll: more than fits, and the fade says so
        var sv = Box.All().OfType<ScrollView>().First(); Is(sv.verticalScroller.Shown, "it scrolls when it must"); Is(Box.Kids[^1].Shown, "a fade while more is below");
        sv.scrollOffset = new Vector2(0, 999); Run(0.3f); Is(!Box.Kids[^1].Shown, "no fade at the end"); Is(sv.scrollOffset.y > 0 && RowOf("Staff").Box.yMax <= sv.Box.yMax + 0.1f, "the last row is whole at the end"); sv.scrollOffset = new Vector2(0, 0); Run(0.3f);

        // folding; kept
        Click(Mid("Season")); Is(Rows().Count == 13 && Rows()[0] == "Season 4", "folded: " + string.Join("|", Rows())); Is(File.ReadAllText(File_).Contains("category\tSeason\tshut"), "kept in the file");
        Is(!Box.Kids[^1].Shown || sv.verticalScroller.Shown, "fade only with a scroll bar"); Save_("shut");
        foreach (var g in new[] { "Team", "Transfers", "Club" }) Click(Mid(g)); Is(string.Join("|", Rows()) == "Season 4|Team 3|Transfers 4|Club 2", "all folded"); Is(!sv.verticalScroller.Shown, "no scroll bar when all fits"); Save_("allshut");
        Fresh(keepFile: true); Is(Rows().Count == 4, "still folded at the next start"); Click(Mid("Season")); Is(Rows().Count == 8, "open again");
        Down(Mid("Season")); Move(new Vector2(900, 300)); Up(); Is(Rows().Count == 8, "let go elsewhere: nothing");

        // a press opens, the open page is lit, a page about another club doesn't light ours
        Fresh(); Click(Mid("First Team")); Is(MarkPages.Did.SequenceEqual(new[] { "fm First Team" }), "opens First Team: " + string.Join(",", MarkPages.Did));
        MarkPages.Open_ = new() { Page = Page("First Team", 1381513472) }; Marks.Turned(new PanelHistoryManager(), 1); Run(0.8f); Is(RowOf("First Team").style.F("borderLeftWidth") == 3 && Rows().Count(r => RowOf(r.Split(' ')[0] == r ? r : Labels(Box).First(l => r.StartsWith(l.text)).text).style.F("borderLeftWidth") == 3) == 1, "the open one is lit, alone"); Save_("lit");
        MarkPages.Open_ = new() { Page = Page("Ajax: First Team", 1381513472, "24:3:9") }; Marks.Turned(new PanelHistoryManager(), 2); Run(0.8f); Is(RowOf("First Team").style.F("borderLeftWidth") == 0, "Ajax's squad doesn't light ours");

        // dragging: to another category, up in its own, to a shut one, off the list
        Fresh(); Down(Mid("Finances")); Is(RowOf("Finances").style.F("opacity", 1) == 1, "not yet"); Move(Mid("Youth Setup")); Move(new Vector2(60, RowOf("Youth Setup").Box.yMin + 3)); Is(_root.Kids.Any(k => k.Kids.OfType<Label>().Any(l => l.text == "Finances")), "it hangs at the mouse"); Save_("drag"); Up(); Run(0.3f);
        Is(string.Join("|", Rows()).Contains("Team 4|First Team|Finances|Youth Setup|Data Hub|") && Rows()[^2] == "Club 1", "dropped before Youth Setup: " + string.Join("|", Rows())); Is(_root.Kids.Count == 1, "nothing left at the mouse"); Is(MarkPages.Did.Count == 0, "a drag opens nothing");
        Down(Mid("Data Hub")); Move(new Vector2(60, RowOf("First Team").Box.yMin + 2)); Up(); Is(string.Join("|", Rows()).Contains("Team 4|Data Hub|First Team|Finances|Youth Setup|"), "up in its own category");
        Down(Mid("Data Hub")); Move(new Vector2(60, RowOf("Data Hub").Box.yMin + 6)); Move(new Vector2(60, RowOf("Data Hub").Box.yMin + 16)); Up(); Is(string.Join("|", Rows()).Contains("Team 4|Data Hub|First Team|"), "dropped where it was");
        Click(Mid("Season")); Down(Mid("First Team")); Move(Mid("Season")); Is(RowOf("Season").style.P.ContainsKey("backgroundColor"), "the shut category is lit"); Up(); Is(Rows()[0] == "Season 5", "into the shut one: " + Rows()[0]); Is(!RowOf("Season").style.P.ContainsKey("backgroundColor"), "and no longer lit");
        var was = string.Join("|", Rows()); Down(Mid("Data Hub")); Move(new Vector2(60, 700)); Move(new Vector2(1200, 300)); Up(); Is(string.Join("|", Rows()) == was, "dropped off the list: nothing");
        Fresh(); sv = Box.All().OfType<ScrollView>().First(); Down(Mid("Messages")); Move(new Vector2(60, sv.Box.yMax - 5)); Run(1f); Is(sv.scrollOffset.y > 40, "the list moves on under a drag: " + sv.scrollOffset.y); Up(); Is(Rows()[^1] == "Messages" || Rows()[^2] == "Messages" || Rows()[^3] == "Messages", "down to Club: " + string.Join("|", Rows()));

        // the + menu: a new category, named at once
        Fresh(); var plus = _head.Kids[1]; plus.Box = new Rect(150, Y + 13, 18, 18); Send(plus, new PointerDownEvent()); Run(0.05f); Is(string.Join("|", Choices()) == "Bookmark this page|No page is open|New category", "no page: " + string.Join("|", Choices())); Save_("menu0");
        Choose("New category"); Is(Menu == null, "the menu goes"); Is(InputManager.Held == 1, "FM's keys are held off"); Type("Cup run"); Is(Rows()[0] == "Cup run 0", "named: " + Rows()[0]); Is(InputManager.Held == 0, "and given back"); Is(Field == null && _root.Kids.Count == 1, "the box is gone");
        Send(plus, new PointerDownEvent()); Run(0.05f); Choose("New category"); Type("something", KeyCode.Escape); Is(Rows()[0] == "New category 0", "Escape leaves the name: " + Rows()[0]); Is(InputManager.Held == 0, "keys given back after Escape");
        Click(Mid("New category"), 1); Choose("Rename"); Run(0.1f); Save_("edit"); Field.text = "Clicked away"; Click(new Vector2(1500, 300)); Is(Rows()[0] == "Clicked away 0", "a press elsewhere keeps it: " + Rows()[0]); Is(InputManager.Held == 0, "keys given back after a press elsewhere");
        Click(Mid("Clicked away"), 1); Choose("Rename"); Run(0.1f); Field.text = "Lost"; _root.panel.focusController.focusedElement = null; Run(0.1f); Is(Field == null && InputManager.Held == 0 && Rows()[0] == "Lost 0", "keys given back when something else takes them");
        VisualElement.Steals = true; Click(Mid("Lost"), 1); Choose("Rename"); _root.panel.focusController.focusedElement = null; Run(2f); Is(Field == null && InputManager.Held == 0, "keys given back when the box never gets them"); VisualElement.Steals = false;
        Click(Mid("Lost"), 1); Choose("Rename"); Run(0.1f); Marks.Turned(new PanelHistoryManager(), 3); Is(Field == null && InputManager.Held == 0, "keys given back when the page changes");
        Click(Mid("Lost"), 1); Choose("Rename"); Run(0.1f); Rail.Beside = false; Run(0.1f); Is(Field == null && InputManager.Held == 0, "keys given back when the list goes"); Rail.Beside = true; Run(0.3f);

        // category menu
        Click(Mid("Team"), 1); Is(string.Join("|", Choices()) == "Team|Bookmark this page here|No page is open|Rename|Move up|Move down|Delete category|Its bookmarks go to Season|New category below", "category menu: " + string.Join("|", Choices())); Save_("menugroup");
        Choose("Move up"); Is(Rows().FindIndex(r => r == "Team 3") < Rows().FindIndex(r => r == "Season 4"), "moved up"); Click(Mid("Lost"), 1); Is(!Choices().Contains("Move up") && Choices().Contains("Delete category") && !Choices().Any(c => c.StartsWith("Its bookmarks")), "the first can't go up; an empty one has nothing to hand on: " + string.Join("|", Choices()));
        Choose("Delete category"); Is(!Rows().Contains("Lost 0"), "deleted"); Click(Mid("Cup run"), 1); Choose("Delete category"); Click(Mid("Team"), 1); Choose("Delete category"); Is(Rows()[0] == "Season 7" && Rows()[1] == "First Team", "its bookmarks go to the next: " + string.Join("|", Rows()));

        // a bookmark's menu
        Click(Mid("Data Hub"), 1); Is(string.Join("|", Choices()) == "Data Hub|Move to Transfers|Move to Club|Move to a new category|FM's own: take it off with the cog", "FM's bookmark: " + string.Join("|", Choices())); Save_("menufm"); Choose("Move to Club"); Is(Rows()[^1] == "Data Hub", "moved");
        Click(Mid("Data Hub"), 1); Choose("Move to a new category"); Type("Numbers"); Is(string.Join("|", Rows()).EndsWith("Numbers 1|Data Hub"), "to a new one: " + string.Join("|", Rows())); Click(new Vector2(60, Y + H - 4), 1);

        // any page
        Fresh(); MarkPages.Open_ = new() { Page = Page("AFC Ajax: Overview", 3146487296, "3:648:"), Next = Page("Next opponent: Overview", 3146487296) }; Send(plus = _head.Kids[1], new PointerDownEvent()); Run(0.05f); Save_("menupage");
        Is(string.Join("|", Choices()) == "Bookmark this page|AFC Ajax: Overview|Always for your next opponent|Next opponent: Overview|New category", "with a page: " + string.Join("|", Choices())); Choose("Bookmark this page"); Is(Rows()[0] == "Custom 1" && Rows()[1] == "AFC Ajax: Overview", "in Custom, on top: " + string.Join("|", Rows())); Is(File.ReadAllText(File_).Contains("AFC Ajax"), "kept");
        Run(0.6f); Is(RowOf("AFC Ajax: Overview").style.F("borderLeftWidth") == 3, "and lit: he is on it"); Send(plus, new PointerDownEvent()); Run(0.05f); Is(Choices().Contains("It is in your bookmarks already"), "not twice"); Click(new Vector2(1500, 300)); Is(Menu == null, "a press elsewhere shuts the menu"); Save_("custom");
        Click(Mid("AFC Ajax: Overview")); Is(MarkPages.Did.LastOrDefault() == "own AFC Ajax: Overview", "opens"); Run(3f); Is(!File.ReadAllText(File_).Contains("trying"), "it stood: nothing to ask next time");
        MarkPages.Answer = "No longer in this game"; Click(Mid("AFC Ajax: Overview")); Run(0.1f); Is(Choices().FirstOrDefault() == MarkPages.Answer, "says why not: " + string.Join("|", Choices())); Save_("gone"); Choose("Remove this bookmark"); Is(Rows()[0] == "Season 4", "removed, its category with it: " + Rows()[0]); MarkPages.Answer = "";
        Is(!File.ReadAllText(File_).Contains("page\t"), "and out of the file");
        MarkPages.Open_ = new() { Page = Page("Medical Centre", 77) }; Click(Mid("Team"), 1); Choose("Bookmark this page here"); Is(string.Join("|", Rows()).Contains("Data Hub|Medical Centre|Transfers"), "into the category asked for: " + string.Join("|", Rows()));
        Click(Mid("Medical Centre"), 1); Choose("Rename"); Type("Injuries and everyone out until spring"); Is(Rows().Contains("Injuries and everyone out until spring"), "renamed"); Is(CardAt(Mid("Injuries and everyone out until spring"))?.Name == "Injuries and everyone out until spring", "a name that is cut off is whole in its tooltip"); Save_("long");
        MarkPages.Open_ = new() { Page = Page("First Team", 1381513472) }; Send(plus, new PointerDownEvent()); Run(0.05f); Is(Choices().Contains("It is in your bookmarks already"), "one of FM's isn't made again"); Click(new Vector2(1500, 300));
        MarkPages.Open_ = new() { Why = "FM can't open this from a bookmark" }; Send(plus, new PointerDownEvent()); Run(0.05f); Is(Choices().Contains("FM can't open this from a bookmark"), "says when it can't be one"); Save_("menuno"); Click(new Vector2(1500, 300));

        // a page that can't be read whole, and the owner's own of 0.12, kept without its club
        MarkPages.Open_ = new() { Why = "Couldn't read which competition", Said = "comp=nothing" }; Send(plus, new PointerDownEvent()); Run(0.05f); Is(string.Join("|", Choices()) == "Bookmark this page|Couldn't read which competition|New category", "not kept, and says so: " + string.Join("|", Choices())); Save_("menuunread"); string shown = string.Join("|", Rows()); Choose("Bookmark this page"); Is(Menu != null && string.Join("|", Rows()) == shown, "a press on it does nothing"); Click(new Vector2(1500, 300));
        const string old = MarkBook.Head + "\ncategory\tCustom\topen\t4\tp1\ncategory\tSeason\topen\t0\t837367296\npage\tp1\t3146487296\t0138dc731d8bd504d972f7a3168ce643\tClub Site\t01/07/2026\t\n";
        File.WriteAllText(File_, old); Fresh(keepFile: true); Is(Rows()[1] == "Club Site", "still there: " + string.Join("|", Rows())); Click(Mid("Club Site")); Is(MarkPages.Did.Count == 0 && string.Join("|", Choices()) == "Saved without its club|Bookmark that page again to mend it|Remove this bookmark", "isn't opened, says why: " + string.Join("|", Choices())); Is(!File.ReadAllText(File_).Contains("trying"), "and nothing is noted as being opened"); Save_("menulacks"); Click(new Vector2(1500, 300));
        MarkPages.Open_ = new() { Page = Page("Zenit: Club Site", 3146487296, "3:407:") }; Run(0.6f); Send(_head.Kids[1], new PointerDownEvent()); Run(0.05f); Is(Choices().Contains("Zenit: Club Site") && !Choices().Contains("It is in your bookmarks already"), "the page can be bookmarked: " + string.Join("|", Choices())); Choose("Bookmark this page"); Is(Rows()[0] == "Custom 1" && Rows()[1] == "Zenit: Club Site", "mended where it stood: " + string.Join("|", Rows())); Click(Mid("Zenit: Club Site")); Is(MarkPages.Did.LastOrDefault() == "own Zenit: Club Site", "and opens");
        File.WriteAllText(File_, old); Fresh(keepFile: true); Click(Mid("Club Site")); Choose("Remove this bookmark"); Is(!Rows().Contains("Club Site") && !File.ReadAllText(File_).Contains("page\t"), "or removed");
        Fresh(); plus = _head.Kids[1]; MarkPages.Open_ = new() { Page = Page("Injuries and everyone out until spring", 77) }; Send(plus, new PointerDownEvent()); Run(0.05f); Choose("Bookmark this page");

        // another career; FM closed while a page was opening
        MarkPages.Open_ = new() { Page = Page("Jan Jansen: Profile", 5, "1:99:7") }; Send(plus, new PointerDownEvent()); Run(0.05f); Choose("Bookmark this page"); MarkPages.Career = "another"; Marks.NewSave(); Run(0.6f); Is(!Rows().Contains("Jan Jansen: Profile") && Rows().Contains("Injuries and everyone out until spring"), "a player only in his career, our own page in every one"); MarkPages.Career = "today"; Marks.NewSave(); Run(0.6f); Is(Rows().Contains("Jan Jansen: Profile"), "and back");
        Down(Mid("Jan Jansen: Profile")); Up(); Is(File.ReadAllText(File_).Contains("trying\tp"), "noted before it is opened"); Fresh(keepFile: true); Click(Mid("Jan Jansen: Profile")); Is(Choices().FirstOrDefault() == "FM closed on this page" && MarkPages.Did.Count == 0, "asks first: " + string.Join("|", Choices())); Save_("menuask"); Choose("Open it again"); Is(MarkPages.Did.Count == 1, "then opens");

        // FM's own choice changes: gone and back in the same place; a new one is sorted
        Fresh(); var msg = _list.m_bookmarks.First(b => b.BookmarkText == "Messages"); _list.m_bookmarks.Remove(msg); _list.m_bookmarks._version++; Run(0.3f); Is(Rows()[0] == "Season 3" && !Rows().Contains("Messages"), "taken off with the cog"); _list.m_bookmarks.Add(msg); _list.m_bookmarks.Add(new BookmarkInfo { PanelUID = 305880064, BookmarkText = "Training" }); _list.m_bookmarks._version++; Run(0.3f); Is(Rows()[2] == "Messages" && string.Join("|", Rows()).Contains("Data Hub|Training|"), "back in its place, a new one sorted: " + string.Join("|", Rows()));
        Fresh(1); Save_("one"); Is(string.Join("|", Rows()) == "Season 1|Fixture Schedule", "one bookmark"); Fresh(0); Is(Rows().Count == 0, "none"); Save_("none"); Send(_head.Kids[1], new PointerDownEvent()); Run(0.05f); Is(Choices().Contains("New category"), "none: the + still works"); Choose("New category"); Type("First"); Is(Rows()[0] == "First 0", "a first category by hand"); Click(Mid("First"), 1); Is(!Choices().Contains("Delete category"), "the last one stays"); Click(new Vector2(1500, 300));

        // a broken file, a foreign one
        File.WriteAllText(File_, MarkBook.Head + "\ncategory\tMine\topen\t0\t837367296\nrubbish\n"); Fresh(keepFile: true); Is(Rows()[0].StartsWith("Mine ") && File.Exists(File_ + ".unread"), "a bad line: the rest is read, the file kept: " + Rows()[0]);
        File.WriteAllText(File_, "not ours"); Fresh(keepFile: true); Is(Rows()[0] == "Season 4" && File.ReadAllText(File_ + ".unread") == "not ours", "another file: kept, sorted afresh");

        // more than there is room for, names of every length
        Fresh(); foreach (var (n, i) in new[] { "Borussia Mönchengladbach: Overview", "Wolverhampton Wanderers: Transfers", "Next opponent: Overview", "Champions League: Player Stats", "Virgil van Dijk: Profile", "Netherlands: Overview" }.Select((n, i) => (n, i))) { MarkPages.Open_ = new() { Page = Page(n, (uint)(900 + i), $"3:{i}:1") }; Send(_head.Kids[1], new PointerDownEvent()); Run(0.05f); Choose("Bookmark this page"); }
        Run(0.6f); Save_("many"); Click(Mid("Champions League: Player Stats"), 1); Save_("menumark"); Click(new Vector2(1500, 300));

        // Escape puts a menu away: said in one frame, in a beat or between two, and nothing else happens. FM doesn't hear it: its keys are off from the menu's first frame till Escape is up
        var esc = Keyboard.current.escapeKey; int did = MarkPages.Did.Count; string held = File.ReadAllText(File_);
        void Hear(bool beat) { if (beat) Run(0.01f); else Marks.Hears(); }
        void Esc(bool beat) { esc.wasPressedThisFrame = esc.isPressed = true; Hear(beat); esc.wasPressedThisFrame = false; }
        void Up_(bool beat) { esc.isPressed = false; Hear(beat); }
        Esc(false); Is(Menu == null && InputManager.Held == 0, "no menu: Escape is FM's"); Up_(false);
        foreach (bool beat in new[] { true, false })
        {
            Click(Mid("Champions League: Player Stats"), 1); Is(Menu != null && InputManager.Held == 1, "a bookmark's menu is up, FM's keys are off"); Hear(beat); Is(Menu != null && InputManager.Held == 1, "and stay so");
            Esc(beat); Is(Menu == null && _root.Q("olr-marks-away", null) == null, "Escape: away, and the page can be pressed again"); Is(InputManager.Held == 1, "Escape is still down: FM doesn't get it"); Hear(beat); Is(InputManager.Held == 1, "however long");
            Up_(beat); Is(InputManager.Held == 0, "up: FM has its keys back");
        }
        Send(_head.Kids[1], new PointerDownEvent()); Run(0.05f); Is(Menu != null && InputManager.Held == 1, "the menu of the + is up"); new InputManager().OnExclusiveInputEnd(); Hear(false); Is(InputManager.Held == 1, "a box of FM's is left: off all the same");
        Esc(false); Up_(false); Is(Menu == null && InputManager.Held == 0, "away as well"); Is(MarkPages.Did.Count == did && File.ReadAllText(File_) == held, "nothing was opened or changed");
        Click(Mid("Champions League: Player Stats"), 1); Click(new Vector2(1500, 300)); Hear(false); Is(Menu == null && InputManager.Held == 0, "a press elsewhere: FM has its keys back");
        Click(Mid("Champions League: Player Stats"), 1); Rail.Beside = false; Run(0.1f); Hear(false); Is(Menu == null && InputManager.Held == 0, "the list goes: FM has its keys back"); Rail.Beside = true; Run(0.3f);
        Click(Mid("Champions League: Player Stats"), 1); Choose("Rename"); Run(0.1f); for (int i = 0; i < 3; i++) Hear(false); Is(Field != null && InputManager.Held == 1, "a name is typed from the menu: off till it's done"); Type(Field.text); Hear(false); Is(Field == null && InputManager.Held == 0, "then back");

        Tooltips();

        // off in outlier.cfg, or a fault: FM's list is back
        Fresh(); Settings.Yes = false; Run(0.1f); Is(Box == null && _keys.Shown && _head.Kids.Count == 2 && !Marks.On, "switched off: FM's own list"); Settings.Yes = true;
        Fresh(); _root.Kids.Clear(); _marks.Up = null; Run(0.1f); Is(!Marks.On, "FM took its bar away");

        Is(Out.Lines.All(l => l.Contains("read") || l.Contains("with room for") || l.Contains("bookmark was lit") || l.Contains("closed while") || l.Contains("didn't get the keys") || l.Contains("was kept without its club") || l.Contains("this page can't be kept: comp=nothing")), "nothing went wrong on the way: " + string.Join(" / ", Out.Lines.Where(l => !l.Contains("read"))));

        // faults: FM's own list is always back, and FM never stays without its keys
        void Set(string f, object v) => typeof(Marks).GetField(f, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).SetValue(null, v);
        Fresh(); Resources.Has = Array.Empty<object>(); Marks.NewSave(); Run(9f); Is(Marks.On && _head.Kids.Count == 3, "looks for FM's bookmarks a while"); Run(3f); Is(!Marks.On && _keys.Shown && _head.Kids.Count == 2, "they are nowhere: FM's own list"); Set("_broken", false); Resources.Has = new object[] { _module };
        Fresh(); Click(Mid("Season"), 1); Choose("Rename"); Is(InputManager.Held == 1, "a name is being typed"); _module.m_currentSelectedBookmarksList.m_value = new BookmarksList { m_bookmarks = null }; Run(0.3f); Is(Marks.On, "no list for a moment: waits"); Type("Season");
        Fresh(); Click(Mid("Season"), 1); Choose("Rename"); Is(InputManager.Held == 1, "a name is being typed, then a fault"); Set("_sv", null); Run(0.3f); Is(InputManager.Held == 0, "FM has its keys back at the first fault");
        for (int i = 0; i < 6; i++) { Set("_drawn", ""); Set("_sv", null); Run(0.3f); } Is(!Marks.On && _keys.Shown && _head.Kids.Count == 2 && InputManager.Held == 0, "after a few faults FM's own list is back"); Set("_broken", false); Set("_faults", 0);
        Fresh(); MarkPages.Career = ""; Marks.NewSave(); Run(0.6f); MarkPages.Open_ = new() { Page = Page("Jan Jansen: Profile", 5, "1:99:7") }; Send(_head.Kids[1], new PointerDownEvent()); Run(0.05f); Choose("Bookmark this page"); MarkPages.Career = "today"; Run(0.6f); Is(Rows().Contains("Jan Jansen: Profile"), "kept before the game said which career it is: it stays"); MarkPages.Career = "another"; Marks.NewSave(); Run(0.6f); Is(!Rows().Contains("Jan Jansen: Profile"), "and is that career's from then on");
        // two careers of one day
        Fresh(); MarkPages.Career = "29/10/2026|17-8-2026|Arsenal|24:12"; Marks.NewSave(); Run(0.6f); MarkPages.Open_ = new() { Page = Page("Jan Jansen: Profile", 5, "1:99:7") }; Send(_head.Kids[1], new PointerDownEvent()); Run(0.05f); Choose("Bookmark this page"); Run(0.6f); Is(Rows().Contains("Jan Jansen: Profile"), "kept in the one");
        MarkPages.Career = "29/10/2026|17-8-2026|Liverpool|24:31"; Marks.NewSave(); Run(0.6f); Is(!Rows().Contains("Jan Jansen: Profile"), "not in the other"); MarkPages.Career = "29/10/2026|17-8-2026|Arsenal|24:12"; Marks.NewSave(); Run(0.6f); Is(Rows().Contains("Jan Jansen: Profile"), "and still in the one");
        // 0.19.1: no bookmark of a page the list above opens; the file keeps them, and as it was before
        File.Delete(File_ + ".0190"); Fresh(); string whole = File.ReadAllText(File_); Rail.RowsUp = true; Fresh(keepFile: true);
        Is(string.Join("|", Rows()) == "Season 1|Around The World|Transfers 1|Shortlists", "only what the list has not: " + string.Join("|", Rows())); Save_("listed");
        Is(File.ReadAllText(File_) == whole && File.ReadAllText(File_ + ".0190") == whole, "the file is as it was, and kept once more");
        plus = _head.Kids[1]; MarkPages.Open_ = new() { Page = Page("Data Hub", 2384599296) }; Marks.Turned(new PanelHistoryManager(), 3); Run(0.8f); Is(!Rows().Any(r => RowOf(r.Split(' ')[^1] == "1" ? r[..^2] : r).style.F("borderLeftWidth") == 3), "none is lit on it");
        Send(plus, new PointerDownEvent()); Run(0.05f); Is(string.Join("|", Choices()) == "Bookmark this page|It is in the list above already|New category", "it can't be made one: " + string.Join("|", Choices())); Save_("menulisted"); Click(new Vector2(1500, 300));
        var deep = Page("Set Piece Analysis", 2384599296); deep.Args.Add(new("selectedTabIndex", 'i', "6")); MarkPages.Open_ = new() { Page = deep }; Send(plus, new PointerDownEvent()); Run(0.05f); Choose("Bookmark this page"); Is(Rows().Contains("Set Piece Analysis"), "a page further in can");
        Click(Mid("Around The World"), 1); Choose("Move to Team"); Is(string.Join("|", Rows()).Contains("Team 1|Around The World"), "a category that didn't show comes back with it: " + string.Join("|", Rows()));
        Rail.RowsUp = false; Run(0.6f); Is(Rows().Contains("Messages") && Rows().Contains("Data Hub"), "without those rows (no job) they are back"); File.Delete(File_ + ".0190");
        Console.WriteLine($"{_n - _bad} of {_n} as they should be; pages in {_out}"); return _bad == 0 ? 0 : 1;
    }

    // ---- the tooltips (Marks.Told, RailCards, RailTip) -------------------------------------------------------------------------------

    private static string Named(string key) => key switch { "DataHub" => "Data Hub", "Youth" => "Youth Setup", "Players" => "Player Database", "Planner" => "Squad Planner", _ => key };
    // As long as FM's words get: a cup's full name, a double surname, a headline
    private static RailFacts Longest()
    {
        var f = new RailFacts
        {
            Tasks = 128, Answers = 12, Unread = 1024, Newest = "Wolverhampton Wanderers have made an offer for Bartholomew Ogbeche-Fernandes", News = "Borussia Mönchengladbach confirm the signing of Bartholomew Ogbeche-Fernandes", When = "In 128 Days",
            Next = new() { Opp = "Wolverhampton Wanderers", Comp = "UEFA Champions League Qualifying", Time = "20:45", At = "A" }, After = new() { Opp = "Borussia Mönchengladbach", At = "N", Day = "30/9/2033" },
            Last = new() { Opp = "Wolverhampton Wanderers", Score = "10 - 11", Result = -1 }, League = "Eredivisie European Competition Play-Off", Place = "18th", Points = 102, Played = 38,
            Players = 133, Injured = 15, Banned = 11, Unhappy = 21, OnLoan = 155, Tactic = "Control Possession 4-3-3 DM Wide, away from home", Shape = "4-1-2-1-2 Diamond Narrow", AtRisk = 10, Returns = "Bartholomew Ogbeche-Fernandes, Gilberto, Conesa by 12 Oct", Pros = 14, Cons = 12,
            Ready = 11, IntakeDays = 365, Intake = (2034, 9, 27), IntakeLevel = 20, IntakeWord = "Exceptional", FoundIn = true, FocusIn = true, ScoutsIn = true, DealsIn = true,
            Found = 1276, ByScouts = 1041, Focuses = 13, Struggling = 11, Scouts = 28, ToAnswer = 11, Shortlist = 119, ShortlistEnding = 22, Window = "Opens 4 January, closes 31 January",
            Ending = 12, Sign = "£", Transfer = 219.17e6, Scouting = 12.7e6, Balance = -1259.7e6, Forecast = -130.4e6, WageRoom = "£1,125K p/w", Board = 13, Fans = 1, Fair = false,
            Staff = 134, Vacancies = 12, Adverts = 11, Jobs = 14, Applied = 10, Security = 0, SecurityWord = "Extremely Insecure", ContractEnd = "30/6/2036",
        };
        f.TaskNames.AddRange(new[] { "Team meeting before Borussia Mönchengladbach", "Decide who takes the free kicks near the penalty area" }); for (int i = 0; i < 12; i++) f.EndingNames.Add("Bartholomew Ogbeche-Fernandes");
        foreach (var (n, i) in new[] { "Eredivisie", "UEFA Champions League", "KNVB Beker", "Johan Cruijff Schaal", "Eredivisie European Competition Play-Off", "FIFA Club World Cup", "Friendlies" }.Select((n, i) => (n, i))) f.Comps[i] = (n, i == 1 ? "First Knockout Round, 30 Nov" : "18th");
        return f;
    }

    // The facts of the drawing (RailCardsTests.Full)
    private static RailFacts Usual()
    {
        var f = new RailFacts
        {
            Tasks = 3, Answers = 2, Unread = 7, Newest = "Scouting report: three left backs", News = "López injury blow for FC Groningen", When = "Today",
            Next = new() { Opp = "FC Groningen", Comp = "Eredivisie", Time = "16:45", At = "A" }, After = new() { Opp = "Feyenoord", At = "H", Day = "12/10/2033" },
            Last = new() { Opp = "Fortuna Sittard", Score = "2 - 0", Result = 1 }, League = "Eredivisie", Place = "2nd", Points = 18, Played = 6,
            Players = 33, Injured = 5, Banned = 1, Unhappy = 1, OnLoan = 55, Tactic = "Gegenpress", Shape = "4-2-3-1", AtRisk = 10, Returns = "Rodić, Gilberto, Conesa by 12 Oct", Pros = 4, Cons = 2,
            Ready = 1, IntakeDays = 169, Intake = (2034, 3, 27), IntakeLevel = 11, IntakeWord = "Poor", FoundIn = true, FocusIn = true, ScoutsIn = true, DealsIn = true,
            Found = 76, ByScouts = 41, Focuses = 3, Struggling = 1, Scouts = 8, ToAnswer = 1, Shortlist = 9, ShortlistEnding = 2, Window = "Opens 4 January",
            Ending = 2, Sign = "£", Transfer = 9.17e6, Scouting = 270e3, Balance = 59.7e6, Forecast = -30.4e6, WageRoom = "£125K p/w", Board = 9, Fans = 12, Fair = false,
            Staff = 34, Vacancies = 2, Adverts = 1, Jobs = 4, Applied = 0, Security = 5, SecurityWord = "Secure", ContractEnd = "30/6/2036",
        };
        f.TaskNames.Add("Team meeting before FC Groningen"); f.EndingNames.AddRange(new[] { "Jeff Jones", "Rodrigo Huescas" });
        f.Comps[1] = ("Eredivisie", "2nd"); f.Comps[2] = ("Champions League", "League Phase"); f.Comps[3] = ("KNVB Beker", "Second Round, 30 Nov");
        return f;
    }

    private static readonly StringBuilder _cards = new();
    private static void Card(string name, RailCard c, float row)
    {
        Is(c != null && c.Name != "" && c.What != "", name + ": a card with a name and what it is for"); if (c == null) return;
        var box = RailTip.Make(); RailTip.Fill(box, c); float high = RailTip.High(c); var (y, below) = RailTip.Place(row, high, 945);
        box.style.left = 196 + RailTip.Gap; if (below) box.style.bottom = y; else box.style.top = y;
        box.style.position = Position.Relative; box.style.left = box.style.top = box.style.bottom = StyleKeyword.Null; Html(box, _cards); box.style.position = Position.Absolute; box.style.left = 196 + RailTip.Gap; if (below) box.style.bottom = y; else box.style.top = y;
        var j = new StringBuilder(); Json(box, j);
        File.WriteAllText(Path.Combine(_out, "cards", name + ".json"), $"{{\"high\":{high.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)},\"row\":{row},\"below\":{(below ? "true" : "false")},\"box\":{j}}}");
    }

    private static void Tooltips()
    {
        if (Directory.Exists(Path.Combine(_out, "cards"))) Directory.Delete(Path.Combine(_out, "cards"), true); Directory.CreateDirectory(Path.Combine(_out, "cards"));
        // what is under the mouse
        Fresh(); RailRead.Facts = Longest(); _module.m_allBookmarksList.m_value = new BookmarksList(); for (int i = 0; i < 32; i++) _module.m_allBookmarksList.m_value.m_bookmarks.Add(new BookmarkInfo());
        var plus = _head.Kids[1]; plus.Box = new Rect(150, Y + 13, 18, 18); _head.Kids[2].Box = new Rect(170, Y + 13, 18, 18);
        Is(CardAt(plus.Box.center)?.Name == "Bookmark this page", "the +"); Is(CardAt(_head.Kids[2].Box.center) is { Name: "Choose bookmarks", Figure: "13 of 32" }, "FM's cog"); Is(CardAt(new Vector2(20, Y + 5)) == null, "nothing on the heading's words");
        Is(CardAt(Mid("Season")) is { Name: "Season", Figure: "4 bookmarks" } g && g.What.StartsWith("Click to fold it"), "a category"); Is(CardAt(Mid("Messages")) is { Name: "Messages", Figure: "1,024 unread" }, "one of FM's"); Is(CardAt(Mid("Finances"))?.Lines.Count == 4, "with what is known now");
        Is(CardAt(new Vector2(900, 300)) == null, "nothing beside the list"); foreach (var r in Rows()) { string n = r.Split(' ')[^1].All(char.IsDigit) ? r[..r.LastIndexOf(' ')] : r; Is(CardAt(Mid(n))?.Name == n, "each row its own: " + n); }
        var sv = Sv; sv.scrollOffset = new Vector2(0, 40); var gone = RowOf("Season"); Is(gone.Box.yMax < sv.Box.yMin && CardAt(gone.Box.center) == null, "a row scrolled out of view has none");
        Click(Mid("Season"), 1); Is(CardAt(Mid("Messages")) == null, "none while a menu is open"); Choose("Rename"); Run(0.1f); Is(CardAt(Mid("Messages")) == null, "or a name is typed"); Type("Season"); Is(CardAt(Mid("Messages")) != null, "and again after");
        Down(Mid("Finances")); Move(Mid("Youth Setup")); Move(new Vector2(60, RowOf("Youth Setup").Box.yMin + 3)); Is(CardAt(Mid("Messages")) == null, "or a bookmark dragged"); Up();
        MarkPages.Open_ = new() { Page = Page("AFC Ajax: Overview", 3146487296, "3:648:") }; Send(plus, new PointerDownEvent()); Run(0.05f); Choose("Bookmark this page"); Is(CardAt(Mid("AFC Ajax: Overview")) is { } o && o.What == "A page you bookmarked, about one club" && o.Foot != "", "his own: " + CardAt(Mid("AFC Ajax: Overview"))?.What);

        // every card there is, with the longest facts and with none, to be laid out with FM's engine (HOW: marks-bench.csproj)
        const float first = 98f, step = 27f; int k = 0;
        foreach (var (_, key) in RailCards.Pages) { Card("page-" + key + "-long", RailCards.Page(key, Named(key), Longest()), first + step * k); Card("page-" + key + "-usual", RailCards.Page(key, Named(key), Usual()), first + step * k); Card("page-" + key + "-none", RailCards.Page(key, Named(key), new RailFacts()), first + step * k++); }
        string[] fms = "Messages|Fixture Schedule|Competitions|News Home|First Team|Data Hub|Youth Setup|Training|Player Database|Squad Planner|Transfer Activity|Staff|Finances|Club Site|Competition Stages|Shortlists|Staff Search|Calendar|Recruitment Focuses|Player Recommendations|Set Pieces|Transfer Room In|Transfer Room Out|Transfer Window|Staff Responsibilities|Staff Transfer Activity|Recruitment Budgets|Job Centre|Around The World|Competitions Hub|Transfer Hub|Managerial Vacancies".Split('|');
        var all = (Dictionary<uint, (string, string)>)typeof(RailCards).GetField("Marks", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetValue(null); Is(all.Count == fms.Length, "a name for each of FM's bookmarks"); k = 0;
        foreach (var (uid, name) in all.Keys.Zip(fms)) foreach (var (f, how) in new[] { (Longest(), "long"), (Usual(), "usual"), (new RailFacts(), "none") }) Card($"mark-{name.Replace(" ", "")}-{how}", RailCards.Mark(uid, name, Named, f), 662 + 20 * (k++ % 14));
        Card("own", RailCards.Own("Borussia Mönchengladbach: Tactics", "club", false, null), 700); Card("own-next", RailCards.Own("Next opponent: Overview", "club", true, null), 930); Card("own-broken", RailCards.Own("Club Site", "", false, "competition"), 930); Card("own-broken2", RailCards.Own("Club Site", "", false, ""), 700);
        Card("group", RailCards.Group("Injuries and everyone out until spring", 128, true), 930); Card("group-open", RailCards.Group("Season", 1, false), 700); Card("plus", RailCards.Plus(), 659); Card("cog", RailCards.Cog(13, 32), 659);
        File.WriteAllText(Path.Combine(_out, "cards.html"), "<meta charset=utf-8><style>@font-face{font-family:B;src:url(font.woff2)}*{box-sizing:border-box}body{margin:16px;background:#111822;font-family:B,Verdana;columns:6;width:1980px}div{display:flex;flex-direction:column;flex-shrink:0}.Label{display:block}#olr-rail-tip,.olr-rail-tip{break-inside:avoid;margin-bottom:16px;border:1px solid #3A4B62}</style>" + _cards);
        RailRead.Facts = new();
    }

    // ---- to look at, and for the layout check -------------------------------------------------------------------------------------

    private static string Kebab(string s) => string.Concat(s.Select(c => char.IsUpper(c) ? "-" + char.ToLowerInvariant(c) : c.ToString()));
    private static string Val(string k, object v) => v is float f ? f.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + (k is "flexGrow" or "flexShrink" or "opacity" ? "" : "px") : v is Color c ? c.ToString() : v.ToString() is var s && k == "whiteSpace" ? s.ToLowerInvariant() : k == "unityTextAlign" ? "" : Kebab(v.ToString()).TrimStart('-');
    private static void Html(VisualElement e, StringBuilder o)
    {
        if (e.style.Has("display", DisplayStyle.None)) return;
        var s = new StringBuilder(); foreach (var (k, v) in e.style.P) { if (k == "unityFontStyleAndWeight") s.Append("font-weight:600;"); else if (k == "unityTextAlign") s.Append("line-height:1.25;"); else s.Append(Kebab(k)).Append(':').Append(Val(k, v)).Append(';'); }
        string cls = string.Join(" ", e.Classes.Append(e.name).Append(e.GetType().Name)).Trim();
        o.Append($"<div class=\"{cls}\" style=\"{s}\">");
        if (e is Label l) o.Append(System.Net.WebUtility.HtmlEncode(l.text)); if (e is TextField t) o.Append("<span style='align-self:center;background:rgba(61,128,223,.65)'>" + System.Net.WebUtility.HtmlEncode(t.text) + "</span>");
        if (e.Draw != null) { var g = new Painter2D(); float w = e.style.F("width", e.Box.width), h = e.style.F("height", e.Box.height); e.Draw(g, new Rect(0, 0, w, h)); o.Append($"<svg width='{w}' height='{h}' style='position:absolute;left:0;top:0'>").Append(string.Concat(g.Out)).Append("</svg>"); }
        foreach (var k in e.Kids) Html(k, o); o.Append("</div>");
    }
    private static void Json(VisualElement e, StringBuilder o)
    {
        string Q(string s) => System.Text.Json.JsonSerializer.Serialize(s);
        o.Append("{\"t\":" + Q(e.GetType().Name) + ",\"id\":" + Q(e.name) + ",\"c\":[" + string.Join(",", e.Classes.Select(Q)) + "],\"text\":" + Q(e is TextElement l ? l.text : "") + ",\"s\":{" + string.Join(",", e.style.P.Select(p => Q(Kebab(p.Key)) + ":" + Q(Val(p.Key, p.Value)))) + "},\"k\":[");
        for (int i = 0; i < e.Kids.Count; i++) { if (i > 0) o.Append(','); Json(e.Kids[i], o); } o.Append("]}");
    }
    private static void Save_(string name)
    {
        Lay(); var h = new StringBuilder(); Html(_root, h);
        float y = Box?.All().OfType<ScrollView>().First().scrollOffset.y ?? 0;
        File.WriteAllText(Path.Combine(_out, name + ".html"), "<meta charset=utf-8><style>@font-face{font-family:B;src:url(font.woff2)}*{box-sizing:border-box}body{margin:0;background:#1A2330;font-family:B,Verdana}div{display:flex;flex-direction:column;position:relative;min-width:0;min-height:0;flex-shrink:1}.Label{display:block}.root{width:2257.5px;height:945px}.olr-rail-marks{position:absolute;left:0;top:" + Y + "px;width:195px;height:" + H + "px;background:#121922}.head{margin:7px 16px 0;padding-top:7px;border-top:1px solid rgba(227,232,238,.1);align-items:center;color:#9DB9DA;font-size:13px}.BookmarksPopupWidget{width:16px;height:16px;border:2px dotted #8A95A5;border-radius:8px}.olr-mark:hover{background:#1D2733}.hot:hover{background:#30415A}.ScrollView{overflow:hidden;flex-direction:column}.unity-content-container{flex-shrink:0;top:-" + y.ToString(System.Globalization.CultureInfo.InvariantCulture) + "px}.Scroller{top:0;bottom:0;background:#1F2935;border-radius:3px}</style>" + h);
        // the list, the + and what lies over the page (a menu, the text box)
        foreach (var (e, part) in new[] { (Box, ""), (_head.Q("olr-marks-add", null), ".add"), (Menu, ".menu"), ((VisualElement)Field, ".field") }) { var j = new StringBuilder(); if (e != null) { Json(e, j); File.WriteAllText(Path.Combine(_out, name + part + ".json"), j.ToString()); } }
    }
}
