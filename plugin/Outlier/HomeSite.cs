using System;
using System.Collections.Generic;
using System.Linq;
using SI.Bindable;
using SI.Core;
using SI.UI;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// For 0.18 (owner 23 Dec 18:29, on 0.17: "The home screen shouldn't feel so lifeless"; 18:38 "I like all of them; can we have a few
// customisable options"): Portal > Overview in the Outlier layout picked in Preferences
// (Layouts). HomePlan says what goes where, ClubView draws it; here is what FM is asked and when, and FM's page under it.
//
//  * Two of FM's tiles stay as they are, live, and are moved into their places: the messages (their tabs, buttons and ways on), and the
//    news, whose tile also held the fixtures and the table: those are out of sight. FM places its tiles again whenever it builds the
//    grid, so theirs are given again right after (Placed, from RowFill) and looked at now and then.
//  * FM's other tiles are out of sight, still filling: the budgets' words, the data wheel and the ways on are taken from them.
//  * The page is held until this one is drawn (Fade.Hold; HoldCap at most). Once read it is drawn at once the next time, and read again
//    behind; after a Continue it is read before it is drawn.
//  * No team, a nation's team, too little room (16:9) or a fault: FM's own page.
// Read only. [Views] HomePage. Log: "home:".
internal static partial class HomeSite
{
    private const string Part = "home", Grid = "Content";
    private const float HoldCap = 0.9f, FirstAt = 0.24f, TeamBy = 2.5f, RoomBy = 1.5f, Cap = 2f, Settling = 0.6f, Every = 0.3f, Gone = 20f, Pause = 0.12f, WheelAsk = 0.6f, WheelBy = 6f;

    private sealed class Injured { public readonly Named P = new(); public string Short = ""; public string Name => P.Name; }
    private sealed class Event { public string Name = "", Brief = "", Said = "", Kind = ""; public Named Team = new(); }
    private sealed class Day { public string Name = "", No = ""; public bool Today, Passed; public List<Event> Events = new(); }
    private sealed class Joined { public TypedValue Src; public Named P = new(), From = new(); public double Fee = double.NaN; public bool Loan; }

    private sealed class Reading
    {
        public readonly HomeFacts F = new();
        public readonly ClubAsk A = new(Part);
        public float From;
        public string Day = "";                        // the date it was read on, in FM's own words
        public bool ChancesDone, Final, Nation, GamesIn, DayIn, OppAsked, Extra, WheelIn, WheelAsked, NamesAsked, Waits;
        public readonly List<Game> Games = new(), Theirs = new();
        public Game Met;
        public readonly List<(string Text, string Hint)> Notes = new(), OppNotes = new();
        public readonly List<Injured> Hurt = new();
        public readonly HomeLead[] Leads = { new() { What = "Best rating" }, new() { What = "Goals" }, new() { What = "Assists" } };
        public readonly List<Day> Days = new();
        public readonly List<Man> Men = new();
        public readonly List<Joined> In = new();
        public string Place = "", OppPlace = "", OppGoals = "";
        public Named OppLeague = new(), OppMan = new();
        public HomeSide Opp = new();
        public double WindowStatus = double.NaN, WindowDays = double.NaN, Budget = double.NaN;
        public TypedValue Year;
        public int Squad = -1;
        public float WheelNext;
        public List<TypedValue> Points;
        public void End() => A.End();
    }

    private static readonly ClubWatch Watch = new("PortalScreen", null, Grid, Is);
    private static VisualElement _found, _grid, _host, _plain;   // the page just opened; the one taken (its #Content); Outlier's page over it; a page left to FM
    private static VisualElement _mail;                          // FM's Messages tile on it
    private static ClubView _page;
    private static Reading _r, _next;
    internal static HomeFacts Told => _r is { Final: true } ? _r.F : null;      // for the Continue pop-up, should it have read nothing yet
    private static HomeFacts _known;                    // drawn from at the next opening, until a Continue
    private static bool _broken, _held, _ours, _shown, _listening, _changed, _stale;
    private static float _w, _h, _k = 1, _since, _look, _drawnAt, _goneAt = -1f, _linkAt, _staleAt;
    private static int _painted, _built = -1, _faults, _notes, _pages, _design;

    private static void Note(string s) { if (_notes++ < 30) Out.Line($"{Part}: {s}"); }

    // ---- FM's page -------------------------------------------------------------------------------------------------------------------------

    // What holds the grid of tiles on Portal > Overview: #PortalScreen > ... > #Overview > #Content. In it, one in the other: FM's
    // MultiGridLayoutElement, a ScalableBindableGridLayoutElement, the FixedAspectGridLayoutElement that places the tiles, a scroll view as
    // large as the page, and #GridLayoutElementContent, a few units smaller and in its middle, which holds them (dump B19-s16, 0.7.x)
    internal static bool Wants(string name) => name == Grid;
    private static bool Is(VisualElement e)
    {
        if (e?.hierarchy.parent is not { name: "Overview" } a) return false;
        for (int up = 0; a != null && up < 10; a = a.hierarchy.parent, up++) if (a.name == "PortalScreen") return true;
        return false;
    }

    // The grid that places the tiles, and what holds them
    private static GridLayoutElementBase Tiled(VisualElement e, int depth = 0)
    {
        if (e == null || depth > 8) return null;
        if (e.TryCast<FixedAspectGridLayoutElement>() is { } g) return g;
        for (int i = 0; i < e.hierarchy.childCount; i++) if (Tiled(e.hierarchy[i], depth + 1) is { } hit) return hit;
        return null;
    }
    private static GridLayoutElementBase _tiled; private static VisualElement _tiles; private static IntPtr _tiledIn;
    private static VisualElement Holder(VisualElement page)
    {
        if (page == null) return null;
        if (_tiledIn == page.Pointer && _tiled?.panel != null && _tiles?.panel != null) return _tiles;
        _tiled = Tiled(page); _tiledIn = page.Pointer;
        return _tiles = _tiled == null ? null : _tiled.Q("GridLayoutElementContent", (string)null) ?? _tiled.m_content;
    }

    private static bool Wanted => !_broken && Settings.On("HomePage") && !Settings.PartOff(Part) && !MatchMode.Live;

    // Fade's hook for every screen FM opens. True: held out of sight until Outlier's page is there.
    public static bool Opened(VisualElement element)
    {
        if (element == null || !Wanted) return false;
        _held = _ours = false;
        if (Watch.Opened(element, el => { _shown = false; _held = Fade.Hold(el, Ready, HoldCap, HomeTurn.Covers() || Fade.Swift ? 0.001f : 0.14f); }) is { } p) { _ours = true; Notice(p); }
        return _held;
    }
    private static bool Ready() => _broken || _shown || (_ours ? _page == null && _found == null : !Watch.Waiting);

    // From the watch or the census
    public static void Notice(VisualElement grid)
    {
        if (grid == null || !Wanted) return;
        if (Same(_grid, grid) || Same(_found, grid) || Same(_plain, grid)) return;
        if (!Is(grid)) return;
        if (!_listening) { _listening = true; Layouts.Changed += () => _changed = true; }
        Drop();
        _found = grid; _since = Time.realtimeSinceStartup; _look = 0;
    }
    private static bool Same(VisualElement a, VisualElement b) => a != null && b != null && a.Pointer == b.Pointer;

    // Home is what is seen, or was last (a tool of FM's may lie over it)
    internal static bool InView => ClubStage.Showing(_host) || _plain != null && ClubStage.Showing(_plain);
    // It says what is true of today
    internal static bool Stands => InView && (_host == null || _plain != null || _shown && !_stale && _next == null && _r is { Final: true } && _page is { Busy: false });

    // Nothing of it is still to come: the page over it may give way (HomeTurn)
    internal static bool There => !Wanted || _shown || _plain != null;
    // Seen again without FM having made it anew: as it was read, and read again behind once it has been back for a second. Not after a short look
    // elsewhere, and not while the game continues, which has its own reading
    internal static void Kept()
    {
        float now = Time.realtimeSinceStartup;
        if (_painted != Theme.Version) _built = -1;       // drawn before the colours were changed
        if (_r is not { Final: true } || _next != null || _stale || ContinueCard.On || now - _r.From < 10f) return;
        _stale = true; _staleAt = now;
    }

    private static string _redone = "";                // the date of a reading that was found old: once for each
    private static int _olds;
    private static int _voids;                         // how often FM said nothing about your team
    public static void NewSave() { _voids = 0; _redone = ""; Drop(); Watch.Drop(); _known = null; Forget(); }

    // A Continue went by: what was known is of another day
    public static void Stale() { _known = null; Forget(); _stale = true; _staleAt = Time.realtimeSinceStartup; }

    private static void Drop()
    {
        _r?.End(); _next?.End(); _r = _next = null;
        try { _page?.Dispose(); } catch { }
        try { _host?.RemoveFromHierarchy(); } catch { }
        try { if (_grid != null) GiveBack(); } catch { }
        _grid = _host = _plain = _found = _mail = null; _page = null;
        _w = _h = 0; _built = -1; _goneAt = -1f; _shown = false; _linkAt = 0; _again = -1; _told = "";
    }

    // FM's own page
    private static void Leave(string why)
    {
        var g = _grid ?? _found;
        Drop();
        _plain = g; _look = 0; _since = Time.realtimeSinceStartup;
        if (why != "") Note(why);
    }

    public static void Tick(float now)
    {
        if (_broken) return;
        try
        {
            if (Watch.Look(now) is { } p) { _ours = true; Notice(p); }
            if (_changed)
            {
                _changed = false;
                var g = _grid;                                // not for another Continue pop-up, nor on a page that is FM's own
                if (g?.panel != null && _design != Layouts.Home) { Drop(); _found = g; _since = now; }
            }
            if (_found != null) Take(now);
            if (_page != null) Live(now);
            else if (_plain != null) Plain(now);
        }
        catch (Exception e)
        {
            // a fault costs the page it came on; the third in a row, this page for the session
            _broken = ++_faults >= ClubStage.MaxFaults;
            _known = null;
            try { Leave($"{(_broken ? "off for this session" : "this page left to FM")}: {Hover.FirstLine(e.Message)} {ClubPage.Where(e)}"); } catch { }
        }
    }

    private static void Take(float now)
    {
        if (_found.panel == null) { if (now - _since > 2f) Drop(); return; }
        if (!ClubStage.Room(_found, HomePlan.MinW, HomePlan.MinH, out float w, out float h, out float k)) { if (now - _since > RoomBy) Leave("FM's page has no size: left as it is"); return; }
        if (!HomePlan.Fits(w, h)) { if (now - _since > 0.1f) Leave($"the page is {w:0} x {h:0}, Outlier's needs {HomePlan.MinW:0} x {HomePlan.MinH:0}: FM's shown"); return; }
        if (Tile(_found, "Messages") == null || News(_found) == null) { if (now - _since > RoomBy) Leave($"FM's page is not made as expected ({string.Join(", ", Names(_found))}): left as it is"); return; }
        BlackBox.Made("home");
        _grid = _found; _found = null; _w = w; _h = h; _k = k; _design = Layouts.Home;
        _host = new VisualElement { name = "olr-home", pickingMode = PickingMode.Ignore };
        _host.style.position = Position.Absolute;
        _page = new ClubView("olr-home-view", Part, Clicked) { Small = k };
        _host.Add(_page.Root);
        ClubStage.Into(_grid, _host);
        Fit();
        Arrange();
        _look = 0;
    }

    private static void Fit()
    {
        var s = _host.style;
        s.left = 0; s.top = 0; s.width = _w * _k; s.height = _h * _k;
    }

    // FM's page as it is: only whether it is still there
    private static void Plain(float now)
    {
        if (now < _look) return;
        _look = now + Every;
        if (_plain.panel != null) { _goneAt = -1f; return; }
        if (_goneAt < 0) _goneAt = now; else if (now - _goneAt > Gone) Drop();
    }

    // ---- FM's tiles ------------------------------------------------------------------------------------------------------------------------

    private static IEnumerable<VisualElement> Tiles(VisualElement grid)
    {
        var c = Holder(grid);
        for (int i = 0; c != null && i < c.hierarchy.childCount; i++) if (c.hierarchy[i] is { } e && !string.IsNullOrEmpty(e.name)) yield return e;
    }
    private static List<string> Names(VisualElement grid) => Tiles(grid).Select(e => e.name).Take(12).ToList();
    private static VisualElement Tile(VisualElement grid, string name) => Tiles(grid).FirstOrDefault(e => e.name == name);
    private static VisualElement News(VisualElement grid) => Tiles(grid).FirstOrDefault(e => e.name.Contains("Adaptive")) is { } a && a.Q("LHS", (string)null) != null ? a : null;

    // FM placed the grid's tiles (RowFill): the ones kept go back into their places before anything is drawn
    internal static void Placed(GridLayoutElementBase g)
    {
        if (_grid == null || g == null || _tiled == null || g.Pointer != _tiled.Pointer) return;
        try { Arrange(); } catch (Exception e) { Note("placing: " + Hover.FirstLine(e.Message)); }
    }

    private static void Arrange()
    {
        var home = Holder(_grid);
        if (home == null) return;
        var (messages, news, week) = HomePlan.Cells(_design, _w, _h);
        var off = home.worldBound; var own = _grid.worldBound;
        float dx = 0, dy = 0;
        // the tiles' parent is as wide as FM's columns and may stand in the middle of the page
        if (!float.IsNaN(off.x) && !float.IsNaN(own.x) && off.width > 1f)
        {
            var p = home.WorldToLocal(new Vector2(own.x, own.y)); dx = p.x; dy = p.y;
        }
        if (home.style.overflow.value != Overflow.Visible || home.style.overflow.keyword != StyleKeyword.Undefined) home.style.overflow = Overflow.Visible;
        bool train = _r?.F.FmWeek == true;
        foreach (var t in Tiles(_grid))
        {
            var s = t.style;
            HomePlan.Cell? c = t.name == "Messages" ? messages : t.name.Contains("Adaptive") && news.W > 0 ? news : train && week.W > 0 && t.name == "Training" ? week : null;
            if (c is not { } q) { if (s.display.value != DisplayStyle.None || s.display.keyword != StyleKeyword.Undefined) s.display = DisplayStyle.None; continue; }
            if (s.display.keyword != StyleKeyword.Null) s.display = StyleKeyword.Null;
            Set(s, q.X * _k + dx, q.Y * _k + dy, q.W * _k, q.H * _k);      // FM's own letters keep their size
        }
        if (news.W > 0 && News(_grid) is { } n) OnlyNews(n);
        if (messages.W > 0 && Tile(_grid, "Messages") is { } m) Headed(m);
    }
    // FM's Messages with the heading of the page's own panels: the bar, its height and its colour. FM's words and count stay, as they are
    private static void Headed(VisualElement tile)
    {
        var bar = UQueryExtensions.Query(tile).Class("headingportal_messages").First(); if (bar == null) return;
        Change(bar, s =>
        {
            s.height = Sheet.HeadH * _k; s.flexShrink = 0; s.marginLeft = 0; s.marginRight = 0; s.paddingLeft = 16; s.translate = new StyleTranslate(new Translate(0, 0, 0)); s.alignItems = Align.Center;
            s.backgroundColor = Hex(Olr.Bar); s.borderBottomWidth = 1; s.borderBottomColor = Hex(Olr.Text, 0.12f); s.borderTopLeftRadius = Olr.InPanel; s.borderTopRightRadius = Olr.InPanel;
        }, s =>
        {
            s.height = StyleKeyword.Null; s.flexShrink = StyleKeyword.Null; s.marginLeft = StyleKeyword.Null; s.marginRight = StyleKeyword.Null; s.paddingLeft = StyleKeyword.Null; s.translate = StyleKeyword.Null; s.alignItems = StyleKeyword.Null;
            s.backgroundColor = StyleKeyword.Null; s.borderBottomWidth = StyleKeyword.Null; s.borderBottomColor = StyleKeyword.Null; s.borderTopLeftRadius = StyleKeyword.Null; s.borderTopRightRadius = StyleKeyword.Null;
        });
        if (bar.hierarchy.childCount > 0) Change(bar.hierarchy[0], s => { s.fontSize = Mathf.Ceil(Olr.HeadSize * _k); s.color = Hex(Sheet.Head); }, s => { s.fontSize = StyleKeyword.Null; s.color = StyleKeyword.Null; });
        Change(tile.Q("Content", (string)null), s => s.paddingTop = 10, s => s.paddingTop = StyleKeyword.Null);
    }
    private static void Set(IStyle s, float x, float y, float w, float h)
    {
        if (Math.Abs(s.left.value.value - x) > 0.5f) s.left = x;
        if (Math.Abs(s.top.value.value - y) > 0.5f) s.top = y;
        if (Math.Abs(s.width.value.value - w) > 0.5f) s.width = w;
        if (Math.Abs(s.height.value.value - h) > 0.5f) s.height = h;
    }

    // What was changed inside FM's tiles, to be put back when the page is FM's again
    private static readonly List<(VisualElement E, Action<IStyle> Undo)> Undone = new();
    private static readonly HashSet<IntPtr> Touched = new();
    private static void Change(VisualElement e, Action<IStyle> now, Action<IStyle> undo)
    {
        if (e == null || !Touched.Add(e.Pointer)) return;
        Undone.Add((e, undo));
        now(e.style);
    }

    // The news tile without the fixtures and the table. Its parts get their widths from FM (ExpandableContentElement) as the tile changes
    // size: the least width given here outdoes them, and what is not shown stands outside the row.
    private static void OnlyNews(VisualElement tile)
    {
        var left = tile.Q("LHS", (string)null);
        var row = left?.hierarchy.parent;
        if (row == null) return;
        for (int i = 0; i < row.hierarchy.childCount; i++)
        {
            var e = row.hierarchy[i];
            if (e.Pointer == left.Pointer)
                Change(e, s => { s.minWidth = Length.Percent(100); s.maxWidth = StyleKeyword.None; s.marginRight = 0; s.flexShrink = 0; }, s => { s.minWidth = StyleKeyword.Null; s.maxWidth = StyleKeyword.Null; s.marginRight = StyleKeyword.Null; s.flexShrink = StyleKeyword.Null; });
            else
            {
                Change(e, s => { s.position = Position.Absolute; s.visibility = Visibility.Hidden; }, s => { s.position = StyleKeyword.Null; s.visibility = StyleKeyword.Null; s.display = StyleKeyword.Null; });
                if (e.style.display.value != DisplayStyle.None || e.style.display.keyword != StyleKeyword.Undefined) e.style.display = DisplayStyle.None;
            }
        }
        Change(left.Q("EmployedOnly", (string)null), s => { s.position = Position.Absolute; s.visibility = Visibility.Hidden; s.display = DisplayStyle.None; }, s => { s.position = StyleKeyword.Null; s.visibility = StyleKeyword.Null; s.display = StyleKeyword.Null; });
        // (451 high at the least, for the room it had over the fixtures)
        Change(left.Q("News", (string)null), s => s.minHeight = 0, s => s.minHeight = 451);
        // FM's heading is a small underlined link; HomePlan draws one like the other tiles' in its place
        foreach (string name in new[] { "standard-news-link", "tdd-news-link" }) Change(left.Q(name, (string)null), s => { s.visibility = Visibility.Hidden; s.marginBottom = 8 + HomePlan.NewsDown; }, s => { s.visibility = StyleKeyword.Null; s.marginBottom = StyleKeyword.Null; });
        if (_design != HomePlan.FrontPage)
        {
            // the story's first words, cut through at the picture's lower edge (the owner's picture of 0.18.0): the headline says it
            foreach (string name in new[] { "standard-news", "tdd-news" }) Change(left.Q(name, (string)null)?.Q("newsBodyText", (string)null), s => s.display = DisplayStyle.None, s => s.display = StyleKeyword.Null);
            // the picture as high as three stories under it leave room for
            float high = HomePlan.Picture(HomePlan.Cells(_design, _w, _h).News.H * _k);
            foreach (string name in new[] { "standard-news", "tdd-news" }) Change(left.Q(name, (string)null), s => s.height = high, s => s.height = StyleKeyword.Null);
            return;
        }
        // Front page: the picture at the left, as high as the tile, and the other stories beside it
        var rest = left.Q("OtherNewsRemap", (string)null);
        var both = rest?.hierarchy.parent;
        if (both == null || both.hierarchy.childCount < 2) return;
        Change(both, s => { s.flexDirection = FlexDirection.Row; s.flexGrow = 1; s.flexShrink = 1; s.flexBasis = 0; s.minHeight = 0; s.alignItems = Align.Stretch; },
            s => { s.flexDirection = StyleKeyword.Null; s.flexGrow = StyleKeyword.Null; s.flexShrink = StyleKeyword.Null; s.flexBasis = StyleKeyword.Null; s.minHeight = StyleKeyword.Null; s.alignItems = StyleKeyword.Null; });
        Change(rest, s => { s.flexGrow = 1; s.flexShrink = 1; s.flexBasis = 0; s.minWidth = 0; }, s => { s.flexGrow = StyleKeyword.Null; s.flexShrink = StyleKeyword.Null; s.flexBasis = StyleKeyword.Null; s.minWidth = StyleKeyword.Null; });
        var turn = both.hierarchy[0];
        if (turn.Pointer == rest.Pointer) return;
        Change(turn, s => { s.width = Length.Percent(60); s.marginBottom = 0; s.marginRight = 14; }, s => { s.width = StyleKeyword.Null; s.marginBottom = StyleKeyword.Null; s.marginRight = StyleKeyword.Null; });
        foreach (string name in new[] { "standard-news", "tdd-news" })
        {
            var pic = turn.Q(name, (string)null);
            Change(pic, s => { s.height = StyleKeyword.Auto; s.flexGrow = 1; s.flexShrink = 1; s.flexBasis = 0; s.minHeight = 0; }, s => { s.height = StyleKeyword.Null; s.flexGrow = StyleKeyword.Null; s.flexShrink = StyleKeyword.Null; s.flexBasis = StyleKeyword.Null; s.minHeight = StyleKeyword.Null; });
            Change(pic?.hierarchy.parent, s => { s.flexGrow = 1; s.flexShrink = 1; }, s => { s.flexGrow = StyleKeyword.Null; s.flexShrink = StyleKeyword.Null; });
        }
    }

    private static void GiveBack()
    {
        foreach (var (e, undo) in Undone) try { undo(e.style); } catch { }
        Undone.Clear(); Touched.Clear();
        foreach (var (e, _) in Inked.Values) try { e.style.color = StyleKeyword.Null; } catch { }
        Inked.Clear(); Labels.Clear(); Quiet.Clear();
        if (_grid.panel == null) return;
        var home = Holder(_grid);
        if (home != null) home.style.overflow = StyleKeyword.Null;
        foreach (var t in Tiles(_grid)) { t.style.display = StyleKeyword.Null; t.style.opacity = StyleKeyword.Null; }
        var g = _tiled;
        _grid = null;                                   // not placed by us any more
        if (g != null) RowFill.Place(g);
    }

    // FM greys the headline of a message once it is read, and its labels are all nearly white. Here each label of a new one has its own colour, FM's for that kind.
    // A read one is as on the Messages page, headline and label (owner 26 Dec 2026, on 0.39.1: "read messages need to have the same hue under home as they do in
    // messages"; until then its headline was nearly white here). Rows are used again for others as the list moves.
    private static readonly Dictionary<IntPtr, (VisualElement E, string Class)> Inked = new();
    private static readonly (string Class, uint Ink)[] Tags =
    {
        ("message-tag-default", 0), ("message-tag-blue", 0x6FB2EE), ("message-tag-cyan", 0x35C3AE), ("message-tag-green", 0xB4CC4A), ("message-tag-magenta", 0xF07AC0), ("message-tag-navy", 0xA49DF7),
        ("message-tag-orange", 0xF0A05A), ("message-tag-purple", 0xCB86E4), ("message-tag-induction", 0xBFED26),
    };
    private const string Read = "portal-messages-item-message-text-read";

    private static readonly HashSet<IntPtr> Quiet = new();         // the labels of read messages
    private static readonly Dictionary<IntPtr, (VisualElement Head, IntPtr Label)> Labels = new();       // of each headline: a row keeps its parts
    private static IntPtr LabelOf(VisualElement head)
    {
        if (Labels.TryGetValue(head.Pointer, out var kept)) return kept.Label;
        if (Labels.Count > 80) Labels.Clear();
        var a = head.hierarchy.parent; VisualElement label = null;
        for (int up = 0; a != null && up < 7 && label == null; a = a.hierarchy.parent, up++)
        {
            label = UQueryExtensions.Query(a, null, "message-tag-text").First();
            if (label != null && UQueryExtensions.Query(a, "MessageHeadline", (string)null).ToList().Count > 1) return IntPtr.Zero;      // that is the list: this message has no label
        }
        var of = label?.Pointer ?? IntPtr.Zero;
        if (of != IntPtr.Zero) Labels[head.Pointer] = (head, of);
        return of;
    }

    private static void Brighten()
    {
        if (Tile(_grid, "Messages") is not { } tile) return;
        if (Inked.Count > 160) { foreach (var (e, _) in Inked.Values) if (e.panel == null) e.style.color = StyleKeyword.Null; foreach (var k in Inked.Where(x => x.Value.E.panel == null).Select(x => x.Key).ToList()) Inked.Remove(k); }
        void Ink(VisualElement e, string cls, uint ink)
        {
            if (Inked.TryGetValue(e.Pointer, out var was) && was.Class == cls) return;
            if (cls == "") { if (was.E != null) { e.style.color = StyleKeyword.Null; Inked.Remove(e.Pointer); } return; }
            e.style.color = ink == 0 ? StyleKeyword.Null : new StyleColor(Hex(ink)); Inked[e.Pointer] = (e, cls);
        }
        var heads = UQueryExtensions.Query(tile, "MessageHeadline", (string)null).ToList();
        Quiet.Clear();
        for (int i = 0; i < heads.Count && i < 40; i++) if (heads[i].ClassListContains(Read) && LabelOf(heads[i]) is var label && label != IntPtr.Zero) Quiet.Add(label);
        var tags = UQueryExtensions.Query(tile, null, "message-tag-text").ToList();
        for (int i = 0; i < tags.Count && i < 80; i++)
        {
            var e = tags[i]; string cls = ""; uint ink = 0;
            bool Has(string c) { var a = e.hierarchy.parent; for (int up = 0; a != null && up < 4; a = a.hierarchy.parent, up++) if (a.ClassListContains(c)) return true; return false; }
            if (Quiet.Contains(e.Pointer)) { Ink(e, Read, 0); continue; }
            if (Inked.TryGetValue(e.Pointer, out var was) && Has(was.Class)) continue;
            foreach (var (c, k) in Tags) if (Has(c)) { cls = c; ink = k; break; }
            Ink(e, cls, ink);
        }
    }

    // ---- live --------------------------------------------------------------------------------------------------------------------------------

    private static void Live(float now)
    {
        if (_grid.panel == null || _host.panel == null)
        {
            // FM may bring the same page back: it stands as it was for a while
            if (_goneAt < 0) _goneAt = now; else if (now - _goneAt > Gone || _grid.panel != null) Drop();
            return;
        }
        if (_goneAt >= 0) { _goneAt = -1f; _look = 0; _since = now; _stale = true; _staleAt = 0; }
        if (_mail?.panel != null) HomeMail.Hand(_mail);
        // after 0.46.1: read while a holiday went on, and the game stands on another day by now
        if (!_stale && _r != null && ClubStage.Showing(_host) && (_next ?? _r) is { Day: var day } && day != _redone && DayWatch.Old(day, now))
        {
            _redone = day; _known = null; _stale = true; _staleAt = -100f;
            if (_olds++ < 12) Note($"it was read on another day ({day}; now {DayWatch.Date}): read again");
        }
        // told as the Continue card comes up: read once it is down, with the day over
        if (_stale && _r != null && now - _staleAt > 1f && (!ProcTime.Up || ContinueCard.Homing || now - _staleAt > 20f && !ContinueCard.On) && ClubStage.Showing(_host)) { _stale = false; _next?.End(); Forget(); _next = Start(now); }
        Along(now);
        if (now >= _look)
        {
            _look = now - _since < Settling ? now + 0.05f : now + Every;
            if (ClubStage.Room(_grid, HomePlan.MinW, HomePlan.MinH, out float w, out float h, out float k) && (Math.Abs(w - _w) > 0.5f || Math.Abs(h - _h) > 0.5f || Math.Abs(k - _k) > 0.002f))
            {
                if (!HomePlan.Fits(w, h)) { Leave($"the page became {w:0} x {h:0}: FM's shown"); return; }
                _w = w; _h = h; _k = k; _page.Small = k; _built = -1;
            }
            // FM may put up another grid for another size
            if (_tiled?.panel == null && Tile(_grid, "Messages") == null) { var again = _grid; Drop(); _found = again; _since = now; return; }
            Fit(); Arrange(); Brighten(); HomeMail.Look(_mail = Tile(_grid, "Messages"), now);
        }
        if (_r == null)
        {
            // opened while the game continues: read now, and again once the day is over
            if (ClubOurs.Now(now)) { _stale = ProcTime.Up; _staleAt = now; _r = Start(now); _built = -1; }
            else if (now - _since > TeamBy) { Leave("no club of yours known: FM's page shown"); return; }
            else return;
        }
        if (_again >= 0) { Paint(now); return; }
        var on = _next ?? _r;
        if (!on.A.Empty) on.A.Pump(Idle.ForPage(ContinueCard.On ? 1 : 6));
        Follow(on, now);
        if (on.Nation) { Leave("a nation's team: FM's page shown"); return; }
        if (on == _r && now - _r.From > TeamBy && !_r.GamesIn && !_r.F.Us.Team.Is)
        {
            // after 0.45.1: asked again, twice at most, and who you are with it, before the page is left to FM (it asked about the last save's club)
            if (_voids++ < 2) { Note("FM said nothing about your team: asked for again"); ClubOurs.NewSave(); var again = _grid; Drop(); _found = again; _since = now; return; }
            Leave($"FM said nothing about your team: its page shown (not answered: {_r.A.Missing})"); return;
        }
        if (_r.F.Us.Team.Is) _voids = 0;
        More(on, now);
        if (_next is { Final: true }) { _r.End(); _r = _next; _next = null; _built = -1; if (_along) _r.A.End(); }
        Paint(now);
    }

    // On a holiday the game goes on for weeks behind the Continue pop-up, and this page beside it stood on the day it began (the owner on
    // 0.55). Each day it is read again, a millisecond a frame. What it has open is let go first, and stays so: FM works a value out anew only
    // once nobody has it open. Read once more when the card is down, as ever
    private static void Along(float now)
    {
        bool on = ContinueCard.Long(now) && ClubStage.Showing(_host);
        if (on != _along) { _along = on; if (on) _days = 0; else { _again = -1; _told = ""; _built = -1; if (News(_grid) is { } back) back.style.opacity = StyleKeyword.Null; if (_days > 0) Note($"read {_days} times while the game went on"); } }
        if (!on || _r == null) return;
        if (_again >= 0)
        {
            if (Beat.Count < _again) return;
            _again = -1; Forget(); _known = null; _next?.End(); _next = Start(now); _days++;
            return;
        }
        var day = ContinueCard.Day;
        if (_next != null || !_r.Final || day.Year <= 0 || _r.F.Today.Equals(day) || now - _r.From < 3f || ContinueCard.Reads) return;
        _stale = true; _staleAt = now; _r.A.End(); _again = Beat.Count + 3;
    }
    private static bool _along; private static int _again = -1, _days; private static string _told = "";

    private static void Paint(float now)
    {
        // FM's news tile stands still as well: the pop-up's news over it for as long
        var stories = _along ? ContinueCard.Stories : null;
        if (stories is not { Count: > 0 } || !HomePlan.HasNews(_design)) stories = null;
        string told = stories == null ? "" : string.Join("|", stories.Select(s => s.Title + s.Age));
        if (told != _told) { _told = told; _built = -1; if (News(_grid) is { } tile) { if (stories != null) tile.style.opacity = 0f; else tile.style.opacity = StyleKeyword.Null; } }
        // what was known at the last look is drawn until the new answers are in
        bool early = !_r.Final && _known != null;
        if (_built < 0 && !_r.Final && !early && now - _r.From < (_r.OppAsked && _r.A.AllIn ? 0.05f : FirstAt)) return;
        int version = early ? 0 : 1 + _r.A.Version;
        if (_built != version && !_page.Busy && (_built < 0 || now - _drawnAt >= Pause))
        {
            _built = version; _drawnAt = now; _painted = Theme.Version;
            HomeFacts f;
            if (early) { f = _known; Shown(f); Extra(f, _r); } else { Whole(_r); Extra(_r.F, _r); f = _r.F; if (_r.Final && !_stale) { _known = f; StartKeep.Keep(f); } }
            _page.Show(HomePlan.Build(f, _design, _w, _h, stories));
        }
        bool done = _page.Pump(_shown ? 1.5 : 12);
        if (!done || _shown) return;
        _shown = true; _faults = 0;
        if (_pages++ < 8) Note($"{LayoutRule.Home.Names[_design]} shown {(now - _since) * 1000:0} ms after FM's page, {_w:0} x {_h:0}, {_page.Made} elements ({(early ? "as at the last look" : _r.Final ? "all in" : "still open: " + _r.A.Missing)})");
    }
    // the tiles' words may have come since
    private static void Shown(HomeFacts f) { if (f.FmWeek && _r != null) _r.F.FmWeek = true; }

    // ---- what is asked ----------------------------------------------------------------------------------------------------------------------

    private static Reading Start(float now)
    {
        var r = new Reading { From = now };
        var f = r.F; var a = r.A; var t = ClubOurs.Team; var c = ClubOurs.Club;
        a.At = ClubAsk.PlaceOf(c, t, null, true, null, ("teamrequestingreport", t), ("previousamount", TypedValue.Create(6)), ("futureamount", TypedValue.Create(12)), ("number", TypedValue.Create(10)));
        Fm.Once("game.CurrentGameDate", v => { try { string s = v?.AsString() ?? ""; var d = ContractPlan.GameDate(s); if (d.Year > 0) { r.Day = s; f.Today = d; r.DayIn = true; a.Version++; } } catch { } });
        a.Named(t, "", f.Us.Team);
        a.Text(t, "ShortName", s => f.Us.Team.Brief = s, false);
        a.Ask(t, "IsNation", v => r.Nation = ClubAsk.Yes(v), false);
        ClubAsk.Colours(a, c, x => f.Colour = x);
        Shirt(a, t, f.Us);
        a.Text(t, "LeaguePositionString", s => r.Place = s);
        a.Text(t, "NextMatchDaysText", s => f.Days = s);
        a.Named(t, "DivisionOrNextDivisionIfNone", f.League, 2);
        a.List(t, "FixtureList", rows => { r.GamesIn = true; r.Games.Clear(); foreach (var row in rows) r.Games.Add(Row(a, row)); }, most: 24);
        a.List(t, "Division.CurrentStage.LeagueTable", rows => { f.Table.Clear(); foreach (var row in rows) f.Table.Add(CompSite.Row(a, row)); }, most: 40);
        Chances(r, t);
        News(a, t, r.Notes);
        a.List(t, "CurrentInjuryList", rows =>
        {
            r.Hurt.Clear();
            foreach (var row in rows)
            {
                var x = new Injured(); r.Hurt.Add(x);
                a.Injured(row, x.P, s => x.Short = s);
            }
        }, false, most: 14);
        Leader(a, t, r.Leads[0], "HighestAverageRatingPlayer", true);
        Leader(a, t, r.Leads[1], "TopGoalscorerPlayer", false);
        Leader(a, t, r.Leads[2], "MostAssistsPlayer", false);
        a.Words(t, General + "PerformanceSummaryExtended", s => f.Summary = s);
        a.Num(c, "TransferBudget", n => r.Budget = n, false);
        a.List(ClubOurs.Human, "TrainingCalendar.DaysOverview", rows =>
        {
            r.Days.Clear();
            foreach (var row in rows)
            {
                var d = new Day(); r.Days.Add(d);
                a.Text(row, "DayOfTheWeek", s => d.Name = s, false);
                a.Text(row, "DayOfTheMonth", s => d.No = s, false);
                a.Ask(row, "IsCurrentDay", v => d.Today = ClubAsk.Yes(v));
                a.Ask(row, "HasDayPassed", v => d.Passed = ClubAsk.Yes(v));
                a.List(row, "Events", all =>
                {
                    d.Events = new();
                    foreach (var one in all)
                    {
                        var e = new Event(); d.Events.Add(e);
                        a.Text(one, "SessionName", s => e.Name = s, false);
                        a.Text(one, "ShortString", s => e.Brief = s, false);
                        a.Text(one, "DisplayString", s => e.Said = s, false);
                        a.Text(one, "SessionCategory", s => e.Kind = s, false);
                        a.Named(one, "TeamOpponent", e.Team, 0, false);
                    }
                }, most: 6);
            }
        }, most: 42);
        return r;
    }
    private const string General = "KeyFindingsVisuals.GeneralPerformanceVisual.";

    private static void Shirt(ClubAsk a, TypedValue team, HomeSide s)
    {
        a.Ask(team, "KitHome.BackgroundColour", v => s.One = ClubAsk.Colour(v));
        a.Ask(team, "KitHome.ForegroundColour", v => s.Two = ClubAsk.Colour(v));
    }

    internal static Game Row(ClubAsk a, TypedValue row)
    {
        var g = new Game { Result = 2, One = new(), Two = new() };
        a.Named(row, "HomeTeam", g.One); a.Text(row, "HomeTeam.ShortName", s => g.One.Brief = s, false);
        a.Named(row, "AwayTeam", g.Two); a.Text(row, "AwayTeam.ShortName", s => g.Two.Brief = s, false);
        a.Named(row, "Competition", g.Comp, 2);
        a.Ask(row, "FixtureDate", v => g.Day = ClubRead.Day(ClubAsk.Str(v)));
        a.Text(row, "KickoffTime", s => g.Time = s, false);
        a.Text(row, "Stadium.Name", s => g.Ground = s, false);
        a.Ask(row, "HasFinalResult", v => g.Over = ClubAsk.Yes(v));
        a.Num(row, "HomeScore", n => g.OneN = n, false);
        a.Num(row, "AwayScore", n => g.TwoN = n, false);
        a.Text(row, "MatchVenueShort", x => g.Neutral = x.StartsWith("N", StringComparison.OrdinalIgnoreCase), false);
        return g;
    }

    private static void News(ClubAsk a, TypedValue team, List<(string Text, string Hint)> into, ClubAsk.Place at = null) => a.List(team, "NextFixture.TeamNews", rows =>
    {
        into.Clear();
        foreach (var row in rows)
        {
            int i = into.Count; into.Add(("", ""));
            a.Words(row, "Text", s => { if (i < into.Count) into[i] = (s, into[i].Hint); }, at: at);
            a.Words(row, "Hint", s => { if (i < into.Count) into[i] = (into[i].Text, s); }, false, at);
        }
    }, at: at, most: 20);

    private static void Leader(ClubAsk a, TypedValue team, HomeLead l, string path, bool rating, ClubAsk.Place at = null, bool counts = true)
    {
        a.Named(team, path + ".Player", l.P, 0, counts, at);
        a.Ask(team, path + ".StatValue", v =>
        {
            double n = ClubAsk.Number(v); string s = ClubRead.Said(ClubAsk.Str(v));
            l.Value = double.IsNaN(n) ? s.Contains('{') ? "" : s : n <= 0 ? "" : rating ? n.ToString("0.00", Sheet.Inv) : n.ToString("0", Sheet.Inv);
            if (rating && double.TryParse(l.Value, System.Globalization.NumberStyles.Float, Sheet.Inv, out n)) l.Ink = n > 0 ? Sheet.RatingInk(n) : null;
        }, counts, at);
    }

    // What depends on the first answers, and what comes from elsewhere than the reading's own asks
    private static void Follow(Reading r, float now)
    {
        var f = r.F; var a = r.A;
        if (!r.OppAsked && r.GamesIn && r.DayIn && a.Empty && (a.AllIn || now - r.From > 0.6f))
        {
            Sides(r);
            r.OppAsked = true;
            var g = f.Face == 1 ? f.Last : f.Next;
            if (g?.Opp.Ref != null && Fm.AsTyped(g.Opp.Ref as Il2CppSystem.Object) is { } them) Them(r, them, g);
            if (f.Face == 1) After(r); else if (f.Face == 2) Break(r);
        }
        if (r.Squad != Squad.Version) { r.Squad = Squad.Version; a.Version++; }
        if (!r.NamesAsked && r.In.Count > 0 && a.Empty && r.In.All(x => !double.IsNaN(x.Fee))) New(r);
        if (now >= _linkAt || r.WheelNext == 0) { _linkAt = now + (now - r.From < 2f ? 0.1f : 1f); Money(r); }
        Figures(r, now);
        if (r.Final || !r.A.Settled(now, r.OppAsked && f.Us.Team.Is, Cap) || r.In.Count > 0 && !r.NamesAsked && now - r.From < Cap) return;
        if ((!r.OppAsked || r.Waits) && now - r.From < Cap) return;
        if (!r.NamesAsked && r.In.Count > 0) { New(r); return; }
        r.Final = f.Settled = true; a.Version++;
        Whole(r);
        if (f.FmWeek && _page != null) { if (r == _next && _r != null) _r.F.FmWeek = true; Arrange(); }
        if (_pages < 8) Note($"all in after {(now - r.From) * 1000:0} ms ({a.Count} asks; {f.Games.Count} matches, table {f.Table.Count}, {f.Leads.Count} leaders, week {r.Days.Count} days{(f.FmWeek ? " (FM's tile)" : "")}, wheel {f.Wheel.Count}, out {f.Us.Out.Count} and {f.Opp.Out.Count}, {r.Hurt.Count} injured, {r.Hurt.Count(x => x.Short != "")} with a time (\"{r.Hurt.FirstOrDefault(x => x.Short != "")?.Short}\"), {f.Leads.Count(l => l.Note != "")} of them leaders; not answered: {a.Missing})");
    }

    private static void Them(Reading r, TypedValue them, Game g)
    {
        var a = r.A; var s = r.Opp; var at = ClubAsk.PlaceOf(null, them, null, true, null, ("teamrequestingreport", ClubOurs.Team), ("previousamount", TypedValue.Create(6)), ("futureamount", TypedValue.Create(2)));
        s.Team = g.Opp; ClubScale.Soon = them;       // the league of the next opponent, for their report
        a.Ask(them, "KitHome.BackgroundColour", v => s.One = ClubAsk.Colour(v), true, at);
        a.Ask(them, "KitHome.ForegroundColour", v => s.Two = ClubAsk.Colour(v), true, at);
        a.Text(them, "LeaguePositionString", x => r.OppPlace = x, true, at);
        a.Named(them, "DivisionOrNextDivisionIfNone", r.OppLeague, 2, true, at);
        a.List(them, "FixtureList", rows => { r.Theirs.Clear(); foreach (var row in rows) r.Theirs.Add(Result(a, row, at)); }, true, at, 12);
        if (r.F.Face != 0) return;
        News(a, them, r.OppNotes, at);
        var top = new HomeLead(); r.OppMan = top.P;
        a.Named(them, "TopGoalscorerPlayer.Player", top.P, 0, true, at);
        a.Num(them, "TopGoalscorerPlayer.StatValue", n => r.OppGoals = n <= 0 ? "" : n == 1 ? "1 goal" : $"{n:0} goals", true, at);
        a.Ask(them, "PreviousMeetings.LastFixture", v => { if (v.Get() != null) r.Met = Row(a, Fm.Rewrap(v)); }, true, at);
    }
    // of their matches only how they ended is shown
    internal static Game Result(ClubAsk a, TypedValue row, ClubAsk.Place at)
    {
        var g = new Game { Result = 2, One = new(), Two = new() };
        a.Named(row, "HomeTeam", g.One, 0, true, at); a.Named(row, "AwayTeam", g.Two, 0, true, at); a.Text(row, "HomeTeam.ShortName", s => g.One.Brief = s, false, at); a.Text(row, "AwayTeam.ShortName", s => g.Two.Brief = s, false, at);
        a.Ask(row, "FixtureDate", v => g.Day = ClubRead.Day(ClubAsk.Str(v)), true, at);
        a.Ask(row, "HasFinalResult", v => g.Over = ClubAsk.Yes(v), true, at);
        a.Num(row, "HomeScore", n => g.OneN = n, false, at); a.Num(row, "AwayScore", n => g.TwoN = n, false, at);
        return g;
    }

    // The day after a match: who made it
    private static void After(Reading r)
    {
        var a = r.A;
        a.List(ClubOurs.Team, "LastFixture.PastMatchPlayerTacticData", rows =>
        {
            r.Men.Clear();
            foreach (var row in rows)
            {
                var m = new Man(); r.Men.Add(m);
                a.Named(row, "Player", m.P);
                a.Num(row, "MatchRating", n => m.Rating = n);
                a.Ask(row, "ScoredInMatch", v => { double n = ClubAsk.Number(v); m.Goals = double.IsNaN(n) ? ClubAsk.Yes(v) ? 1 : 0 : (int)n; });
            }
        }, most: 30);
    }

    // No match for a while: the window, and who joined
    private static void Break(Reading r)
    {
        var a = r.A;
        if (ClubOurs.Comp != null)
        {
            a.Num(ClubOurs.Comp, "TransferWindowData.TransferWindowStatus", n => r.WindowStatus = n);
            a.Num(ClubOurs.Comp, "TransferWindowData.TransferWindowDaysRemaining", n => r.WindowDays = n);
        }
        a.Ask(ClubOurs.Club, "DomesticDivision.CurrentYear.PropertyValue", v =>
        {
            if (v.Get() == null || r.Extra) return;
            r.Extra = true; r.Year = Fm.Rewrap(v);
            var at = ClubAsk.PlaceOf(ClubOurs.Club, ClubOurs.Team, r.Year, true);
            a.List(ClubOurs.Club, "DomesticDivision.SeasonTransferInfo.SeasonTransfersInPlayers", rows =>
            {
                r.In.Clear();
                foreach (var row in rows)
                {
                    var x = new Joined { Src = row }; r.In.Add(x);
                    a.Num(row, "Fee", n => x.Fee = n, true, at);
                    a.Ask(row, "IsOnLoan", y => x.Loan = ClubAsk.Yes(y), true, at);
                }
            }, true, at, 40);
        });
    }
    private static void New(Reading r)
    {
        r.NamesAsked = true;
        var two = r.In.OrderByDescending(x => double.IsNaN(x.Fee) ? -1 : x.Fee).Take(2).ToList();
        r.In.Clear(); r.In.AddRange(two);
        foreach (var x in two) { x.Fee = double.IsNaN(x.Fee) ? -1 : x.Fee; r.A.Named(x.Src, "Player", x.P); r.A.Named(x.Src, "SellingTeam", x.From); }
    }

    // ---- from FM's tiles -------------------------------------------------------------------------------------------------------------------------

    private static string Says(string tile, string name) { try { return Fm.Text(Tile(_grid, tile)?.Q(name, (string)null)?.TryCast<TextElement>()?.text ?? "").Trim(); } catch { return ""; } }

    // The budgets as FM's own tiles say them, in the currency and by the week or the year as chosen in FM
    private static void Money(Reading r)
    {
        var f = r.F;
        string a = Says("TransferBudget", "AvailableValueText"), b = Says("TransferBudget", "SpendingValueText"), c = Says("WageBudget", "AvailableValueText"), d = Says("WageBudget", "SpendingValueText");
        static double V(string s) => ContractPlan.ParseMoney(s).Value;
        if (double.IsNaN(V(a))) a = ""; if (double.IsNaN(V(c))) c = "";
        string spent = double.IsNaN(V(b)) ? "" : b + " spent", paid = double.IsNaN(V(d)) ? "" : d + " paid";
        if (f.Transfer == a && f.Spent == spent && f.Wages == c && f.Paid == paid) return;
        (f.Transfer, f.Spent, f.Wages, f.Paid) = (a, a == "" ? "" : spent, c, c == "" ? "" : paid);
        (f.TransferLeft, f.WagesUsed) = HomePlan.Parts(V(a), V(b), V(c), V(d));
        r.A.Version++;
    }

    // The wheel's figures, as FM's Data Hub tile drew them; a tile without its chart, FM's list of them
    private static void Figures(Reading r, float now)
    {
        if (r.WheelIn || now < r.WheelNext || now - r.From > WheelBy) return;
        r.Waits = ClubScale.Hold(null, now);       // the league's clubs, for its scale
        r.WheelNext = now + (r.Waits ? 0.03f : 0.1f);
        if (r.Waits) return;
        var l = OppReport.Spokes(Tile(_grid, "DataHub"));
        if (l == null && r.Points != null)
        {
            l = r.Points.Select(OppReport.Of).Where(s => s != null).ToList();
            r.Points = null;
        }
        if (l is { Count: >= 3 }) { ClubScale.Put(l); r.WheelIn = true; r.F.Wheel.Clear(); r.F.Wheel.AddRange(l); r.A.Version++; return; }
        if (r.WheelAsked || now - r.From < WheelAsk) return;
        r.WheelAsked = true;
        r.A.List(ClubOurs.Team, General + "DataPointList", rows => r.Points = rows, false, most: 16);
    }

    // ---- from the answers to what the page says ---------------------------------------------------------------------------------------------

    private static void Sides(Reading r)
    {
        var f = r.F; string us = f.Us.Team.Name;
        foreach (var g in r.Games) g.Side(n => n == us);
        f.Games.Clear();
        f.Games.AddRange(r.Games.Where(g => g.Opp.Is && g.Day != "").OrderBy(g => ClubRead.DayNumber(g.Day)));
    }

    private static List<Absent> Absent(List<(string Text, string Hint)> notes) => notes.Select(n => ReportPlan.Read(n.Text, n.Hint)).Where(x => x != null).ToList();
    private static List<int> Form(IEnumerable<Game> games) => games.Where(g => g.Over && g.Result != 2).OrderBy(g => ClubRead.DayNumber(g.Day)).Select(g => g.Result).TakeLast(5).ToList();

    private static void Whole(Reading r)
    {
        var f = r.F; string us = f.Us.Team.Name;
        Sides(r);
        f.Us.Form = Form(f.Games);
        foreach (var row in f.Table) row.Ours = row.Team.Name == us && us != "";
        f.Table.Sort((x, y) => (x.Pos == 0 ? 999 : x.Pos).CompareTo(y.Pos == 0 ? 999 : y.Pos));
        string Stands(string place, string name) => place == "" ? "" : f.Table.FirstOrDefault(q => q.Team.Name == name) is { Points: not "" } q ? $"{place}, {q.Points} points" : place;
        f.Us.Place = Stands(r.Place, us);
        f.Us.Out = Absent(r.Notes);
        // them
        var o = f.Opp = r.Opp; string them = o.Team.Name;
        foreach (var g in r.Theirs) g.Side(n => n == them);
        o.Form = Form(r.Theirs.Where(g => g.Opp.Is));
        o.Place = f.Table.Any(q => q.Team.Name == them) || r.OppLeague.Name == "" || r.OppPlace == "" || r.OppLeague.Name == f.League.Name ? Stands(r.OppPlace, them) : $"{r.OppPlace}, {Or(r.OppLeague)}";
        o.Out = Absent(r.OppNotes);
        // the same news for both would be of one side: then yours is the list of the injured
        if (f.Us.Out.Count > 0 && f.Us.Out.Select(x => x.Name).SequenceEqual(o.Out.Select(x => x.Name))) f.Us.Out.Clear();
        ReportPlan.Add(f.Us.Out, r.Hurt.Where(x => x.Name != "").Select(x => new Absent { Name = x.Name, Why = x.Short == "" ? "Injured" : $"Out {x.Short}", State = 1 }));
        f.KeyMan = r.OppMan; f.KeySaid = r.OppGoals;
        r.Met?.Side(n => n == us);
        f.Meeting = r.Met is { Over: true, Score: not "" } ? r.Met : null;
        // your players
        f.Leads.Clear();
        f.Leads.AddRange(r.Leads.Where(l => l.P.Is && l.Value != ""));
        if (f.Leads.Count > 0)
        {
            if (Most("KP", "Key passes") is { } kp) f.Leads.Add(kp);
            if (Most("CS", "Clean sheets") is { } cs) f.Leads.Add(cs);
        }
        foreach (var l in f.Leads) l.Note = r.Hurt.FirstOrDefault(h => h.Name == l.P.Name) is { } h ? h.Short == "" ? "Injured" : $"Out {h.Short}" : "";
        Week(r);
        f.Made.Clear(); var scorers = r.Men.Where(m => m.Goals > 0).Select(m => m.P.Name).ToList();
        foreach (var m in r.Men.Where(m => m.P.Is && !double.IsNaN(m.Rating)).OrderByDescending(m => m.Goals).ThenByDescending(m => m.Rating).Take(2))
            f.Made.Add(new HomeMan { P = m.P, Said = (m.Goals > 0 ? HomePlan.Scored(m.Goals > 1 ? m.Goals : MatchGoals.Of(scorers, m.P.Name)) : "Rated ") + m.Rating.ToString("0.00", Sheet.Inv) });
        // FM's numbers are pounds: the budget says what they are in the money shown
        var (sym, shown, _) = ContractPlan.ParseMoney(f.Transfer);
        double k = ContractPlan.Factor(r.Budget, shown);
        f.New.Clear();
        if (r.NamesAsked) foreach (var x in r.In.Where(x => x.P.Is))
            f.New.Add(new HomeMan { P = x.P, Said = string.Join(", ", new[] { x.From.Is ? "From " + x.From.Name : "", x.Loan ? "on loan" : x.Fee > 0 && !double.IsNaN(k) && sym != null ? TransferPlan.Money(x.Fee * k, sym) : x.Fee == 0 ? "free" : "" }.Where(s => s != "")) });
        f.Window = double.IsNaN(r.WindowDays) || r.WindowDays <= 0 ? "" : $"The transfer window {(r.WindowStatus == 0 ? "opens" : "closes")} {(r.WindowDays == 1 ? "tomorrow" : $"in {r.WindowDays:0} days")}.";
    }
    private static string Or(Named n) => n.Brief != "" ? n.Brief : n.Name;

    // The most of something this season among your players (Squad's figures are per 90 minutes)
    private static HomeLead Most(string key, string what)
    {
        int i = ScoreRule.At(key); double best = 0; Squad.Player who = null;
        foreach (var p in Squad.Players)
        {
            if (p.Values == null || p.Values.Length <= League.Measures.Length + 1 || p.Name == "") continue;
            double n = Math.Round(p.Values[i] * p.Minutes / 90.0);
            if (n > best && !double.IsInfinity(n)) { best = n; who = p; }
        }
        return who == null ? null : new HomeLead { What = what, Value = best.ToString("0", Sheet.Inv), P = new Named { Name = who.Name, Raw = who.Raw, Ref = who.Obj } };
    }

    private static void Week(Reading r)
    {
        var f = r.F; f.Week.Clear();
        int today = r.Days.FindIndex(d => d.Today);
        // FM's list may hold more weeks than this one
        int from = r.Days.Count > 7 && today >= 0 ? today / 7 * 7 : 0;
        for (int i = from; i < r.Days.Count && i < from + 7; i++)
        {
            var d = r.Days[i];
            string date = ""; string name = d.Name, no = d.No;
            if (today >= 0 && f.Today.Y > 0)
            {
                var on = new System.DateTime(f.Today.Y, f.Today.M, f.Today.D).AddDays(i - today);
                name = on.DayOfWeek.ToString().Substring(0, 3); no = on.Day.ToString(Sheet.Inv); date = $"{on.Day}/{on.Month}/{on.Year}";
            }
            var h = new HomeDay { Name = name.Length > 3 ? name.Substring(0, 3) : name, No = no, Date = date, Today = d.Today, Passed = d.Passed };
            var game = date == "" ? null : f.Games.FirstOrDefault(g => ClubRead.DayNumber(g.Day) == ClubRead.DayNumber(date));
            bool put = false;
            void Match(Named team) { if (!put) h.Sessions.Add(new HomeSession { Name = team.Name, Kind = 7, Team = team, Time = game == null ? "" : game.Over ? DayRule.Score(game) : game.Time }); put = true; }
            foreach (var e in d.Events)
            {
                if (e.Team.Is) { Match(game?.Opp ?? e.Team); continue; }
                string say = new[] { e.Name, e.Brief, e.Said }.FirstOrDefault(s => s != "" && !s.Contains('{')) ?? "";
                if (say != "") h.Sessions.Add(new HomeSession { Name = say, Kind = HomePlan.KindOf(say, e.Kind) });
            }
            if (game != null) Match(game.Opp);
            f.Week.Add(h);
        }
        bool any = f.Week.Any(d => d.Sessions.Any(s => s.Kind != 7));
        if (!any) f.Week.Clear();
        f.FmWeek = !any && f.Settled && Tile(_grid, "Training") != null;
    }

    // ---- ways on ------------------------------------------------------------------------------------------------------------------------------

    private static bool Head(VisualElement e) { var b = e?.Q("title-link-button", (string)null)?.TryCast<SIButton>(); if (b == null) return false; b.Submit(); return true; }

    private static bool Report()
    {
        var g = _r?.F.Next;
        if ((g?.Opp.Ref as Il2CppSystem.Object) is not { } o || Fm.AsTyped(o) is not { } them) { Note("go:report: the next opponent isn't known yet"); return false; }
        return MarkPages.TeamReport(them);
    }

    private static void Clicked(string what)
    {
        try
        {
            bool went = what switch
            {
                // after 0.42: FM's Home needn't have the tile of the report (0.42.0: twelve presses, no way there), so its page is opened itself
                "go:report" => Report() || Head(Tile(_grid, "ClubTeamReport")),
                _ when what.StartsWith(HomePlan.Fixture, StringComparison.Ordinal) => FixtureOpen.Go(int.TryParse(what.AsSpan(HomePlan.Fixture.Length), out int day) ? day : 0),
                "go:tactics" => Rail.Press("ClubTacticsButton"),
                "go:fixtures" => Rail.Press("OlrFixturesButton"),
                "go:table" => Head(Tiles(_grid).FirstOrDefault(e => e.name.Contains("Adaptive"))?.Q("LeagueTable", (string)null)) || Rail.Press("OlrCompetitionsButton"),
                "go:squad" => Rail.Press("SquadButton"),
                "go:training" => Head(Tile(_grid, "Training")) || Rail.Press("TrainingButton"),
                "go:datahub" => Head(Tile(_grid, "DataHub")) || Rail.Press("OlrDataHubButton"),
                "go:finances" => Head(Tile(_grid, "TransferBudget")) || Rail.Press("OlrFinancesButton"),
                "go:news" => Rail.Press("OlrNewsButton"),
                "go:deals" => Rail.Press("OlrTransfersButton"),
                "go:contracts" => Rail.Press("OlrPlannerButton"),
                "go:targets" => RecruitPages.Open("find"),
                "go:scouting" => RecruitPages.Open("reports"),
                "go:vision" => Rail.Press("ClubButton"),
                _ => true,
            };
            if (!went) Note($"{what}: FM's way there was not found");
        }
        catch (Exception e) { Note($"{what}: {Hover.FirstLine(e.Message)}"); }
    }
}
